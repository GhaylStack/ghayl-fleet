using System.Net;
using GhaylFleet.Framework.Core.Exceptions;
using GhaylFleet.Modules.Fleet.Contracts;
using GhaylFleet.Modules.Fleet.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Shouldly;
using Xunit;

namespace Fleet.Tests;

[Collection("fleet-postgres")]
public sealed class FleetTireTests(FleetDatabaseFixture database)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private static string Tenant() => "tires-" + Guid.NewGuid().ToString("N");

    [Fact]
    public async Task Rejects_ambiguous_sources_and_duplicate_normalized_positions_before_writing()
    {
        await using var session = database.Open(Tenant());
        var registration = await Should.ThrowAsync<CustomException>(() => session.Service.RegisterTireAsync(
            new(null, "T-1", Guid.NewGuid(), "external"), Ct));
        registration.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var positions = await Should.ThrowAsync<CustomException>(() => session.Service.ChangeVehicleTiresAsync(
            Guid.NewGuid(), new([new(Guid.NewGuid(), 1, "front-l"), new(Guid.NewGuid(), 1, " FRONT-L ")]), Ct));
        positions.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Install_swap_and_remove_preserve_serial_provenance_attribution_and_one_stock_issue()
    {
        string tenant = Tenant();
        var owner = Guid.NewGuid();
        var vehicle = await database.RunAsync(tenant, service => service.CreateVehicleAsync(Vehicle(owner), Ct));
        var order = await database.RunAsync(tenant, service => service.CreateWorkOrderAsync(
            new(vehicle.Id, "Replace tires", BlocksOperation: false), Ct));
        var part = await database.RunAsync(tenant, service => service.CreatePartAsync(new("TIRE", "Tire", UnitId: owner), Ct));
        await database.RunAsync(tenant, service => service.CreateStockMovementAsync(part.Id, new("receipt", 4, "Opening stock", 30), Ct));
        await database.RunAsync(tenant, service => service.CreateStockMovementAsync(part.Id,
            new("issue", 1, "Workshop issue", WorkOrderId: order.Id), Ct));
        var movements = await database.RunAsync(tenant, service => service.ListStockMovementsAsync(part.Id, new(), Ct));
        var issue = movements.Items.Single(x => x.Type == "issue");
        var receipt = movements.Items.Single(x => x.Type == "receipt");
        var invalidSource = await Should.ThrowAsync<CustomException>(() => database.RunAsync(tenant, service =>
            service.RegisterTireAsync(new(owner, "T-900", receipt.Id), Ct)));
        invalidSource.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var first = await database.RunAsync(tenant, service => service.RegisterTireAsync(new(owner, " T-901 ", issue.Id), Ct));
        var second = await ExternalAsync(tenant, owner, "T-902");
        first.SerialNumber.ShouldBe("T-901");
        first.StockIssueId.ShouldBe(issue.Id);
        await Should.ThrowAsync<CustomException>(() => database.RunAsync(tenant, service =>
            service.RegisterTireAsync(new(owner, "t-901", ExternalReference: "Duplicate"), Ct)));
        await Should.ThrowAsync<CustomException>(() => database.RunAsync(tenant, service =>
            service.RegisterTireAsync(new(owner, "T-903", issue.Id), Ct)));

        IReadOnlyList<FleetTireEventDto> installed;
        await using (var session = database.Open(tenant, units: [owner]))
        {
            installed = await session.Service.ChangeVehicleTiresAsync(vehicle.Id,
                new([new(first.Id, 1, "front-l"), new(second.Id, 1, "front-r")], order.Id), Ct);
        }
        installed.Select(x => x.BatchId).Distinct().Count().ShouldBe(1);
        string? actor = installed[0].RecordedBy;
        Guid.TryParse(actor, out var actorId).ShouldBeTrue();
        actorId.ShouldNotBe(Guid.Empty);
        installed.All(x => x.Action == "install" && x.UnitId == owner && x.VehicleUnitId == owner &&
            x.WorkOrderId == order.Id && x.RecordedBy == actor).ShouldBeTrue();
        var rotation = await database.RunAsync(tenant, service => service.ChangeVehicleTiresAsync(vehicle.Id,
            new([new(first.Id, 2, "front-r"), new(second.Id, 2, "front-l")]), Ct), units: [owner]);
        rotation.Select(x => x.BatchId).Distinct().Count().ShouldBe(1);
        rotation.All(x => x.Action == "rotate" && x.TireRevision == 3).ShouldBeTrue();
        var removed = await database.RunAsync(tenant, service => service.ChangeVehicleTiresAsync(vehicle.Id,
            new([new(first.Id, 3, null)]), Ct), units: [owner]);
        removed.Single().PreviousPosition.ShouldBe("FRONT-R");
        removed.Single().NextPosition.ShouldBeNull();
        (await database.RunAsync(tenant, service => service.ListTiresAsync(new(VehicleId: vehicle.Id), Ct), units: [owner]))
            .Items.Single().Id.ShouldBe(second.Id);
        (await database.RunAsync(tenant, service => service.ListTiresAsync(new(Status: "unmounted"), Ct), units: [owner]))
            .Items.Single().Revision.ShouldBe(4);
        var history = await database.RunAsync(tenant, service => service.ListTireHistoryAsync(first.Id, new(), Ct), units: [owner]);
        history.Items.Select(x => x.Action).ToArray().ShouldBe(new[] { "remove", "rotate", "install" });
        history.Items.Last().RecordedBy.ShouldBe(actor);

        await using var read = database.Open(tenant);
        (await read.Db.StockMovements.CountAsync(Ct)).ShouldBe(2);
        (await read.Db.Parts.SingleAsync(Ct)).Quantity.ShouldBe(3);
        (await read.Db.WorkOrders.SingleAsync(Ct)).ActualCost.ShouldBe(0);
        (await read.Db.Expenses.CountAsync(Ct)).ShouldBe(0);
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Transferred_vehicle_requires_both_owners_to_remove_old_fitment()
    {
        string tenant = Tenant();
        var originalOwner = Guid.NewGuid();
        var nextOwner = Guid.NewGuid();
        var vehicle = await database.RunAsync(tenant, service => service.CreateVehicleAsync(Vehicle(originalOwner), Ct));
        var original = await ExternalAsync(tenant, originalOwner, "OLD-TIRE");
        var next = await ExternalAsync(tenant, nextOwner, "NEW-TIRE");
        await database.RunAsync(tenant, service => service.ChangeVehicleTiresAsync(vehicle.Id, new([new(original.Id, 1, "A1-L")]), Ct));
        var transferred = await database.RunAsync(tenant, service => service.UpdateVehicleAsync(vehicle.Id,
            Vehicle(nextOwner) with { Revision = vehicle.Revision }, Ct));
        var remove = new ChangeFleetTiresRequest([new(original.Id, 2, null)]);
        var attempts = new[]
        {
            await Should.ThrowAsync<CustomException>(() => database.RunAsync(tenant,
                service => service.ChangeVehicleTiresAsync(transferred.Id, remove, Ct), units: [nextOwner])),
            await Should.ThrowAsync<CustomException>(() => database.RunAsync(tenant,
                service => service.ChangeVehicleTiresAsync(transferred.Id, remove, Ct), units: [originalOwner])),
            await Should.ThrowAsync<CustomException>(() => database.RunAsync(tenant,
                service => service.ChangeVehicleTiresAsync(transferred.Id, new([new(next.Id, 1, "A1-L")]), Ct), units: [nextOwner])),
            await Should.ThrowAsync<CustomException>(() => database.RunAsync(Tenant(),
                service => service.ChangeVehicleTiresAsync(transferred.Id, remove, Ct))),
        };
        attempts.All(failure => failure.StatusCode == HttpStatusCode.NotFound && failure.MessageKey == "Fleet.RecordMissing")
            .ShouldBeTrue();
        var removed = await database.RunAsync(tenant, service => service.ChangeVehicleTiresAsync(transferred.Id, remove, Ct),
            units: [originalOwner, nextOwner]);
        removed.Single().UnitId.ShouldBe(originalOwner);
        removed.Single().VehicleUnitId.ShouldBe(nextOwner);
        (await database.RunAsync(tenant, service => service.ListTireHistoryAsync(original.Id, new(), Ct), units: [originalOwner]))
            .TotalCount.ShouldBe(0);
        var history = await database.RunAsync(tenant, service => service.ListTireHistoryAsync(original.Id, new(), Ct),
            units: [originalOwner, nextOwner]);
        history.Items.Last().VehicleUnitId.ShouldBe(originalOwner);
        history.Items.Last().PreviousPosition.ShouldBeNull();
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Conflicting_or_interrupted_position_changes_leave_every_fitment_and_event_unchanged()
    {
        string tenant = Tenant();
        var owner = Guid.NewGuid();
        var vehicle = await database.RunAsync(tenant, service => service.CreateVehicleAsync(Vehicle(owner), Ct));
        var first = await ExternalAsync(tenant, owner, "T1");
        var second = await ExternalAsync(tenant, owner, "T2");
        await database.RunAsync(tenant, service => service.ChangeVehicleTiresAsync(vehicle.Id,
            new([new(first.Id, 1, "A1-L"), new(second.Id, 1, "A1-R")]), Ct));
        var occupied = await Should.ThrowAsync<CustomException>(() => database.RunAsync(tenant, service =>
            service.ChangeVehicleTiresAsync(vehicle.Id, new([new(first.Id, 2, "A1-R")]), Ct)));
        occupied.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var stale = await Should.ThrowAsync<CustomException>(() => database.RunAsync(tenant, service =>
            service.ChangeVehicleTiresAsync(vehicle.Id, new([new(first.Id, 2, "A1-R"), new(second.Id, 1, "A1-L")]), Ct)));
        stale.MessageKey.ShouldBe("Fleet.StaleRevision");

        await using (var interrupted = database.Open(tenant, interceptor: new FailTireHistorySave()))
        {
            var failure = await Should.ThrowAsync<InvalidOperationException>(() => interrupted.Service.ChangeVehicleTiresAsync(vehicle.Id,
                new([new(first.Id, 2, "A1-R"), new(second.Id, 2, "A1-L")]), Ct));
            failure.Message.ShouldBe("Synthetic tire history save failure.");
        }
        await using var read = database.Open(tenant);
        var tires = await read.Db.Set<FleetTire>().ToDictionaryAsync(x => x.Id, Ct);
        tires[first.Id].ActivePosition.ShouldBe("A1-L");
        tires[second.Id].ActivePosition.ShouldBe("A1-R");
        tires.Values.All(tire => tire.Revision == 2).ShouldBeTrue();
        (await read.Db.Set<FleetTireEvent>().CountAsync(Ct)).ShouldBe(2);
    }

    private static SaveFleetVehicleRequest Vehicle(Guid owner) => new("TIRE-CAR", "TIRE-1", "Test", "Vehicle", 2024, UnitId: owner);

    private Task<FleetTireDto> ExternalAsync(string tenant, Guid owner, string serial) =>
        database.RunAsync(tenant, service => service.RegisterTireAsync(new(owner, serial, ExternalReference: "External delivery"), Ct));

    private sealed class FailTireHistorySave : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
            InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (eventData.Context?.ChangeTracker.Entries<FleetTireEvent>().Any(x => x.State == EntityState.Added) is true)
                throw new InvalidOperationException("Synthetic tire history save failure.");
            return base.SavingChangesAsync(eventData, result, cancellationToken);
        }
    }
}
