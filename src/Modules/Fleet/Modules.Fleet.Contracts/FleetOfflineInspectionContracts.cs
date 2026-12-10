namespace GhaylFleet.Modules.Fleet.Contracts;

public sealed record FleetOfflineInspectionGrant(Guid VehicleId, int ExpectedVehicleRevision, string CaptureGrant);
public sealed record SubmitFleetInspectionRequest(Guid OperationId, int ExpectedVehicleRevision,
    string CaptureGrant, CreateFleetInspectionRequest Inspection);
