using GhaylFleet.Modules.Fleet.Domain;
using Microsoft.EntityFrameworkCore;

namespace GhaylFleet.Modules.Fleet.Data;

public sealed partial class FleetDbContext
{
    internal DbSet<FleetInspectionSyncReceipt> InspectionSyncReceipts => Set<FleetInspectionSyncReceipt>();

    private static void ConfigureOfflineInspections(ModelBuilder modelBuilder)
    {
        var receipt = modelBuilder.Entity<FleetInspectionSyncReceipt>();
        Configure(receipt, "InspectionSyncReceipts");
        receipt.Property(x => x.Digest).IsRequired().HasMaxLength(64);
        receipt.HasIndex(x => new { x.TenantId, x.OperationId }).IsUnique();
        receipt.HasOne<FleetInspection>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.InspectionId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id })
            .OnDelete(DeleteBehavior.Restrict);
    }
}
