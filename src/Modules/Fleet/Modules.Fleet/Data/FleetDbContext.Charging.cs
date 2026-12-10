using GhaylFleet.Modules.Fleet.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GhaylFleet.Modules.Fleet.Data;

public sealed partial class FleetDbContext
{
    public DbSet<FleetChargingEvent> ChargingEvents => Set<FleetChargingEvent>();
    public DbSet<FleetChargingRevision> ChargingRevisions => Set<FleetChargingRevision>();

    private static void ConfigureCharging(ModelBuilder modelBuilder)
    {
        var current = modelBuilder.Entity<FleetChargingEvent>();
        ConfigureChargingValues(current, "ChargingEvents");
        VehicleReference<FleetChargingEvent>(modelBuilder);
        current.Property(x => x.Source).HasMaxLength(32);
        current.HasIndex(x => new { x.TenantId, x.TransactionId }).IsUnique();
        current.HasIndex(x => new { x.TenantId, x.VehicleId, x.EndedOnUtc });
        current.ToTable("ChargingEvents", table =>
            table.HasCheckConstraint("CK_ChargingEvents_Transaction",
                "\"TransactionId\" <> '00000000-0000-0000-0000-000000000000'::uuid"));

        var revision = modelBuilder.Entity<FleetChargingRevision>();
        ConfigureChargingValues(revision, "ChargingRevisions");
        revision.Property(x => x.Reason).HasMaxLength(500);
        revision.HasOne<FleetChargingEvent>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.EventId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        revision.HasIndex(x => new { x.TenantId, x.EventId, x.EventRevision }).IsUnique();
        revision.ToTable("ChargingRevisions", table =>
            table.HasCheckConstraint("CK_ChargingRevisions_Reason",
                "(\"EventRevision\" = 1 AND \"Reason\" IS NULL) OR " +
                "(\"EventRevision\" > 1 AND \"Reason\" IS NOT NULL AND btrim(\"Reason\") <> '')"));
    }

    private static void ConfigureChargingValues<T>(EntityTypeBuilder<T> entity, string name) where T : FleetRecord
    {
        Configure(entity, name);
        entity.Property<string>(nameof(FleetChargingEvent.Currency)).HasMaxLength(3).IsRequired();
        entity.Property<string>(nameof(FleetChargingEvent.Location)).HasMaxLength(200);
        entity.ToTable(name, table =>
        {
            table.HasCheckConstraint($"CK_{name}_Energy", "\"EnergyKwh\" > 0 AND \"EnergyKwh\" <= 1000000000");
            table.HasCheckConstraint($"CK_{name}_Cost", "\"TotalCost\" BETWEEN 0 AND 1000000000");
            table.HasCheckConstraint($"CK_{name}_Currency", "\"Currency\" ~ '^[A-Z]{3}$'");
            table.HasCheckConstraint($"CK_{name}_Period",
                "isfinite(\"StartedOnUtc\") AND isfinite(\"EndedOnUtc\") AND \"EndedOnUtc\" > \"StartedOnUtc\" AND " +
                "\"EndedOnUtc\" - \"StartedOnUtc\" <= interval '366 days'");
            table.HasCheckConstraint($"CK_{name}_Offsets",
                "\"StartOffsetMinutes\" BETWEEN -840 AND 840 AND \"EndOffsetMinutes\" BETWEEN -840 AND 840");
        });
    }
}
