using GhaylFleet.Framework.Core.Exceptions;
using GhaylFleet.Modules.Fleet.Contracts;
using GhaylFleet.Modules.Fleet.Services;
using Shouldly;
using Xunit;

namespace Fleet.Tests;

[Collection("fleet-postgres")]
public sealed class FleetCostSourceTests(FleetDatabaseFixture database)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Current_owner_sees_only_actual_costs_using_the_workspace_calendar()
    {
        string tenant = "source-" + Guid.NewGuid().ToString("N");
        var unit = Guid.NewGuid();
        var day = new DateOnly(2026, 12, 5);
        var start = new DateTimeOffset(2026, 12, 4, 20, 0, 0, TimeSpan.Zero); // Midnight in Muscat.
        var vehicle = await database.RunAsync(tenant, s => s.CreateVehicleAsync(
            new("SOURCE", "REG-SOURCE", "Fleet", "Car", 2025, FuelType: "hybrid", UnitId: unit), Ct));
        await database.RunAsync(tenant, s => s.CreateFuelEntryAsync(new(vehicle.Id, start.AddMinutes(-1), 10, 8, 90), Ct));
        var fuel = await database.RunAsync(tenant, s => s.CreateFuelEntryAsync(new(vehicle.Id, start, 11, 10, 2), Ct));
        var charge = await database.RunAsync(tenant, s => s.CreateChargingEventAsync(
            new(vehicle.Id, Guid.NewGuid(), start.AddHours(-1), start, 5.625m, 1.5m, "OMR", "Private location"), Ct));
        var work = await database.RunAsync(tenant, s => s.CreateWorkOrderAsync(new(vehicle.Id, "Repair", BlocksOperation: false), Ct));
        await database.RunAsync(tenant, s => s.CompleteWorkOrderAsync(work.Id, new(work.Revision, 7, 12, true), Ct));
        await database.RunAsync(tenant, s => s.CreateWorkOrderAsync(new(vehicle.Id, "Estimate", BlocksOperation: false, EstimatedCost: 80), Ct));
        var expense = await database.RunAsync(tenant, s => s.CreateExpenseAsync(
            new(vehicle.Id, "insurance", day, 13, "OMR", "Vendor", "Private reference", null), Ct));

        await using var owner = database.Open(tenant, [unit], [FleetPermissions.View]);
        var query = new CostSourceQuery(vehicle.Id, day, day, "fuel", 1);
        var fuels = await owner.Service.GetCostSourcesAsync(query, Ct);
        fuels.Items.Single().Id.ShouldBe(fuel.Id);
        fuels.Items.Single().Litres.ShouldBe(10m);
        fuels.HasMore.ShouldBeFalse();
        var charges = await owner.Service.GetCostSourcesAsync(query with { Source = "charging" }, Ct);
        charges.Items.Single().Id.ShouldBe(charge.Id);
        charges.Items.Single().EnergyKwh.ShouldBe(5.625m);
        var jobs = await owner.Service.GetCostSourcesAsync(query with { Source = "maintenance" }, Ct);
        jobs.Items.Single().Id.ShouldBe(work.Id);
        var expenses = await owner.Service.GetCostSourcesAsync(query with { Source = "expenses" }, Ct);
        expenses.Items.Single().Id.ShouldBe(expense.Id);
        var total = new[] { fuels, charges, jobs, expenses }.Sum(page => page.Items.Sum(x => x.Amount));
        total.ShouldBe(23.5m);
        var summary = await database.RunAsync(tenant, s => s.GetCostSummaryAsync(new(day, day, vehicle.Id), Ct));
        total.ShouldBe(summary.TotalCost);
        await Should.ThrowAsync<CustomException>(() => owner.Service.GetCostSourcesAsync(query with { Page = 0 }, Ct));
        await Should.ThrowAsync<CustomException>(() => owner.Service.GetCostSourcesAsync(query with { From = day.AddDays(1) }, Ct));
        await Should.ThrowAsync<CustomException>(() => owner.Service.GetCostSourcesAsync(query with { Source = "unknown" }, Ct));
        await using var other = database.Open(tenant, [Guid.NewGuid()], [FleetPermissions.View]);
        await Should.ThrowAsync<CustomException>(() => other.Service.GetCostSourcesAsync(query, Ct));
        await using var revoked = database.Open(tenant, [unit], [FleetPermissions.View], freshPermissions: []);
        await Should.ThrowAsync<CustomException>(() => revoked.Service.GetCostSourcesAsync(query, Ct));
        await using var foreign = database.Open("source-" + Guid.NewGuid().ToString("N"));
        await Should.ThrowAsync<CustomException>(() => foreign.Service.GetCostSourcesAsync(query, Ct));
    }
}
