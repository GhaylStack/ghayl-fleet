namespace GhaylFleet.Modules.Fleet.Contracts;

public sealed record SaveFleetMaintenanceRuleRequest(
    Guid VehicleId,
    string Name,
    int? IntervalDays = null,
    decimal? IntervalKm = null,
    decimal? IntervalEngineHours = null,
    DateOnly? NextDueDate = null,
    decimal? NextDueOdometerKm = null,
    decimal? NextDueEngineHours = null,
    string Priority = "normal",
    bool BlocksOperation = false,
    bool Enabled = true,
    int? Revision = null);

public sealed record FleetMaintenanceRuleDto(
    Guid Id,
    Guid VehicleId,
    Guid? UnitId,
    string Name,
    bool Enabled,
    int? IntervalDays,
    decimal? IntervalKm,
    decimal? IntervalEngineHours,
    DateOnly? NextDueDate,
    decimal? NextDueOdometerKm,
    decimal? NextDueEngineHours,
    string Priority,
    bool BlocksOperation,
    Guid? ActiveWorkOrderId,
    string? ActiveWorkOrderReference,
    DateTimeOffset? LastCompletedOnUtc,
    decimal? LastCompletedOdometerKm,
    decimal? LastCompletedEngineHours,
    int GeneratedCount,
    IReadOnlyList<string> DueReasons,
    int Revision);

public sealed record RunFleetMaintenanceRulesRequest(Guid? VehicleId = null);

public sealed record FleetMaintenanceRunDto(
    int EvaluatedCount,
    int CreatedCount,
    int SkippedActiveCount,
    int SkippedRetiredCount,
    IReadOnlyList<Guid> WorkOrderIds);
