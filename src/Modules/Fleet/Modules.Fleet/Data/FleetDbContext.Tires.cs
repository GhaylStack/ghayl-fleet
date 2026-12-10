using GhaylFleet.Modules.Fleet.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace GhaylFleet.Modules.Fleet.Data;

public sealed partial class FleetDbContext
{
    private static void ConfigureTires(ModelBuilder modelBuilder)
    {
        var tire = modelBuilder.Entity<FleetTire>();
        Configure(tire, "Tires");
        tire.Property(x => x.SerialNumber).HasMaxLength(100).Metadata.SetAfterSaveBehavior(PropertySaveBehavior.Throw);
        tire.Property(x => x.SerialKey).HasMaxLength(100).Metadata.SetAfterSaveBehavior(PropertySaveBehavior.Throw);
        tire.Property(x => x.ExternalReference).HasMaxLength(200).Metadata.SetAfterSaveBehavior(PropertySaveBehavior.Throw);
        tire.Property(x => x.StockIssueId).Metadata.SetAfterSaveBehavior(PropertySaveBehavior.Throw);
        tire.Property(x => x.UnitId).Metadata.SetAfterSaveBehavior(PropertySaveBehavior.Throw);
        tire.Property(x => x.ActivePosition).HasMaxLength(32);
        tire.HasOne<FleetVehicle>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.ActiveVehicleId }).HasPrincipalKey(x => new { x.TenantId, x.Id })
            .OnDelete(DeleteBehavior.Restrict);
        tire.HasOne<FleetStockMovement>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.StockIssueId }).HasPrincipalKey(x => new { x.TenantId, x.Id })
            .OnDelete(DeleteBehavior.Restrict);
        tire.HasIndex(x => new { x.TenantId, x.SerialKey }).IsUnique();
        tire.HasIndex(x => new { x.TenantId, x.StockIssueId }).IsUnique();
        tire.HasIndex(x => new { x.TenantId, x.ActiveVehicleId, x.ActivePosition }).IsUnique();
        tire.ToTable("Tires", table =>
        {
            table.HasCheckConstraint("CK_Tires_Provenance", """
                ("StockIssueId" IS NOT NULL AND "ExternalReference" IS NULL)
                OR ("StockIssueId" IS NULL AND "ExternalReference" IS NOT NULL AND btrim("ExternalReference") <> '')
                """);
            table.HasCheckConstraint("CK_Tires_Position", """
                ("ActiveVehicleId" IS NULL AND "ActivePosition" IS NULL)
                OR ("ActiveVehicleId" IS NOT NULL AND "ActivePosition" IS NOT NULL
                    AND "ActivePosition" ~ '^[A-Z0-9][A-Z0-9-]{0,31}$')
                """);
        });

        var history = modelBuilder.Entity<FleetTireEvent>();
        Configure(history, "TireEvents");
        history.Property(x => x.Action).HasMaxLength(8);
        history.Property(x => x.PreviousPosition).HasMaxLength(32);
        history.Property(x => x.NextPosition).HasMaxLength(32);
        history.HasOne<FleetTire>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.TireId }).HasPrincipalKey(x => new { x.TenantId, x.Id })
            .OnDelete(DeleteBehavior.Restrict);
        history.HasOne<FleetVehicle>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.VehicleId }).HasPrincipalKey(x => new { x.TenantId, x.Id })
            .OnDelete(DeleteBehavior.Restrict);
        history.HasOne<FleetWorkOrder>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.WorkOrderId }).HasPrincipalKey(x => new { x.TenantId, x.Id })
            .OnDelete(DeleteBehavior.Restrict);
        history.HasIndex(x => new { x.TenantId, x.TireId, x.TireRevision }).IsUnique();
        history.ToTable("TireEvents", table =>
        {
            table.HasCheckConstraint("CK_TireEvents_Change", """
                "TireRevision" > 1 AND
                (("Action" = 'install' AND "PreviousPosition" IS NULL AND "NextPosition" IS NOT NULL)
                 OR ("Action" = 'rotate' AND "PreviousPosition" IS NOT NULL AND "NextPosition" IS NOT NULL
                    AND "PreviousPosition" <> "NextPosition")
                 OR ("Action" = 'remove' AND "PreviousPosition" IS NOT NULL AND "NextPosition" IS NULL))
                """);
        });
        foreach (var property in history.Metadata.GetProperties())
            property.SetAfterSaveBehavior(PropertySaveBehavior.Throw);
    }
}
