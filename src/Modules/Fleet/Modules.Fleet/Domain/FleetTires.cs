using GhaylFleet.Modules.Auditing.Contracts;

namespace GhaylFleet.Modules.Fleet.Domain;

public sealed class FleetTire : FleetRecord, IAuditExempt
{
    public string SerialNumber { get; init; } = string.Empty;
    public string SerialKey { get; init; } = string.Empty;
    public Guid? StockIssueId { get; init; }
    public string? ExternalReference { get; init; }
    public Guid? ActiveVehicleId { get; internal set; }
    public string? ActivePosition { get; internal set; }
}

public sealed class FleetTireEvent : FleetRecord, IAuditExempt
{
    public Guid BatchId { get; init; }
    public Guid TireId { get; init; }
    public Guid VehicleId { get; init; }
    public Guid? VehicleUnitId { get; init; }
    public Guid? WorkOrderId { get; init; }
    public string Action { get; init; } = string.Empty;
    public string? PreviousPosition { get; init; }
    public string? NextPosition { get; init; }
    public int TireRevision { get; init; }
}
