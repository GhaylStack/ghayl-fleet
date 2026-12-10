namespace GhaylFleet.Modules.Fleet.Services;

// Only a server resolver may supply this snapshot. Resolve current owner authority
// and independently verified registry policy on every call. Bind the intersection
// of their validity intervals and change PolicyRevision on any policy change,
// including revocation and reapproval. Never infer approval from an opaque ID.
internal sealed record FleetLiveDeviceApproval(FleetDeviceAuthorization Mapping, long PolicyRevision,
    DateTimeOffset FromInclusiveUtc, DateTimeOffset UntilExclusiveUtc)
{
    public override string ToString() => nameof(FleetLiveDeviceApproval);

    internal bool Matches(string tenant, Guid installation, Guid vehicle, long device, Guid? mappingId, long revision) =>
        Mapping is not null && Mapping.TenantId == tenant && Mapping.InstallationId == installation &&
        Mapping.VehicleId == vehicle && Mapping.DeviceId == device && Mapping.MappingId != Guid.Empty &&
        Mapping.MappingId == mappingId && Mapping.Revision == revision && revision > 0;

    internal bool Covers(FleetDeviceCapability capability, DateTimeOffset start, DateTimeOffset end, DateTimeOffset now) =>
        Mapping is not null && Mapping.Capability == capability && Mapping.ActorId != Guid.Empty &&
        Mapping.UnitId != Guid.Empty && Mapping.ApprovalId != Guid.Empty && Mapping.RetentionPolicyId != Guid.Empty &&
        PolicyRevision > 0 && FromInclusiveUtc != default && FromInclusiveUtc <= start &&
        start <= end && end <= now && now < UntilExclusiveUtc;
}
