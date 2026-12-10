using GhaylFleet.Modules.Fleet.Data;
using GhaylFleet.Modules.Fleet.Domain;
using Microsoft.EntityFrameworkCore;

namespace GhaylFleet.Modules.Fleet.Services;

public sealed class FleetWriter(FleetDbContext db, FleetAccess access, TimeProvider clock)
{
    internal DateTimeOffset Now => clock.GetUtcNow();
    internal Task<T> WriteAsync<T>(Func<Task<T>> change, CancellationToken ct) =>
        LockedAsync(change, save: true, ct);

    internal Task<T> ReadLockedAsync<T>(Func<Task<T>> read, CancellationToken ct) =>
        LockedAsync(read, save: false, ct);

    private async Task<T> LockedAsync<T>(Func<Task<T>> change, bool save, CancellationToken ct)
    {
        string tenant = access.Tenant;
        await using var tx = await db.Database.BeginTransactionAsync(ct).ConfigureAwait(false);
        // Shares Organizations' lock: permission changes, booking overlap checks and inventory
        // balance checks are serialized in one tenant without blocking unrelated workspaces.
        await db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(hashtextextended({tenant}, 4104))", ct).ConfigureAwait(false);
        T result = await change().ConfigureAwait(false);
        if (save) await db.SaveChangesAsync(ct).ConfigureAwait(false);
        await tx.CommitAsync(ct).ConfigureAwait(false);
        return result;
    }

    internal T New<T>(T entity) where T : FleetRecord
    {
        entity.TenantId = access.Tenant;
        entity.CreatedOnUtc = Now;
        entity.CreatedBy = access.Actor.ToString();
        entity.Revision = 1;
        return entity;
    }

    internal void Changed(FleetRecord entity)
    {
        entity.Revision++;
        entity.LastModifiedOnUtc = Now;
        entity.LastModifiedBy = access.Actor.ToString();
    }

    internal void Record(FleetRecord entity, string type, string action, string summary) =>
        db.Activity.Add(New(new FleetActivity
        {
            UnitId = entity.UnitId, EntityId = entity.Id, EntityType = type,
            Action = action, Summary = summary
        }));
}
