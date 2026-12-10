namespace GhaylFleet.Modules.Fleet.Contracts;

public sealed record FleetOutlookRuleDto(
    Guid RuleId, int RuleRevision, Guid VehicleId, int VehicleRevision, bool Enabled, bool Retired,
    bool HasActiveWorkOrder, DateOnly? NextDueDate, decimal? NextDueOdometerKm,
    decimal? NextDueEngineHours, decimal OdometerKm, decimal EngineHours);

public sealed record FleetOutlookTripDto(
    Guid Id, int Revision, DateTimeOffset? StartedOnUtc, decimal? StartKm,
    DateTimeOffset? CompletedOnUtc, decimal? EndKm);

public sealed record FleetOutlookMaintenanceDto(
    Guid Id, int Revision, DateTimeOffset? ClosedOnUtc, decimal? CompletedKm);

// Only completed records visible to the requesting actor are included.
// A bounded response with status "coverage-limit" cannot support extrapolation.
public sealed record FleetOutlookEvidenceDto(
    DateTimeOffset AsOfUtc, DateTimeOffset WindowStartUtc, FleetOutlookRuleDto Rule,
    IReadOnlyList<FleetOutlookTripDto> Trips, IReadOnlyList<FleetOutlookMaintenanceDto> Maintenance);

public sealed record FleetOdometerProjectionDto(
    DateTimeOffset FirstReadingUtc, DateTimeOffset LastReadingUtc, decimal ObservedKm,
    decimal MeanKmPerElapsedDay, DateTimeOffset EstimatedThresholdUtc);

public sealed record FleetMaintenanceOutlookDto(
    string Method, string OdometerStatus, FleetOutlookEvidenceDto Evidence,
    FleetOdometerProjectionDto? OdometerProjection, string AiStatus);
