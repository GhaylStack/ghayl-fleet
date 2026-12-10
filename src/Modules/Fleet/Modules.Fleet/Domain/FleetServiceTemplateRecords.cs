namespace GhaylFleet.Modules.Fleet.Domain;

public sealed class FleetServiceTemplate : FleetRecord
{
    private FleetServiceTemplate()
    {
    }

    internal FleetServiceTemplate(Guid? unitId) => UnitId = unitId;
}

public sealed class FleetServiceTemplateVersion : FleetRecord
{
    public Guid TemplateId { get; init; }
    public int Version { get; init; }
    public string Name { get; init; } = string.Empty;
    public int? IntervalDays { get; init; }
    public decimal? IntervalKm { get; init; }
    public decimal? IntervalEngineHours { get; init; }
    public string Priority { get; init; } = "normal";
    public bool BlocksOperation { get; init; }
}
