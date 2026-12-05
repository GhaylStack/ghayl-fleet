using System.Net;
using System.Text;
using GhaylFleet.Framework.Core.Exceptions;
using GhaylFleet.Modules.Fleet.Contracts;
using GhaylFleet.Modules.Fleet.Domain;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using Xunit;

namespace Fleet.Tests;

[Collection("fleet-postgres")]
public sealed class FleetPersistenceTests(FleetDatabaseFixture database)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private DateTimeOffset Now => database.Clock.GetUtcNow();
    private static string Tenant() => "fleet-" + Guid.NewGuid().ToString("N");
    private static SaveFleetVehicleRequest Vehicle(string code = "CAR-1", Guid? unit = null, decimal odometer = 100) =>
        new(code, "REG-" + code, "Toyota", "Hilux", 2025, OdometerKm: odometer, UnitId: unit);
    private CreateFleetTripRequest Trip(string title = "Delivery", Guid? unit = null) =>
        new(title, "Muscat", "Sohar", Now.AddMinutes(-5), Now.AddHours(2), unit);

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Tenant_filters_prevent_list_detail_and_foreign_key_leaks()
    {
        string first = Tenant(), second = Tenant();
        var vehicle = await database.RunAsync(first, service => service.CreateVehicleAsync(Vehicle(), Ct));
        var secondVehicle = await database.RunAsync(second, service => service.CreateVehicleAsync(Vehicle(), Ct));
        secondVehicle.Id.ShouldNotBe(vehicle.Id);
        var list = await database.RunAsync(second, service => service.ListVehiclesAsync(new(), Ct));
        list.Items.Select(x => x.Id).ShouldBe([secondVehicle.Id]);
        var missing = await Should.ThrowAsync<CustomException>(() => database.RunAsync(second, service => service.GetVehicleAsync(vehicle.Id, Ct)));
        missing.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        await using var session = database.Open(second);
        session.Db.WorkOrders.Add(new FleetWorkOrder
        {
            TenantId = second, VehicleId = vehicle.Id, Reference = "CROSS-TENANT", Title = "Invalid cross-tenant reference", Revision = 1,
            CreatedOnUtc = Now
        });
        await Should.ThrowAsync<DbUpdateException>(() => session.Db.SaveChangesAsync(Ct));
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Tenant_context_and_permission_are_required_even_for_unassigned_records()
    {
        string tenant = Tenant();
        await Should.ThrowAsync<ForbiddenException>(() => database.RunAsync(tenant, service => service.ListVehiclesAsync(new(), Ct), permissions: []));
        await using var mismatch = database.Open(tenant, callerTenant: "another-tenant");
        await Should.ThrowAsync<ForbiddenException>(() => mismatch.Service.GetSettingsAsync(Ct));
        await using var missingTenant = database.Open(string.Empty);
        await Should.ThrowAsync<ForbiddenException>(() => missingTenant.Service.ListVehiclesAsync(new(), Ct));
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Organization_scope_applies_to_search_reports_export_and_detail()
    {
        string tenant = Tenant();
        Guid unitA = Guid.NewGuid(), unitB = Guid.NewGuid();
        var visible = await database.RunAsync(tenant, service => service.CreateVehicleAsync(Vehicle("VISIBLE", unitA), Ct));
        var hidden = await database.RunAsync(tenant, service => service.CreateVehicleAsync(Vehicle("HIDDEN", unitB), Ct));
        var list = await database.RunAsync(tenant, service => service.ListVehiclesAsync(new(), Ct), [unitA]);
        list.TotalCount.ShouldBe(1); list.Items[0].Id.ShouldBe(visible.Id);
        var report = await database.RunAsync(tenant, service => service.GetReportAsync(null, null, Ct), [unitA]);
        report.Vehicles.Select(x => x.VehicleId).ShouldBe([visible.Id]);
        var csv = await database.RunAsync(tenant, service => service.ExportVehiclesAsync(Ct), [unitA]);
        Encoding.UTF8.GetString(csv).ShouldContain("VISIBLE"); Encoding.UTF8.GetString(csv).ShouldNotContain("HIDDEN");
        await Should.ThrowAsync<CustomException>(() => database.RunAsync(tenant, service => service.GetVehicleAsync(hidden.Id, Ct), [unitA]));
        await Should.ThrowAsync<CustomException>(() => database.RunAsync(tenant, service => service.CreateVehicleAsync(Vehicle("DENIED", unitB), Ct), [unitA]));
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Concurrent_bookings_allow_only_one_overlapping_vehicle_reservation()
    {
        string tenant = Tenant();
        var vehicle = await database.RunAsync(tenant, service => service.CreateVehicleAsync(Vehicle(), Ct));
        var first = await database.RunAsync(tenant, service => service.CreateTripAsync(Trip("First"), Ct));
        var second = await database.RunAsync(tenant, service => service.CreateTripAsync(Trip("Second"), Ct));
        var results = await Task.WhenAll(Attempt(() => database.RunAsync(tenant, service => service.ScheduleTripAsync(first.Id, new(vehicle.Id, null, first.Revision), Ct))),
            Attempt(() => database.RunAsync(tenant, service => service.ScheduleTripAsync(second.Id, new(vehicle.Id, null, second.Revision), Ct))));
        results.Count(x => x is null).ShouldBe(1);
        results.Single(x => x is not null)!.MessageKey.ShouldBe("Fleet.ScheduleConflict");
        var trips = await database.RunAsync(tenant, service => service.ListTripsAsync(new(Status: "scheduled"), Ct));
        trips.TotalCount.ShouldBe(1);
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Driver_conflicts_are_detected_across_different_vehicles()
    {
        string tenant = Tenant();
        var one = await database.RunAsync(tenant, service => service.CreateVehicleAsync(Vehicle("ONE"), Ct));
        var two = await database.RunAsync(tenant, service => service.CreateVehicleAsync(Vehicle("TWO"), Ct));
        var driver = await database.RunAsync(tenant, service => service.CreateDriverAsync(new("Driver", "LIC-1", "B", new DateOnly(2028, 1, 1)), Ct));
        var first = await database.RunAsync(tenant, service => service.CreateTripAsync(Trip("First"), Ct));
        var second = await database.RunAsync(tenant, service => service.CreateTripAsync(Trip("Second"), Ct));
        await database.RunAsync(tenant, service => service.ScheduleTripAsync(first.Id, new(one.Id, driver.Id, first.Revision), Ct));
        var failure = await Should.ThrowAsync<CustomException>(() => database.RunAsync(tenant, service => service.ScheduleTripAsync(second.Id, new(two.Id, driver.Id, second.Revision), Ct)));
        failure.MessageKey.ShouldBe("Fleet.ScheduleConflict");
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Concurrent_revisions_prevent_lost_vehicle_updates()
    {
        string tenant = Tenant();
        var vehicle = await database.RunAsync(tenant, service => service.CreateVehicleAsync(Vehicle(), Ct));
        var request = Vehicle() with { Revision = vehicle.Revision };
        var results = await Task.WhenAll(Attempt(() => database.RunAsync(tenant, service => service.UpdateVehicleAsync(vehicle.Id, request with { Notes = "first" }, Ct))),
            Attempt(() => database.RunAsync(tenant, service => service.UpdateVehicleAsync(vehicle.Id, request with { Notes = "second" }, Ct))));
        results.Count(x => x is null).ShouldBe(1);
        results.Single(x => x is not null)!.MessageKey.ShouldBe("Fleet.StaleRevision");
        (await database.RunAsync(tenant, service => service.GetVehicleAsync(vehicle.Id, Ct))).Revision.ShouldBe(2);
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Concurrent_stock_issues_cannot_overdraw_inventory()
    {
        string tenant = Tenant();
        var part = await database.RunAsync(tenant, service => service.CreatePartAsync(new("P-1", "Brake pad", UnitCost: 4), Ct));
        await database.RunAsync(tenant, service => service.CreateStockMovementAsync(part.Id, new("receipt", 5, "Opening balance"), Ct));
        var results = await Task.WhenAll(Attempt(() => database.RunAsync(tenant, service => service.CreateStockMovementAsync(part.Id, new("issue", 4, "Job one"), Ct))),
            Attempt(() => database.RunAsync(tenant, service => service.CreateStockMovementAsync(part.Id, new("issue", 4, "Job two"), Ct))));
        results.Count(x => x is null).ShouldBe(1);
        results.Single(x => x is not null)!.MessageKey.ShouldBe("Fleet.InsufficientStock");
        (await database.RunAsync(tenant, service => service.ListPartsAsync(new(), Ct))).Items.Single().Quantity.ShouldBe(1);
        (await database.RunAsync(tenant, service => service.ListStockMovementsAsync(part.Id, new(), Ct))).TotalCount.ShouldBe(2);
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Failed_inspection_blocks_dispatch_until_repair_and_safety_confirmation()
    {
        string tenant = Tenant();
        var vehicle = await database.RunAsync(tenant, service => service.CreateVehicleAsync(Vehicle(), Ct));
        var trip = await database.RunAsync(tenant, service => service.CreateTripAsync(Trip(), Ct));
        var inspection = await database.RunAsync(tenant, service => service.CreateInspectionAsync(new(vehicle.Id, 100,
            [new("Brakes", "fail", "Fluid leak")]), Ct));
        inspection.WorkOrderId.ShouldNotBeNull(); inspection.BlocksOperation.ShouldBeTrue();
        var unsafeVehicle = await database.RunAsync(tenant, service => service.GetVehicleAsync(vehicle.Id, Ct));
        unsafeVehicle.TechnicalStatus.ShouldBe("out-of-service");
        await Should.ThrowAsync<CustomException>(() => database.RunAsync(tenant, service => service.ScheduleTripAsync(trip.Id, new(vehicle.Id, null, trip.Revision), Ct)));
        await Should.ThrowAsync<CustomException>(() => database.RunAsync(tenant, service => service.UpdateVehicleAsync(vehicle.Id,
            Vehicle() with { Revision = unsafeVehicle.Revision, TechnicalStatus = " ready " }, Ct)));
        var order = (await database.RunAsync(tenant, service => service.ListWorkOrdersAsync(new(), Ct))).Items.Single();
        await Should.ThrowAsync<CustomException>(() => database.RunAsync(tenant, service => service.CompleteWorkOrderAsync(order.Id, new(order.Revision, 20, 100, false), Ct)));
        await Should.ThrowAsync<CustomException>(() => database.RunAsync(tenant, service => service.CancelWorkOrderAsync(order.Id, new(order.Revision, "Ignore defect"), Ct)));
        await database.RunAsync(tenant, service => service.CompleteWorkOrderAsync(order.Id, new(order.Revision, 20, 100, true), Ct));
        (await database.RunAsync(tenant, service => service.GetVehicleAsync(vehicle.Id, Ct))).TechnicalStatus.ShouldBe("ready");
        (await database.RunAsync(tenant, service => service.ScheduleTripAsync(trip.Id, new(vehicle.Id, null, trip.Revision), Ct))).Status.ShouldBe("scheduled");
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Completing_one_work_order_does_not_clear_other_blocking_maintenance()
    {
        string tenant = Tenant();
        var vehicle = await database.RunAsync(tenant, service => service.CreateVehicleAsync(Vehicle(), Ct));
        var first = await database.RunAsync(tenant, service => service.CreateWorkOrderAsync(new(vehicle.Id, "Brakes"), Ct));
        var second = await database.RunAsync(tenant, service => service.CreateWorkOrderAsync(new(vehicle.Id, "Steering"), Ct));
        await database.RunAsync(tenant, service => service.CompleteWorkOrderAsync(first.Id, new(first.Revision, 10, 100, true), Ct));
        (await database.RunAsync(tenant, service => service.GetVehicleAsync(vehicle.Id, Ct))).TechnicalStatus.ShouldBe("maintenance");
        await database.RunAsync(tenant, service => service.CompleteWorkOrderAsync(second.Id, new(second.Revision, 20, 100, true), Ct));
        (await database.RunAsync(tenant, service => service.GetVehicleAsync(vehicle.Id, Ct))).TechnicalStatus.ShouldBe("ready");
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Approval_is_configurable_and_completion_records_actual_distance()
    {
        string tenant = Tenant();
        var vehicle = await database.RunAsync(tenant, service => service.CreateVehicleAsync(Vehicle(), Ct));
        (await database.RunAsync(tenant, service => service.CreateTripAsync(Trip("Simple"), Ct))).Status.ShouldBe("approved");
        await database.RunAsync(tenant, service => service.SaveSettingsAsync(new("organization", "OMR", "Asia/Muscat", "km", "litre", true, false, 30, "Fleet", 0), Ct));
        var trip = await database.RunAsync(tenant, service => service.CreateTripAsync(Trip("Approved flow"), Ct));
        trip.Status.ShouldBe("pending-approval");
        await Should.ThrowAsync<CustomException>(() => database.RunAsync(tenant, service => service.ScheduleTripAsync(trip.Id, new(vehicle.Id, null, trip.Revision), Ct)));
        trip = await database.RunAsync(tenant, service => service.ApproveTripAsync(trip.Id, new(trip.Revision), Ct));
        trip = await database.RunAsync(tenant, service => service.ScheduleTripAsync(trip.Id, new(vehicle.Id, null, trip.Revision), Ct));
        trip = await database.RunAsync(tenant, service => service.StartTripAsync(trip.Id, new(100, trip.Revision), Ct));
        var activeVehicle = await database.RunAsync(tenant, service => service.GetVehicleAsync(vehicle.Id, Ct));
        var retirement = await Should.ThrowAsync<CustomException>(() => database.RunAsync(tenant, service => service.UpdateVehicleAsync(vehicle.Id,
            Vehicle() with { Revision = activeVehicle.Revision, TechnicalStatus = " retired " }, Ct)));
        retirement.MessageKey.ShouldBe("Fleet.RetirementBlocked");
        await Should.ThrowAsync<CustomException>(() => database.RunAsync(tenant, service => service.CompleteTripAsync(trip.Id, new(99, trip.Revision), Ct)));
        trip = await database.RunAsync(tenant, service => service.CompleteTripAsync(trip.Id, new(145, trip.Revision), Ct));
        trip.Status.ShouldBe("completed");
        var report = await database.RunAsync(tenant, service => service.GetReportAsync(new DateOnly(2026, 12, 5), new DateOnly(2026, 12, 5), Ct));
        report.CompletedTrips.ShouldBe(1); report.DistanceKm.ShouldBe(45);
        (await database.RunAsync(tenant, service => service.GetVehicleAsync(vehicle.Id, Ct))).OdometerKm.ShouldBe(145);
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Temporary_assignment_preserves_ownership_and_cannot_authorize_a_longer_trip()
    {
        string tenant = Tenant();
        Guid owner = Guid.NewGuid(), beneficiary = Guid.NewGuid();
        var vehicle = await database.RunAsync(tenant, service => service.CreateVehicleAsync(Vehicle(unit: owner), Ct));
        var assignment = await database.RunAsync(tenant, service => service.CreateAssignmentAsync(new(vehicle.Id, beneficiary, Now.AddHours(-1), Now.AddHours(1)), Ct));
        (await database.RunAsync(tenant, service => service.GetVehicleAsync(vehicle.Id, Ct), [beneficiary])).UnitId.ShouldBe(owner);
        var trip = await database.RunAsync(tenant, service => service.CreateTripAsync(Trip(unit: beneficiary), Ct), [beneficiary]);
        var failure = await Should.ThrowAsync<CustomException>(() => database.RunAsync(tenant, service => service.ScheduleTripAsync(trip.Id, new(vehicle.Id, null, trip.Revision), Ct), [beneficiary]));
        failure.MessageKey.ShouldBe("Fleet.AssignmentDoesNotCoverTrip");
        await Should.ThrowAsync<CustomException>(() => database.RunAsync(tenant, service => service.UpdateVehicleAsync(vehicle.Id, Vehicle(unit: beneficiary) with { Revision = vehicle.Revision }, Ct), [beneficiary]));
        await database.RunAsync(tenant, service => service.ReturnAssignmentAsync(assignment.Id, new(assignment.Revision), Ct));
        await Should.ThrowAsync<CustomException>(() => database.RunAsync(tenant, service => service.GetVehicleAsync(vehicle.Id, Ct), [beneficiary]));
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Service_reminders_use_date_odometer_and_engine_hours_and_readiness_is_not_availability()
    {
        string tenant = Tenant();
        var vehicle = await database.RunAsync(tenant, service => service.CreateVehicleAsync(Vehicle() with { EngineHours = 500 }, Ct));
        await database.RunAsync(tenant, service => service.CreateServicePlanAsync(new(vehicle.Id, "Mileage service", DueOdometerKm: 99), Ct));
        await database.RunAsync(tenant, service => service.CreateServicePlanAsync(new(vehicle.Id, "Engine service", DueEngineHours: 500), Ct));
        await database.RunAsync(tenant, service => service.CreateServicePlanAsync(new(vehicle.Id, "Date service", new DateOnly(2026, 12, 4)), Ct));
        var trip = await database.RunAsync(tenant, service => service.CreateTripAsync(Trip(), Ct));
        await database.RunAsync(tenant, service => service.ScheduleTripAsync(trip.Id, new(vehicle.Id, null, trip.Revision), Ct));
        var summary = await database.RunAsync(tenant, service => service.GetSummaryAsync(Ct));
        summary.OverdueServices.ShouldBe(3); summary.ReadyVehicles.ShouldBe(1); summary.AvailableVehicles.ShouldBe(0);
        summary.Alerts.Count(x => x.Kind == "service").ShouldBe(3);
        (await database.RunAsync(tenant, service => service.ListServicePlansAsync(new(VehicleId: Guid.NewGuid()), Ct))).TotalCount.ShouldBe(0);
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Import_preview_and_invalid_batch_do_not_persist_partial_rows()
    {
        string tenant = Tenant();
        var preview = await database.RunAsync(tenant, service => service.ImportVehiclesAsync(new([Vehicle("ONE"), Vehicle("TWO")]), Ct));
        preview.Valid.ShouldBeTrue(); preview.Imported.ShouldBeFalse();
        (await database.RunAsync(tenant, service => service.ListVehiclesAsync(new(), Ct))).TotalCount.ShouldBe(0);
        var invalid = await database.RunAsync(tenant, service => service.ImportVehiclesAsync(new([Vehicle("ONE"), Vehicle("ONE")], false), Ct));
        invalid.Valid.ShouldBeFalse(); invalid.Errors.Single().Row.ShouldBe(2);
        (await database.RunAsync(tenant, service => service.ListVehiclesAsync(new(), Ct))).TotalCount.ShouldBe(0);
        var imported = await database.RunAsync(tenant, service => service.ImportVehiclesAsync(new([Vehicle("ONE"), Vehicle("TWO")], false), Ct));
        imported.Imported.ShouldBeTrue(); imported.Count.ShouldBe(2);
        (await database.RunAsync(tenant, service => service.ListVehiclesAsync(new(), Ct))).TotalCount.ShouldBe(2);
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Fuel_history_preserves_reading_order_and_cost_reports_and_locks_currency()
    {
        string tenant = Tenant();
        var vehicle = await database.RunAsync(tenant, service => service.CreateVehicleAsync(Vehicle(), Ct));
        var entry = new CreateFleetFuelEntryRequest(vehicle.Id, Now.AddHours(-1).ToOffset(TimeSpan.FromHours(4)), 120, 20, 5);
        await database.RunAsync(tenant, service => service.CreateFuelEntryAsync(entry, Ct));
        await Should.ThrowAsync<CustomException>(() => database.RunAsync(tenant, service => service.CreateFuelEntryAsync(entry, Ct)));
        await Should.ThrowAsync<CustomException>(() => database.RunAsync(tenant, service => service.CreateFuelEntryAsync(entry with { FilledOnUtc = Now.AddHours(-2), OdometerKm = 121 }, Ct)));
        await database.RunAsync(tenant, service => service.CreateFuelEntryAsync(entry with { FilledOnUtc = Now.AddHours(-2), OdometerKm = 110 }, Ct));
        var report = await database.RunAsync(tenant, service => service.GetReportAsync(null, null, Ct));
        report.FuelCost.ShouldBe(10); report.FuelLitres.ShouldBe(40);
        var failure = await Should.ThrowAsync<CustomException>(() => database.RunAsync(tenant, service => service.SaveSettingsAsync(new("team", "USD", "UTC", "km", "litre", false, false, 30, "Fleet", 0), Ct)));
        failure.MessageKey.ShouldBe("Fleet.CurrencyLocked");
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Financial_reports_include_both_occurrences_of_a_repeated_local_midnight()
    {
        string tenant = Tenant();
        await database.RunAsync(tenant, service => service.SaveSettingsAsync(new("personal", "OMR", "America/Havana", "km", "litre", false, false, 30, "Fleet", 0), Ct));
        var vehicle = await database.RunAsync(tenant, service => service.CreateVehicleAsync(Vehicle(), Ct));
        var firstMidnight = new DateTimeOffset(2026, 11, 1, 4, 30, 0, TimeSpan.Zero);
        await database.RunAsync(tenant, service => service.CreateFuelEntryAsync(new(vehicle.Id, firstMidnight, 110, 20, 5), Ct));
        await database.RunAsync(tenant, service => service.CreateFuelEntryAsync(new(vehicle.Id, firstMidnight.AddHours(1), 120, 20, 6), Ct));
        var report = await database.RunAsync(tenant, service => service.GetReportAsync(new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 1), Ct));
        report.FuelCost.ShouldBe(11); report.FuelLitres.ShouldBe(40);
        var previous = await database.RunAsync(tenant, service => service.GetReportAsync(new DateOnly(2026, 10, 31), new DateOnly(2026, 10, 31), Ct));
        previous.FuelCost.ShouldBe(0);
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Electric_vehicles_cannot_store_litres_as_charging_or_create_false_fuel_costs()
    {
        string tenant = Tenant();
        var vehicle = await database.RunAsync(tenant, service => service.CreateVehicleAsync(Vehicle() with { FuelType = "electric" }, Ct));
        var request = new CreateFleetFuelEntryRequest(vehicle.Id, Now, 120, 20, 5);
        var electricVehicle = await Should.ThrowAsync<CustomException>(() => database.RunAsync(tenant, service => service.CreateFuelEntryAsync(request, Ct)));
        electricVehicle.MessageKey.ShouldBe("Fleet.ElectricFuelInvalid");
        var electricFuel = await Should.ThrowAsync<CustomException>(() => database.RunAsync(tenant, service => service.CreateFuelEntryAsync(request with { FuelType = "electric" }, Ct)));
        electricFuel.MessageKey.ShouldBe("Fleet.ChoiceInvalid");
        (await database.RunAsync(tenant, service => service.ListFuelEntriesAsync(new(), Ct))).TotalCount.ShouldBe(0);
        (await database.RunAsync(tenant, service => service.GetReportAsync(null, null, Ct))).FuelCost.ShouldBe(0);
        (await database.RunAsync(tenant, service => service.GetVehicleAsync(vehicle.Id, Ct))).OdometerKm.ShouldBe(100);
    }

    private static async Task<CustomException?> Attempt<T>(Func<Task<T>> action)
    {
        try { await action().ConfigureAwait(false); return null; }
        catch (CustomException ex) { return ex; }
    }
}
