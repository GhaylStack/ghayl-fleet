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

internal sealed record FuelCardReviewedItem(Guid EvidenceId, DateTimeOffset OccurredOnUtc, decimal Litres, decimal Amount,
    string Currency, string State, int Sequence)
{
    public override string ToString() => nameof(FuelCardReviewedItem);
}

internal sealed record FuelCardReviewedPage(IReadOnlyList<FuelCardReviewedItem> Items, FuelCardPendingCursor? Next);

public sealed partial class FleetService
{
    // Select a vehicle first. Never infer financial access from temporary vehicle visibility.
    // The caller opens GetFuelCardReviewAsync for current revisions and any explicit decision.
    internal async Task<FuelCardPendingPage> GetPendingFuelCardsAsync(Guid vehicleId, int limit,
        FuelCardPendingCursor? after, CancellationToken ct)
    {
        var (unit, revision) = await DiscoveryOwnerAsync(vehicleId, after, ct).ConfigureAwait(false);
        var rows = await PendingFuelCards(db, vehicleId, unit, limit, after).ToArrayAsync(ct).ConfigureAwait(false);
        await RecheckDiscoveryOwnerAsync(vehicleId, unit, revision, ct).ConfigureAwait(false);

        if (rows.Length <= limit) return new(rows, null);
        var last = rows[limit - 1];
        return new(rows[..limit], new(vehicleId, revision, last.OccurredOnUtc, last.EvidenceId));
    }

    internal async Task<FuelCardReviewedPage> GetReviewedFuelCardsAsync(Guid vehicleId, int limit,
        FuelCardPendingCursor? after, CancellationToken ct)
    {
        var (unit, revision) = await DiscoveryOwnerAsync(vehicleId, after, ct).ConfigureAwait(false);
        var rows = await ReviewedFuelCards(db, vehicleId, unit, limit, after).ToArrayAsync(ct).ConfigureAwait(false);
        await RecheckDiscoveryOwnerAsync(vehicleId, unit, revision, ct).ConfigureAwait(false);

        if (rows.Length <= limit) return new(rows, null);
        var last = rows[limit - 1];
        return new(rows[..limit], new(vehicleId, revision, last.OccurredOnUtc, last.EvidenceId));
    }

    private async Task<(Guid? Unit, int Revision)> DiscoveryOwnerAsync(Guid vehicleId, FuelCardPendingCursor? after, CancellationToken ct)
    {
        var vehicle = await EligibleDiscoveryVehicleAsync(vehicleId, ct).ConfigureAwait(false);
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

        return (unit, revision);
    }

    private async Task RecheckDiscoveryOwnerAsync(Guid vehicleId, Guid? unit, int revision, CancellationToken ct)
    {
        var current = await EligibleDiscoveryVehicleAsync(vehicleId, ct).ConfigureAwait(false);
        if (current.UnitId != unit) throw FleetRules.Missing();
        FleetRules.Revision(current.Revision, revision);
    }

    private async Task<FleetVehicle> EligibleDiscoveryVehicleAsync(Guid vehicleId, CancellationToken ct)
    {
        var vehicle = await access.CurrentOwnerAsync(vehicleId, FleetPermissions.Manage,
            requireAllForShared: true, ct).ConfigureAwait(false);
        if (vehicle.TechnicalStatus == "retired" || vehicle.FuelType == "electric") throw FleetRules.Missing();
        return vehicle;
    }

    private static IQueryable<FleetFuelCardTransaction> DiscoveryRows(FleetDbContext context, Guid vehicleId,
        Guid? unit, int limit, FuelCardPendingCursor? after)
    {
        if (limit is < 1 or > 50) throw FleetRules.Invalid("Invalid fuel-card review.");
        var rows = context.FuelCardTransactions.AsNoTracking().Where(e => e.VehicleId == vehicleId && e.UnitId == unit);
        if (after is not null)
            rows = rows.Where(e => e.OccurredOnUtc < after.OccurredOnUtc ||
                (e.OccurredOnUtc == after.OccurredOnUtc && e.Id.CompareTo(after.EvidenceId) < 0));
        return rows;
    }

    // Show the current decision only. A stale or out-of-scope link cannot be revisited or counted.
    internal static IQueryable<FuelCardReviewedItem> ReviewedFuelCards(FleetDbContext context, Guid vehicleId,
        Guid? unit, int limit, FuelCardPendingCursor? after) =>
        (from e in DiscoveryRows(context, vehicleId, unit, limit, after)
         join h in context.FuelCardReviewHeads on e.Id equals h.EvidenceId
         join d in context.FuelCardDecisions on h.DecisionId equals d.Id
         where h.UnitId == unit && d.UnitId == unit && d.EvidenceId == e.Id && d.Sequence == h.Revision &&
               d.FuelEntryId == h.FuelEntryId &&
               ((d.State == "matched" && d.FuelEntryId != null && context.FuelEntries.Any(f =>
                   f.Id == d.FuelEntryId && f.Revision == d.FuelRevision && f.VehicleId == vehicleId && f.UnitId == unit)) ||
                ((d.State == "rejected" || d.State == "unmatched") && d.FuelEntryId == null && d.FuelRevision == null))
         orderby e.OccurredOnUtc descending, e.Id descending
         select new FuelCardReviewedItem(e.Id, e.OccurredOnUtc, e.Litres, e.Amount, e.Currency, d.State, d.Sequence))
        .Take(limit + 1);

    internal static IQueryable<FuelCardPendingItem> PendingFuelCards(FleetDbContext context, Guid vehicleId,
        Guid? unit, int limit, FuelCardPendingCursor? after)
    {
        // Only new evidence and the current explicitly unmatched disposition belong here.
        // A null link alone also includes rejected evidence. Historical decisions cannot reopen it.
        var query = DiscoveryRows(context, vehicleId, unit, limit, after)
            .Where(e =>
                (!context.FuelCardReviewHeads.Any(h => h.EvidenceId == e.Id) ||
                 context.FuelCardReviewHeads.Any(h => h.EvidenceId == e.Id && h.UnitId == unit && h.FuelEntryId == null &&
                     context.FuelCardDecisions.Any(d => d.Id == h.DecisionId && d.EvidenceId == e.Id &&
                         d.UnitId == unit && d.Sequence == h.Revision && d.State == "unmatched" && d.FuelEntryId == null))));

        return query.OrderByDescending(e => e.OccurredOnUtc).ThenByDescending(e => e.Id)
            .Take(limit + 1)
            .Select(e => new FuelCardPendingItem(e.Id, e.OccurredOnUtc, e.Litres, e.Amount, e.Currency));
    }
}
