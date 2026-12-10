using GhaylFleet.Framework.Core.Exceptions;
using GhaylFleet.Modules.Fleet.Contracts;
using GhaylFleet.Modules.Fleet.Domain;
using GhaylFleet.Modules.Fleet.Services;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using Xunit;

namespace Fleet.Tests;

[Collection("fleet-postgres")]
public sealed class FleetDiagnosticStoragePersistenceTests(FleetDatabaseFixture database)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private DateTimeOffset Now => database.Clock.GetUtcNow();

    private async Task<(ApprovedFleetInstallation Installation, Guid Owner, Guid Vehicle, FleetDeviceMappingView Mapping)> SeedAsync()
    {
        var installation = new ApprovedFleetInstallation("storage-" + Guid.NewGuid().ToString("N"), Guid.NewGuid());
        var owner = Guid.NewGuid();
        await using var seed = database.Open(installation.TenantId, permissions: [FleetPermissions.Manage]);
        var vehicle = await seed.Service.CreateVehicleAsync(new("CAR", "REG-CAR", "Make", "Model", 2025, UnitId: owner), Ct);
        var mapping = await seed.Service.AddDeviceMappingAsync(installation, vehicle.Id,
            new(41, null, Now.AddDays(1), null, Guid.NewGuid(), Guid.NewGuid()), Ct);
        return (installation, owner, vehicle.Id, mapping);
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Concurrent_exact_replay_stores_one_private_snapshot_and_conflicting_payload_never_overwrites_it()
    {
        var (installation, owner, vehicle, mapping) = await SeedAsync();
        var source = new LocalSource();
        Task<FleetDiagnosticResult> ImportAsync() => database.RunAsync(installation.TenantId,
            s => s.ImportDiagnosticCaptureAsync(installation, vehicle, Now, Now, source, Ct), [owner], [FleetPermissions.Manage]);
        var imported = await Task.WhenAll(ImportAsync(), ImportAsync());
        imported.All(x => x.Status == "ok" && x.Snapshot?.MappingId == mapping.Id).ShouldBeTrue();
        source.Speed = 99;
        await Should.ThrowAsync<CustomException>(ImportAsync);
        await using var read = database.Open(installation.TenantId, [owner], [FleetPermissions.Manage]);
        var stored = await read.Db.StoredDiagnostics.SingleAsync(Ct);
        stored.FirstObservedUtc.ShouldBe(Now);
        stored.ExpiresUtc.ShouldBe(Now.AddHours(12));
        var latest = await read.Service.LatestDiagnosticCaptureAsync(installation, vehicle, Now, Now, source, Ct);
        latest.Snapshot.ShouldNotBeNull().Readings.Single(x => x.Pid == "0D").Value.ShouldBe(35);
        source.Retention = TimeSpan.FromMinutes(5);
        await Should.ThrowAsync<CustomException>(() =>
            read.Service.LatestDiagnosticCaptureAsync(installation, vehicle, Now, Now, source, Ct));
        (await read.Db.Activity.AnyAsync(x => x.EntityId == stored.Id || x.Summary.Contains("private-capture"), Ct)).ShouldBeFalse();
        read.Db.Entry(stored).Property(x => x.SnapshotJson).CurrentValue = "{}";
        await Should.ThrowAsync<InvalidOperationException>(() => read.Db.SaveChangesAsync(Ct));
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Denied_scopes_never_call_source_and_revocation_between_lookup_and_write_discards_the_capture()
    {
        var (installation, owner, vehicle, mapping) = await SeedAsync();
        var source = new LocalSource();
        await using var session = database.Open(installation.TenantId, [owner], [FleetPermissions.Manage]);
        var unavailable = await session.Service.ImportDiagnosticCaptureAsync(installation, vehicle, Now, Now, null, Ct);
        unavailable.Status.ShouldBe("unavailable");
        await Should.ThrowAsync<CustomException>(() => database.RunAsync(installation.TenantId,
            s => s.ImportDiagnosticCaptureAsync(installation, vehicle, Now, Now, source, Ct), [Guid.NewGuid()], [FleetPermissions.Manage]));
        await Should.ThrowAsync<CustomException>(() => database.RunAsync("other-" + installation.TenantId,
            s => s.ImportDiagnosticCaptureAsync(installation, vehicle, Now, Now, source, Ct), [owner], [FleetPermissions.Manage]));
        source.Calls.ShouldBe(0);
        source.DuringRead = async () =>
        {
            session.Db.Database.CurrentTransaction.ShouldBeNull();
            await database.RunAsync(installation.TenantId, s =>
                s.RevokeDeviceMappingAsync(installation, vehicle, mapping.Id, mapping.Revision, Ct), [owner], [FleetPermissions.Manage]);
        };
        await Should.ThrowAsync<CustomException>(() =>
            session.Service.ImportDiagnosticCaptureAsync(installation, vehicle, Now, Now, source, Ct));
        source.Calls.ShouldBe(1);
        (await session.Db.StoredDiagnostics.AnyAsync(Ct)).ShouldBeFalse();
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Replacement_with_the_same_device_and_revision_cannot_reveal_or_replay_old_mapping_evidence()
    {
        var (installation, owner, vehicle, mapping) = await SeedAsync();
        var source = new LocalSource();
        await using var session = database.Open(installation.TenantId, [owner], [FleetPermissions.Manage]);
        await session.Service.ImportDiagnosticCaptureAsync(installation, vehicle, Now, Now, source, Ct);
        var replacement = await session.Service.ReplaceDeviceMappingAsync(installation, vehicle, mapping.Id, mapping.Revision,
            new(mapping.DeviceId, null, Now.AddHours(3), null, Guid.NewGuid(), mapping.RetentionPolicyId), Ct);
        replacement.Revision.ShouldBe(mapping.Revision);
        var hidden = await session.Service.LatestDiagnosticCaptureAsync(installation, vehicle, Now, Now, source, Ct);
        hidden.Status.ShouldBe("unavailable");
        var current = await session.Service.ImportDiagnosticCaptureAsync(installation, vehicle, Now, Now, source, Ct);
        current.Snapshot.ShouldNotBeNull().MappingId.ShouldBe(replacement.Id);
        (await session.Db.StoredDiagnostics.CountAsync(Ct)).ShouldBe(2);
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Stored_driver_summary_requires_an_independently_confirmed_exact_ingestion_receipt()
    {
        var installation = new ApprovedFleetInstallation("driver-" + Guid.NewGuid().ToString("N"), Guid.NewGuid());
        var owner = Guid.NewGuid();
        await using var session = database.Open(installation.TenantId, [owner], [FleetPermissions.Manage]);
        var vehicle = await session.Service.CreateVehicleAsync(new("CAR", "REG-CAR", "Make", "Model", 2025, UnitId: owner), Ct);
        var driver = await session.Service.CreateDriverAsync(new("Driver", "LIC-1", "B", new DateOnly(2028, 1, 1), UnitId: owner), Ct);
        var start = Now.AddHours(-1);
        // Seed a pre-existing approval because this fixture's clock is fixed.
        var mapping = new FleetDeviceMapping
        {
            TenantId = installation.TenantId, UnitId = owner, InstallationId = installation.InstallationId,
            VehicleId = vehicle.Id, DeviceId = 41, FromUtc = start, UntilUtc = Now.AddDays(1),
            DiagnosticsApprovalId = Guid.NewGuid(), RetentionPolicyId = Guid.NewGuid(), Revision = 1, CreatedOnUtc = start
        };
        session.Db.DeviceMappings.Add(mapping);
        await session.Db.SaveChangesAsync(Ct);
        var source = new LocalSource();
        Task<FleetDiagnosticImport> ImportAsync() =>
            session.Service.ImportDiagnosticEvidenceAsync(installation, vehicle.Id, start, Now.AddMinutes(-10), source, Ct);
        var imported = await ImportAsync();
        var reference = imported.Reference.ShouldNotBeNull();
        (await ImportAsync()).Reference.ShouldBe(reference);
        imported.Result.Snapshot.ShouldNotBeNull().MappingId.ShouldBe(mapping.Id);
        var grant = new FleetDriverEvidenceGrant(installation.TenantId, driver.Id, vehicle.Id, installation.InstallationId,
            41, 1, 1, mapping.Id, Guid.NewGuid(), start, Now);
        var coverage = new Coverage(grant, reference);
        Task<FleetDriverSpeedResult> ReadAsync(IFleetDriverCoveragePolicy? proof) =>
            session.Service.StoredDriverSpeedAsync(installation, driver.Id, vehicle.Id, start, Now, 30, source, proof, Ct);
        (await ReadAsync(null)).Status.ShouldBe("unavailable");
        var summary = (await ReadAsync(coverage)).Summary.ShouldNotBeNull();
        summary.AttributionId.ShouldBe(grant.AttributionId);
        summary.MappingId.ShouldBe(mapping.Id);
        summary.AboveThresholdCount.ShouldBe(1);
        summary.HighestObservedKmh.ShouldBe(35);
        coverage.Sources = [];
        (await ReadAsync(coverage)).Status.ShouldBe("unavailable");
        coverage.Sources = [reference, reference with { Id = Guid.NewGuid() }];
        (await ReadAsync(coverage)).Status.ShouldBe("unavailable");
        coverage.Sources = [reference with { SourceDigest = new string('A', 64) }];
        (await ReadAsync(coverage)).Status.ShouldBe("unavailable");
        coverage.Sources = [reference];
        coverage.ChangeOnRecheck = true;
        (await ReadAsync(coverage)).Status.ShouldBe("unavailable");
        await session.Service.RevokeDeviceMappingAsync(installation, vehicle.Id, mapping.Id, 1, Ct);
        coverage.ChangeOnRecheck = false;
        (await ReadAsync(coverage)).Status.ShouldBe("unavailable");
        source.Calls.ShouldBe(2);
    }

    private sealed class Coverage(FleetDriverEvidenceGrant grant, FleetStoredCaptureReference source) : IFleetDriverCoveragePolicy
    {
        internal IReadOnlyList<FleetStoredCaptureReference> Sources { get; set; } = [source];
        internal bool ChangeOnRecheck { get; set; }
        private int checks;

        public FleetDriverCoverage Resolve(FleetDeviceAuthorization mapping, Guid driverId, int driverRevision,
            DateTimeOffset fromInclusiveUtc, DateTimeOffset untilExclusiveUtc) =>
            new(mapping, driverRevision, ChangeOnRecheck && ++checks > 1 ? grant with { AttributionRevision = 2 } : grant,
                fromInclusiveUtc, untilExclusiveUtc, true, Sources);
    }

    private sealed class LocalSource : IFleetDiagnosticStoragePolicy, IFleetDiagnosticSource
    {
        private int calls;
        internal int Calls => calls;
        internal decimal Speed { get; set; } = 35;
        internal TimeSpan Retention { get; set; } = TimeSpan.FromHours(12);
        internal Func<Task>? DuringRead { get; set; }

        public ApprovedDiagnosticSource Resolve(FleetDeviceAuthorization mapping) =>
            new(mapping, new(false, false, true), true, null, Retention, this);

        public async Task<FleetDiagnosticCapture?> ReadAsync(FleetDiagnosticGrant grant, DateTimeOffset fromUtc,
            DateTimeOffset toUtc, CancellationToken ct)
        {
            Interlocked.Increment(ref calls);
            if (DuringRead is { } change) await change();
            return new FleetDiagnosticCapture(grant.TenantId, grant.InstallationId, grant.VehicleId, grant.DeviceId,
                grant.MappingRevision, "private-capture", toUtc, toUtc, [new("0D", Speed, "km/h")], [], null)
                { MappingId = grant.MappingId };
        }
    }
}
