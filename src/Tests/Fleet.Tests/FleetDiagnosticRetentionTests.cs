using GhaylFleet.Framework.Core.Exceptions;
using GhaylFleet.Modules.Fleet.Contracts;
using GhaylFleet.Modules.Fleet.Domain;
using GhaylFleet.Modules.Fleet.Services;
using GhaylFleet.Modules.Organizations.Contracts.Authorization;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using Xunit;

namespace Fleet.Tests;

[Collection("fleet-postgres")]
public sealed class FleetDiagnosticRetentionTests(FleetDatabaseFixture database)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    // Disposable database only. Synthetic expired rows cannot be created through
    // ingestion, which must reject expired evidence before persisting it.
    private async Task<string> SeedAsync()
    {
        var tenant = "expiry-" + Guid.NewGuid().ToString("N");
        var now = database.Clock.GetUtcNow();
        var owner = Guid.NewGuid();
        var approval = Guid.NewGuid();
        await using var seed = database.Open(tenant, permissions: [FleetPermissions.Manage]);
        var vehicle = await seed.Service.CreateVehicleAsync(new("CAR", "REG-CAR", "Make", "Model", 2025, UnitId: owner), Ct);
        var mapping = new FleetDeviceMapping
        {
            TenantId = tenant, UnitId = owner, InstallationId = Guid.NewGuid(), VehicleId = vehicle.Id,
            DeviceId = 41, FromUtc = now.AddDays(-2), UntilUtc = now.AddDays(1),
            DiagnosticsApprovalId = approval, RetentionPolicyId = Guid.NewGuid(), Revision = 1, CreatedOnUtc = now.AddDays(-2)
        };
        seed.Db.DeviceMappings.Add(mapping);
        var observed = now.AddDays(-1);
        foreach (var (capture, expires) in new[] { ("older", now.AddMinutes(-1)), ("equal", now), ("future", now.AddMicroseconds(1)) })
        {
            seed.Db.StoredDiagnostics.Add(new FleetStoredDiagnostic
            {
                TenantId = tenant, UnitId = owner, Revision = 1, CreatedOnUtc = observed, MappingId = mapping.Id,
                MappingRevision = 1, InstallationId = mapping.InstallationId, VehicleId = vehicle.Id, DeviceId = mapping.DeviceId,
                ApprovalId = approval, RetentionPolicyId = mapping.RetentionPolicyId, CaptureId = capture,
                EarliestEventUtc = observed, EventTimeUtc = observed, ProviderReceivedUtc = observed, FirstObservedUtc = observed,
                ExpiresUtc = expires, RecordedById = Guid.NewGuid(), ProfileDigest = new string('A', 64),
                SourceDigest = new string('B', 64), SnapshotJson = "{}"
            });
        }

        await seed.Db.SaveChangesAsync(Ct);
        await seed.Service.RevokeDeviceMappingAsync(new(tenant, mapping.InstallationId), vehicle.Id, mapping.Id, 1, Ct);
        return tenant;
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Expiry_runs_without_maintenance_and_cannot_purge_another_scope()
    {
        var tenant = await SeedAsync();
        var other = await SeedAsync();
        await using var scope = database.Open(tenant);
        var runner = new FleetAutomationRunner(scope.Db, database.Clock);
        await Should.ThrowAsync<InvalidOperationException>(() => runner.ExpireAsync(other, Ct));
        await runner.ExpireAsync(tenant, Ct);
        await runner.ExpireAsync(tenant, Ct);
        await using var read = database.Open(tenant);
        (await read.Db.StoredDiagnostics.SingleAsync(Ct)).CaptureId.ShouldBe("future");
        await using var untouched = database.Open(other);
        (await untouched.Db.StoredDiagnostics.CountAsync(Ct)).ShouldBe(3);
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Oldest_first_includes_exact_expiry_after_revocation_and_preserves_other_tenants_and_history()
    {
        var tenant = await SeedAsync();
        var other = await SeedAsync();
        await using var scope = database.Open(tenant, permissions: [FleetPermissions.Manage]);
        var activity = await scope.Db.Activity.CountAsync(Ct);
        var vehicle = await scope.Db.Vehicles.AsNoTracking().SingleAsync(Ct);
        (await scope.Service.PurgeExpiredDiagnosticsAsync(1, Ct)).ShouldBe(1);
        (await scope.Db.StoredDiagnostics.AnyAsync(x => x.CaptureId == "older", Ct)).ShouldBeFalse();
        (await scope.Db.StoredDiagnostics.CountAsync(Ct)).ShouldBe(2);
        (await scope.Service.PurgeExpiredDiagnosticsAsync(100, Ct)).ShouldBe(1);
        (await scope.Service.PurgeExpiredDiagnosticsAsync(100, Ct)).ShouldBe(0);

        await using var read = database.Open(tenant);
        (await read.Db.StoredDiagnostics.SingleAsync(Ct)).CaptureId.ShouldBe("future");
        var mapping = await read.Db.DeviceMappings.SingleAsync(Ct);
        mapping.Revision.ShouldBe(2);
        mapping.RevokedOnUtc.ShouldBe(database.Clock.GetUtcNow());
        (await read.Db.Activity.CountAsync(Ct)).ShouldBe(activity);
        (await read.Db.Vehicles.SingleAsync(Ct)).Revision.ShouldBe(vehicle.Revision);
        await using var outsider = database.Open(other);
        (await outsider.Db.StoredDiagnostics.CountAsync(Ct)).ShouldBe(3);
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Both_fresh_workspace_permissions_and_matching_tenant_are_required_even_with_cached_grants()
    {
        var tenant = await SeedAsync();
        foreach (var fresh in new[] { new[] { FleetPermissions.Manage }, new[] { OrganizationsPermissions.AccessAll }, Array.Empty<string>() })
        {
            await using var denied = database.Open(tenant, permissions: [FleetPermissions.Manage], freshPermissions: fresh);
            await Should.ThrowAsync<ForbiddenException>(() => denied.Service.PurgeExpiredDiagnosticsAsync(100, Ct));
        }

        await using var wrong = database.Open(tenant, permissions: [FleetPermissions.Manage], callerTenant: "other");
        await Should.ThrowAsync<ForbiddenException>(() => wrong.Service.PurgeExpiredDiagnosticsAsync(100, Ct));
        await using var read = database.Open(tenant);
        (await read.Db.StoredDiagnostics.CountAsync(Ct)).ShouldBe(3);
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Separate_batches_serialize_and_dirty_contexts_cannot_flush_changes()
    {
        var tenant = await SeedAsync();
        await using var dirty = database.Open(tenant, permissions: [FleetPermissions.Manage]);
        var vehicle = await dirty.Db.Vehicles.SingleAsync(Ct);
        vehicle.Revision++;
        await Should.ThrowAsync<InvalidOperationException>(() => dirty.Service.PurgeExpiredDiagnosticsAsync(1, Ct));
        await using var tracked = database.Open(tenant, permissions: [FleetPermissions.Manage]);
        await tracked.Db.StoredDiagnostics.LoadAsync(Ct);
        await Should.ThrowAsync<InvalidOperationException>(() => tracked.Service.PurgeExpiredDiagnosticsAsync(1, Ct));
        Task<int> BatchAsync() => database.RunAsync(tenant, s => s.PurgeExpiredDiagnosticsAsync(1, Ct), permissions: [FleetPermissions.Manage]);
        var counts = await Task.WhenAll(BatchAsync(), BatchAsync());
        counts.ShouldBe(new[] { 1, 1 });
        await using var read = database.Open(tenant);
        (await read.Db.Vehicles.SingleAsync(Ct)).Revision.ShouldBe(vehicle.Revision - 1);
        (await read.Db.StoredDiagnostics.SingleAsync(Ct)).CaptureId.ShouldBe("future");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(101)]
    public async Task Invalid_batch_limits_are_rejected_before_database_access(int size)
    {
        await using var scope = database.Open("limits");
        await Should.ThrowAsync<ArgumentOutOfRangeException>(() => scope.Service.PurgeExpiredDiagnosticsAsync(size, Ct));
    }
}
