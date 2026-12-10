using GhaylFleet.Modules.Fleet.Contracts;
using GhaylFleet.Modules.Fleet.Data;
using GhaylFleet.Modules.Fleet.Domain;
using Microsoft.EntityFrameworkCore;

namespace GhaylFleet.Modules.Fleet.Services;

// A continuation is a position in a live queue, never an authorization grant.
internal sealed record FuelCardPendingCursor(Guid VehicleId, int VehicleRevision, DateTimeOffset OccurredOnUtc, Guid EvidenceId)
{
    public override string ToString() => nameof(FuelCardPendingCursor);
}

internal sealed record FuelCardPendingItem(Guid EvidenceId, DateTimeOffset OccurredOnUtc, decimal Litres, decimal Amount, string Currency)
{
    public override string ToString() => nameof(FuelCardPendingItem);
}

internal sealed record FuelCardPendingPage(IReadOnlyList<FuelCardPendingItem> Items, FuelCardPendingCursor? Next);

public sealed partial class FleetService
{
    // Select a vehicle first. Never infer financial access from temporary vehicle visibility.
    // The caller opens GetFuelCardReviewAsync for current revisions and any explicit decision.
    internal async Task<FuelCardPendingPage> GetPendingFuelCardsAsync(Guid vehicleId, int limit,
        FuelCardPendingCursor? after, CancellationToken ct)
    {
        var vehicle = await PendingOwnerAsync(vehicleId, ct).ConfigureAwait(false);
        // CurrentOwnerAsync can refresh the same tracked instance on the second check.
        var unit = vehicle.UnitId;
        int revision = vehicle.Revision;
        if (after is not null)
        {
            if (after.VehicleId != vehicleId || after.EvidenceId == Guid.Empty ||
                after.OccurredOnUtc.Offset != TimeSpan.Zero ||
                after.OccurredOnUtc.Ticks % TimeSpan.TicksPerMicrosecond != 0)
                throw FleetRules.Invalid("Invalid fuel-card review.");
            FleetRules.Revision(revision, after.VehicleRevision);
        }

        var rows = await PendingFuelCards(db, vehicleId, unit, limit, after).ToArrayAsync(ct).ConfigureAwait(false);
        var current = await PendingOwnerAsync(vehicleId, ct).ConfigureAwait(false);
        if (current.UnitId != unit) throw FleetRules.Missing();
        FleetRules.Revision(current.Revision, revision);

        if (rows.Length <= limit) return new(rows, null);
        var last = rows[limit - 1];
        return new(rows[..limit], new(vehicleId, revision, last.OccurredOnUtc, last.EvidenceId));
    }

    private async Task<FleetVehicle> PendingOwnerAsync(Guid vehicleId, CancellationToken ct)
    {
        var vehicle = await access.CurrentOwnerAsync(vehicleId, FleetPermissions.Manage,
            requireAllForShared: true, ct).ConfigureAwait(false);
        if (vehicle.TechnicalStatus == "retired" || vehicle.FuelType == "electric") throw FleetRules.Missing();
        return vehicle;
    }

    internal static IQueryable<FuelCardPendingItem> PendingFuelCards(FleetDbContext context, Guid vehicleId,
        Guid? unit, int limit, FuelCardPendingCursor? after)
    {
        if (limit is < 1 or > 50) throw FleetRules.Invalid("Invalid fuel-card review.");

        // Only new evidence and the current explicitly unmatched disposition belong here.
        // A null link alone also includes rejected evidence. Historical decisions cannot reopen it.
        var query = context.FuelCardTransactions.AsNoTracking()
            .Where(e => e.VehicleId == vehicleId && e.UnitId == unit &&
                (!context.FuelCardReviewHeads.Any(h => h.EvidenceId == e.Id) ||
                 context.FuelCardReviewHeads.Any(h => h.EvidenceId == e.Id && h.UnitId == unit && h.FuelEntryId == null &&
                     context.FuelCardDecisions.Any(d => d.Id == h.DecisionId && d.EvidenceId == e.Id &&
                         d.UnitId == unit && d.Sequence == h.Revision && d.State == "unmatched" && d.FuelEntryId == null))));
        if (after is not null)
            query = query.Where(e => e.OccurredOnUtc < after.OccurredOnUtc ||
                (e.OccurredOnUtc == after.OccurredOnUtc && e.Id.CompareTo(after.EvidenceId) < 0));

        return query.OrderByDescending(e => e.OccurredOnUtc).ThenByDescending(e => e.Id)
            .Take(limit + 1)
            .Select(e => new FuelCardPendingItem(e.Id, e.OccurredOnUtc, e.Litres, e.Amount, e.Currency));
    }
}
