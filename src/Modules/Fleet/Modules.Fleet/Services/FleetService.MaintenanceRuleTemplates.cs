using GhaylFleet.Modules.Fleet.Contracts;
using GhaylFleet.Modules.Fleet.Domain;
using Microsoft.EntityFrameworkCore;

namespace GhaylFleet.Modules.Fleet.Services;

public sealed partial class FleetService
{
    public Task<FleetMaintenanceRuleDto> CreateMaintenanceRuleFromTemplateAsync(
        CreateFleetMaintenanceRuleFromTemplateRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var selection = ValidateMaintenanceTemplateSelection(request.Selection);
        return writer.WriteAsync(async () =>
        {
            var owned = await access.ScopeAsync(db.Vehicles, FleetPermissions.Maintain, ct).ConfigureAwait(false);
            var vehicle = await owned.SingleOrDefaultAsync(x => x.Id == request.VehicleId, ct).ConfigureAwait(false)
                ?? throw FleetRules.Missing();
            await access.UnitAsync(vehicle.UnitId, FleetPermissions.Maintain, ct).ConfigureAwait(false);
            RequireMaintenanceVehicleActive(vehicle);
            var definition = await MaintenanceTemplateVersionAsync(vehicle, selection.TemplateId, selection.Version, ct).ConfigureAwait(false);
            var rule = writer.New(new FleetMaintenanceRule { VehicleId = vehicle.Id, UnitId = vehicle.UnitId, Enabled = request.Enabled });
            var today = await ApplyTemplateDefinitionAsync(rule, vehicle, definition, request.Schedule, ct).ConfigureAwait(false);
            db.MaintenanceRules.Add(rule);
            RecordRuleTemplateDecision(rule, definition.Id, selection.Mode == "follow" ? "followed" : "copied");
            return ProjectMaintenanceRule(rule, vehicle, null, today);
        }, ct);
    }

    public Task<FleetMaintenanceRuleDto> ApplyMaintenanceRuleTemplateAsync(
        Guid id, ApplyFleetMaintenanceRuleTemplateRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var selection = ValidateMaintenanceTemplateSelection(request.Selection);
        return writer.WriteAsync(async () =>
        {
            var (rule, vehicle) = await OwnedTemplateRuleAsync(id, FleetPermissions.Maintain, ct).ConfigureAwait(false);
            FleetRules.Revision(rule.Revision, request.Revision);
            if (await LatestRuleTemplateDecisionAsync(rule.Id, ct).ConfigureAwait(false) is { IsFollowing: true })
                throw FleetRules.Conflict("Advance or detach the followed service template before choosing another definition.");
            await RequireInactiveMaintenanceCycleAsync(rule, ct).ConfigureAwait(false);
            RequireMaintenanceVehicleActive(vehicle);
            var definition = await MaintenanceTemplateVersionAsync(vehicle, selection.TemplateId, selection.Version, ct).ConfigureAwait(false);
            var today = await ApplyTemplateDefinitionAsync(rule, vehicle, definition, request.Schedule, ct).ConfigureAwait(false);
            writer.Changed(rule);
            RecordRuleTemplateDecision(rule, definition.Id, selection.Mode == "follow" ? "followed" : "copied");
            return ProjectMaintenanceRule(rule, vehicle, null, today);
        }, ct);
    }

    public Task<FleetMaintenanceRuleDto> AdvanceMaintenanceRuleTemplateAsync(
        Guid id, AdvanceFleetMaintenanceRuleTemplateRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        return writer.WriteAsync(async () =>
        {
            var (rule, vehicle) = await OwnedTemplateRuleAsync(id, FleetPermissions.Maintain, ct).ConfigureAwait(false);
            FleetRules.Revision(rule.Revision, request.Revision);
            var decision = await LatestRuleTemplateDecisionAsync(rule.Id, ct).ConfigureAwait(false);
            if (decision is not { IsFollowing: true })
                throw FleetRules.Conflict("Only a rule following a service template can advance its version.");
            await RequireInactiveMaintenanceCycleAsync(rule, ct).ConfigureAwait(false);
            RequireMaintenanceVehicleActive(vehicle);
            var current = await DecisionTemplateVersionAsync(decision.TemplateVersionId, ct).ConfigureAwait(false);
            var definition = await MaintenanceTemplateVersionAsync(vehicle, request.TemplateId, request.Version, ct).ConfigureAwait(false);
            FleetRules.Revision(current.Version, request.ExpectedTemplateVersion);
            if (definition.TemplateId != current.TemplateId || definition.Version <= current.Version)
                throw FleetRules.Conflict("Advance to a newer published version of the same service template.");
            var today = await ApplyTemplateDefinitionAsync(rule, vehicle, definition, request.Schedule, ct).ConfigureAwait(false);
            writer.Changed(rule);
            RecordRuleTemplateDecision(rule, definition.Id, "advanced");
            return ProjectMaintenanceRule(rule, vehicle, null, today);
        }, ct);
    }

    public Task<FleetMaintenanceRuleDto> DetachMaintenanceRuleTemplateAsync(
        Guid id, DetachFleetMaintenanceRuleTemplateRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        return writer.WriteAsync(async () =>
        {
            var (rule, vehicle) = await OwnedTemplateRuleAsync(id, FleetPermissions.Maintain, ct).ConfigureAwait(false);
            FleetRules.Revision(rule.Revision, request.Revision);
            var decision = await LatestRuleTemplateDecisionAsync(rule.Id, ct).ConfigureAwait(false);
            if (decision is not { IsFollowing: true })
                throw FleetRules.Conflict("Only a rule following a service template can detach from it.");
            // Detaching retains all effective values, including those an open order will use on completion.
            rule.UnitId = vehicle.UnitId;
            writer.Changed(rule);
            RecordRuleTemplateDecision(rule, decision.TemplateVersionId, "detached");
            return (await ProjectMaintenanceRulesAsync([rule], ct).ConfigureAwait(false))[0];
        }, ct);
    }

    public async Task<FleetMaintenanceRuleTemplateBindingDto?> GetMaintenanceRuleTemplateBindingAsync(Guid id, CancellationToken ct)
    {
        var (rule, vehicle) = await OwnedTemplateRuleAsync(id, FleetPermissions.View, ct).ConfigureAwait(false);
        var decision = await LatestRuleTemplateDecisionAsync(rule.Id, ct).ConfigureAwait(false);
        if (decision is null) return null;
        var version = await DecisionTemplateVersionAsync(decision.TemplateVersionId, ct).ConfigureAwait(false);
        string mode = decision.IsFollowing ? "follow" : "copy";
        return version.UnitId is null || version.UnitId == vehicle.UnitId
            ? new(mode, version.TemplateId, version.Version)
            : new(mode, null, null);
    }

    private async Task<(FleetMaintenanceRule Rule, FleetVehicle Vehicle)> OwnedTemplateRuleAsync(
        Guid id, string permission, CancellationToken ct)
    {
        var vehicles = await access.ScopeAsync(db.Vehicles, permission, ct).ConfigureAwait(false);
        var query = from rule in db.MaintenanceRules.Where(x => x.Id == id)
                    join vehicle in vehicles on new { rule.TenantId, Id = rule.VehicleId }
                        equals new { vehicle.TenantId, vehicle.Id }
                    select new { Rule = rule, Vehicle = vehicle };
        var row = await query.SingleOrDefaultAsync(ct).ConfigureAwait(false) ?? throw FleetRules.Missing();
        await access.UnitAsync(row.Vehicle.UnitId, permission, ct).ConfigureAwait(false);
        return (row.Rule, row.Vehicle);
    }

    private async Task<FleetServiceTemplateVersion> MaintenanceTemplateVersionAsync(
        FleetVehicle vehicle, Guid templateId, int version, CancellationToken ct)
    {
        var template = await ServiceTemplateAsync(templateId, FleetPermissions.Maintain, ct).ConfigureAwait(false);
        if (template.UnitId is { } templateUnit && templateUnit != vehicle.UnitId) throw FleetRules.Missing();
        return await ServiceTemplateVersions(template).SingleOrDefaultAsync(x => x.Version == version, ct).ConfigureAwait(false)
            ?? throw FleetRules.Missing();
    }

    private Task<FleetServiceTemplateVersion> DecisionTemplateVersionAsync(Guid id, CancellationToken ct) =>
        db.Set<FleetServiceTemplateVersion>().AsNoTracking().SingleAsync(x => x.Id == id, ct);

    private Task<FleetMaintenanceRuleTemplateDecision?> LatestRuleTemplateDecisionAsync(Guid ruleId, CancellationToken ct) =>
        db.Set<FleetMaintenanceRuleTemplateDecision>().AsNoTracking().Where(x => x.RuleId == ruleId)
            .OrderByDescending(x => x.RuleRevision).FirstOrDefaultAsync(ct);

    private async Task RequireInactiveMaintenanceCycleAsync(FleetMaintenanceRule rule, CancellationToken ct)
    {
        if (rule.ActiveWorkOrderId is not null || await db.MaintenanceOccurrences
            .AnyAsync(x => x.RuleId == rule.Id && x.ClosedOnUtc == null, ct).ConfigureAwait(false))
            throw FleetRules.Conflict("Close the current work order before applying a service template version.");
    }

    private async Task<DateOnly> ApplyTemplateDefinitionAsync(FleetMaintenanceRule rule, FleetVehicle vehicle,
        FleetServiceTemplateVersion definition, FleetMaintenanceRuleTemplateSchedule? schedule, CancellationToken ct)
    {
        string zone = (await SettingsAsync(ct).ConfigureAwait(false)).TimeZone;
        var today = FleetAutomationEngine.LocalDate(Now, zone);
        var (date, odometer, hours) = TemplateDueThresholds(rule, definition, schedule, zone);
        var request = new SaveFleetMaintenanceRuleRequest(vehicle.Id, definition.Name, definition.IntervalDays,
            definition.IntervalKm, definition.IntervalEngineHours, date, odometer, hours,
            definition.Priority, definition.BlocksOperation, rule.Enabled);
        ValidateMaintenanceRule(request);
        ApplyMaintenanceRule(rule, request, vehicle, today);
        return today;
    }

    private static (DateOnly? Date, decimal? Odometer, decimal? Hours) TemplateDueThresholds(FleetMaintenanceRule rule,
        FleetServiceTemplateVersion definition, FleetMaintenanceRuleTemplateSchedule? schedule, string zone)
    {
        var date = schedule?.NextDueDate;
        var odometer = schedule?.NextDueOdometerKm;
        var hours = schedule?.NextDueEngineHours;
        if (date is null && definition.IntervalDays is { } days && rule.IntervalDays != days && rule.LastCompletedOnUtc is { } completed)
            date = FleetAutomationEngine.LocalDate(completed, zone).AddDays(days);
        if (odometer is null && definition.IntervalKm is { } km && rule.IntervalKm != km && rule.LastCompletedOdometerKm is { } lastKm)
            odometer = lastKm + km;
        if (hours is null && definition.IntervalEngineHours is { } intervalHours && rule.IntervalEngineHours != intervalHours &&
            rule.LastCompletedEngineHours is { } lastHours)
            hours = lastHours + intervalHours;
        return (date, odometer, hours);
    }

    private void RecordRuleTemplateDecision(FleetMaintenanceRule rule, Guid templateVersionId, string action)
    {
        db.Set<FleetMaintenanceRuleTemplateDecision>().Add(writer.New(new FleetMaintenanceRuleTemplateDecision
        {
            UnitId = rule.UnitId,
            RuleId = rule.Id,
            TemplateVersionId = templateVersionId,
            RuleRevision = rule.Revision,
            AfterOccurrenceSequence = rule.GeneratedCount,
            Action = action
        }));
        writer.Record(rule, "maintenance-rule", "template-" + action, rule.Name);
    }

    private static FleetMaintenanceRuleTemplateSelection ValidateMaintenanceTemplateSelection(FleetMaintenanceRuleTemplateSelection? selection)
    {
        if (selection is null || selection.TemplateId == Guid.Empty || selection.Version < 1)
            throw FleetRules.Invalid("Choose a published service template version.");
        string mode = FleetRules.Choice(selection.Mode, "maintenance rule status", "copy", "follow");
        return selection with { Mode = mode };
    }
}
