namespace GhaylFleet.Modules.Fleet.Domain;

public sealed class FleetMaintenanceRule : FleetRecord
{
    public Guid VehicleId { get; internal set; }
    public string Name { get; internal set; } = string.Empty;
    public bool Enabled { get; internal set; } = true;
    public int? IntervalDays { get; internal set; }
    public decimal? IntervalKm { get; internal set; }
    public decimal? IntervalEngineHours { get; internal set; }
    public DateOnly? NextDueDate { get; internal set; }
    public decimal? NextDueOdometerKm { get; internal set; }
    public decimal? NextDueEngineHours { get; internal set; }
    public string Priority { get; internal set; } = "normal";
    public bool BlocksOperation { get; internal set; }
    public Guid? ActiveWorkOrderId { get; internal set; }
    public DateTimeOffset? LastCompletedOnUtc { get; internal set; }
    public decimal? LastCompletedOdometerKm { get; internal set; }
    public decimal? LastCompletedEngineHours { get; internal set; }
    public int GeneratedCount { get; internal set; }
}

public sealed class FleetMaintenanceOccurrence : FleetRecord
{
    public Guid RuleId { get; internal set; }
    public Guid VehicleId { get; internal set; }
    public Guid WorkOrderId { get; internal set; }
    public int Sequence { get; internal set; }
    public DateTimeOffset? ClosedOnUtc { get; internal set; }
    public string? Outcome { get; internal set; }
    public decimal? CompletedOdometerKm { get; internal set; }
    public decimal? CompletedEngineHours { get; internal set; }
}

public sealed class FleetMaintenanceRuleTemplateDecision : FleetRecord
{
    public Guid RuleId { get; init; }
    public Guid TemplateVersionId { get; init; }
    public int RuleRevision { get; init; }
    public int AfterOccurrenceSequence { get; init; }
    public string Action { get; init; } = string.Empty;

    internal bool IsFollowing => Action is "followed" or "advanced";
}
