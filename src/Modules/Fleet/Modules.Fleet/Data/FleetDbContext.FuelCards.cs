using GhaylFleet.Modules.Fleet.Domain;
using Microsoft.EntityFrameworkCore;

namespace GhaylFleet.Modules.Fleet.Data;

public sealed partial class FleetDbContext
{
    public DbSet<FleetFuelCardTransaction> FuelCardTransactions => Set<FleetFuelCardTransaction>();

    static partial void ConfigureFuelCards(ModelBuilder modelBuilder)
    {
        ConfigureFuelCardReviews(modelBuilder);
        var transaction = modelBuilder.Entity<FleetFuelCardTransaction>();
        Configure(transaction, "FuelCardTransactions");
        VehicleReference<FleetFuelCardTransaction>(modelBuilder);
        // Ordinal, case-sensitive ASCII external references. Provider is normalized
        // by the server validator; no dependence on the database's default collation.
        transaction.Property(x => x.Provider).HasMaxLength(50).UseCollation("C");
        transaction.Property(x => x.TransactionId).HasMaxLength(100).UseCollation("C");
        transaction.Property(x => x.Currency).HasMaxLength(3);
        transaction.HasIndex(x => new { x.TenantId, x.Provider, x.TransactionId }).IsUnique();
        transaction.HasIndex(x => new { x.TenantId, x.VehicleId, x.OccurredOnUtc });
        transaction.ToTable("FuelCardTransactions", table =>
        {
            table.HasCheckConstraint("CK_FuelCardTransactions_Amount", "\"Amount\" BETWEEN 0 AND 1000000000");
            table.HasCheckConstraint("CK_FuelCardTransactions_Currency", "\"Currency\" ~ '^[A-Z]{3}$'");
            table.HasCheckConstraint("CK_FuelCardTransactions_Litres", "\"Litres\" > 0 AND \"Litres\" <= 100000");
            table.HasCheckConstraint("CK_FuelCardTransactions_Odometer", "\"OdometerKm\" IS NULL OR \"OdometerKm\" BETWEEN 0 AND 100000000");
            table.HasCheckConstraint("CK_FuelCardTransactions_Provider", "\"Provider\" ~ '^[a-z0-9][a-z0-9-]{0,49}$' AND length(regexp_replace(\"Provider\", '[^0-9]', '', 'g')) < 12");
            table.HasCheckConstraint("CK_FuelCardTransactions_TransactionId", "\"TransactionId\" ~ '^[A-Za-z0-9][A-Za-z0-9._-]{0,99}$' AND length(regexp_replace(\"TransactionId\", '[^0-9]', '', 'g')) < 12");
        });
    }
}
