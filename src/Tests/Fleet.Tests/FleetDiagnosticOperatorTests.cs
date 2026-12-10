using System.Text.Json;
using GhaylFleet.Modules.Fleet.Contracts;
using GhaylFleet.Modules.Fleet.Services;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using Xunit;

namespace Fleet.Tests;

// Explicit test installation only. Never register this adapter as a production fallback.
internal sealed class SyntheticDiagnosticFixture : IFleetDiagnosticSource, IFleetDiagnosticStoragePolicy
{
    internal int Reads { get; private set; }
    internal string Origin { get; set; } = "synthetic";
    internal Action DuringRead { get; set; } = () => { };
    internal decimal Temperature { get; set; } = 212;

    public ApprovedDiagnosticSource Resolve(FleetDeviceAuthorization mapping) =>
        new(mapping, new(true, true, false), true, new(false, true, false), TimeSpan.FromHours(1), this)
        { Origin = Origin };

    public Task<FleetDiagnosticCapture?> ReadAsync(FleetDiagnosticGrant grant, DateTimeOffset fromUtc,
        DateTimeOffset toUtc, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        grant.MappingId.ShouldBe(grant.Authority.ShouldNotBeNull().Mapping.MappingId);
        Reads++;
        DuringRead();
        return Task.FromResult<FleetDiagnosticCapture?>(new(grant.TenantId, grant.InstallationId, grant.VehicleId,
            grant.DeviceId, grant.MappingRevision, "private-fixture", toUtc.AddSeconds(-2), toUtc.AddSeconds(-1),
            [new("05", Temperature, "degF")], [new("P0301", "pending")],
            [new(1, "P0301", fromUtc, [new("0C", 900, "rpm")])]) { MappingId = grant.MappingId });
    }
}

public sealed class FleetDiagnosticOperatorTests
{
    [Fact]
    public void Evidence_profile_separates_origin_and_approval_revision_from_unclassified_history()
    {
        var mapping = new FleetDeviceAuthorization("synthetic", Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            Guid.NewGuid(), 41, Guid.NewGuid(), 1, FleetDeviceCapability.Diagnostics, Guid.NewGuid(), Guid.NewGuid());
        var source = new SyntheticDiagnosticFixture().Resolve(mapping);
        FleetDiagnosticStorage.Approved(mapping, source).ShouldBeFalse();
        var approval = new FleetLiveDeviceApproval(mapping, 1, DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch.AddDays(1));
        var bound = source with { Authority = approval };
        FleetDiagnosticStorage.Approved(mapping, bound).ShouldBeTrue();
        FleetDiagnosticStorage.Approved(mapping, bound with { Origin = "unknown" }).ShouldBeFalse();
        FleetDiagnosticStorage.Approved(mapping, bound with { Authority = approval with { PolicyRevision = 0 } }).ShouldBeFalse();
        bound.ProfileDigest.ShouldNotBe((bound with { Origin = "device" }).ProfileDigest);
        bound.ProfileDigest.ShouldNotBe((bound with { Authority = approval with { PolicyRevision = 2 } }).ProfileDigest);
        bound.ProfileDigest.ShouldNotBe((source with { Origin = null }).ProfileDigest);
    }
}

[Collection("fleet-postgres")]
public sealed class FleetDiagnosticOperatorPersistenceTests(FleetDatabaseFixture database)
{
    private sealed class Clock(DateTimeOffset initial) : TimeProvider
    {
        internal DateTimeOffset Now { get; set; } = initial;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Synthetic_capture_requires_live_approval_preserves_evidence_and_expires()
    {
        var ct = TestContext.Current.CancellationToken;
        var start = database.Clock.GetUtcNow();
        var end = start.AddMinutes(1);
        var clock = new Clock(start);
        var install = new ApprovedFleetInstallation("diag-" + Guid.NewGuid().ToString("N"), Guid.NewGuid());
        await using var owner = database.Open(install.TenantId, permissions: [FleetPermissions.Manage], clock: clock);
        var service = owner.Service;
        var vehicle = await service.CreateVehicleAsync(new("SYNTH", "SYNTHETIC", "Demo", "Sample", 2026), ct);
        await service.AddDeviceMappingAsync(install, vehicle.Id,
            new(41, null, start.AddDays(1), null, Guid.NewGuid(), Guid.NewGuid()), ct);
        clock.Now = end;
        var mapping = await service.ResolveDeviceMappingAsync(install, vehicle.Id, FleetDeviceCapability.Diagnostics, start, end, ct);
        var approval = new FleetLiveDeviceApproval(mapping, 1, start, end.AddHours(2));
        var registry = new SyntheticDeviceApprovalRegistry();
        var source = new SyntheticDiagnosticFixture();
        var access = service.Diagnostics(install, registry, source);
        Task<FleetDiagnosticViewResult> Import() => access.ImportAsync(vehicle.Id, start, end, ct);
        Task<FleetDiagnosticViewResult> Latest() => access.LatestAsync(vehicle.Id, start, end, ct);

        (await Import()).Status.ShouldBe("unavailable");
        registry.Current = approval;
        (await access.ImportAsync(vehicle.Id, start.AddDays(-1), end, ct)).Status.ShouldBe("unavailable");
        await using var denied = database.Open(install.TenantId, permissions: [FleetPermissions.Manage], freshPermissions: [], clock: clock);
        var restricted = denied.Service.Diagnostics(install, registry, source);
        (await restricted.ImportAsync(vehicle.Id, start, end, ct)).Status.ShouldBe("unavailable");
        source.Reads.ShouldBe(0);
        source.DuringRead = () => registry.Current = null;
        (await Import()).Status.ShouldBe("unavailable");
        (await owner.Db.StoredDiagnostics.AnyAsync(ct)).ShouldBeFalse();

        registry.Current = approval with { PolicyRevision = 2 };
        source.DuringRead = () => { };
        var imported = await Import();
        imported.Status.ShouldBe("ok");
        var view = imported.Capture.ShouldNotBeNull();
        view.Origin.ShouldBe("synthetic");
        view.EventTimeUtc.ShouldBe(end.AddSeconds(-2));
        view.ProviderReceivedUtc.ShouldBe(end.AddSeconds(-1));
        view.FirstObservedUtc.ShouldBe(end);
        view.ExpiresUtc.ShouldBe(start.AddHours(1));
        view.Readings.Single(x => x.Pid == "05").Value.ShouldBe(100m);
        view.Readings.Single(x => x.Pid == "05").Unit.ShouldBe("degC");
        view.Readings.Single(x => x.Pid == "0C").Status.ShouldBe("missing");
        view.Readings.Single(x => x.Pid == "0D").Status.ShouldBe("unsupported");
        view.TroubleCodes.Single().ReportedState.ShouldBe("pending");
        view.FreezeFrames.Single().Readings.Single(x => x.Pid == "0C").Value.ShouldBe(900m);
        var json = JsonSerializer.Serialize(imported);
        foreach (var field in new[] { install.TenantId, "private-fixture", "DeviceId", "Mapping", "InstallationId",
                     "VehicleId", "ApprovalId", "RetentionPolicyId", "CaptureId", "Digest" })
            json.ShouldNotContain(field);
        imported.ToString().ShouldNotContain("P0301");

        clock.Now = end.AddMinutes(1);
        (await Import()).Capture.ShouldNotBeNull().FirstObservedUtc.ShouldBe(end);
        source.Temperature = 200;
        (await Import()).Status.ShouldBe("conflict");
        (await owner.Db.StoredDiagnostics.CountAsync(ct)).ShouldBe(1);
        JsonSerializer.Serialize(await Latest()).ShouldBe(json);
        (await restricted.LatestAsync(vehicle.Id, start, end, ct)).Status.ShouldBe("unavailable");
        source.Origin = "device";
        (await Latest()).Status.ShouldBe("unavailable");
        source.Origin = "synthetic";
        var renewed = new SyntheticDeviceApprovalRegistry { Current = approval with { PolicyRevision = 3 } };
        (await service.Diagnostics(install, renewed, source).LatestAsync(vehicle.Id, start, end, ct)).Status.ShouldBe("unavailable");
        source.Reads.ShouldBe(4);

        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();
        await Should.ThrowAsync<OperationCanceledException>(() => access.ImportAsync(vehicle.Id, start, end, cancelled.Token));
        (await Latest()).Status.ShouldBe("ok");
        clock.Now = view.ExpiresUtc;
        (await Latest()).Status.ShouldBe("unavailable");
        await using var clean = database.Open(install.TenantId, permissions: [FleetPermissions.Manage], clock: clock);
        (await clean.Service.PurgeExpiredDiagnosticsAsync(1, ct)).ShouldBe(1);
        (await clean.Db.StoredDiagnostics.AnyAsync(ct)).ShouldBeFalse();
    }
}
