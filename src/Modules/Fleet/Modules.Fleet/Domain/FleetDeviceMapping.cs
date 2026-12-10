using GhaylFleet.Modules.Auditing.Contracts;

namespace GhaylFleet.Modules.Fleet.Domain;

// The mapping itself is the restricted decision record. Never copy device or approval
// identifiers to the generic change stream or the ordinary Fleet activity feed.
internal sealed class FleetDeviceMapping : FleetRecord, IAuditExempt
{
    public Guid InstallationId { get; init; }
    public long DeviceId { get; init; }
    public Guid VehicleId { get; init; }
    public DateTimeOffset FromUtc { get; init; }
    public DateTimeOffset UntilUtc { get; init; }
    public Guid? PositionApprovalId { get; init; }
    public Guid? DiagnosticsApprovalId { get; init; }
    public Guid RetentionPolicyId { get; init; }
    public Guid? ReplacesId { get; init; }
    public DateTimeOffset? RevokedOnUtc { get; internal set; }
    public string? Closure { get; internal set; }
}
