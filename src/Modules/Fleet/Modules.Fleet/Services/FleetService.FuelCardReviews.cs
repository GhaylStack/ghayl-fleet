using GhaylFleet.Modules.Fleet.Contracts;
using GhaylFleet.Modules.Fleet.Domain;
using Microsoft.EntityFrameworkCore;

namespace GhaylFleet.Modules.Fleet.Services;

internal sealed record FuelCardHistoryItem(
    int Sequence, string Action, string Reason, string State, DateTimeOffset ReviewedOnUtc);
internal sealed record FuelCardHistoryPage(IReadOnlyList<FuelCardHistoryItem> Items, int? BeforeSequence);

public sealed partial class FleetService
{
    internal async Task<FuelCardHistoryPage> GetFuelCardHistoryAsync(Guid evidenceId, int? beforeSequence, CancellationToken ct)
    {
        const int limit = 20;
        var (evidence, vehicle) = await ReviewOwnerAsync(evidenceId, ct).ConfigureAwait(false);
        int revision = vehicle.Revision;
        // Only closed action codes and dates are exposed. Never project actor, entry or source identifiers.
        var query = db.FuelCardDecisions.AsNoTracking()
            .Where(x => x.EvidenceId == evidenceId && x.UnitId == evidence.UnitId);
        if (beforeSequence is int cursor) query = query.Where(x => x.Sequence < cursor);
        var rows = await query.OrderByDescending(x => x.Sequence).Take(limit + 1)
            .Select(x => new FuelCardHistoryItem(x.Sequence, x.Action, x.Reason, x.State, x.ReviewedOnUtc))
            .ToArrayAsync(ct).ConfigureAwait(false);
        var (_, currentVehicle) = await ReviewOwnerAsync(evidenceId, ct).ConfigureAwait(false);
        FleetRules.Revision(currentVehicle.Revision, revision);
        return rows.Length > limit ? new(rows[..limit], rows[limit - 1].Sequence) : new(rows, null);
    }

    // A bounded preview can establish ambiguity from two examples. Confirmation
    // independently resolves every supplied ID under the tenant writer lock.
    internal async Task<FleetFuelCardReviewDto> GetFuelCardReviewAsync(Guid evidenceId, CancellationToken ct)
    {
        var (evidence, vehicle) = await ReviewOwnerAsync(evidenceId, ct).ConfigureAwait(false);
        // CurrentOwnerAsync refreshes a tracked vehicle in place on the second check.
        int vehicleRevision = vehicle.Revision;
        var head = await db.FuelCardReviewHeads.AsNoTracking()
            .SingleOrDefaultAsync(x => x.EvidenceId == evidence.Id, ct).ConfigureAwait(false);
        var previous = await CurrentReviewAsync(evidence, head, ct).ConfigureAwait(false);
        string currency = await ReviewCurrencyAsync(ct).ConfigureAwait(false);
        var candidates = await db.FuelEntries.AsNoTracking().Where(x => x.VehicleId == evidence.VehicleId && x.UnitId == evidence.UnitId &&
                evidence.Currency == currency && x.FilledOnUtc == evidence.OccurredOnUtc &&
                x.TotalCost == evidence.Amount && x.Litres == evidence.Litres &&
                (evidence.OdometerKm == null || x.OdometerKm == evidence.OdometerKm))
            .OrderBy(x => x.Id).Take(2)
            .Select(x => new FleetFuelCardCandidateDto(x.Id, x.Revision,
                db.FuelCardReviewHeads.Any(h => h.FuelEntryId == x.Id)))
            .ToArrayAsync(ct).ConfigureAwait(false);
        var (_, currentVehicle) = await ReviewOwnerAsync(evidenceId, ct).ConfigureAwait(false);
        FleetRules.Revision(currentVehicle.Revision, vehicleRevision);
        string status = candidates.Length switch
        {
            0 => "unmatched",
            1 when candidates[0].AlreadyLinked && previous?.FuelEntryId != candidates[0].FuelEntryId => "conflict",
            1 => "single",
            _ => "ambiguous"
        };
        return new(evidence.Id, evidence.Revision, vehicleRevision, previous?.ToDto(), status, candidates);
    }

    // Explicit review only. No candidate is selected from amounts or timestamps.
    internal Task<FleetFuelCardDecisionDto> ReviewFuelCardAsync(ReviewFleetFuelCardRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        return writer.WriteAsync(async () =>
        {
            var (evidence, vehicle) = await ReviewOwnerAsync(request.EvidenceId, ct).ConfigureAwait(false);
            var requestedFuel = await ReviewFuelAsync(evidence, request.FuelEntryId, ct).ConfigureAwait(false);

            // A retry can arrive after another decision. Return its original receipt only
            // to its original reviewer after reauthorizing the evidence and linked record.
            var replay = await db.FuelCardDecisions.AsNoTracking()
                .SingleOrDefaultAsync(x => x.RequestId == request.RequestId, ct).ConfigureAwait(false);
            if (replay is not null)
            {
                if (replay.UnitId != evidence.UnitId || !replay.Replays(request, access.Actor))
                    throw FleetRules.Conflict("Fuel-card review conflicts with existing history.");
                return replay.ToDto();
            }

            FleetRules.Revision(evidence.Revision, request.EvidenceRevision);
            FleetRules.Revision(vehicle.Revision, request.VehicleRevision);
            var head = await db.FuelCardReviewHeads
                .SingleOrDefaultAsync(x => x.EvidenceId == evidence.Id, ct).ConfigureAwait(false);
            // The request context may have tracked an earlier review before acquiring the lock.
            if (head is not null) await db.Entry(head).ReloadAsync(ct).ConfigureAwait(false);
            var previous = await CurrentReviewAsync(evidence, head, ct).ConfigureAwait(false);
            string state = FleetFuelCardReview.NextState(request, previous);
            if (requestedFuel is not null)
                await CheckReviewMatchAsync(evidence, requestedFuel, request.FuelRevision, ct).ConfigureAwait(false);

            // The host interceptor overwrites CreatedOnUtc during persistence. Keep the
            // review instant independently at PostgreSQL precision for stable retries.
            var reviewed = Now;
            var decision = writer.New(new FleetFuelCardDecision
            {
                UnitId = evidence.UnitId, EvidenceId = evidence.Id, EvidenceRevision = evidence.Revision,
                VehicleRevision = vehicle.Revision, Sequence = checked(request.ExpectedSequence + 1),
                PreviousDecisionId = previous?.Id, RequestId = request.RequestId, ReviewerId = access.Actor,
                ReviewedOnUtc = reviewed.AddTicks(-(reviewed.Ticks % TimeSpan.TicksPerMicrosecond)),
                Action = request.Action, Reason = request.Reason, State = state,
                FuelEntryId = requestedFuel?.Id, FuelRevision = requestedFuel?.Revision
            });
            db.FuelCardDecisions.Add(decision);
            if (head is null)
            {
                head = writer.New(new FleetFuelCardReviewHead { UnitId = evidence.UnitId, EvidenceId = evidence.Id });
                db.FuelCardReviewHeads.Add(head);
            }
            else
            {
                writer.Changed(head);
            }

            head.DecisionId = decision.Id;
            head.FuelEntryId = decision.FuelEntryId;
            writer.Record(decision, "fuel-card-decision", decision.Action, string.Empty);
            return decision.ToDto();
        }, ct);
    }

    private async Task<(FleetFuelCardTransaction Evidence, FleetVehicle Vehicle)> ReviewOwnerAsync(
        Guid evidenceId, CancellationToken ct)
    {
        await access.RequireCurrentPermissionAsync(FleetPermissions.Manage, ct).ConfigureAwait(false);
        var binding = await db.FuelCardTransactions.AsNoTracking().Where(x => x.Id == evidenceId)
            .Select(x => new { x.VehicleId, x.UnitId }).SingleOrDefaultAsync(ct).ConfigureAwait(false)
            ?? throw FleetRules.Missing();
        var vehicle = await access.CurrentOwnerAsync(binding.VehicleId, FleetPermissions.Manage,
            requireAllForShared: true, ct).ConfigureAwait(false);
        if (vehicle.UnitId != binding.UnitId || vehicle.TechnicalStatus == "retired" || vehicle.FuelType == "electric")
            throw FleetRules.Missing();
        var evidence = await db.FuelCardTransactions.AsNoTracking().SingleOrDefaultAsync(x =>
            x.Id == evidenceId && x.VehicleId == binding.VehicleId && x.UnitId == binding.UnitId, ct)
            .ConfigureAwait(false) ?? throw FleetRules.Missing();
        return (evidence, vehicle);
    }

    private async Task<FleetFuelEntry?> ReviewFuelAsync(FleetFuelCardTransaction evidence, Guid? fuelId, CancellationToken ct)
    {
        if (fuelId is null) return null;
        return await db.FuelEntries.AsNoTracking().SingleOrDefaultAsync(x => x.Id == fuelId &&
            x.VehicleId == evidence.VehicleId && x.UnitId == evidence.UnitId, ct).ConfigureAwait(false)
            ?? throw FleetRules.Missing();
    }

    private async Task<FleetFuelCardDecision?> CurrentReviewAsync(
        FleetFuelCardTransaction evidence, FleetFuelCardReviewHead? head, CancellationToken ct)
    {
        if (head is null) return null;
        var current = await db.FuelCardDecisions.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == head.DecisionId && x.EvidenceId == evidence.Id, ct)
            .ConfigureAwait(false) ?? throw FleetRules.Missing();
        if (head.UnitId != evidence.UnitId || current.UnitId != evidence.UnitId ||
            head.Revision != current.Sequence || head.FuelEntryId != current.FuelEntryId)
            throw FleetRules.Missing();
        var oldFuel = await ReviewFuelAsync(evidence, current.FuelEntryId, ct).ConfigureAwait(false);
        if (oldFuel is not null) FleetRules.Revision(oldFuel.Revision, current.FuelRevision);
        return current;
    }

    private async Task CheckReviewMatchAsync(
        FleetFuelCardTransaction evidence, FleetFuelEntry fuel, int? revision, CancellationToken ct)
    {
        FleetRules.Revision(fuel.Revision, revision);
        string currency = await ReviewCurrencyAsync(ct).ConfigureAwait(false);
        if (!FleetFuelCardReview.Consistent(evidence, fuel, currency))
            throw FleetRules.Conflict("Fuel-card evidence differs from the selected entry.");
        if (await db.FuelCardReviewHeads.AnyAsync(x => x.FuelEntryId == fuel.Id, ct).ConfigureAwait(false))
            throw FleetRules.Conflict("Fuel-card review conflicts with existing history.");
    }

    private async Task<string> ReviewCurrencyAsync(CancellationToken ct) =>
        await db.Settings.AsNoTracking().Select(x => x.Currency)
            .SingleOrDefaultAsync(ct).ConfigureAwait(false) ?? new FleetSettings().Currency;
}
