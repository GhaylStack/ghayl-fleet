using GhaylFleet.Modules.Fleet.Contracts;
using GhaylFleet.Modules.Fleet.Data;
using Microsoft.EntityFrameworkCore;

namespace GhaylFleet.Modules.Fleet.Services;

// Host-only entry point: the job establishes the tenant before resolving this scoped service.
// It is not an alternative authenticated Fleet API and does not change FleetAccess.
internal sealed class FleetAutomationRunner(FleetDbContext db, TimeProvider clock)
{
    // Commit expiry separately so a failed maintenance rule cannot roll back erasure.
    internal async Task ExpireAsync(string expectedTenant, CancellationToken ct)
    {
        FleetAutomationEngine.ValidateTenant(db, expectedTenant);
        var cutoff = clock.GetUtcNow();
        var expired = db.StoredDiagnostics.Where(x => x.TenantId == expectedTenant && x.ExpiresUtc <= cutoff);
        var batch = expired.OrderBy(x => x.ExpiresUtc).ThenBy(x => x.Id).Take(500).Select(x => x.Id);
        await expired.Where(x => batch.Contains(x.Id)).ExecuteDeleteAsync(ct).ConfigureAwait(false);
    }

    internal async Task<FleetMaintenanceRunDto> RunAsync(string expectedTenant, CancellationToken ct)
    {
        FleetAutomationEngine.ValidateTenant(db, expectedTenant);
        await using var transaction = await db.Database.BeginTransactionAsync(ct).ConfigureAwait(false);
        await db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(hashtextextended({expectedTenant}, 4104))", ct).ConfigureAwait(false);
        var result = await new FleetAutomationEngine(db, clock)
            .RunAsync(db.Vehicles, db.MaintenanceRules, expectedTenant, "fleet-automation", ct).ConfigureAwait(false);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        await transaction.CommitAsync(ct).ConfigureAwait(false);
        return result;
    }
}
