using GhaylFleet.Modules.Fleet.Contracts;
using GhaylFleet.Modules.Fleet.Domain;
using Microsoft.EntityFrameworkCore;

namespace GhaylFleet.Modules.Fleet.Services;

public sealed partial class FleetService
{
    public async Task<FleetMaintenanceOutlookDto> GetMaintenanceOutlookAsync(Guid ruleId, CancellationToken ct)
    {
        var asOf = Now;
        var evidence = await OutlookEvidenceAsync(ruleId, asOf, ct).ConfigureAwait(false);
        var result = FleetMaintenanceOutlook.Evaluate(evidence);
        // Reapply current permissions and compare every cited value and revision before release.
        var current = await OutlookEvidenceAsync(ruleId, asOf, ct).ConfigureAwait(false);
        if (!FleetMaintenanceOutlook.SameSources(evidence, current)) throw FleetRules.Missing();
        return result;
    }

    private async Task<FleetOutlookEvidenceDto> OutlookEvidenceAsync(Guid ruleId, DateTimeOffset asOf, CancellationToken ct)
    {
        // Temporary vehicle assignments do not grant access to the owner's historical evidence.
        // The ordinary query scope narrows candidates. It cannot establish current grants.
        await access.RequireCurrentPermissionAsync(FleetPermissions.View, ct).ConfigureAwait(false);
        var rules = await access.ScopeAsync(db.MaintenanceRules, FleetPermissions.View, ct).ConfigureAwait(false);
        var vehicles = await access.ScopeAsync(db.Vehicles, FleetPermissions.View, ct).ConfigureAwait(false);
        var basis = await (from rule in rules
                           join vehicle in vehicles on rule.VehicleId equals vehicle.Id
                           where rule.Id == ruleId
                           select new
                           {
                               RuleOwner = rule.UnitId, VehicleOwner = vehicle.UnitId,
                               Rule = new FleetOutlookRuleDto(
                                   rule.Id, rule.Revision, vehicle.Id, vehicle.Revision, rule.Enabled,
                                   vehicle.TechnicalStatus == "retired", rule.ActiveWorkOrderId != null,
                                   rule.NextDueDate, rule.NextDueOdometerKm, rule.NextDueEngineHours,
                                   vehicle.OdometerKm, vehicle.EngineHours)
                           })
            .SingleOrDefaultAsync(ct).ConfigureAwait(false) ?? throw FleetRules.Missing();
        await access.RequireCurrentOwnersAsync(basis.RuleOwner, basis.VehicleOwner, FleetPermissions.View, ct)
            .ConfigureAwait(false);

        var start = asOf.AddDays(-FleetMaintenanceOutlook.WindowDays);
        const int take = FleetMaintenanceOutlook.LimitPerSource + 1;
        var trips = await access.ScopeAsync(db.Trips, FleetPermissions.View, ct).ConfigureAwait(false);
        var travel = await trips
            .Where(x => x.VehicleId == basis.Rule.VehicleId && x.Status == "completed" &&
                (x.CompletedOnUtc == null || x.CompletedOnUtc >= start))
            .OrderBy(x => x.StartedOnUtc).ThenBy(x => x.Id).Take(take)
            .Select(x => new
            {
                x.UnitId,
                Evidence = new FleetOutlookTripDto(x.Id, x.Revision, x.StartedOnUtc, x.StartOdometerKm,
                    x.CompletedOnUtc, x.EndOdometerKm)
            })
            .ToArrayAsync(ct).ConfigureAwait(false);

        var history = await access.ScopeAsync(db.MaintenanceOccurrences, FleetPermissions.View, ct).ConfigureAwait(false);
        var maintenance = await history
            .Where(x => x.VehicleId == basis.Rule.VehicleId && x.Outcome == "completed" &&
                (x.ClosedOnUtc == null || x.ClosedOnUtc >= start))
            .OrderBy(x => x.ClosedOnUtc).ThenBy(x => x.Id).Take(take)
            .Select(x => new
            {
                x.UnitId,
                Evidence = new FleetOutlookMaintenanceDto(x.Id, x.Revision, x.ClosedOnUtc, x.CompletedOdometerKm)
            })
            .ToArrayAsync(ct).ConfigureAwait(false);

        // Historical rows can have different owners after a transfer. Preserve
        // ordinary shared View while verifying every named owner before disclosure.
        var owners = travel.Select(x => x.UnitId).Concat(maintenance.Select(x => x.UnitId))
            .Append(basis.RuleOwner).Append(basis.VehicleOwner);
        await access.RequireCurrentEvidenceOwnersAsync(owners, FleetPermissions.View, requireAllForShared: false, ct)
            .ConfigureAwait(false);
        return new(asOf, start, basis.Rule, travel.Select(x => x.Evidence).ToArray(),
            maintenance.Select(x => x.Evidence).ToArray());
    }
}
