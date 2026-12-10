namespace GhaylFleet.Modules.Fleet.Contracts;

// Only surrogate IDs and closed action/reason codes cross this internal review boundary.
public sealed record ReviewFleetFuelCardRequest(
    Guid EvidenceId, int EvidenceRevision, int VehicleRevision, int ExpectedSequence,
    Guid? PreviousDecisionId, Guid RequestId, string Action, string Reason,
    Guid? FuelEntryId = null, int? FuelRevision = null)
{
    public override string ToString() => nameof(ReviewFleetFuelCardRequest);
}

public sealed record FleetFuelCardDecisionDto(
    Guid Id, Guid EvidenceId, int Sequence, Guid? PreviousDecisionId, string Action, string Reason,
    string State, Guid? FuelEntryId, int? FuelRevision, Guid ReviewerId, DateTimeOffset ReviewedOnUtc);

public sealed record FleetFuelCardCandidateDto(Guid FuelEntryId, int Revision, bool AlreadyLinked);

public sealed record FleetFuelCardReviewDto(
    Guid EvidenceId, int EvidenceRevision, int VehicleRevision, FleetFuelCardDecisionDto? Latest,
    string CandidateStatus, IReadOnlyList<FleetFuelCardCandidateDto> Candidates);
