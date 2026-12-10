namespace GhaylFleet.Modules.Fleet.Contracts;

public sealed record FleetMaintenanceRuleTemplateSelection(Guid TemplateId, int Version, string Mode);

public sealed record FleetMaintenanceRuleTemplateSchedule(
    DateOnly? NextDueDate = null,
    decimal? NextDueOdometerKm = null,
    decimal? NextDueEngineHours = null);

public sealed record CreateFleetMaintenanceRuleFromTemplateRequest(
    Guid VehicleId,
    FleetMaintenanceRuleTemplateSelection Selection,
    FleetMaintenanceRuleTemplateSchedule? Schedule = null,
    bool Enabled = true);

public sealed record ApplyFleetMaintenanceRuleTemplateRequest(
    int Revision,
    FleetMaintenanceRuleTemplateSelection Selection,
    FleetMaintenanceRuleTemplateSchedule? Schedule = null);

public sealed record AdvanceFleetMaintenanceRuleTemplateRequest(
    int Revision,
    Guid TemplateId,
    int ExpectedTemplateVersion,
    int Version,
    FleetMaintenanceRuleTemplateSchedule? Schedule = null);

public sealed record DetachFleetMaintenanceRuleTemplateRequest(int Revision);

public sealed record FleetMaintenanceRuleTemplateBindingDto(string Mode, Guid? TemplateId, int? Version);
