using GhaylFleet.Modules.Fleet.Data;
using GhaylFleet.Modules.Fleet.Domain;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using Xunit;

namespace Fleet.Tests;

public sealed class FleetModelTests
{
    [Fact]
    public void Every_fleet_record_has_tenant_isolation_and_revision_concurrency()
    {
        using var db = new FleetDbContextFactory().CreateDbContext([]);
        var entities = db.Model.GetEntityTypes().ToArray();
        entities.Length.ShouldBe(19);
        foreach (var entity in entities)
        {
            entity.FindAnnotation("Finbuckle:MultiTenant").ShouldNotBeNull(entity.Name);
            entity.FindProperty(nameof(FleetRecord.TenantId))!.IsNullable.ShouldBeFalse(entity.Name);
            entity.FindProperty(nameof(FleetRecord.Revision))!.IsConcurrencyToken.ShouldBeTrue(entity.Name);
            foreach (var foreignKey in entity.GetForeignKeys())
                foreignKey.Properties.Select(x => x.Name).ShouldContain(nameof(FleetRecord.TenantId));
        }
    }

    [Fact]
    public void Explicit_migration_snapshot_matches_the_current_fleet_model()
    {
        using var db = new FleetDbContextFactory().CreateDbContext([]);
        db.Database.GetMigrations().ShouldNotBeEmpty();
        db.Database.HasPendingModelChanges().ShouldBeFalse();
    }
}
