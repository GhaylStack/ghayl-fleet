using GhaylFleet.Modules.Fleet.Domain;
using Microsoft.EntityFrameworkCore;

namespace GhaylFleet.Modules.Fleet.Data;

public sealed partial class FleetDbContext
{
    public DbSet<FleetExpense> Expenses => Set<FleetExpense>();
    public DbSet<FleetWarranty> Warranties => Set<FleetWarranty>();

    static partial void ConfigureFinance(ModelBuilder modelBuilder)
    {
        var expense = modelBuilder.Entity<FleetExpense>();
        Configure(expense, "Expenses");
        VehicleReference<FleetExpense>(modelBuilder);
        expense.Property(x => x.Category).HasMaxLength(32);
        expense.Property(x => x.Currency).HasMaxLength(3);
        expense.Property(x => x.Vendor).HasMaxLength(200);
        expense.Property(x => x.Reference).HasMaxLength(120);
        expense.Property(x => x.Notes).HasMaxLength(2000);
        expense.HasIndex(x => new { x.TenantId, x.VehicleId, x.IncurredOn });
        expense.HasIndex(x => new { x.TenantId, x.Category, x.IncurredOn });
        expense.ToTable("Expenses", table =>
        {
            table.HasCheckConstraint("CK_Expenses_Amount", "\"Amount\" > 0");
            table.HasCheckConstraint("CK_Expenses_Category", "\"Category\" IN ('insurance', 'registration', 'tolls', 'parking', 'lease', 'acquisition', 'other')");
            table.HasCheckConstraint("CK_Expenses_Currency", "\"Currency\" ~ '^[A-Z]{3}$'");
        });

        var warranty = modelBuilder.Entity<FleetWarranty>();
        Configure(warranty, "Warranties");
        warranty.Property(x => x.Scope).HasMaxLength(16);
        warranty.Property(x => x.Provider).HasMaxLength(200);
        warranty.Property(x => x.Title).HasMaxLength(200);
        warranty.Property(x => x.PolicyReference).HasMaxLength(120);
        warranty.Property(x => x.CoverageNotes).HasMaxLength(2000);
        warranty.HasIndex(x => new { x.TenantId, x.VehicleId, x.ExpiresOn });
        warranty.HasIndex(x => new { x.TenantId, x.PartId });
        warranty.HasOne<FleetVehicle>().WithMany().HasForeignKey(x => new { x.TenantId, x.VehicleId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        warranty.HasOne<FleetPart>().WithMany().HasForeignKey(x => new { x.TenantId, x.PartId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        warranty.ToTable("Warranties", table =>
        {
            table.HasCheckConstraint("CK_Warranties_Scope", "(\"Scope\" = 'vehicle' AND \"VehicleId\" IS NOT NULL AND \"PartId\" IS NULL) OR (\"Scope\" = 'part' AND \"PartId\" IS NOT NULL)");
            table.HasCheckConstraint("CK_Warranties_DateRange", "\"ExpiresOn\" IS NULL OR \"ExpiresOn\" >= \"StartsOn\"");
            table.HasCheckConstraint("CK_Warranties_Bound", "\"ExpiresOn\" IS NOT NULL OR \"OdometerLimitKm\" IS NOT NULL");
            table.HasCheckConstraint("CK_Warranties_Odometer", "\"OdometerLimitKm\" IS NULL OR (\"OdometerLimitKm\" > 0 AND \"VehicleId\" IS NOT NULL)");
            table.HasCheckConstraint("CK_Warranties_WarningKm", "\"WarningKm\" >= 0");
        });
    }
}
