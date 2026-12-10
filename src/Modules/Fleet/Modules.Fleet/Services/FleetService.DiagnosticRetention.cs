using GhaylFleet.Modules.Fleet.Contracts;
using Microsoft.EntityFrameworkCore;

namespace GhaylFleet.Modules.Fleet.Services;

public sealed partial class FleetService
{
    // One explicit local batch. Expiry survives mapping revocation and owner transfer.
    // Never accept a tenant, caller-supplied cutoff, or provider deletion instruction.
    internal Task<int> PurgeExpiredDiagnosticsAsync(int batchSize, CancellationToken ct)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(batchSize, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(batchSize, 100);
        return writer.WriteAsync(async () =>
        {
            await access.RequireCurrentWorkspaceAsync(FleetPermissions.Manage, ct).ConfigureAwait(false);
            // ExecuteDelete bypasses tracking. Require a clean scope so no deleted
            // snapshot remains tracked and FleetWriter cannot flush unrelated edits.
            if (db.ChangeTracker.HasChanges() || db.StoredDiagnostics.Local.Count != 0)
                throw new InvalidOperationException("Diagnostic expiry requires a clean context.");

            var tenant = access.Tenant;
            var cutoff = MappingClock();
            var expired = db.StoredDiagnostics.Where(x => x.TenantId == tenant && x.ExpiresUtc <= cutoff);
            var batch = expired.OrderBy(x => x.ExpiresUtc).ThenBy(x => x.Id).Take(batchSize).Select(x => x.Id);
            return await expired.Where(x => batch.Contains(x.Id)).ExecuteDeleteAsync(ct).ConfigureAwait(false);
        }, ct);
    }
}
