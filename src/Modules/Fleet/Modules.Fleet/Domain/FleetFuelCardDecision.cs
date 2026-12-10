using GhaylFleet.Modules.Auditing.Contracts;
using GhaylFleet.Modules.Fleet.Contracts;

namespace GhaylFleet.Modules.Fleet.Domain;

// Each decision describes the resulting disposition. Its predecessor preserves the
// prior link and revision even after a replacement, rejection reversal or unmatch.
internal sealed class FleetFuelCardDecision : FleetRecord, IAuditExempt
{
    public Guid EvidenceId { get; init; }
    public int EvidenceRevision { get; init; }
    public int VehicleRevision { get; init; }
    public int Sequence { get; init; }
    public Guid? PreviousDecisionId { get; init; }
    public Guid RequestId { get; init; }
    public Guid ReviewerId { get; init; }
    public DateTimeOffset ReviewedOnUtc { get; init; }
    public string Action { get; init; } = string.Empty;
    public string Reason { get; init; } = string.Empty;
    public string State { get; init; } = string.Empty;
    public Guid? FuelEntryId { get; init; }
    public int? FuelRevision { get; init; }

    internal bool Replays(ReviewFleetFuelCardRequest request, Guid actor) =>
        actor == ReviewerId && request == new ReviewFleetFuelCardRequest(
            EvidenceId, EvidenceRevision, VehicleRevision, Sequence - 1, PreviousDecisionId,
            RequestId, Action, Reason, FuelEntryId, FuelRevision);

    internal FleetFuelCardDecisionDto ToDto() =>
        new(Id, EvidenceId, Sequence, PreviousDecisionId, Action, Reason, State,
            FuelEntryId, FuelRevision, ReviewerId, ReviewedOnUtc);
}

// Only this projection changes. Its revision is the sequence of its latest decision.
internal sealed class FleetFuelCardReviewHead : FleetRecord, IAuditExempt
{
    public Guid EvidenceId { get; init; }
    public Guid DecisionId { get; set; }
    public Guid? FuelEntryId { get; set; }
}

internal static class FleetFuelCardReview
{
    internal static string NextState(ReviewFleetFuelCardRequest request, FleetFuelCardDecision? previous)
    {
        FleetRules.Revision(previous?.Sequence ?? 0, request.ExpectedSequence);
        if (request.PreviousDecisionId != previous?.Id)
            throw FleetRules.Conflict("This record changed. Refresh it before trying again.");
        if (request.RequestId == Guid.Empty || request.FuelEntryId == Guid.Empty ||
            request.FuelEntryId.HasValue != request.FuelRevision.HasValue || request.FuelRevision is <= 0)
            throw FleetRules.Invalid("Invalid fuel-card review.");

        bool linked = request.FuelEntryId.HasValue;
        return (previous?.State ?? "unmatched", request.Action, request.Reason) switch
        {
            ("unmatched", "match", "verified") when linked => "matched",
            ("unmatched", "reject", "duplicate" or "unrelated" or "disputed") when !linked => "rejected",
            ("matched", "unmatch", "wrong-link" or "disputed") when !linked => "unmatched",
            ("matched", "correct", "wrong-link") when linked && previous?.FuelEntryId != request.FuelEntryId => "matched",
            ("rejected", "correct", "reopen") when !linked => "unmatched",
            _ => throw FleetRules.Conflict("Invalid fuel-card review transition.")
        };
    }

    internal static bool Consistent(FleetFuelCardTransaction evidence, FleetFuelEntry entry, string workspaceCurrency) =>
        evidence.VehicleId == entry.VehicleId && evidence.UnitId == entry.UnitId &&
        evidence.Currency == workspaceCurrency && evidence.Amount == entry.TotalCost &&
        evidence.Litres == entry.Litres && evidence.OccurredOnUtc == entry.FilledOnUtc &&
        (evidence.OdometerKm == null || evidence.OdometerKm == entry.OdometerKm);
}
