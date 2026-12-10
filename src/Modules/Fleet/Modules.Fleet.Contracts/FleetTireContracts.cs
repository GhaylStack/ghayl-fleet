namespace GhaylFleet.Modules.Fleet.Contracts;

public sealed record RegisterFleetTireRequest(
    Guid? UnitId, string SerialNumber, Guid? StockIssueId = null, string? ExternalReference = null);

public sealed record FleetTirePositionChange(Guid TireId, int Revision, string? Position);

public sealed record ChangeFleetTiresRequest(IReadOnlyList<FleetTirePositionChange> Changes, Guid? WorkOrderId = null);

public sealed record FleetTireDto(
    Guid Id, Guid? UnitId, string SerialNumber, Guid? StockIssueId, string? ExternalReference,
    Guid? ActiveVehicleId, string? ActivePosition, int Revision);

public sealed record FleetTireEventDto(
    Guid Id, Guid BatchId, Guid TireId, Guid VehicleId, Guid? UnitId, Guid? VehicleUnitId,
    Guid? WorkOrderId, string Action, string? PreviousPosition, string? NextPosition,
    int TireRevision, DateTimeOffset RecordedOnUtc, string? RecordedBy);
