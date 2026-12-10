using System.Net;
using GhaylFleet.Framework.Core.Exceptions;
using GhaylFleet.Modules.Fleet.Contracts;
using GhaylFleet.Modules.Fleet.Domain;
using GhaylFleet.Modules.Fleet.Localization;
using Microsoft.EntityFrameworkCore;

namespace GhaylFleet.Modules.Fleet.Services;

public sealed partial class FleetService
{
    public Task<FleetPage<FleetMaintenanceRuleDto>> ListMaintenanceRulesAsync(FleetListQuery query, CancellationToken ct) =>
        ListMaintenanceRulesAsync(query, null, ct);

    public async Task<FleetPage<FleetMaintenanceRuleDto>> ListMaintenanceRulesAsync(FleetListQuery query,
        Guid? activeWorkOrderId, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(query);
        await access.RequireAsync(FleetPermissions.View, ct).ConfigureAwait(false);
        var rows = await access.VehicleRecordsAsync(db.MaintenanceRules, LookupPermission(query), ct).ConfigureAwait(false);
        if (query.VehicleId is { } vehicleId) rows = rows.Where(x => x.VehicleId == vehicleId);
        if (activeWorkOrderId is { } orderId) rows = rows.Where(x => x.ActiveWorkOrderId == orderId);
        string search = Search(query);
        if (search.Length > 0) rows = rows.Where(x => EF.Functions.ILike(x.Name, search, "\\"));
        if (!string.IsNullOrWhiteSpace(query.Status))
        {
            string status = FleetRules.Choice(query.Status, "Maintenance rule status", "enabled", "paused", "due");
            rows = status == "paused" ? rows.Where(x => !x.Enabled) : rows.Where(x => x.Enabled);
            if (status == "due")
            {
                var today = FleetAutomationEngine.LocalDate(Now, (await SettingsAsync(ct).ConfigureAwait(false)).TimeZone);
                rows = FleetAutomationEngine.DueRules(rows, db.Vehicles, today);
            }
        }
        var page = await PageAsync(rows, query, x => x, ct).ConfigureAwait(false);
        return new(await ProjectMaintenanceRulesAsync(page.Items, ct).ConfigureAwait(false), page.TotalCount, page.Page, page.PageSize);
    }

    public async Task<FleetMaintenanceRuleDto> GetMaintenanceRuleAsync(Guid id, CancellationToken ct)
    {
        var rule = await MaintenanceRuleAsync(id, FleetPermissions.View, ct).ConfigureAwait(false);
        return (await ProjectMaintenanceRulesAsync([rule], ct).ConfigureAwait(false))[0];
    }

    public Task<FleetMaintenanceRuleDto> CreateMaintenanceRuleAsync(SaveFleetMaintenanceRuleRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        ValidateMaintenanceRule(request);
        return writer.WriteAsync(async () =>
        {
            var vehicle = await VehicleAsync(request.VehicleId, FleetPermissions.Maintain, ct).ConfigureAwait(false);
            RequireMaintenanceVehicleActive(vehicle);
            var today = FleetAutomationEngine.LocalDate(Now, (await SettingsAsync(ct).ConfigureAwait(false)).TimeZone);
            var rule = writer.New(new FleetMaintenanceRule { VehicleId = vehicle.Id, UnitId = vehicle.UnitId });
            ApplyMaintenanceRule(rule, request, vehicle, today);
            db.MaintenanceRules.Add(rule);
            writer.Record(rule, "maintenance-rule", "created", rule.Name);
            return ProjectMaintenanceRule(rule, vehicle, null, today);
        }, ct);
    }

    public Task<FleetMaintenanceRuleDto> UpdateMaintenanceRuleAsync(Guid id, SaveFleetMaintenanceRuleRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        ValidateMaintenanceRule(request);
        return writer.WriteAsync(async () =>
        {
            var rule = await MaintenanceRuleAsync(id, FleetPermissions.Maintain, ct).ConfigureAwait(false);
            var templateDecision = await LatestRuleTemplateDecisionAsync(rule.Id, ct).ConfigureAwait(false);
            var vehicle = templateDecision is null
                ? await VehicleAsync(rule.VehicleId, FleetPermissions.Maintain, ct).ConfigureAwait(false)
                : (await OwnedTemplateRuleAsync(rule.Id, FleetPermissions.Maintain, ct).ConfigureAwait(false)).Vehicle;
            FleetRules.Revision(rule.Revision, request.Revision);
            if (rule.VehicleId != request.VehicleId)
                throw new CustomException("Create a new maintenance rule to use another vehicle.", (IEnumerable<string>?)null, HttpStatusCode.Conflict)
                    .Localized<FleetResources>("Fleet.AutomationVehicleLocked");
            if (templateDecision is not null && ChangesMaintenanceDefinition(rule, request))
            {
                if (templateDecision.IsFollowing)
                    throw FleetRules.Conflict("Advance or detach the followed service template to change the rule definition.");
                await RequireInactiveMaintenanceCycleAsync(rule, ct).ConfigureAwait(false);
            }
            var today = FleetAutomationEngine.LocalDate(Now, (await SettingsAsync(ct).ConfigureAwait(false)).TimeZone);
            ApplyMaintenanceRule(rule, request, vehicle, today);
            writer.Changed(rule);
            writer.Record(rule, "maintenance-rule", "updated", rule.Name);
            return (await ProjectMaintenanceRulesAsync([rule], ct).ConfigureAwait(false))[0];
        }, ct);
    }

    public Task<FleetMaintenanceRuleDto> PauseMaintenanceRuleAsync(Guid id, FleetDecisionRequest request, CancellationToken ct) =>
        SetMaintenanceRuleEnabledAsync(id, request, false, ct);

    public Task<FleetMaintenanceRuleDto> ResumeMaintenanceRuleAsync(Guid id, FleetDecisionRequest request, CancellationToken ct) =>
        SetMaintenanceRuleEnabledAsync(id, request, true, ct);

    private Task<FleetMaintenanceRuleDto> SetMaintenanceRuleEnabledAsync(Guid id, FleetDecisionRequest request, bool enabled, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        return writer.WriteAsync(async () =>
        {
            var rule = await MaintenanceRuleAsync(id, FleetPermissions.Maintain, ct).ConfigureAwait(false);
            if (await LatestRuleTemplateDecisionAsync(rule.Id, ct).ConfigureAwait(false) is not null)
                _ = await OwnedTemplateRuleAsync(rule.Id, FleetPermissions.Maintain, ct).ConfigureAwait(false);
            FleetRules.Revision(rule.Revision, request.Revision);
            if (rule.Enabled != enabled)
            {
                rule.Enabled = enabled;
                writer.Changed(rule);
                writer.Record(rule, "maintenance-rule", enabled ? "resumed" : "paused", rule.Name);
            }
            return (await ProjectMaintenanceRulesAsync([rule], ct).ConfigureAwait(false))[0];
        }, ct);
    }

    public Task<FleetMaintenanceRunDto> RunMaintenanceRulesAsync(RunFleetMaintenanceRulesRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        return writer.WriteAsync(async () =>
        {
            var vehicles = await access.VehiclesAsync(FleetPermissions.Maintain, ct).ConfigureAwait(false);
            if (request.VehicleId is { } vehicleId)
            {
                _ = await VehicleAsync(vehicleId, FleetPermissions.Maintain, ct).ConfigureAwait(false);
                vehicles = vehicles.Where(x => x.Id == vehicleId);
            }
            var owned = await access.ScopeAsync(db.Vehicles, FleetPermissions.Maintain, ct).ConfigureAwait(false);
            var engine = new FleetAutomationEngine(db, clock);
            return await engine.RunAsync(vehicles, engine.ManualRules(owned), access.Tenant, access.Actor.ToString(), ct)
                .ConfigureAwait(false);
        }, ct);
    }

    private async Task<FleetMaintenanceRule> MaintenanceRuleAsync(Guid id, string permission, CancellationToken ct) =>
        await (await access.VehicleRecordsAsync(db.MaintenanceRules, permission, ct).ConfigureAwait(false))
            .SingleOrDefaultAsync(x => x.Id == id, ct).ConfigureAwait(false) ?? throw FleetRules.Missing();

    private static void RequireMaintenanceVehicleActive(FleetVehicle vehicle)
    {
        if (vehicle.TechnicalStatus == "retired")
            throw new CustomException("A retired vehicle cannot receive a new maintenance rule.", (IEnumerable<string>?)null, HttpStatusCode.Conflict)
                .Localized<FleetResources>("Fleet.AutomationRetiredVehicle");
    }

    private static bool ChangesMaintenanceDefinition(FleetMaintenanceRule rule, SaveFleetMaintenanceRuleRequest request) =>
        rule.Name != request.Name.Trim() ||
        !string.Equals(rule.Priority, request.Priority.Trim(), StringComparison.OrdinalIgnoreCase) ||
        rule.BlocksOperation != request.BlocksOperation ||
        rule.IntervalDays != request.IntervalDays ||
        rule.IntervalKm != request.IntervalKm ||
        rule.IntervalEngineHours != request.IntervalEngineHours;

    private static void ValidateMaintenanceRule(SaveFleetMaintenanceRuleRequest request)
    {
        _ = FleetRules.Required(request.Name, "Maintenance rule name", 200);
        _ = FleetRules.Choice(request.Priority, "priority", "low", "normal", "high", "critical");
        if (request.IntervalDays is null && request.IntervalKm is null && request.IntervalEngineHours is null)
            throw new CustomException("Set at least one positive recurrence interval.", (IEnumerable<string>?)null, HttpStatusCode.BadRequest)
                .Localized<FleetResources>("Fleet.AutomationIntervalRequired");
        if (request.IntervalDays is < 1 or > 36500)
            throw new CustomException("The recurrence interval must be between 1 and 36,500 days.", (IEnumerable<string>?)null, HttpStatusCode.BadRequest)
                .Localized<FleetResources>("Fleet.AutomationDaysRange");
        if (request.IntervalKm is { } km) FleetRules.Positive(km, "Distance interval", 100000000);
        if (request.IntervalEngineHours is { } hours) FleetRules.Positive(hours, "Engine hours interval", 10000000);
        if ((request.NextDueDate is not null && request.IntervalDays is null) ||
            (request.NextDueOdometerKm is not null && request.IntervalKm is null) ||
            (request.NextDueEngineHours is not null && request.IntervalEngineHours is null))
            throw new CustomException("Each initial threshold requires its matching recurrence interval.", (IEnumerable<string>?)null, HttpStatusCode.BadRequest)
                .Localized<FleetResources>("Fleet.AutomationThresholdMismatch");
        if (request.NextDueOdometerKm is { } odometer) FleetRules.NonNegative(odometer, "Odometer threshold");
        if (request.NextDueEngineHours is { } engineHours) FleetRules.NonNegative(engineHours, "Engine hour threshold");
    }

    private static void ApplyMaintenanceRule(FleetMaintenanceRule rule, SaveFleetMaintenanceRuleRequest request,
        FleetVehicle vehicle, DateOnly today)
    {
        DateOnly? preservedDate = null;
        decimal? preservedOdometer = null, preservedHours = null;
        if (rule.IntervalDays == request.IntervalDays) preservedDate = rule.NextDueDate;
        if (rule.IntervalKm == request.IntervalKm) preservedOdometer = rule.NextDueOdometerKm;
        if (rule.IntervalEngineHours == request.IntervalEngineHours) preservedHours = rule.NextDueEngineHours;
        rule.NextDueDate = request.IntervalDays is { } days
            ? request.NextDueDate ?? preservedDate ?? today.AddDays(days) : null;
        rule.NextDueOdometerKm = request.IntervalKm is { } km
            ? request.NextDueOdometerKm ?? preservedOdometer ?? vehicle.OdometerKm + km : null;
        rule.NextDueEngineHours = request.IntervalEngineHours is { } hours
            ? request.NextDueEngineHours ?? preservedHours ?? vehicle.EngineHours + hours : null;
        rule.IntervalDays = request.IntervalDays;
        rule.IntervalKm = request.IntervalKm;
        rule.IntervalEngineHours = request.IntervalEngineHours;
        rule.Name = request.Name.Trim();
        rule.Priority = FleetRules.Choice(request.Priority, "priority", "low", "normal", "high", "critical");
        rule.BlocksOperation = request.BlocksOperation;
        rule.Enabled = request.Enabled;
        rule.UnitId = vehicle.UnitId;
    }

    private async Task<IReadOnlyList<FleetMaintenanceRuleDto>> ProjectMaintenanceRulesAsync(
        IReadOnlyList<FleetMaintenanceRule> rules, CancellationToken ct)
    {
        if (rules.Count == 0) return [];
        var vehicleIds = rules.Select(x => x.VehicleId).Distinct().ToArray();
        var vehicles = await db.Vehicles.AsNoTracking().Where(x => vehicleIds.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, ct).ConfigureAwait(false);
        var orderIds = rules.Where(x => x.ActiveWorkOrderId != null).Select(x => x.ActiveWorkOrderId!.Value).ToArray();
        var references = await db.WorkOrders.AsNoTracking().Where(x => orderIds.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, x => x.Reference, ct).ConfigureAwait(false);
        var today = FleetAutomationEngine.LocalDate(Now, (await SettingsAsync(ct).ConfigureAwait(false)).TimeZone);
        return rules.Select(rule => ProjectMaintenanceRule(rule, vehicles[rule.VehicleId],
            rule.ActiveWorkOrderId is { } orderId ? references.GetValueOrDefault(orderId) : null, today)).ToArray();
    }

    private static FleetMaintenanceRuleDto ProjectMaintenanceRule(FleetMaintenanceRule rule, FleetVehicle vehicle,
        string? reference, DateOnly today) => new(rule.Id, rule.VehicleId, vehicle.UnitId, rule.Name, rule.Enabled,
            rule.IntervalDays, rule.IntervalKm, rule.IntervalEngineHours, rule.NextDueDate, rule.NextDueOdometerKm,
            rule.NextDueEngineHours, rule.Priority, rule.BlocksOperation, rule.ActiveWorkOrderId, reference,
            rule.LastCompletedOnUtc, rule.LastCompletedOdometerKm, rule.LastCompletedEngineHours, rule.GeneratedCount,
            FleetAutomationEngine.DueReasons(rule, vehicle, today), rule.Revision);

    private async Task AdvanceAutomationAfterCompletionAsync(FleetWorkOrder order, FleetVehicle vehicle,
        decimal? engineHours, CancellationToken ct)
    {
        if (engineHours is { } hours)
        {
            FleetRules.NonNegative(hours, "Engine hours", 10000000);
            if (hours < vehicle.EngineHours) throw FleetRules.Conflict("Engine hours cannot decrease.");
            vehicle.EngineHours = hours;
        }
        var occurrence = await db.MaintenanceOccurrences.SingleOrDefaultAsync(x => x.WorkOrderId == order.Id, ct).ConfigureAwait(false);
        if (occurrence is null) return;
        var rule = await db.MaintenanceRules.SingleAsync(x => x.Id == occurrence.RuleId, ct).ConfigureAwait(false);
        if (rule.IntervalEngineHours is not null && engineHours is null)
            throw new CustomException("Record the engine hours when completing this recurring maintenance.", (IEnumerable<string>?)null, HttpStatusCode.BadRequest)
                .Localized<FleetResources>("Fleet.AutomationHoursRequired");
        if (rule.ActiveWorkOrderId != order.Id || occurrence.ClosedOnUtc is not null)
            throw new InvalidOperationException("The recurring maintenance work order link is inconsistent.");

        var completed = order.CompletedOnUtc ?? throw new InvalidOperationException("Work order completion time is required.");
        var today = FleetAutomationEngine.LocalDate(completed, (await SettingsAsync(ct).ConfigureAwait(false)).TimeZone);
        rule.NextDueDate = rule.IntervalDays is { } days ? today.AddDays(days) : null;
        rule.NextDueOdometerKm = rule.IntervalKm is { } km ? vehicle.OdometerKm + km : null;
        rule.NextDueEngineHours = rule.IntervalEngineHours is { } interval ? vehicle.EngineHours + interval : null;
        rule.LastCompletedOnUtc = completed;
        rule.LastCompletedOdometerKm = vehicle.OdometerKm;
        rule.LastCompletedEngineHours = vehicle.EngineHours;
        rule.ActiveWorkOrderId = null;
        rule.UnitId = vehicle.UnitId;
        occurrence.ClosedOnUtc = completed;
        occurrence.Outcome = "completed";
        occurrence.CompletedOdometerKm = vehicle.OdometerKm;
        occurrence.CompletedEngineHours = vehicle.EngineHours;
        writer.Changed(rule);
        writer.Changed(occurrence);
        writer.Record(rule, "maintenance-rule", "advanced", rule.Name);
    }
}
