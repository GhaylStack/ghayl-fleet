using GhaylFleet.Modules.Fleet.Contracts;
using GhaylFleet.Modules.Fleet.Data;
using GhaylFleet.Modules.Fleet.Domain;
using Microsoft.EntityFrameworkCore;

namespace GhaylFleet.Modules.Fleet.Services;

// Called only inside a tenant's Fleet write transaction. The public service supplies an
// authorized vehicle and rule queries. The host job supplies its established tenant scope.
internal sealed class FleetAutomationEngine(FleetDbContext db, TimeProvider clock)
{
    // A temporary assignment can still cover ordinary rules on this same vehicle.
    // As with rule edits, any template decision requires current ownership scope.
    internal IQueryable<FleetMaintenanceRule> ManualRules(IQueryable<FleetVehicle> ownedVehicles) =>
        db.MaintenanceRules.Where(rule => ownedVehicles.Any(vehicle => vehicle.Id == rule.VehicleId) ||
            !db.Set<FleetMaintenanceRuleTemplateDecision>().Any(decision => decision.RuleId == rule.Id));

    internal async Task<FleetMaintenanceRunDto> RunAsync(IQueryable<FleetVehicle> permittedVehicles,
        IQueryable<FleetMaintenanceRule> permittedRules, string tenant, string actor, CancellationToken ct)
    {
        ValidateTenant(db, tenant);
        ArgumentException.ThrowIfNullOrWhiteSpace(actor);
        if (db.Database.CurrentTransaction is null)
            throw new InvalidOperationException("Maintenance automation requires the Fleet transaction lock.");
        var now = clock.GetUtcNow();
        string zone = await db.Settings.Select(x => x.TimeZone).SingleOrDefaultAsync(ct).ConfigureAwait(false) ?? "Asia/Muscat";
        var today = LocalDate(now, zone);
        var ids = permittedVehicles.Select(x => x.Id);
        var eligible = permittedRules.Where(x => x.Enabled && ids.Contains(x.VehicleId));
        int evaluated = await eligible.CountAsync(ct).ConfigureAwait(false);
        var due = DueRules(eligible, permittedVehicles, today);
        var rows = await due.OrderBy(x => x.CreatedOnUtc).ThenBy(x => x.Id)
            .Join(permittedVehicles, x => x.VehicleId, x => x.Id, (rule, vehicle) => new { Rule = rule, Vehicle = vehicle })
            .ToListAsync(ct).ConfigureAwait(false);
        var activeIds = rows.Where(x => x.Rule.ActiveWorkOrderId != null).Select(x => x.Rule.ActiveWorkOrderId!.Value).ToArray();
        var orders = await db.WorkOrders.Where(x => activeIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, ct).ConfigureAwait(false);
        int sequence = await db.WorkOrders.CountAsync(ct).ConfigureAwait(false);
        int skippedActive = 0, skippedRetired = 0;
        List<Guid> created = [];
        foreach (var row in rows)
        {
            ct.ThrowIfCancellationRequested();
            if (row.Vehicle.TechnicalStatus == "retired")
            {
                skippedRetired++;
                continue;
            }
            if (row.Rule.ActiveWorkOrderId is { } activeId)
            {
                if (!orders.TryGetValue(activeId, out var previous))
                    throw new InvalidOperationException("The recurring maintenance work order is missing.");
                if (previous.Status is "open" or "in-progress")
                {
                    skippedActive++;
                    continue;
                }
                if (previous.Status != "cancelled")
                    throw new InvalidOperationException("A completed maintenance cycle was not advanced.");
                var occurrence = await db.MaintenanceOccurrences.SingleAsync(x => x.WorkOrderId == activeId, ct).ConfigureAwait(false);
                occurrence.ClosedOnUtc = now;
                occurrence.Outcome = "cancelled";
                Changed(occurrence, actor, now);
                row.Rule.ActiveWorkOrderId = null;
                // Release the database's one-open-cycle constraint before its replacement is
                // inserted. This flush stays inside the same transaction and advisory lock.
                await db.SaveChangesAsync(ct).ConfigureAwait(false);
            }

            var order = New(new FleetWorkOrder
            {
                VehicleId = row.Vehicle.Id,
                UnitId = row.Vehicle.UnitId,
                Reference = $"WO-{++sequence:D6}",
                Title = row.Rule.Name,
                Priority = row.Rule.Priority,
                BlocksOperation = row.Rule.BlocksOperation,
                DueDate = row.Rule.NextDueDate is { } date && date < today ? date : today
            }, tenant, actor, now);
            db.WorkOrders.Add(order);
            if (order.BlocksOperation)
            {
                if (row.Vehicle.TechnicalStatus == "ready") row.Vehicle.TechnicalStatus = "maintenance";
                Changed(row.Vehicle, actor, now);
            }
            row.Rule.ActiveWorkOrderId = order.Id;
            row.Rule.GeneratedCount++;
            row.Rule.UnitId = row.Vehicle.UnitId;
            Changed(row.Rule, actor, now);
            db.MaintenanceOccurrences.Add(New(new FleetMaintenanceOccurrence
            {
                RuleId = row.Rule.Id,
                VehicleId = row.Vehicle.Id,
                UnitId = row.Vehicle.UnitId,
                WorkOrderId = order.Id,
                Sequence = row.Rule.GeneratedCount
            }, tenant, actor, now));
            Record(order, "work-order", "created", order.Reference, tenant, actor, now);
            Record(row.Rule, "maintenance-rule", "triggered", row.Rule.Name, tenant, actor, now);
            created.Add(order.Id);
        }
        return new(evaluated, created.Count, skippedActive, skippedRetired, created);
    }

    internal static void ValidateTenant(FleetDbContext context, string expectedTenant)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(expectedTenant);
        if (!string.Equals(context.TenantInfo?.Id, expectedTenant, StringComparison.Ordinal))
            throw new InvalidOperationException("Maintenance automation requires its explicit tenant scope.");
    }

    internal static DateOnly LocalDate(DateTimeOffset now, string zone) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, TimeZoneInfo.FindSystemTimeZoneById(zone)).DateTime);

    internal static IQueryable<FleetMaintenanceRule> DueRules(IQueryable<FleetMaintenanceRule> rules,
        IQueryable<FleetVehicle> vehicles, DateOnly today) => rules.Where(rule =>
            (rule.NextDueDate != null && rule.NextDueDate <= today) ||
            vehicles.Any(vehicle => vehicle.Id == rule.VehicleId &&
                ((rule.NextDueOdometerKm != null && vehicle.OdometerKm >= rule.NextDueOdometerKm) ||
                 (rule.NextDueEngineHours != null && vehicle.EngineHours >= rule.NextDueEngineHours))));

    internal static IReadOnlyList<string> DueReasons(FleetMaintenanceRule rule, FleetVehicle vehicle, DateOnly today)
    {
        List<string> reasons = [];
        if (rule.NextDueDate <= today) reasons.Add("date");
        if (rule.NextDueOdometerKm <= vehicle.OdometerKm) reasons.Add("odometer");
        if (rule.NextDueEngineHours <= vehicle.EngineHours) reasons.Add("engine-hours");
        return reasons;
    }

    private static T New<T>(T entity, string tenant, string actor, DateTimeOffset now) where T : FleetRecord
    {
        entity.TenantId = tenant;
        entity.Revision = 1;
        entity.CreatedOnUtc = now;
        entity.CreatedBy = actor;
        return entity;
    }

    private static void Changed(FleetRecord entity, string actor, DateTimeOffset now)
    {
        entity.Revision++;
        entity.LastModifiedOnUtc = now;
        entity.LastModifiedBy = actor;
    }

    private void Record(FleetRecord entity, string type, string action, string summary,
        string tenant, string actor, DateTimeOffset now) => db.Activity.Add(New(new FleetActivity
        {
            UnitId = entity.UnitId,
            EntityId = entity.Id,
            EntityType = type,
            Action = action,
            Summary = summary
        }, tenant, actor, now));
}
