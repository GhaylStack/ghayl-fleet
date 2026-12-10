namespace GhaylFleet.Modules.Fleet.Contracts;

public sealed record FleetServiceTemplateDefinition(
    string Name,
    int? IntervalDays = null,
    decimal? IntervalKm = null,
    decimal? IntervalEngineHours = null,
    string Priority = "normal",
    bool BlocksOperation = false);

public sealed record CreateFleetServiceTemplateRequest(Guid? UnitId, FleetServiceTemplateDefinition Definition);

public sealed record PublishFleetServiceTemplateVersionRequest(int Revision, FleetServiceTemplateDefinition Definition);

public sealed record FleetServiceTemplateDto(
    Guid Id,
    Guid? UnitId,
    int Revision,
    FleetServiceTemplateVersionDto CurrentVersion);

public sealed record FleetServiceTemplateVersionDto(
    Guid TemplateId,
    int Version,
    FleetServiceTemplateDefinition Definition,
    DateTimeOffset CreatedOnUtc);
