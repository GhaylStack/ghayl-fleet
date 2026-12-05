using System.Net;
using GhaylFleet.Framework.Core.Exceptions;
using GhaylFleet.Modules.Fleet.Contracts;
using GhaylFleet.Modules.Fleet.Domain;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using Xunit;

namespace Fleet.Tests;

[Collection("fleet-postgres")]
public sealed class FleetFinanceTests(FleetDatabaseFixture database)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private DateTimeOffset Now => database.Clock.GetUtcNow();
    private static DateOnly Today => new(2026, 12, 5);
    private static string Tenant() => "finance-" + Guid.NewGuid().ToString("N");
    private static SaveFleetVehicleRequest Vehicle(string code = "FIN-1", Guid? unit = null) =>
        new(code, "REG-" + code, "Toyota", "Hilux", 2025, OdometerKm: 100, UnitId: unit);
    private static SaveFleetExpenseRequest Expense(Guid vehicle, decimal amount = 12.345m) =>
        new(vehicle, "insurance", Today, amount, "OMR", "Provider", "INV-001", "Recorded total");
    private static SaveFleetWarrantyRequest Warranty(Guid vehicle) =>
        new("vehicle", "Manufacturer", "Powertrain warranty", Today.AddMonths(-1), Today.AddYears(1), 10000, vehicle,
            PolicyReference: "POL-001", CoverageNotes: "Subject to the provider's policy terms");

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Expenses_persist_exact_amounts_metadata_and_revision_checked_edits()
    {
        string tenant = Tenant();
        var vehicle = await database.RunAsync(tenant, service => service.CreateVehicleAsync(Vehicle(), Ct));
        var saved = await database.RunAsync(tenant, service => service.CreateExpenseAsync(Expense(vehicle.Id) with
        {
            Category = " INSURANCE ", Currency = "omr", Vendor = "  Provider 100%  ", Reference = " INV-002 ", Notes = " evidence "
        }, Ct));
        saved.Amount.ShouldBe(12.345m); saved.Currency.ShouldBe("OMR"); saved.Vendor.ShouldBe("Provider 100%");
        saved.Reference.ShouldBe("INV-002"); saved.Notes.ShouldBe("evidence"); saved.Revision.ShouldBe(1);
        var found = await database.RunAsync(tenant, service => service.ListExpensesAsync(new(Search: "100%", Category: "Insurance", From: Today, To: Today), Ct));
        found.Items.Single().Id.ShouldBe(saved.Id);
        var updated = await database.RunAsync(tenant, service => service.UpdateExpenseAsync(saved.Id,
            Expense(vehicle.Id, 50.125m) with { Revision = saved.Revision }, Ct));
        updated.Revision.ShouldBe(2);
        (await database.RunAsync(tenant, service => service.GetExpenseAsync(saved.Id, Ct))).Amount.ShouldBe(50.125m);
        var stale = await Should.ThrowAsync<CustomException>(() => database.RunAsync(tenant, service => service.UpdateExpenseAsync(saved.Id,
            Expense(vehicle.Id, 1) with { Revision = saved.Revision }, Ct)));
        stale.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await database.RunAsync(tenant, service => service.ListActivityAsync(new(), Ct))).Items.Count(x => x.EntityType == "expense").ShouldBe(2);
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Additional_expenses_reject_fuel_maintenance_mixed_currency_future_dates_and_invalid_precision()
    {
        string tenant = Tenant();
        var vehicle = await database.RunAsync(tenant, service => service.CreateVehicleAsync(Vehicle(), Ct));
        var valid = Expense(vehicle.Id);
        SaveFleetExpenseRequest[] invalid =
        [
            valid with { Category = "fuel" }, valid with { Category = "maintenance" },
            valid with { Amount = 0 }, valid with { Amount = -1 }, valid with { Amount = 1.0001m },
            valid with { Currency = "USD" }, valid with { Currency = "X" },
            valid with { IncurredOn = Today.AddDays(1) }, valid with { IncurredOn = default }
        ];
        foreach (var request in invalid)
        {
            var failure = await Should.ThrowAsync<CustomException>(() => database.RunAsync(tenant, service => service.CreateExpenseAsync(request, Ct)));
            failure.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        }
        (await database.RunAsync(tenant, service => service.ListExpensesAsync(new(), Ct))).TotalCount.ShouldBe(0);
        var range = await Should.ThrowAsync<CustomException>(() => database.RunAsync(tenant,
            service => service.ListExpensesAsync(new(From: Today, To: Today.AddDays(-1)), Ct)));
        range.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Expense_dates_use_the_workspace_day_and_expenses_lock_currency_changes()
    {
        string tenant = Tenant();
        var settings = await database.RunAsync(tenant, service => service.SaveSettingsAsync(
            new("personal", "OMR", "America/Adak", "km", "litre", false, false, 30, "Finance", 0), Ct));
        var vehicle = await database.RunAsync(tenant, service => service.CreateVehicleAsync(Vehicle(), Ct));
        // The fixture's 09:00 UTC is still the previous date in this workspace.
        await Should.ThrowAsync<CustomException>(() => database.RunAsync(tenant, service => service.CreateExpenseAsync(Expense(vehicle.Id), Ct)));
        await database.RunAsync(tenant, service => service.CreateExpenseAsync(Expense(vehicle.Id) with { IncurredOn = Today.AddDays(-1) }, Ct));
        var failure = await Should.ThrowAsync<CustomException>(() => database.RunAsync(tenant, service => service.SaveSettingsAsync(
            new("personal", "USD", settings.TimeZone, "km", "litre", false, false, 30, "Finance", settings.Revision), Ct)));
        failure.MessageKey.ShouldBe("Fleet.CurrencyLocked");
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Financial_and_warranty_grants_remain_separate_and_do_not_require_organization_view()
    {
        string tenant = Tenant();
        var vehicle = await database.RunAsync(tenant, service => service.CreateVehicleAsync(Vehicle(), Ct));
        var expense = await database.RunAsync(tenant, service => service.CreateExpenseAsync(Expense(vehicle.Id), Ct), [], [FleetPermissions.Manage]);
        var warranty = await database.RunAsync(tenant, service => service.CreateWarrantyAsync(Warranty(vehicle.Id), Ct), [], [FleetPermissions.Maintain]);
        await Should.ThrowAsync<ForbiddenException>(() => database.RunAsync(tenant,
            service => service.CreateExpenseAsync(Expense(vehicle.Id), Ct), [], [FleetPermissions.View, FleetPermissions.Maintain]));
        await Should.ThrowAsync<ForbiddenException>(() => database.RunAsync(tenant,
            service => service.CreateWarrantyAsync(Warranty(vehicle.Id), Ct), [], [FleetPermissions.View, FleetPermissions.Manage]));
        await Should.ThrowAsync<ForbiddenException>(() => database.RunAsync(tenant, service => service.GetExpenseAsync(expense.Id, Ct), [], [FleetPermissions.Manage]));
        await Should.ThrowAsync<ForbiddenException>(() => database.RunAsync(tenant, service => service.GetWarrantyAsync(warranty.Id, Ct), [], [FleetPermissions.Maintain]));
        (await database.RunAsync(tenant, service => service.ListExpensesAsync(new(), Ct), [], [FleetPermissions.View])).TotalCount.ShouldBe(1);
        (await database.RunAsync(tenant, service => service.ListWarrantiesAsync(new(), Ct), [], [FleetPermissions.View])).TotalCount.ShouldBe(1);
        (await database.RunAsync(tenant, service => service.GetCostSummaryAsync(new(), Ct), [], [FleetPermissions.View])).TotalCost.ShouldBe(expense.Amount);
        await Should.ThrowAsync<ForbiddenException>(() => database.RunAsync(tenant, service => service.GetCostSummaryAsync(new(), Ct), permissions: []));
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Tenant_and_organization_scopes_apply_before_finance_paging_detail_and_totals()
    {
        string tenant = Tenant(), otherTenant = Tenant();
        Guid allowed = Guid.NewGuid(), hidden = Guid.NewGuid();
        var visibleVehicle = await database.RunAsync(tenant, service => service.CreateVehicleAsync(Vehicle("VISIBLE", allowed), Ct));
        var hiddenVehicle = await database.RunAsync(tenant, service => service.CreateVehicleAsync(Vehicle("HIDDEN", hidden), Ct));
        var visible = await database.RunAsync(tenant, service => service.CreateExpenseAsync(Expense(visibleVehicle.Id, 5), Ct));
        var hiddenExpense = await database.RunAsync(tenant, service => service.CreateExpenseAsync(Expense(hiddenVehicle.Id, 900), Ct));
        var visibleWarranty = await database.RunAsync(tenant, service => service.CreateWarrantyAsync(Warranty(visibleVehicle.Id), Ct));
        var hiddenWarranty = await database.RunAsync(tenant, service => service.CreateWarrantyAsync(Warranty(hiddenVehicle.Id), Ct));
        var expenses = await database.RunAsync(tenant, service => service.ListExpensesAsync(new(PageSize: 1), Ct), [allowed]);
        expenses.TotalCount.ShouldBe(1); expenses.Items.Single().Id.ShouldBe(visible.Id);
        var warranties = await database.RunAsync(tenant, service => service.ListWarrantiesAsync(new(PageSize: 1), Ct), [allowed]);
        warranties.TotalCount.ShouldBe(1); warranties.Items.Single().Id.ShouldBe(visibleWarranty.Id);
        await Should.ThrowAsync<CustomException>(() => database.RunAsync(tenant, service => service.GetExpenseAsync(hiddenExpense.Id, Ct), [allowed]));
        await Should.ThrowAsync<CustomException>(() => database.RunAsync(tenant, service => service.GetWarrantyAsync(hiddenWarranty.Id, Ct), [allowed]));
        (await database.RunAsync(tenant, service => service.GetCostSummaryAsync(new(), Ct), [allowed])).TotalCost.ShouldBe(5);
        (await database.RunAsync(tenant, service => service.GetCostSummaryAsync(new(UnitId: hidden), Ct), [allowed])).Vehicles.ShouldBeEmpty();
        (await database.RunAsync(otherTenant, service => service.ListExpensesAsync(new(), Ct))).Items.ShouldBeEmpty();
        (await database.RunAsync(otherTenant, service => service.ListWarrantiesAsync(new(), Ct))).Items.ShouldBeEmpty();
        (await database.RunAsync(otherTenant, service => service.GetCostSummaryAsync(new(), Ct))).TotalCost.ShouldBe(0);
        var missing = await Should.ThrowAsync<CustomException>(() => database.RunAsync(otherTenant, service => service.GetExpenseAsync(visible.Id, Ct)));
        missing.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        await Should.ThrowAsync<CustomException>(() => database.RunAsync(otherTenant, service => service.CreateWarrantyAsync(Warranty(visibleVehicle.Id), Ct)));
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Temporary_vehicle_access_does_not_authorize_owner_expense_edits_and_ends_on_return()
    {
        string tenant = Tenant();
        Guid owner = Guid.NewGuid(), borrower = Guid.NewGuid();
        var vehicle = await database.RunAsync(tenant, service => service.CreateVehicleAsync(Vehicle(unit: owner), Ct));
        var expense = await database.RunAsync(tenant, service => service.CreateExpenseAsync(Expense(vehicle.Id), Ct));
        var assignment = await database.RunAsync(tenant, service => service.CreateAssignmentAsync(new(vehicle.Id, borrower, Now.AddDays(-1), Now.AddDays(1)), Ct));
        (await database.RunAsync(tenant, service => service.GetExpenseAsync(expense.Id, Ct), [borrower])).Id.ShouldBe(expense.Id);
        await Should.ThrowAsync<CustomException>(() => database.RunAsync(tenant, service => service.CreateExpenseAsync(Expense(vehicle.Id), Ct), [borrower]));
        await Should.ThrowAsync<CustomException>(() => database.RunAsync(tenant, service => service.UpdateExpenseAsync(expense.Id,
            Expense(vehicle.Id) with { Revision = expense.Revision }, Ct), [borrower]));
        await database.RunAsync(tenant, service => service.ReturnAssignmentAsync(assignment.Id, new(assignment.Revision), Ct));
        await Should.ThrowAsync<CustomException>(() => database.RunAsync(tenant, service => service.GetExpenseAsync(expense.Id, Ct), [borrower]));
        (await database.RunAsync(tenant, service => service.GetCostSummaryAsync(new(), Ct), [borrower])).TotalCost.ShouldBe(0);
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Costs_add_final_fuel_work_orders_and_expenses_once_and_filter_dates_vehicles_and_units()
    {
        string tenant = Tenant();
        Guid unit = Guid.NewGuid(), other = Guid.NewGuid();
        var vehicle = await database.RunAsync(tenant, service => service.CreateVehicleAsync(Vehicle(unit: unit), Ct));
        var idle = await database.RunAsync(tenant, service => service.CreateVehicleAsync(Vehicle("IDLE", unit), Ct));
        var excluded = await database.RunAsync(tenant, service => service.CreateVehicleAsync(Vehicle("OTHER", other), Ct));
        await database.RunAsync(tenant, service => service.CreateFuelEntryAsync(new(vehicle.Id, Now.AddHours(-1), 100, 10, 20.125m), Ct));
        var trip = await database.RunAsync(tenant, service => service.CreateTripAsync(new("Cost journey", "Depot", "Site", Now.AddMinutes(-5), Now.AddHours(1), unit), Ct));
        trip = await database.RunAsync(tenant, service => service.ScheduleTripAsync(trip.Id, new(vehicle.Id, null, trip.Revision), Ct));
        trip = await database.RunAsync(tenant, service => service.StartTripAsync(trip.Id, new(100, trip.Revision), Ct));
        await database.RunAsync(tenant, service => service.CompleteTripAsync(trip.Id, new(125, trip.Revision), Ct));
        var work = await database.RunAsync(tenant, service => service.CreateWorkOrderAsync(new(vehicle.Id, "Completed job", BlocksOperation: false), Ct));
        var part = await database.RunAsync(tenant, service => service.CreatePartAsync(new("P-FIN", "Filter", UnitCost: 2.5m, UnitId: unit), Ct));
        await database.RunAsync(tenant, service => service.CreateStockMovementAsync(part.Id, new("receipt", 4, "Receive parts"), Ct));
        await database.RunAsync(tenant, service => service.CreateStockMovementAsync(part.Id, new("issue", 2, "Included in job total", WorkOrderId: work.Id), Ct));
        await database.RunAsync(tenant, service => service.CompleteWorkOrderAsync(work.Id, new(work.Revision, 30.5m, 125, true), Ct));
        await database.RunAsync(tenant, service => service.CreateWorkOrderAsync(new(vehicle.Id, "Future estimate", BlocksOperation: false, EstimatedCost: 9999), Ct));
        await database.RunAsync(tenant, service => service.CreateExpenseAsync(Expense(vehicle.Id, 10.375m), Ct));
        await database.RunAsync(tenant, service => service.CreateExpenseAsync(Expense(vehicle.Id, 1000) with { Category = "acquisition", IncurredOn = new(2026, 11, 30) }, Ct));
        await database.RunAsync(tenant, service => service.CreateExpenseAsync(Expense(excluded.Id, 999), Ct));
        var summary = await database.RunAsync(tenant, service => service.GetCostSummaryAsync(new(UnitId: unit), Ct));
        summary.CompletedTrips.ShouldBe(1); summary.DistanceKm.ShouldBe(25);
        summary.FuelCost.ShouldBe(20.125m); summary.MaintenanceCost.ShouldBe(30.5m); summary.AdditionalExpenseCost.ShouldBe(10.375m);
        summary.TotalCost.ShouldBe(61); summary.CostPerKm.ShouldBe(2.44m);
        summary.Categories.Single(x => x.Category == "insurance").Amount.ShouldBe(10.375m);
        summary.Categories.Single(x => x.Category == "acquisition").Amount.ShouldBe(0);
        summary.Vehicles.Single(x => x.VehicleId == idle.Id).CostPerKm.ShouldBeNull();
        summary.Vehicles.ShouldNotContain(x => x.VehicleId == excluded.Id);
        var vehicleOnly = await database.RunAsync(tenant, service => service.GetCostSummaryAsync(new(VehicleId: vehicle.Id), Ct));
        vehicleOnly.Vehicles.Single().VehicleId.ShouldBe(vehicle.Id); vehicleOnly.TotalCost.ShouldBe(61);
        var historical = await database.RunAsync(tenant, service => service.GetCostSummaryAsync(new(new(2026, 11, 30), new(2026, 11, 30), vehicle.Id), Ct));
        historical.TotalCost.ShouldBe(1000); historical.CostPerKm.ShouldBeNull();
        var empty = await database.RunAsync(Tenant(), service => service.GetCostSummaryAsync(new(), Ct));
        empty.TotalCost.ShouldBe(0); empty.CostPerKm.ShouldBeNull();
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Cost_dates_include_both_repeated_local_midnights_and_date_only_expenses()
    {
        string tenant = Tenant();
        await database.RunAsync(tenant, service => service.SaveSettingsAsync(new("personal", "OMR", "America/Havana", "km", "litre", false, false, 30, "Finance", 0), Ct));
        var vehicle = await database.RunAsync(tenant, service => service.CreateVehicleAsync(Vehicle(), Ct));
        var midnight = new DateTimeOffset(2026, 11, 1, 4, 30, 0, TimeSpan.Zero);
        await database.RunAsync(tenant, service => service.CreateFuelEntryAsync(new(vehicle.Id, midnight, 110, 20, 5), Ct));
        await database.RunAsync(tenant, service => service.CreateFuelEntryAsync(new(vehicle.Id, midnight.AddHours(1), 120, 20, 6), Ct));
        await database.RunAsync(tenant, service => service.CreateExpenseAsync(Expense(vehicle.Id, 9) with { IncurredOn = new(2026, 11, 1) }, Ct));
        var summary = await database.RunAsync(tenant, service => service.GetCostSummaryAsync(new(new(2026, 11, 1), new(2026, 11, 1)), Ct));
        summary.FuelCost.ShouldBe(11); summary.AdditionalExpenseCost.ShouldBe(9); summary.TotalCost.ShouldBe(20); summary.CostPerKm.ShouldBeNull();
        (await database.RunAsync(tenant, service => service.GetCostSummaryAsync(new(new(2026, 10, 31), new(2026, 10, 31)), Ct))).TotalCost.ShouldBe(0);
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Warranty_statuses_use_inclusive_expiry_dates_live_odometer_and_filter_before_paging()
    {
        string tenant = Tenant();
        var vehicle = await database.RunAsync(tenant, service => service.CreateVehicleAsync(Vehicle(), Ct));
        var active = await database.RunAsync(tenant, service => service.CreateWarrantyAsync(Warranty(vehicle.Id), Ct));
        active.Status.ShouldBe("active"); active.Warnings.ShouldBeEmpty();
        var expiresToday = await database.RunAsync(tenant, service => service.CreateWarrantyAsync(Warranty(vehicle.Id) with { ExpiresOn = Today, OdometerLimitKm = null }, Ct));
        expiresToday.Status.ShouldBe("expiring"); expiresToday.RemainingDays.ShouldBe(0); expiresToday.Warnings.ShouldContain("date-expiring");
        var expired = await database.RunAsync(tenant, service => service.CreateWarrantyAsync(Warranty(vehicle.Id) with { ExpiresOn = Today.AddDays(-1), OdometerLimitKm = null }, Ct));
        expired.Status.ShouldBe("expired"); expired.Warnings.ShouldContain("date-expired");
        var future = await database.RunAsync(tenant, service => service.CreateWarrantyAsync(Warranty(vehicle.Id) with { StartsOn = Today.AddDays(1), ExpiresOn = Today.AddDays(10), OdometerLimitKm = null }, Ct));
        future.Status.ShouldBe("scheduled"); future.Warnings.ShouldBeEmpty();
        var mileage = await database.RunAsync(tenant, service => service.CreateWarrantyAsync(Warranty(vehicle.Id) with { ExpiresOn = null, OdometerLimitKm = 200, WarningKm = 100 }, Ct));
        mileage.Status.ShouldBe("expiring"); mileage.RemainingKm.ShouldBe(100); mileage.Warnings.ShouldContain("odometer-near-limit");
        var filtered = await database.RunAsync(tenant, service => service.ListWarrantiesAsync(new(PageSize: 1, Status: "expired"), Ct));
        filtered.TotalCount.ShouldBe(1); filtered.Items.Single().Id.ShouldBe(expired.Id);
        await database.RunAsync(tenant, service => service.UpdateVehicleAsync(vehicle.Id, Vehicle() with { OdometerKm = 200, Revision = vehicle.Revision }, Ct));
        var refreshed = await database.RunAsync(tenant, service => service.GetWarrantyAsync(mileage.Id, Ct));
        refreshed.Status.ShouldBe("expired"); refreshed.RemainingKm.ShouldBe(0); refreshed.CurrentOdometerKm.ShouldBe(200);
        refreshed.Warnings.ShouldContain("odometer-limit-reached"); refreshed.Revision.ShouldBe(mileage.Revision);
        (await database.RunAsync(tenant, service => service.ListWarrantiesAsync(new(Status: "expired"), Ct))).TotalCount.ShouldBe(2);
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Part_warranties_include_scoped_part_labels_and_require_vehicle_context_for_odometer_limits()
    {
        string tenant = Tenant();
        Guid unit = Guid.NewGuid(), other = Guid.NewGuid();
        var vehicle = await database.RunAsync(tenant, service => service.CreateVehicleAsync(Vehicle(unit: unit), Ct));
        var part = await database.RunAsync(tenant, service => service.CreatePartAsync(new("BRAKE-1", "Brake assembly", UnitId: unit), Ct));
        var request = new SaveFleetWarrantyRequest("part", "Supplier", "Part warranty", Today, Today.AddDays(20), PartId: part.Id);
        var saved = await database.RunAsync(tenant, service => service.CreateWarrantyAsync(request, Ct));
        saved.PartSku.ShouldBe("BRAKE-1"); saved.PartName.ShouldBe("Brake assembly"); saved.UnitId.ShouldBe(unit);
        saved.CurrentOdometerKm.ShouldBeNull(); saved.RemainingKm.ShouldBeNull(); saved.Status.ShouldBe("expiring");
        var listed = await database.RunAsync(tenant, service => service.ListWarrantiesAsync(new(PartId: part.Id, Scope: "part"), Ct), [unit]);
        listed.Items.Single().PartName.ShouldBe("Brake assembly");
        (await database.RunAsync(tenant, service => service.ListWarrantiesAsync(new(PartId: part.Id), Ct), [other])).Items.ShouldBeEmpty();
        await Should.ThrowAsync<CustomException>(() => database.RunAsync(tenant, service => service.CreateWarrantyAsync(request with { OdometerLimitKm = 1000 }, Ct)));
        var attached = await database.RunAsync(tenant, service => service.CreateWarrantyAsync(request with { VehicleId = vehicle.Id, OdometerLimitKm = 1000 }, Ct));
        attached.CurrentOdometerKm.ShouldBe(100);
        var hiddenPart = await database.RunAsync(tenant, service => service.CreatePartAsync(new("OTHER-PART", "Other part", UnitId: other), Ct));
        await Should.ThrowAsync<CustomException>(() => database.RunAsync(tenant, service => service.CreateWarrantyAsync(request with { PartId = hiddenPart.Id, VehicleId = vehicle.Id }, Ct)));
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Warranty_validation_rejects_unbounded_or_inconsistent_records_without_partial_persistence()
    {
        string tenant = Tenant();
        var vehicle = await database.RunAsync(tenant, service => service.CreateVehicleAsync(Vehicle(), Ct));
        var request = Warranty(vehicle.Id);
        SaveFleetWarrantyRequest[] invalid =
        [
            request with { VehicleId = null }, request with { PartId = Guid.NewGuid() }, request with { Scope = "part", PartId = null },
            request with { StartsOn = default }, request with { ExpiresOn = request.StartsOn.AddDays(-1) },
            request with { ExpiresOn = null, OdometerLimitKm = null }, request with { OdometerLimitKm = 0 },
            request with { WarningKm = -1 }, request with { WarningKm = 0.0001m }, request with { Provider = " " }
        ];
        foreach (var input in invalid)
        {
            var failure = await Should.ThrowAsync<CustomException>(() => database.RunAsync(tenant, service => service.CreateWarrantyAsync(input, Ct)));
            failure.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        }
        (await database.RunAsync(tenant, service => service.ListWarrantiesAsync(new(), Ct))).TotalCount.ShouldBe(0);
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Concurrent_expense_and_warranty_edits_each_allow_only_one_revision_winner()
    {
        string tenant = Tenant();
        var vehicle = await database.RunAsync(tenant, service => service.CreateVehicleAsync(Vehicle(), Ct));
        var expense = await database.RunAsync(tenant, service => service.CreateExpenseAsync(Expense(vehicle.Id), Ct));
        var expenseRequest = Expense(vehicle.Id) with { Revision = expense.Revision };
        var expenseResults = await Task.WhenAll(Attempt(() => database.RunAsync(tenant, service => service.UpdateExpenseAsync(expense.Id, expenseRequest with { Amount = 10 }, Ct))),
            Attempt(() => database.RunAsync(tenant, service => service.UpdateExpenseAsync(expense.Id, expenseRequest with { Amount = 20 }, Ct))));
        expenseResults.Count(x => x is null).ShouldBe(1);
        expenseResults.Single(x => x is not null)!.MessageKey.ShouldBe("Fleet.StaleRevision");
        (await database.RunAsync(tenant, service => service.GetExpenseAsync(expense.Id, Ct))).Revision.ShouldBe(2);
        var warranty = await database.RunAsync(tenant, service => service.CreateWarrantyAsync(Warranty(vehicle.Id), Ct));
        var warrantyRequest = Warranty(vehicle.Id) with { Revision = warranty.Revision };
        var warrantyResults = await Task.WhenAll(Attempt(() => database.RunAsync(tenant, service => service.UpdateWarrantyAsync(warranty.Id, warrantyRequest with { Provider = "First correction" }, Ct))),
            Attempt(() => database.RunAsync(tenant, service => service.UpdateWarrantyAsync(warranty.Id, warrantyRequest with { Provider = "Second correction" }, Ct))));
        warrantyResults.Count(x => x is null).ShouldBe(1);
        warrantyResults.Single(x => x is not null)!.MessageKey.ShouldBe("Fleet.StaleRevision");
        (await database.RunAsync(tenant, service => service.GetWarrantyAsync(warranty.Id, Ct))).Revision.ShouldBe(2);
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Finance_foreign_keys_reject_cross_tenant_vehicle_and_part_references_in_postgresql()
    {
        string first = Tenant(), second = Tenant();
        var vehicle = await database.RunAsync(first, service => service.CreateVehicleAsync(Vehicle(), Ct));
        var part = await database.RunAsync(first, service => service.CreatePartAsync(new("FOREIGN-PART", "Foreign part"), Ct));
        await using (var session = database.Open(second))
        {
            session.Db.Expenses.Add(new FleetExpense
            {
                TenantId = second, VehicleId = vehicle.Id, Category = "insurance", IncurredOn = Today,
                Amount = 1, Currency = "OMR", Revision = 1, CreatedOnUtc = Now
            });
            await Should.ThrowAsync<DbUpdateException>(() => session.Db.SaveChangesAsync(Ct));
        }
        await using (var session = database.Open(second))
        {
            session.Db.Warranties.Add(new FleetWarranty
            {
                TenantId = second, Scope = "vehicle", VehicleId = vehicle.Id, Provider = "Provider", Title = "Foreign vehicle",
                StartsOn = Today, ExpiresOn = Today.AddDays(1), Revision = 1, CreatedOnUtc = Now
            });
            await Should.ThrowAsync<DbUpdateException>(() => session.Db.SaveChangesAsync(Ct));
        }
        await using (var session = database.Open(second))
        {
            session.Db.Warranties.Add(new FleetWarranty
            {
                TenantId = second, Scope = "part", PartId = part.Id, Provider = "Provider", Title = "Foreign part",
                StartsOn = Today, ExpiresOn = Today.AddDays(1), Revision = 1, CreatedOnUtc = Now
            });
            await Should.ThrowAsync<DbUpdateException>(() => session.Db.SaveChangesAsync(Ct));
        }
    }

    private static async Task<CustomException?> Attempt<T>(Func<Task<T>> action)
    {
        try { await action().ConfigureAwait(false); return null; }
        catch (CustomException exception) { return exception; }
    }
}
