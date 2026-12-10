using System.Net;
using GhaylFleet.Framework.Core.Exceptions;
using GhaylFleet.Modules.Fleet.Contracts;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using Xunit;

namespace Fleet.Tests;

[Collection("fleet-postgres")]
public sealed class FleetOfflineInspectionTests(FleetDatabaseFixture database)
{
    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Retry_after_the_failure_locks_the_vehicle_returns_the_same_inspection_and_work_order()
    {
        var ct = TestContext.Current.CancellationToken;
        var tenant = "offline-inspection-" + Guid.NewGuid().ToString("N");
        var actor = Guid.NewGuid();
        var protection = new EphemeralDataProtectionProvider();
        SubmitFleetInspectionRequest command;
        FleetInspectionDto recorded;

        await using (var creator = database.Open(tenant, actor: actor))
        {
            var vehicle = await creator.Service.CreateVehicleAsync(new("OFF-1", "REG-OFF-1", "Toyota", "Hilux", 2025, UnitId: Guid.NewGuid()), ct);
            var grant = await creator.Service.GrantOfflineInspectionAsync(vehicle.Id, protection, ct);
            command = new(Guid.NewGuid(), grant.ExpectedVehicleRevision, grant.CaptureGrant,
                new(vehicle.Id, 10m, [new("Brake", "fail", "Synthetic failure")], BlocksOperation: false, CreateWorkOrder: false));
            recorded = await creator.Service.SubmitOfflineInspectionAsync(command, protection, ct);
            recorded.BlocksOperation.ShouldBeTrue();
            recorded.WorkOrderId.ShouldNotBeNull();
        }

        await using var retry = database.Open(tenant, actor: actor);
        (await retry.Service.SubmitOfflineInspectionAsync(command, protection, ct)).Id.ShouldBe(recorded.Id);
        (await retry.Db.Inspections.CountAsync(ct)).ShouldBe(1);
        (await retry.Db.WorkOrders.CountAsync(ct)).ShouldBe(1);
        (await retry.Db.InspectionSyncReceipts.CountAsync(ct)).ShouldBe(1);

        var changed = command with { Inspection = command.Inspection with { OdometerKm = 11m } };
        (await Should.ThrowAsync<CustomException>(async () => await retry.Service.SubmitOfflineInspectionAsync(changed, protection, ct))).StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task A_capture_grant_requires_current_owner_scope_and_the_original_actor()
    {
        var ct = TestContext.Current.CancellationToken;
        var tenant = "offline-scope-" + Guid.NewGuid().ToString("N");
        var actor = Guid.NewGuid();
        var unit = Guid.NewGuid();
        var protection = new EphemeralDataProtectionProvider();
        SubmitFleetInspectionRequest command;

        await using (var owner = database.Open(tenant, [unit], actor: actor))
        {
            var vehicle = await owner.Service.CreateVehicleAsync(new("OFF-2", "REG-OFF-2", "Toyota", "Hilux", 2025, UnitId: unit), ct);
            var grant = await owner.Service.GrantOfflineInspectionAsync(vehicle.Id, protection, ct);
            command = new(Guid.NewGuid(), grant.ExpectedVehicleRevision, grant.CaptureGrant,
                new(vehicle.Id, 10m, [new("Brake", "pass")]));
        }

        await using var differentActor = database.Open(tenant, [unit]);
        (await Should.ThrowAsync<CustomException>(async () => await differentActor.Service.SubmitOfflineInspectionAsync(command, protection, ct))).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        await using var revoked = database.Open(tenant, [Guid.NewGuid()], actor: actor);
        (await Should.ThrowAsync<CustomException>(async () => await revoked.Service.SubmitOfflineInspectionAsync(command, protection, ct))).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await revoked.Db.InspectionSyncReceipts.CountAsync(ct)).ShouldBe(0);
    }
}
