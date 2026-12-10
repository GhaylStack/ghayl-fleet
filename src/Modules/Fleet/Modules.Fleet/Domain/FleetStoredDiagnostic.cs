using GhaylFleet.Modules.Auditing.Contracts;

namespace GhaylFleet.Modules.Fleet.Domain;

// The normalized typed snapshot is the only retained payload. Never duplicate it
// in generic entity-diff auditing. Expiry is anchored to the oldest included event.
internal sealed class FleetStoredDiagnostic : FleetRecord, IAuditExempt
{
    public Guid MappingId { get; init; }
    public int MappingRevision { get; init; }
    public Guid InstallationId { get; init; }
    public Guid VehicleId { get; init; }
    public long DeviceId { get; init; }
    public Guid ApprovalId { get; init; }
    public Guid RetentionPolicyId { get; init; }
    public string CaptureId { get; init; } = string.Empty;
    public DateTimeOffset EarliestEventUtc { get; init; }
    public DateTimeOffset EventTimeUtc { get; init; }
    public DateTimeOffset ProviderReceivedUtc { get; init; }
    public DateTimeOffset FirstObservedUtc { get; init; }
    public DateTimeOffset ExpiresUtc { get; init; }
    public Guid RecordedById { get; init; }
    public string ProfileDigest { get; init; } = string.Empty;
    public string SourceDigest { get; init; } = string.Empty;
    public string SnapshotJson { get; init; } = string.Empty;

    public override string ToString() => nameof(FleetStoredDiagnostic);
}
