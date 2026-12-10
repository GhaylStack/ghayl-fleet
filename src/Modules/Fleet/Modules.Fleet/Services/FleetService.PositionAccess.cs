using System.Net;
using GhaylFleet.Framework.Core.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace GhaylFleet.Modules.Fleet.Services;

// Local server policy only. Independently verify installation, capability, consent and
// retention for this exact mapping. Return null on absence, ambiguity or withdrawal.
// Advance PolicyRevision on every change, including reinstatement. Never perform I/O
// against the provider here or derive approval from the mapping's opaque IDs.
internal interface IFleetDeviceApprovalRegistry
{
    FleetLiveDeviceApproval? Resolve(FleetDeviceAuthorization mapping);
}

public sealed partial class FleetService
{
    // One scoped adapter per approved installation. The reader calls it before and
    // after provider I/O and compares the complete grant. Neither call spans that I/O.
    internal IFleetPositionAccess PositionAccess(ApprovedFleetInstallation installation,
        IFleetDeviceApprovalRegistry? registry) => new CurrentPositionAccess(this, installation, registry);

    private sealed class CurrentPositionAccess(FleetService service, ApprovedFleetInstallation installation,
        IFleetDeviceApprovalRegistry? registry) : IFleetPositionAccess
    {
        public Task<FleetPositionGrant?> ResolveAsync(Guid vehicleId, DateTimeOffset fromUtc,
            DateTimeOffset toUtc, CancellationToken ct) =>
            service.ResolvePositionGrantAsync(installation, registry, vehicleId, fromUtc, toUtc, ct);
    }

    private async Task<FleetPositionGrant?> ResolvePositionGrantAsync(ApprovedFleetInstallation installation,
        IFleetDeviceApprovalRegistry? registry, Guid vehicleId, DateTimeOffset fromUtc, DateTimeOffset toUtc, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (registry is null || db.Database.CurrentTransaction is not null) return null;

        try
        {
            return await writer.ReadLockedAsync(async () =>
            {
                var mapping = await ResolveDeviceMappingAsync(installation, vehicleId, FleetDeviceCapability.Position,
                    fromUtc, toUtc, ct).ConfigureAwait(false);
                var window = await db.DeviceMappings.AsNoTracking()
                    .Where(x => x.Id == mapping.MappingId && x.Revision == mapping.Revision && x.RevokedOnUtc == null)
                    .Select(x => new { x.FromUtc, x.UntilUtc }).SingleOrDefaultAsync(ct).ConfigureAwait(false);
                if (window is null) return null;
                var approval = registry.Resolve(mapping);
                return BindPositionGrant(mapping, window.FromUtc, window.UntilUtc, approval, fromUtc, toUtc, Now);
            }, ct).ConfigureAwait(false);
        }
        catch (CustomException ex) when (ex.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.NotFound)
        {
            ct.ThrowIfCancellationRequested();
            return null;
        }
    }

    internal static FleetPositionGrant? BindPositionGrant(FleetDeviceAuthorization mapping,
        DateTimeOffset mappedFromUtc, DateTimeOffset mappedUntilUtc, FleetLiveDeviceApproval? approval,
        DateTimeOffset fromUtc, DateTimeOffset toUtc, DateTimeOffset now)
    {
        if (approval is null || approval.Mapping != mapping || mappedFromUtc == default ||
            !approval.Covers(FleetDeviceCapability.Position, fromUtc, toUtc, now) ||
            !approval.Matches(mapping.TenantId, mapping.InstallationId, mapping.VehicleId, mapping.DeviceId,
                mapping.MappingId, mapping.Revision)) return null;

        // Preserve the earlier exclusive expiry for the reader's final time check.
        var effective = approval with
        {
            FromInclusiveUtc = mappedFromUtc > approval.FromInclusiveUtc ? mappedFromUtc : approval.FromInclusiveUtc,
            UntilExclusiveUtc = mappedUntilUtc < approval.UntilExclusiveUtc ? mappedUntilUtc : approval.UntilExclusiveUtc
        };
        if (!effective.Covers(FleetDeviceCapability.Position, fromUtc, toUtc, now)) return null;
        return new(mapping.TenantId, mapping.InstallationId, mapping.VehicleId, mapping.DeviceId, mapping.Revision)
        {
            MappingId = mapping.MappingId,
            Authority = effective
        };
    }
}
