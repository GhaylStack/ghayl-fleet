using GhaylFleet.Modules.Fleet.Contracts;
using GhaylFleet.Modules.Fleet.Domain;
using Microsoft.EntityFrameworkCore;

namespace GhaylFleet.Modules.Fleet.Services;

// Trusted operator inputs only. No request binding. A future configuration adapter must
// verify the installation and resolve the evidence references before invoking these methods.
internal sealed record ApprovedFleetInstallation(string TenantId, Guid InstallationId);

internal sealed record FleetDeviceDecision(long DeviceId, DateTimeOffset? FromUtc, DateTimeOffset UntilUtc,
    Guid? PositionApprovalId, Guid? DiagnosticsApprovalId, Guid RetentionPolicyId)
{
    public override string ToString() => nameof(FleetDeviceDecision);
}

internal sealed record FleetDeviceMappingView(Guid Id, Guid VehicleId, Guid? UnitId, long DeviceId,
    DateTimeOffset FromUtc, DateTimeOffset UntilUtc, Guid? PositionApprovalId, Guid? DiagnosticsApprovalId,
    Guid RetentionPolicyId, Guid? ReplacesId, DateTimeOffset? RevokedOnUtc, string? Closure, int Revision)
{
    public override string ToString() => nameof(FleetDeviceMappingView);
}

internal enum FleetDeviceCapability { Position, Diagnostics }

internal sealed record FleetDeviceAuthorization(string TenantId, Guid ActorId, Guid InstallationId, Guid VehicleId, Guid? UnitId,
    long DeviceId, Guid MappingId, int Revision, FleetDeviceCapability Capability, Guid ApprovalId, Guid RetentionPolicyId)
{
    public override string ToString() => nameof(FleetDeviceAuthorization);
}

public sealed partial class FleetService
{
    internal Task<FleetDeviceMappingView> AddDeviceMappingAsync(ApprovedFleetInstallation installation,
        Guid vehicleId, FleetDeviceDecision decision, CancellationToken ct) =>
        SaveDeviceMappingAsync(installation, vehicleId, decision, null, ct);

    internal Task<FleetDeviceMappingView> ReplaceDeviceMappingAsync(ApprovedFleetInstallation installation,
        Guid vehicleId, Guid mappingId, int revision, FleetDeviceDecision decision, CancellationToken ct) =>
        SaveDeviceMappingAsync(installation, vehicleId, decision, (mappingId, revision), ct);

    private Task<FleetDeviceMappingView> SaveDeviceMappingAsync(ApprovedFleetInstallation installation,
        Guid vehicleId, FleetDeviceDecision decision, (Guid Id, int Revision)? previous, CancellationToken ct) =>
        writer.WriteAsync(async () =>
        {
            var vehicle = await MappingOwnerAsync(installation, vehicleId, ct).ConfigureAwait(false);
            if (vehicle.TechnicalStatus == "retired") throw FleetRules.Conflict("This device mapping is unavailable.");
            var now = MappingClock();
            var (start, end) = MappingWindow(decision, now);
            FleetDeviceMapping? old = previous is { } p
                ? await OpenMappingAsync(installation, vehicle, p.Id, p.Revision, ct).ConfigureAwait(false)
                : null;

            // Compare half-open intervals, clipping any prior grant at revocation.
            // A handover at the exact prior end is valid.
            Guid? excluded = old?.Id;
            if (await db.DeviceMappings.AnyAsync(x => x.InstallationId == installation.InstallationId &&
                (x.RevokedOnUtc == null || (x.FromUtc < x.RevokedOnUtc && start < x.RevokedOnUtc)) &&
                x.Id != excluded && x.FromUtc < end && start < x.UntilUtc &&
                (x.DeviceId == decision.DeviceId || x.VehicleId == vehicle.Id), ct).ConfigureAwait(false))
                throw FleetRules.Conflict("This device mapping is unavailable.");

            if (old is not null) CloseMapping(old, now, "replaced");
            var next = writer.New(new FleetDeviceMapping
            {
                InstallationId = installation.InstallationId, DeviceId = decision.DeviceId,
                VehicleId = vehicle.Id, UnitId = vehicle.UnitId, FromUtc = start, UntilUtc = end,
                PositionApprovalId = decision.PositionApprovalId, DiagnosticsApprovalId = decision.DiagnosticsApprovalId,
                RetentionPolicyId = decision.RetentionPolicyId, ReplacesId = excluded
            });
            db.DeviceMappings.Add(next);
            return MappingView(next);
        }, ct);

    internal Task<FleetDeviceMappingView> RevokeDeviceMappingAsync(ApprovedFleetInstallation installation,
        Guid vehicleId, Guid mappingId, int revision, CancellationToken ct) =>
        writer.WriteAsync(async () =>
        {
            var vehicle = await MappingOwnerAsync(installation, vehicleId, ct).ConfigureAwait(false);
            var mapping = await OpenMappingAsync(installation, vehicle, mappingId, revision, ct).ConfigureAwait(false);
            CloseMapping(mapping, MappingClock(), "revoked");
            return MappingView(mapping);
        }, ct);

    internal Task<FleetPage<FleetDeviceMappingView>> ListDeviceMappingsAsync(ApprovedFleetInstallation installation,
        Guid vehicleId, int page, int pageSize, CancellationToken ct) =>
        writer.ReadLockedAsync(async () =>
        {
            var vehicle = await MappingOwnerAsync(installation, vehicleId, ct).ConfigureAwait(false);
            return await PageAsync(OwnerMappings(installation, vehicle), new FleetListQuery(page, pageSize),
                MappingView, ct).ConfigureAwait(false);
        }, ct);

    // Consumers must compare the entire snapshot across external work and resolve again
    // inside FleetWriter before persistence. Never hold a tenant lock during network I/O.
    internal Task<FleetDeviceAuthorization> ResolveDeviceMappingAsync(ApprovedFleetInstallation installation,
        Guid vehicleId, FleetDeviceCapability capability, DateTimeOffset fromInclusiveUtc,
        DateTimeOffset toInclusiveUtc, CancellationToken ct)
    {
        return db.Database.CurrentTransaction is null ? writer.ReadLockedAsync(ResolveAsync, ct) : ResolveAsync();

        async Task<FleetDeviceAuthorization> ResolveAsync()
        {
            var vehicle = await MappingOwnerAsync(installation, vehicleId, ct).ConfigureAwait(false);
            var now = MappingClock();
            var from = fromInclusiveUtc.ToUniversalTime();
            var to = toInclusiveUtc.ToUniversalTime();
            if (vehicle.TechnicalStatus == "retired" || from > to || to > now ||
                from.UtcTicks % TimeSpan.TicksPerMicrosecond != 0 || to.UtcTicks % TimeSpan.TicksPerMicrosecond != 0)
                throw FleetRules.Missing();

            var rows = await OwnerMappings(installation, vehicle).AsNoTracking()
                .Where(x => x.RevokedOnUtc == null && x.FromUtc <= from && now < x.UntilUtc)
                .Take(2).ToListAsync(ct).ConfigureAwait(false);
            if (rows.Count != 1) throw FleetRules.Missing();
            var row = rows[0];
            Guid? approval = capability switch
            {
                FleetDeviceCapability.Position => row.PositionApprovalId,
                FleetDeviceCapability.Diagnostics => row.DiagnosticsApprovalId,
                _ => null
            };
            if (approval is not { } reference || reference == Guid.Empty || row.RetentionPolicyId == Guid.Empty ||
                row.DeviceId <= 0) throw FleetRules.Missing();
            // Fail closed on ambiguous imported history, even if another mapping was closed
            // partway through the requested interval. Never bridge an ownership boundary.
            if (await db.DeviceMappings.AnyAsync(x => x.InstallationId == installation.InstallationId &&
                x.Id != row.Id && (x.DeviceId == row.DeviceId || x.VehicleId == vehicleId) &&
                x.FromUtc <= now && from < x.UntilUtc &&
                (x.RevokedOnUtc == null || (x.FromUtc < x.RevokedOnUtc && from < x.RevokedOnUtc)), ct)
                .ConfigureAwait(false)) throw FleetRules.Missing();
            return new(access.Tenant, access.Actor, installation.InstallationId, vehicleId, vehicle.UnitId, row.DeviceId,
                row.Id, row.Revision, capability, reference, row.RetentionPolicyId);
        }
    }

    private Task<FleetVehicle> MappingOwnerAsync(ApprovedFleetInstallation installation, Guid vehicleId, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(installation);
        if (installation.InstallationId == Guid.Empty || installation.TenantId != access.Tenant)
            throw FleetRules.Missing();
        return access.CurrentOwnerAsync(vehicleId, FleetPermissions.Manage, requireAllForShared: true, ct);
    }

    private IQueryable<FleetDeviceMapping> OwnerMappings(ApprovedFleetInstallation installation, FleetVehicle vehicle) =>
        db.DeviceMappings.Where(x => x.InstallationId == installation.InstallationId &&
            x.VehicleId == vehicle.Id && x.UnitId == vehicle.UnitId);

    private async Task<FleetDeviceMapping> OpenMappingAsync(ApprovedFleetInstallation installation, FleetVehicle vehicle,
        Guid id, int revision, CancellationToken ct)
    {
        var mapping = await OwnerMappings(installation, vehicle)
            .SingleOrDefaultAsync(x => x.Id == id && x.RevokedOnUtc == null, ct).ConfigureAwait(false)
            ?? throw FleetRules.Missing();
        FleetRules.Revision(mapping.Revision, revision);
        return mapping;
    }

    // Called only within the same tenant writer transaction as a transfer or retirement.
    // Include future grants so restoring an earlier owner or status cannot revive consent.
    private async Task CloseVehicleMappingsAsync(Guid vehicleId, string closure, CancellationToken ct)
    {
        var rows = await db.DeviceMappings.Where(x => x.VehicleId == vehicleId && x.RevokedOnUtc == null)
            .ToListAsync(ct).ConfigureAwait(false);
        var now = MappingClock();
        foreach (var row in rows) CloseMapping(row, now, closure);
    }

    private void CloseMapping(FleetDeviceMapping mapping, DateTimeOffset now, string closure)
    {
        mapping.RevokedOnUtc = now;
        mapping.Closure = closure;
        writer.Changed(mapping);
    }

    // Match PostgreSQL's microsecond precision at every comparison boundary.
    private DateTimeOffset MappingClock()
    {
        long ticks = Now.UtcTicks;
        return new DateTimeOffset(ticks - ticks % TimeSpan.TicksPerMicrosecond, TimeSpan.Zero);
    }

    internal static (DateTimeOffset Start, DateTimeOffset End) MappingWindow(FleetDeviceDecision decision, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(decision);
        var start = decision.FromUtc?.ToUniversalTime() ?? now;
        var end = decision.UntilUtc.ToUniversalTime();
        if (decision.DeviceId <= 0 || decision.RetentionPolicyId == Guid.Empty ||
            (decision.PositionApprovalId is null && decision.DiagnosticsApprovalId is null) ||
            decision.PositionApprovalId == Guid.Empty || decision.DiagnosticsApprovalId == Guid.Empty ||
            start < now || start.UtcTicks % TimeSpan.TicksPerMicrosecond != 0 ||
            end.UtcTicks % TimeSpan.TicksPerMicrosecond != 0)
            throw FleetRules.Invalid("Check the device, approval references, retention policy and effective dates.");
        FleetRules.Period(start, end);
        return (start, end);
    }

    private static FleetDeviceMappingView MappingView(FleetDeviceMapping row) =>
        new(row.Id, row.VehicleId, row.UnitId, row.DeviceId, row.FromUtc, row.UntilUtc,
            row.PositionApprovalId, row.DiagnosticsApprovalId, row.RetentionPolicyId, row.ReplacesId,
            row.RevokedOnUtc, row.Closure, row.Revision);
}
