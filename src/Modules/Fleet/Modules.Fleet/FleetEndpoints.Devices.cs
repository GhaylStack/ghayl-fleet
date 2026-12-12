using GhaylFleet.Framework.Shared.Auditing;
using GhaylFleet.Framework.Shared.Identity.Authorization;
using GhaylFleet.Modules.Fleet.Contracts;
using GhaylFleet.Modules.Fleet.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Mvc;
using GhaylFleet.Framework.Shared.Constants;
using Microsoft.Extensions.Configuration;

namespace GhaylFleet.Modules.Fleet;

internal static partial class FleetEndpoints
{
    private static void MapDevices(RouteGroupBuilder group)
    {
        group.MapPost("/devices/{vehicleId:guid}/{operation}", DeviceOperationAsync)
            .WithName("FleetVehicleDevice").WithMetadata(new SensitiveHttpAuditAttribute())
            .RequirePermission(FleetPermissions.Manage);
    }

    private static async Task<IResult> DeviceOperationAsync(Guid vehicleId, string operation, int? minutes, int? threshold,
        Guid? bindingId, int? revision, HttpContext context, FleetService service, [FromServices] FleetAccess access,
        IConfiguration configuration, [FromServices] TimeProvider clock, CancellationToken ct)
    {
        context.Response.Headers.CacheControl = "no-store";
        if (context.User.HasClaim(c => c.Type == ClaimConstants.ActorSubject)) return Results.Forbid();
        if (operation is not ("status" or "connect" or "disconnect" or "refresh") ||
            minutes is < 1 or > 1440 || threshold is < 0 or > 255) return Results.BadRequest();

        await access.RequireCurrentWorkspaceAsync(FleetPermissions.Settings, ct).ConfigureAwait(false);
        await access.CurrentOwnerAsync(vehicleId, FleetPermissions.Manage, true, ct).ConfigureAwait(false);
        string? directory = configuration["FleetDevices:Directory"];
        var profile = await DeviceFiles.ReadAsync<DeviceProfile>(directory, vehicleId, "policy", ct).ConfigureAwait(false);
        var now = clock.GetUtcNow();
        if (profile is null || !profile.Valid(access.Tenant, vehicleId, now))
            return Results.Ok(new { status = "disabled" });
        var installation = new ApprovedFleetInstallation(access.Tenant, profile.Installation);
        var list = await service.ListDeviceMappingsAsync(installation, vehicleId, 1, 100, ct).ConfigureAwait(false);
        var binding = list.Items.FirstOrDefault(m => m.RevokedOnUtc is null && m.UntilUtc > now);
        if (operation == "connect")
        {
            if (binding is not null) return Results.Conflict();
            var decision = new FleetDeviceDecision(profile.Device, null, profile.ValidUntil, profile.PositionConsent,
                profile.DiagnosticConsent, profile.RetentionPolicy);
            binding = await service.AddDeviceMappingAsync(installation, vehicleId, decision, ct).ConfigureAwait(false);
        }
        if (binding is null) return Results.Ok(new { status = "available", profile.Origin });
        if (binding.Id != bindingId && operation is "disconnect" or "refresh") return Results.Conflict();
        if (operation == "disconnect")
        {
            if (revision != binding.Revision) return Results.Conflict();
            await service.RevokeDeviceMappingAsync(installation, vehicleId, binding.Id, binding.Revision, ct).ConfigureAwait(false);
            return Results.Ok(new { status = "available", profile.Origin });
        }
        var feed = new FleetDeviceFeed(profile, binding, directory!);
        var end = DateTimeOffset.FromUnixTimeMilliseconds(clock.GetUtcNow().ToUnixTimeMilliseconds());
        var start = new[] { binding.FromUtc, profile.ValidFrom,
            end.AddMinutes(-Math.Min(minutes ?? 60, profile.RetentionHours * 60)) }.Max().ToUniversalTime();
        var op = service.Diagnostics(installation, feed, feed);
        var importing = operation == "refresh";
        var fromMs = DateTimeOffset.FromUnixTimeMilliseconds(start.ToUnixTimeMilliseconds());
        if (fromMs < start) fromMs = fromMs.AddMilliseconds(1);
        var positions = new FleetPositionBatch("disabled", []);
        if (importing && profile.PositionConsent.HasValue && fromMs < end)
        {
            using var reader = new FleetTraccarPositionReader(
                new FleetTraccarOptions(true, access.Tenant, profile.Installation, profile.TraccarOrigin),
                configuration["FleetDevices:TraccarToken"], service.PositionAccess(installation, feed), clock);
            positions = await reader.ReadAsync(vehicleId, fromMs, end, ct).ConfigureAwait(false);
        }
        string ingestion = "disabled";
        FleetDriverSpeedViewResult? speed = null;
        FleetDiagnosticViewResult? latest = null;
        if (profile.DiagnosticConsent.HasValue && start < end)
        {
            if (importing)
            {
                var batch = await DeviceFiles.ReadAsync<DeviceBatch>(directory, vehicleId, "captures", ct).ConfigureAwait(false);
                ingestion = await feed.ImportAsync(batch, op, start, end, ct).ConfigureAwait(false);
                if (ingestion == "ok" && batch is not null && profile.Driver is { } driver && threshold.HasValue)
                    speed = await op.DriverSpeedAsync(driver.Id, vehicleId, batch.From.ToUniversalTime(),
                        batch.Until.ToUniversalTime(), threshold, feed, ct).ConfigureAwait(false);
            }
            latest = await op.LatestAsync(vehicleId, start, end, ct).ConfigureAwait(false);
        }
        await access.RequireCurrentWorkspaceAsync(FleetPermissions.Settings, ct).ConfigureAwait(false);
        var current = await DeviceFiles.ReadAsync<DeviceProfile>(directory, vehicleId, "policy", ct).ConfigureAwait(false);
        if (current != profile || !profile.Valid(access.Tenant, vehicleId, clock.GetUtcNow())) return Results.Conflict();
        var checkedBindings = await service.ListDeviceMappingsAsync(installation, vehicleId, 1, 100, ct).ConfigureAwait(false);
        if (!checkedBindings.Items.Contains(binding)) return Results.Conflict();
        return Results.Ok(new
        {
            status = "connected", profile.Origin, binding.Id, binding.Revision, binding.FromUtc, binding.UntilUtc,
            location = positions.Status,
            positions = positions.Positions.Select(x => new { x.Latitude, x.Longitude, x.EventTimeUtc, x.ProviderReceivedUtc, x.ObservedOnUtc }),
            ingestion, latest, speed, driverId = speed?.Summary is null ? (Guid?)null : profile.Driver?.Id
        });
    }
}
