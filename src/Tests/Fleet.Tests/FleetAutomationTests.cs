using System.Net;
using Finbuckle.MultiTenant;
using Finbuckle.MultiTenant.Abstractions;
using GhaylFleet.Framework.Core.Exceptions;
using GhaylFleet.Framework.Shared.Multitenancy;
using GhaylFleet.Modules.Fleet;
using GhaylFleet.Modules.Fleet.Contracts;
using GhaylFleet.Modules.Fleet.Data;
using GhaylFleet.Modules.Fleet.Domain;
using GhaylFleet.Modules.Fleet.Jobs;
using GhaylFleet.Modules.Fleet.Services;
using Hangfire;
using Hangfire.Common;
using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Shouldly;
using Xunit;

namespace Fleet.Tests;

[Collection("fleet-postgres")]
public sealed class FleetAutomationTests(FleetDatabaseFixture database)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private DateTimeOffset Now => database.Clock.GetUtcNow();
    private static string Tenant() => "automation-" + Guid.NewGuid().ToString("N");
    private static SaveFleetVehicleRequest Vehicle(string code = "CAR-1", Guid? unit = null) =>
        new(code, "REG-" + code, "Toyota", "Hilux", 2025, OdometerKm: 100, EngineHours: 50, UnitId: unit);

    [Fact]
    public async Task Recurrence_input_rejects_missing_negative_imprecise_and_unmatched_intervals()
    {
        await using var session = database.Open(Tenant());
        var request = new SaveFleetMaintenanceRuleRequest(Guid.NewGuid(), "Service");
        var missing = await Should.ThrowAsync<CustomException>(() => session.Service.CreateMaintenanceRuleAsync(request, Ct));
        missing.MessageKey.ShouldBe("Fleet.AutomationIntervalRequired");
        var days = await Should.ThrowAsync<CustomException>(() => session.Service.CreateMaintenanceRuleAsync(request with { IntervalDays = 0 }, Ct));
        days.MessageKey.ShouldBe("Fleet.AutomationDaysRange");
        await Should.ThrowAsync<CustomException>(() => session.Service.CreateMaintenanceRuleAsync(request with { IntervalKm = -1 }, Ct));
        var precision = await Should.ThrowAsync<CustomException>(() => session.Service.CreateMaintenanceRuleAsync(request with { IntervalEngineHours = 1.0001m }, Ct));
        precision.MessageKey.ShouldBe("Fleet.NumberPrecision");
        var mismatch = await Should.ThrowAsync<CustomException>(() => session.Service.CreateMaintenanceRuleAsync(request with { IntervalDays = 30, NextDueOdometerKm = 100 }, Ct));
        mismatch.MessageKey.ShouldBe("Fleet.AutomationThresholdMismatch");
    }

    [Fact]
    public async Task Host_module_registers_the_actual_maintenance_job_every_five_minutes()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Production" });
        builder.Services.AddApiVersioning();
        var jobs = Substitute.For<IRecurringJobManager>();
        builder.Services.AddSingleton(jobs);
        builder.Services.AddSingleton(_ => new GhaylFleet.Modules.Fleet.Services.FleetRouteDeployment(null, null));
        await using var app = builder.Build();
        new FleetModule().MapEndpoints(app);
        jobs.Received(1).AddOrUpdate(FleetMaintenanceAutomationJob.RecurringJobId,
            Arg.Is<Job>(job => job.Type == typeof(FleetMaintenanceAutomationJob) && job.Method.Name == nameof(FleetMaintenanceAutomationJob.RunAsync)),
            "*/5 * * * *", Arg.Is<RecurringJobOptions>(options => options.TimeZone == TimeZoneInfo.Utc));
    }

    [Theory(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    [InlineData("date")]
    [InlineData("odometer")]
    [InlineData("engine-hours")]
    public async Task Any_one_due_threshold_creates_one_nonblocking_order(string reason)
    {
        string tenant = Tenant();
        var vehicle = await database.RunAsync(tenant, service => service.CreateVehicleAsync(Vehicle(), Ct));
        var request = new SaveFleetMaintenanceRuleRequest(vehicle.Id, "Routine service", 30, 500, 100,
            reason == "date" ? new DateOnly(2026, 12, 5) : new DateOnly(2027, 1, 1),
            reason == "odometer" ? 100 : 600, reason == "engine-hours" ? 50 : 150);
        var rule = await database.RunAsync(tenant, service => service.CreateMaintenanceRuleAsync(request, Ct));
        rule.DueReasons.ShouldBe([reason]);
        // List/detail are observations; only the command or registered job performs a scan.
        (await database.RunAsync(tenant, service => service.ListMaintenanceRulesAsync(new(Status: "due"), Ct))).TotalCount.ShouldBe(1);
        (await database.RunAsync(tenant, service => service.ListWorkOrdersAsync(new(), Ct))).TotalCount.ShouldBe(0);
        var run = await database.RunAsync(tenant, service => service.RunMaintenanceRulesAsync(new(), Ct));
        run.CreatedCount.ShouldBe(1);
        var order = (await database.RunAsync(tenant, service => service.ListWorkOrdersAsync(new(), Ct))).Items.Single();
        order.Id.ShouldBe(run.WorkOrderIds.Single());
        order.BlocksOperation.ShouldBeFalse();
        order.Title.ShouldBe("Routine service");
        (await database.RunAsync(tenant, service => service.GetVehicleAsync(vehicle.Id, Ct))).TechnicalStatus.ShouldBe("ready");
        var after = await database.RunAsync(tenant, service => service.GetMaintenanceRuleAsync(rule.Id, Ct));
        after.ActiveWorkOrderId.ShouldBe(order.Id);
        after.ActiveWorkOrderReference.ShouldBe(order.Reference);
        after.GeneratedCount.ShouldBe(1);
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Initial_defaults_and_date_scans_follow_the_workspace_local_day()
    {
        string tenant = Tenant();
        await database.RunAsync(tenant, service => service.SaveSettingsAsync(new("personal", "OMR", "Pacific/Pago_Pago", "km", "litre", false, false, 30, "Personal", 0), Ct));
        var vehicle = await database.RunAsync(tenant, service => service.CreateVehicleAsync(Vehicle(), Ct));
        var defaults = await database.RunAsync(tenant, service => service.CreateMaintenanceRuleAsync(new(vehicle.Id, "Defaults", 10, 500, 100), Ct));
        defaults.NextDueDate.ShouldBe(new DateOnly(2026, 12, 14));
        defaults.NextDueOdometerKm.ShouldBe(600);
        defaults.NextDueEngineHours.ShouldBe(150);
        var nextDay = await database.RunAsync(tenant, service => service.CreateMaintenanceRuleAsync(new(vehicle.Id, "Tomorrow locally", 30, NextDueDate: new DateOnly(2026, 12, 5)), Ct));
        nextDay.DueReasons.ShouldBeEmpty();
        (await database.RunAsync(tenant, service => service.RunMaintenanceRulesAsync(new(), Ct))).CreatedCount.ShouldBe(0);
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Concurrent_manual_and_background_scans_and_retries_create_one_cycle()
    {
        string tenant = Tenant();
        var vehicle = await database.RunAsync(tenant, service => service.CreateVehicleAsync(Vehicle(), Ct));
        var rule = await database.RunAsync(tenant, service => service.CreateMaintenanceRuleAsync(new(vehicle.Id, "Oil", IntervalKm: 500, NextDueOdometerKm: 100), Ct));
        await using var worker = database.Open(tenant);
        var runs = await Task.WhenAll(
            database.RunAsync(tenant, service => service.RunMaintenanceRulesAsync(new(), Ct)),
            new FleetAutomationRunner(worker.Db, database.Clock).RunAsync(tenant, Ct),
            database.RunAsync(tenant, service => service.RunMaintenanceRulesAsync(new(), Ct)));
        runs.Sum(x => x.CreatedCount).ShouldBe(1);
        runs.Sum(x => x.SkippedActiveCount).ShouldBe(2);
        (await database.RunAsync(tenant, service => service.RunMaintenanceRulesAsync(new(), Ct))).CreatedCount.ShouldBe(0);
        await using var read = database.Open(tenant);
        (await read.Db.MaintenanceOccurrences.CountAsync(Ct)).ShouldBe(1);
        (await read.Db.WorkOrders.CountAsync(Ct)).ShouldBe(1);
        (await read.Db.Activity.CountAsync(x => x.EntityId == rule.Id && x.Action == "triggered", Ct)).ShouldBe(1);
        var occurrence = await read.Db.MaintenanceOccurrences.SingleAsync(Ct);
        // The database also rejects a second open occurrence, independently of the application lock.
        var alternate = await database.RunAsync(tenant, service => service.CreateWorkOrderAsync(new(vehicle.Id, "Independent", BlocksOperation: false), Ct));
        read.Db.MaintenanceOccurrences.Add(new FleetMaintenanceOccurrence
        {
            TenantId = tenant, VehicleId = vehicle.Id, RuleId = rule.Id, WorkOrderId = alternate.Id,
            Sequence = occurrence.Sequence + 1, Revision = 1, CreatedOnUtc = Now
        });
        await Should.ThrowAsync<DbUpdateException>(() => read.Db.SaveChangesAsync(Ct));
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Completion_advances_all_thresholds_from_actual_readings_and_completion_day_atomically()
    {
        string tenant = Tenant();
        var vehicle = await database.RunAsync(tenant, service => service.CreateVehicleAsync(Vehicle(), Ct));
        var rule = await database.RunAsync(tenant, service => service.CreateMaintenanceRuleAsync(new(vehicle.Id, "Full service", 30, 500, 100,
            new DateOnly(2026, 10, 1), 100, 50, BlocksOperation: true), Ct));
        await database.RunAsync(tenant, service => service.RunMaintenanceRulesAsync(new(), Ct));
        var order = (await database.RunAsync(tenant, service => service.ListWorkOrdersAsync(new(), Ct))).Items.Single();
        var missing = await Should.ThrowAsync<CustomException>(() => database.RunAsync(tenant,
            service => service.CompleteWorkOrderAsync(order.Id, new(order.Revision, 20, 150, true), Ct)));
        missing.MessageKey.ShouldBe("Fleet.AutomationHoursRequired");
        var decreasing = await Should.ThrowAsync<CustomException>(() => database.RunAsync(tenant,
            service => service.CompleteWorkOrderAsync(order.Id, new(order.Revision, 20, 150, true, EngineHours: 49), Ct)));
        decreasing.MessageKey.ShouldBe("Fleet.EngineHoursDecrease");
        var unchanged = await database.RunAsync(tenant, service => service.GetVehicleAsync(vehicle.Id, Ct));
        unchanged.OdometerKm.ShouldBe(100);
        unchanged.EngineHours.ShouldBe(50);
        unchanged.TechnicalStatus.ShouldBe("maintenance");
        (await database.RunAsync(tenant, service => service.ListWorkOrdersAsync(new(), Ct))).Items.Single().Status.ShouldBe("open");

        await database.RunAsync(tenant, service => service.CompleteWorkOrderAsync(order.Id, new(order.Revision, 20, 150, true, EngineHours: 80), Ct));
        var after = await database.RunAsync(tenant, service => service.GetMaintenanceRuleAsync(rule.Id, Ct));
        after.NextDueDate.ShouldBe(new DateOnly(2027, 1, 4));
        after.NextDueOdometerKm.ShouldBe(650);
        after.NextDueEngineHours.ShouldBe(180);
        after.LastCompletedOnUtc.ShouldBe(Now);
        after.LastCompletedOdometerKm.ShouldBe(150);
        after.LastCompletedEngineHours.ShouldBe(80);
        after.ActiveWorkOrderId.ShouldBeNull();
        after.DueReasons.ShouldBeEmpty();
        (await database.RunAsync(tenant, service => service.RunMaintenanceRulesAsync(new(), Ct))).CreatedCount.ShouldBe(0);
        await using var read = database.Open(tenant);
        var occurrence = await read.Db.MaintenanceOccurrences.SingleAsync(Ct);
        occurrence.Outcome.ShouldBe("completed");
        occurrence.CompletedOdometerKm.ShouldBe(150);
        occurrence.CompletedEngineHours.ShouldBe(80);
        (await database.RunAsync(tenant, service => service.GetVehicleAsync(vehicle.Id, Ct))).TechnicalStatus.ShouldBe("ready");
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Pause_stops_new_orders_and_completion_does_not_resume_a_paused_rule()
    {
        string tenant = Tenant();
        var vehicle = await database.RunAsync(tenant, service => service.CreateVehicleAsync(Vehicle(), Ct));
        var rule = await database.RunAsync(tenant, service => service.CreateMaintenanceRuleAsync(new(vehicle.Id, "Paused", IntervalKm: 500, NextDueOdometerKm: 100, Enabled: false), Ct));
        (await database.RunAsync(tenant, service => service.RunMaintenanceRulesAsync(new(), Ct))).CreatedCount.ShouldBe(0);
        rule = await database.RunAsync(tenant, service => service.ResumeMaintenanceRuleAsync(rule.Id, new(rule.Revision), Ct));
        await database.RunAsync(tenant, service => service.RunMaintenanceRulesAsync(new(), Ct));
        rule = await database.RunAsync(tenant, service => service.GetMaintenanceRuleAsync(rule.Id, Ct));
        rule = await database.RunAsync(tenant, service => service.PauseMaintenanceRuleAsync(rule.Id, new(rule.Revision), Ct));
        rule.ActiveWorkOrderId.ShouldNotBeNull();
        var order = (await database.RunAsync(tenant, service => service.ListWorkOrdersAsync(new(), Ct))).Items.Single();
        await database.RunAsync(tenant, service => service.CreateMaintenanceRuleAsync(new(vehicle.Id, "Unrelated rule", IntervalDays: 30), Ct));
        var linked = await database.RunAsync(tenant, service => service.ListMaintenanceRulesAsync(new(PageSize: 1), order.Id, Ct));
        linked.TotalCount.ShouldBe(1);
        linked.Items.Single().Id.ShouldBe(rule.Id);
        linked.Items.Single().Enabled.ShouldBeFalse();
        await database.RunAsync(tenant, service => service.CompleteWorkOrderAsync(order.Id, new(order.Revision, 10, 120, true), Ct));
        rule = await database.RunAsync(tenant, service => service.GetMaintenanceRuleAsync(rule.Id, Ct));
        rule.Enabled.ShouldBeFalse();
        rule.NextDueOdometerKm.ShouldBe(620);
        (await database.RunAsync(tenant, service => service.ListMaintenanceRulesAsync(new(Status: "paused"), Ct))).TotalCount.ShouldBe(1);
        await Should.ThrowAsync<CustomException>(() => database.RunAsync(tenant, service => service.ResumeMaintenanceRuleAsync(rule.Id, new(rule.Revision - 1), Ct)));
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Cancellation_preserves_the_due_threshold_and_recreates_one_order_on_the_next_scan()
    {
        string tenant = Tenant();
        var vehicle = await database.RunAsync(tenant, service => service.CreateVehicleAsync(Vehicle(), Ct));
        var rule = await database.RunAsync(tenant, service => service.CreateMaintenanceRuleAsync(new(vehicle.Id, "Service", IntervalKm: 500, NextDueOdometerKm: 100), Ct));
        await database.RunAsync(tenant, service => service.RunMaintenanceRulesAsync(new(), Ct));
        var order = (await database.RunAsync(tenant, service => service.ListWorkOrdersAsync(new(), Ct))).Items.Single();
        await database.RunAsync(tenant, service => service.CancelWorkOrderAsync(order.Id, new(order.Revision, "Reschedule workshop"), Ct));
        var next = await database.RunAsync(tenant, service => service.RunMaintenanceRulesAsync(new(), Ct));
        next.CreatedCount.ShouldBe(1);
        next.WorkOrderIds.Single().ShouldNotBe(order.Id);
        (await database.RunAsync(tenant, service => service.RunMaintenanceRulesAsync(new(), Ct))).CreatedCount.ShouldBe(0);
        rule = await database.RunAsync(tenant, service => service.GetMaintenanceRuleAsync(rule.Id, Ct));
        rule.GeneratedCount.ShouldBe(2);
        rule.NextDueOdometerKm.ShouldBe(100);
        rule.LastCompletedOnUtc.ShouldBeNull();
        await using var read = database.Open(tenant);
        (await read.Db.MaintenanceOccurrences.CountAsync(Ct)).ShouldBe(2);
        (await read.Db.MaintenanceOccurrences.CountAsync(x => x.ClosedOnUtc == null, Ct)).ShouldBe(1);
        (await read.Db.MaintenanceOccurrences.SingleAsync(x => x.WorkOrderId == order.Id, Ct)).Outcome.ShouldBe("cancelled");
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Manual_automation_enforces_permissions_vehicle_scope_and_tenant_boundaries()
    {
        string tenant = Tenant(), otherTenant = Tenant();
        Guid unitA = Guid.NewGuid(), unitB = Guid.NewGuid();
        var a = await database.RunAsync(tenant, service => service.CreateVehicleAsync(Vehicle("A", unitA), Ct));
        var b = await database.RunAsync(tenant, service => service.CreateVehicleAsync(Vehicle("B", unitB), Ct));
        var shared = await database.RunAsync(tenant, service => service.CreateVehicleAsync(Vehicle("SHARED"), Ct));
        foreach (var vehicle in new[] { a, b, shared })
            await database.RunAsync(tenant, service => service.CreateMaintenanceRuleAsync(new(vehicle.Id, vehicle.Code, IntervalKm: 500, NextDueOdometerKm: 100), Ct));
        var hidden = (await database.RunAsync(tenant, service => service.ListMaintenanceRulesAsync(new(VehicleId: b.Id), Ct))).Items.Single();
        await Should.ThrowAsync<ForbiddenException>(() => database.RunAsync(tenant, service => service.RunMaintenanceRulesAsync(new(), Ct), permissions: [FleetPermissions.View]));
        await Should.ThrowAsync<CustomException>(() => database.RunAsync(tenant, service => service.CreateMaintenanceRuleAsync(new(b.Id, "Denied", IntervalDays: 30), Ct), [unitA]));
        var scoped = await database.RunAsync(tenant, service => service.RunMaintenanceRulesAsync(new(), Ct), [unitA], [FleetPermissions.Maintain]);
        scoped.CreatedCount.ShouldBe(2);
        scoped.EvaluatedCount.ShouldBe(2);
        var lookupQuery = new FleetListQuery(PageSize: 1, Permission: FleetPermissions.Maintain);
        await Should.ThrowAsync<ForbiddenException>(() => database.RunAsync(tenant,
            service => service.ListMaintenanceRulesAsync(lookupQuery, Ct), [unitA], [FleetPermissions.View]));
        await Should.ThrowAsync<ForbiddenException>(() => database.RunAsync(tenant,
            service => service.ListMaintenanceRulesAsync(lookupQuery, Ct), [unitA], [FleetPermissions.Maintain]));
        var lookup = await database.RunAsync(tenant,
            service => service.ListMaintenanceRulesAsync(lookupQuery, scoped.WorkOrderIds[0], Ct), [unitA], [FleetPermissions.View, FleetPermissions.Maintain]);
        lookup.TotalCount.ShouldBe(1);
        lookup.Items.Single().ActiveWorkOrderId.ShouldBe(scoped.WorkOrderIds[0]);
        (await database.RunAsync(tenant, service => service.ListWorkOrdersAsync(new(VehicleId: b.Id), Ct))).TotalCount.ShouldBe(0);
        await Should.ThrowAsync<CustomException>(() => database.RunAsync(tenant, service => service.RunMaintenanceRulesAsync(new(b.Id), Ct), [unitA]));
        var crossTenant = await Should.ThrowAsync<CustomException>(() => database.RunAsync(otherTenant, service => service.GetMaintenanceRuleAsync(hidden.Id, Ct)));
        crossTenant.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await database.RunAsync(otherTenant, service => service.ListMaintenanceRulesAsync(new(), Ct))).TotalCount.ShouldBe(0);
        var foreignVehicle = await database.RunAsync(otherTenant, service => service.CreateVehicleAsync(Vehicle(), Ct));
        var foreignOrder = await database.RunAsync(otherTenant, service => service.CreateWorkOrderAsync(new(foreignVehicle.Id, "Foreign tenant order", BlocksOperation: false), Ct));
        await using var worker = database.Open(tenant);
        await Should.ThrowAsync<InvalidOperationException>(() => new FleetAutomationRunner(worker.Db, database.Clock).RunAsync(otherTenant, Ct));
        worker.Db.MaintenanceOccurrences.Add(new FleetMaintenanceOccurrence
        {
            TenantId = tenant, RuleId = hidden.Id, VehicleId = b.Id,
            WorkOrderId = foreignOrder.Id, Sequence = 1, Revision = 1, CreatedOnUtc = Now
        });
        await Should.ThrowAsync<DbUpdateException>(() => worker.Db.SaveChangesAsync(Ct));
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Ordinary_work_orders_keep_optional_hours_compatible_and_reject_decreasing_readings()
    {
        string tenant = Tenant();
        var vehicle = await database.RunAsync(tenant, service => service.CreateVehicleAsync(Vehicle(), Ct));
        var legacy = await database.RunAsync(tenant, service => service.CreateWorkOrderAsync(new(vehicle.Id, "Legacy request", BlocksOperation: false), Ct));
        await database.RunAsync(tenant, service => service.CompleteWorkOrderAsync(legacy.Id, new(legacy.Revision, 5, 100, true), Ct));
        (await database.RunAsync(tenant, service => service.GetVehicleAsync(vehicle.Id, Ct))).EngineHours.ShouldBe(50);
        var withHours = await database.RunAsync(tenant, service => service.CreateWorkOrderAsync(new(vehicle.Id, "Engine reading", BlocksOperation: false), Ct));
        var failure = await Should.ThrowAsync<CustomException>(() => database.RunAsync(tenant,
            service => service.CompleteWorkOrderAsync(withHours.Id, new(withHours.Revision, 5, 100, true, EngineHours: 49), Ct)));
        failure.MessageKey.ShouldBe("Fleet.EngineHoursDecrease");
        await database.RunAsync(tenant, service => service.CompleteWorkOrderAsync(withHours.Id, new(withHours.Revision, 5, 100, true, EngineHours: 60), Ct));
        (await database.RunAsync(tenant, service => service.GetVehicleAsync(vehicle.Id, Ct))).EngineHours.ShouldBe(60);
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Editing_preserves_current_thresholds_and_rule_vehicle_cannot_change()
    {
        string tenant = Tenant();
        var vehicle = await database.RunAsync(tenant, service => service.CreateVehicleAsync(Vehicle(), Ct));
        var another = await database.RunAsync(tenant, service => service.CreateVehicleAsync(Vehicle("OTHER"), Ct));
        var request = new SaveFleetMaintenanceRuleRequest(vehicle.Id, "Oil", IntervalKm: 500, NextDueOdometerKm: 400);
        var rule = await database.RunAsync(tenant, service => service.CreateMaintenanceRuleAsync(request, Ct));
        rule = await database.RunAsync(tenant, service => service.UpdateMaintenanceRuleAsync(rule.Id, request with { Name = "Engine oil", NextDueOdometerKm = null, Revision = rule.Revision }, Ct));
        rule.NextDueOdometerKm.ShouldBe(400);
        var failure = await Should.ThrowAsync<CustomException>(() => database.RunAsync(tenant,
            service => service.UpdateMaintenanceRuleAsync(rule.Id, request with { VehicleId = another.Id, Revision = rule.Revision }, Ct)));
        failure.MessageKey.ShouldBe("Fleet.AutomationVehicleLocked");
        rule = await database.RunAsync(tenant, service => service.UpdateMaintenanceRuleAsync(rule.Id,
            request with { IntervalKm = 750, NextDueOdometerKm = null, Revision = rule.Revision }, Ct));
        rule.NextDueOdometerKm.ShouldBe(850);
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Retired_vehicles_are_skipped_without_creating_maintenance_or_changing_condition()
    {
        string tenant = Tenant();
        var vehicle = await database.RunAsync(tenant, service => service.CreateVehicleAsync(Vehicle(), Ct));
        await database.RunAsync(tenant, service => service.CreateMaintenanceRuleAsync(new(vehicle.Id, "Due", IntervalKm: 500, NextDueOdometerKm: 100), Ct));
        vehicle = await database.RunAsync(tenant, service => service.UpdateVehicleAsync(vehicle.Id, Vehicle() with { TechnicalStatus = "retired", Revision = vehicle.Revision }, Ct));
        var run = await database.RunAsync(tenant, service => service.RunMaintenanceRulesAsync(new(), Ct));
        run.CreatedCount.ShouldBe(0);
        run.SkippedRetiredCount.ShouldBe(1);
        (await database.RunAsync(tenant, service => service.GetVehicleAsync(vehicle.Id, Ct))).TechnicalStatus.ShouldBe("retired");
        var failure = await Should.ThrowAsync<CustomException>(() => database.RunAsync(tenant, service => service.CreateMaintenanceRuleAsync(new(vehicle.Id, "New", IntervalDays: 30), Ct)));
        failure.MessageKey.ShouldBe("Fleet.AutomationRetiredVehicle");
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Registered_job_executes_for_active_tenants_without_auth_principal_and_skips_expired_or_inactive_tenants()
    {
        var tenants = new[]
        {
            new AppTenantInfo(Tenant(), "Active one") { IsActive = true, ValidUpto = Now.UtcDateTime.AddDays(1) },
            new AppTenantInfo(Tenant(), "Active two") { IsActive = true, ValidUpto = Now.UtcDateTime.AddDays(1) },
            new AppTenantInfo(Tenant(), "Inactive") { IsActive = false, ValidUpto = Now.UtcDateTime.AddDays(1) },
            new AppTenantInfo(Tenant(), "Expired") { IsActive = true, ValidUpto = Now.UtcDateTime.AddDays(-1) }
        };
        foreach (var tenant in tenants)
        {
            var vehicle = await database.RunAsync(tenant.Id, service => service.CreateVehicleAsync(Vehicle(), Ct));
            await database.RunAsync(tenant.Id, service => service.CreateMaintenanceRuleAsync(new(vehicle.Id, "Background", IntervalKm: 500, NextDueOdometerKm: 100), Ct));
        }
        var store = Substitute.For<IMultiTenantStore<AppTenantInfo>>();
        store.GetAllAsync().Returns(tenants);
        var services = new ServiceCollection();
        services.AddSingleton(store);
        services.AddSingleton<TimeProvider>(database.Clock);
        services.AddScoped(_ => new JobTenantAccessor());
        services.AddScoped<IMultiTenantContextSetter>(provider => provider.GetRequiredService<JobTenantAccessor>());
        services.AddScoped<IMultiTenantContextAccessor<AppTenantInfo>>(provider => provider.GetRequiredService<JobTenantAccessor>());
        services.AddScoped(provider => database.Open(provider.GetRequiredService<JobTenantAccessor>().MultiTenantContext.TenantInfo!.Id));
        services.AddScoped(provider => new FleetAutomationRunner(provider.GetRequiredService<FleetTestSession>().Db, database.Clock));
        services.AddTransient<FleetMaintenanceAutomationJob>();
        await using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        var job = provider.GetRequiredService<FleetMaintenanceAutomationJob>();
        await job.RunAsync(Ct);
        await job.RunAsync(Ct);
        foreach (var tenant in tenants)
        {
            bool active = tenant.IsActive && tenant.ValidUpto > Now.UtcDateTime;
            await using var read = database.Open(tenant.Id);
            (await read.Db.WorkOrders.CountAsync(Ct)).ShouldBe(active ? 1 : 0);
            if (active)
            {
                (await read.Db.WorkOrders.SingleAsync(Ct)).CreatedBy.ShouldBe("fleet-automation");
                (await read.Db.MaintenanceOccurrences.SingleAsync(Ct)).TenantId.ShouldBe(tenant.Id);
            }
        }
    }

#pragma warning disable S2376 // Finbuckle's IMultiTenantContextSetter is a set-only contract.
    private sealed class JobTenantAccessor : IMultiTenantContextAccessor<AppTenantInfo>, IMultiTenantContextSetter
    {
        private IMultiTenantContext<AppTenantInfo> _context = new MultiTenantContext<AppTenantInfo>(new AppTenantInfo());
        public IMultiTenantContext<AppTenantInfo> MultiTenantContext => _context;
        IMultiTenantContext IMultiTenantContextAccessor.MultiTenantContext => _context;
        IMultiTenantContext IMultiTenantContextSetter.MultiTenantContext
        {
            set => _context = (IMultiTenantContext<AppTenantInfo>)value;
        }
    }
#pragma warning restore S2376
}
