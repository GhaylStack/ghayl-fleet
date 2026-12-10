using System.Net;
using GhaylFleet.Framework.Core.Exceptions;
using GhaylFleet.Modules.Fleet.Contracts;
using GhaylFleet.Modules.Fleet.Domain;
using GhaylFleet.Modules.Fleet.Services;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using Xunit;

namespace Fleet.Tests;

[Collection("fleet-postgres")]
public sealed class FleetMaintenanceRuleTemplateTests(FleetDatabaseFixture database)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private static string Tenant() => "rule-templates-" + Guid.NewGuid().ToString("N");
    private static SaveFleetVehicleRequest Vehicle(Guid? unitId = null, decimal odometer = 100) =>
        new("CAR-1", "REG-CAR-1", "Toyota", "Hilux", 2025, OdometerKm: odometer, EngineHours: 50, UnitId: unitId);

    [Fact]
    public async Task Manual_rule_filter_translates_to_a_correlated_tenant_query()
    {
        await using var session = database.Open(Tenant());
        var owner = Guid.NewGuid();
        var owned = session.Db.Vehicles.Where(x => x.UnitId == owner);
        var engine = new FleetAutomationEngine(session.Db, database.Clock);
        string sql = engine.ManualRules(owned).ToQueryString();
        sql.ShouldContain("MaintenanceRuleTemplateDecisions");
        sql.ShouldContain("NOT EXISTS");
        sql.ShouldContain("VehicleId");
        sql.ShouldContain("TenantId");
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Temporary_maintainer_can_run_plain_rules_only_and_cannot_pause_or_resume_template_rules()
    {
        string tenant = Tenant();
        var owner = Guid.NewGuid();
        var borrower = Guid.NewGuid();
        var vehicle = await database.RunAsync(tenant, s => s.CreateVehicleAsync(Vehicle(owner), Ct));
        var template = await database.RunAsync(tenant, s => s.CreateServiceTemplateAsync(
            new(owner, new("Owner service", IntervalKm: 500)), Ct));
        var bound = await database.RunAsync(tenant, s => s.CreateMaintenanceRuleFromTemplateAsync(
            new(vehicle.Id, new(template.Id, 1, "follow"), new(NextDueOdometerKm: 100)), Ct));
        var plain = await database.RunAsync(tenant, s => s.CreateMaintenanceRuleAsync(
            new(vehicle.Id, "Plain service", IntervalKm: 500, NextDueOdometerKm: 100), Ct));
        var now = database.Clock.GetUtcNow();
        await database.RunAsync(tenant, s => s.CreateAssignmentAsync(
            new(vehicle.Id, borrower, now.AddHours(-1), now.AddHours(1)), Ct));

        await using var temporary = database.Open(tenant, units: [borrower]);
        var denied = await Should.ThrowAsync<CustomException>(() =>
            temporary.Service.PauseMaintenanceRuleAsync(bound.Id, new(bound.Revision), Ct));
        denied.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        var stale = await Should.ThrowAsync<CustomException>(() =>
            temporary.Service.UpdateMaintenanceRuleAsync(bound.Id,
                new(vehicle.Id, bound.Name, IntervalKm: 500, Revision: bound.Revision + 1), Ct));
        stale.StatusCode.ShouldBe(HttpStatusCode.NotFound);

        var paused = await database.RunAsync(tenant, s =>
            s.PauseMaintenanceRuleAsync(bound.Id, new(bound.Revision), Ct), [owner]);
        paused.Enabled.ShouldBeFalse();
        var resume = await Should.ThrowAsync<CustomException>(() =>
            temporary.Service.ResumeMaintenanceRuleAsync(bound.Id, new(paused.Revision), Ct));
        resume.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        var resumed = await database.RunAsync(tenant, s =>
            s.ResumeMaintenanceRuleAsync(bound.Id, new(paused.Revision), Ct), [owner]);
        resumed.Enabled.ShouldBeTrue();

        var plainPaused = await temporary.Service.PauseMaintenanceRuleAsync(plain.Id, new(plain.Revision), Ct);
        await temporary.Service.ResumeMaintenanceRuleAsync(plain.Id, new(plainPaused.Revision), Ct);
        var manual = await temporary.Service.RunMaintenanceRulesAsync(new(vehicle.Id), Ct);
        manual.EvaluatedCount.ShouldBe(1);
        manual.CreatedCount.ShouldBe(1);
        await using var verify = database.Open(tenant, units: [owner]);
        var unchanged = await verify.Service.GetMaintenanceRuleAsync(bound.Id, Ct);
        unchanged.Revision.ShouldBe(resumed.Revision);
        unchanged.ActiveWorkOrderId.ShouldBeNull();
        (await verify.Service.GetMaintenanceRuleAsync(plain.Id, Ct)).ActiveWorkOrderId.ShouldBe(manual.WorkOrderIds.Single());
        (await verify.Db.Activity.CountAsync(x => x.EntityId == bound.Id &&
            (x.Action == "paused" || x.Action == "resumed"), Ct)).ShouldBe(2);
        var batch = await database.RunAsync(tenant, s => s.RunMaintenanceRulesAsync(new(), Ct), [borrower]);
        batch.EvaluatedCount.ShouldBe(1);
        batch.CreatedCount.ShouldBe(0);
        (await verify.Service.RunMaintenanceRulesAsync(new(vehicle.Id), Ct)).CreatedCount.ShouldBe(1);
    }

    [Fact]
    public async Task Creation_requires_an_explicit_mode_and_positive_version_before_writing()
    {
        await using var session = database.Open(Tenant());
        var request = new CreateFleetMaintenanceRuleFromTemplateRequest(Guid.NewGuid(), new(Guid.NewGuid(), 0, "copy"));
        var noVersion = await Should.ThrowAsync<CustomException>(() => session.Service.CreateMaintenanceRuleFromTemplateAsync(request, Ct));
        noVersion.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var noMode = await Should.ThrowAsync<CustomException>(() => session.Service.CreateMaintenanceRuleFromTemplateAsync(
            request with { Selection = request.Selection with { Version = 1, Mode = "latest" } }, Ct));
        noMode.MessageKey.ShouldBe("Fleet.ChoiceInvalid");
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Copy_chooses_the_exact_published_version_and_remains_independent()
    {
        string tenant = Tenant();
        var vehicle = await database.RunAsync(tenant, service => service.CreateVehicleAsync(Vehicle(), Ct));
        var template = await database.RunAsync(tenant, service => service.CreateServiceTemplateAsync(
            new(null, new("Service A", IntervalKm: 250)), Ct));
        await database.RunAsync(tenant, service => service.PublishServiceTemplateVersionAsync(template.Id,
            new(template.Revision, new("Service B", IntervalKm: 500)), Ct));
        var rule = await database.RunAsync(tenant, service => service.CreateMaintenanceRuleFromTemplateAsync(
            new(vehicle.Id, new(template.Id, 1, "copy")), Ct));
        rule.Name.ShouldBe("Service A");
        rule.IntervalKm.ShouldBe(250);
        var edited = await database.RunAsync(tenant, service => service.UpdateMaintenanceRuleAsync(rule.Id,
            new(vehicle.Id, "Local service", IntervalKm: 300, Revision: rule.Revision), Ct));
        edited.Name.ShouldBe("Local service");
        edited.IntervalKm.ShouldBe(300);
        var binding = await database.RunAsync(tenant, service => service.GetMaintenanceRuleTemplateBindingAsync(rule.Id, Ct));
        binding.ShouldBe(new("copy", template.Id, 1));
        await using var read = database.Open(tenant);
        (await read.Db.Set<FleetMaintenanceRuleTemplateDecision>().CountAsync(x => x.RuleId == rule.Id, Ct)).ShouldBe(1);
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Following_a_revision_waits_for_an_open_order_and_preserves_completed_history()
    {
        string tenant = Tenant();
        var vehicle = await database.RunAsync(tenant, service => service.CreateVehicleAsync(Vehicle(), Ct));
        var template = await database.RunAsync(tenant, service => service.CreateServiceTemplateAsync(
            new(null, new("Routine v1", IntervalDays: 30, IntervalKm: 500)), Ct));
        var rule = await database.RunAsync(tenant, service => service.CreateMaintenanceRuleFromTemplateAsync(
            new(vehicle.Id, new(template.Id, 1, "follow"), new(NextDueOdometerKm: 100)), Ct));
        var edited = await Should.ThrowAsync<CustomException>(() => database.RunAsync(tenant,
            service => service.UpdateMaintenanceRuleAsync(rule.Id,
                new(vehicle.Id, "Bypass", 30, 501, Revision: rule.Revision), Ct)));
        edited.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var v2 = await database.RunAsync(tenant, service => service.PublishServiceTemplateVersionAsync(template.Id,
            new(template.Revision, new("Routine v2", 10, 100, Priority: "high", BlocksOperation: true)), Ct));
        var stillPinned = await database.RunAsync(tenant, service => service.GetMaintenanceRuleAsync(rule.Id, Ct));
        stillPinned.Name.ShouldBe("Routine v1");
        stillPinned.Revision.ShouldBe(rule.Revision);

        var run = await database.RunAsync(tenant, service => service.RunMaintenanceRulesAsync(new(vehicle.Id), Ct));
        run.CreatedCount.ShouldBe(1);
        var order = (await database.RunAsync(tenant,
            service => service.ListWorkOrdersAsync(new(VehicleId: vehicle.Id), Ct))).Items.Single();
        order.Title.ShouldBe("Routine v1");
        order.BlocksOperation.ShouldBeFalse();
        var active = await database.RunAsync(tenant, service => service.GetMaintenanceRuleAsync(rule.Id, Ct));
        var openOrder = await Should.ThrowAsync<CustomException>(() => database.RunAsync(tenant, service =>
            service.AdvanceMaintenanceRuleTemplateAsync(rule.Id, new(active.Revision, template.Id, 1, v2.Revision), Ct)));
        openOrder.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var completed = await database.RunAsync(tenant, service => service.CompleteWorkOrderAsync(
            order.Id, new(order.Revision, 20, 150, true), Ct));
        var measured = await database.RunAsync(tenant, service => service.GetVehicleAsync(vehicle.Id, Ct));
        await database.RunAsync(tenant, service => service.UpdateVehicleAsync(vehicle.Id,
            Vehicle(odometer: 175) with { Revision = measured.Revision }, Ct));
        var pending = await database.RunAsync(tenant, service => service.GetMaintenanceRuleAsync(rule.Id, Ct));
        var wrongPin = await Should.ThrowAsync<CustomException>(() => database.RunAsync(tenant, service =>
            service.AdvanceMaintenanceRuleTemplateAsync(rule.Id, new(pending.Revision, template.Id, 2, v2.Revision), Ct)));
        wrongPin.MessageKey.ShouldBe("Fleet.StaleRevision");

        var advanced = await database.RunAsync(tenant, service => service.AdvanceMaintenanceRuleTemplateAsync(
            rule.Id, new(pending.Revision, template.Id, 1, v2.Revision), Ct));
        advanced.Name.ShouldBe("Routine v2");
        advanced.Priority.ShouldBe("high");
        advanced.BlocksOperation.ShouldBeTrue();
        advanced.NextDueOdometerKm.ShouldBe(250);
        advanced.LastCompletedOdometerKm.ShouldBe(150);
        advanced.GeneratedCount.ShouldBe(1);
        (await database.RunAsync(tenant, service => service.ListWorkOrdersAsync(new(VehicleId: vehicle.Id), Ct)))
            .Items.Single().ShouldBe(completed);
        await using var read = database.Open(tenant);
        var history = await read.Db.Set<FleetMaintenanceRuleTemplateDecision>().Where(x => x.RuleId == rule.Id)
            .OrderBy(x => x.RuleRevision).ToArrayAsync(Ct);
        history.Select(x => x.Action).ShouldBe(["followed", "advanced"]);
        history.Select(x => x.AfterOccurrenceSequence).ShouldBe([0, 1]);
        history[0].TemplateVersionId.ShouldNotBe(history[1].TemplateVersionId);
        history.All(x => Guid.TryParse(x.CreatedBy, out _)).ShouldBeTrue();
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Concurrent_advances_append_once_and_require_a_forward_version_in_the_same_family()
    {
        string tenant = Tenant();
        var vehicle = await database.RunAsync(tenant, service => service.CreateVehicleAsync(Vehicle(), Ct));
        var template = await database.RunAsync(tenant, service => service.CreateServiceTemplateAsync(
            new(null, new("Service A", IntervalDays: 30)), Ct));
        await database.RunAsync(tenant, service => service.PublishServiceTemplateVersionAsync(template.Id,
            new(1, new("Service B", IntervalDays: 60)), Ct));
        var unrelated = await database.RunAsync(tenant, service => service.CreateServiceTemplateAsync(
            new(null, new("Other service", IntervalDays: 30)), Ct));
        var rule = await database.RunAsync(tenant, service => service.CreateMaintenanceRuleFromTemplateAsync(
            new(vehicle.Id, new(template.Id, 1, "follow")), Ct));
        await Should.ThrowAsync<CustomException>(() => database.RunAsync(tenant, service =>
            service.AdvanceMaintenanceRuleTemplateAsync(rule.Id, new(rule.Revision, unrelated.Id, 1, 1), Ct)));
        await Should.ThrowAsync<CustomException>(() => database.RunAsync(tenant, service =>
            service.AdvanceMaintenanceRuleTemplateAsync(rule.Id, new(rule.Revision, template.Id, 1, 1), Ct)));
        var outcomes = await Task.WhenAll(TryAdvanceAsync(), TryAdvanceAsync());
        outcomes.Count(x => x).ShouldBe(1);
        await using var read = database.Open(tenant);
        var decisions = read.Db.Set<FleetMaintenanceRuleTemplateDecision>().Where(x => x.RuleId == rule.Id);
        (await decisions.CountAsync(Ct)).ShouldBe(2);
        (await decisions.CountAsync(x => x.Action == "advanced", Ct)).ShouldBe(1);

        async Task<bool> TryAdvanceAsync()
        {
            try
            {
                await database.RunAsync(tenant, service => service.AdvanceMaintenanceRuleTemplateAsync(
                    rule.Id, new(rule.Revision, template.Id, 1, 2), Ct));
                return true;
            }
            catch (CustomException exception) when (exception.MessageKey == "Fleet.StaleRevision")
            {
                return false;
            }
        }
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Transfer_redacts_the_old_library_and_allows_the_current_owner_to_detach()
    {
        string tenant = Tenant();
        var owner = Guid.NewGuid();
        var recipient = Guid.NewGuid();
        var vehicle = await database.RunAsync(tenant, service => service.CreateVehicleAsync(Vehicle(owner), Ct));
        var template = await database.RunAsync(tenant, service => service.CreateServiceTemplateAsync(
            new(owner, new("Owner service", IntervalKm: 500)), Ct));
        await database.RunAsync(tenant, service => service.PublishServiceTemplateVersionAsync(template.Id,
            new(1, new("Owner service v2", IntervalKm: 600)), Ct));
        var rule = await database.RunAsync(tenant, service => service.CreateMaintenanceRuleFromTemplateAsync(
            new(vehicle.Id, new(template.Id, 1, "follow")), Ct), units: [owner]);
        var now = database.Clock.GetUtcNow();
        var assignment = await database.RunAsync(tenant, service => service.CreateAssignmentAsync(
            new(vehicle.Id, recipient, now.AddHours(-1), now.AddHours(1)), Ct));
        await using (var beneficiary = database.Open(tenant, units: [recipient]))
        {
            (await beneficiary.Service.GetMaintenanceRuleAsync(rule.Id, Ct)).Id.ShouldBe(rule.Id);
            var denied = await Should.ThrowAsync<CustomException>(() => beneficiary.Service.GetMaintenanceRuleTemplateBindingAsync(rule.Id, Ct));
            denied.StatusCode.ShouldBe(HttpStatusCode.NotFound);
            await Should.ThrowAsync<CustomException>(() => beneficiary.Service.DetachMaintenanceRuleTemplateAsync(rule.Id, new(rule.Revision), Ct));
            await Should.ThrowAsync<CustomException>(() => beneficiary.Service.UpdateMaintenanceRuleAsync(rule.Id,
                new(vehicle.Id, rule.Name, IntervalKm: 500, NextDueOdometerKm: 800, Revision: rule.Revision), Ct));
        }

        await database.RunAsync(tenant, service => service.ReturnAssignmentAsync(assignment.Id, new(assignment.Revision), Ct));
        var prior = await database.RunAsync(tenant, service => service.GetVehicleAsync(vehicle.Id, Ct));
        await database.RunAsync(tenant, service => service.UpdateVehicleAsync(vehicle.Id, Vehicle(recipient) with { Revision = prior.Revision }, Ct));
        var projected = await database.RunAsync(tenant, service => service.GetMaintenanceRuleTemplateBindingAsync(rule.Id, Ct), units: [recipient]);
        projected.ShouldBe(new("follow", null, null));
        var incompatible = await Should.ThrowAsync<CustomException>(() => database.RunAsync(tenant,
            service => service.AdvanceMaintenanceRuleTemplateAsync(rule.Id, new(rule.Revision, template.Id, 1, 2), Ct)));
        incompatible.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        var crossUnit = await Should.ThrowAsync<CustomException>(() => database.RunAsync(tenant, service =>
            service.CreateMaintenanceRuleFromTemplateAsync(new(vehicle.Id, new(template.Id, 1, "copy")), Ct)));
        crossUnit.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        await Should.ThrowAsync<CustomException>(() => database.RunAsync(tenant,
            service => service.GetMaintenanceRuleTemplateBindingAsync(rule.Id, Ct), units: [owner]));
        await Should.ThrowAsync<CustomException>(() => database.RunAsync(Tenant(),
            service => service.DetachMaintenanceRuleTemplateAsync(rule.Id, new(rule.Revision), Ct)));

        var detached = await database.RunAsync(tenant, service => service.DetachMaintenanceRuleTemplateAsync(
            rule.Id, new(rule.Revision), Ct), units: [recipient]);
        detached.Name.ShouldBe(rule.Name);
        detached.NextDueOdometerKm.ShouldBe(rule.NextDueOdometerKm);
        detached.UnitId.ShouldBe(recipient);
        var edited = await database.RunAsync(tenant, service => service.UpdateMaintenanceRuleAsync(rule.Id,
            new(vehicle.Id, "New owner service", IntervalKm: 450, Revision: detached.Revision), Ct), units: [recipient]);
        edited.Name.ShouldBe("New owner service");
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Existing_manual_rules_remain_editable_and_template_application_requires_the_rule_revision()
    {
        string tenant = Tenant();
        var vehicle = await database.RunAsync(tenant, service => service.CreateVehicleAsync(Vehicle(), Ct));
        var manual = await database.RunAsync(tenant, service => service.CreateMaintenanceRuleAsync(
            new(vehicle.Id, "Manual", IntervalKm: 500), Ct));
        var changed = await database.RunAsync(tenant, service => service.UpdateMaintenanceRuleAsync(manual.Id,
            new(vehicle.Id, "Manual revised", IntervalKm: 600, Revision: manual.Revision), Ct));
        changed.IntervalKm.ShouldBe(600);
        (await database.RunAsync(tenant, service => service.GetMaintenanceRuleTemplateBindingAsync(manual.Id, Ct))).ShouldBeNull();
        var template = await database.RunAsync(tenant, service => service.CreateServiceTemplateAsync(
            new(null, new("Library", IntervalKm: 300)), Ct));
        var stale = await Should.ThrowAsync<CustomException>(() => database.RunAsync(tenant, service =>
            service.ApplyMaintenanceRuleTemplateAsync(manual.Id, new(manual.Revision, new(template.Id, 1, "copy")), Ct)));
        stale.MessageKey.ShouldBe("Fleet.StaleRevision");
        var applied = await database.RunAsync(tenant, service => service.ApplyMaintenanceRuleTemplateAsync(
            manual.Id, new(changed.Revision, new(template.Id, 1, "copy")), Ct));
        applied.IntervalKm.ShouldBe(300);
        applied.Id.ShouldBe(manual.Id);
    }
}
