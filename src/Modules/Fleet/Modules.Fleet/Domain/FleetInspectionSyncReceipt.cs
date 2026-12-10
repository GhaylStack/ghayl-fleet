using GhaylFleet.Modules.Auditing.Contracts;

namespace GhaylFleet.Modules.Fleet.Domain;

public sealed class FleetInspectionSyncReceipt : FleetRecord, IAuditExempt
{
    public Guid OperationId { get; init; }
    public Guid InspectionId { get; init; }
    public string Digest { get; init; } = string.Empty;
}
