using GhaylFleet.Modules.Fleet.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace GhaylFleet.Modules.Fleet.Data;

public sealed partial class FleetDbContext
{
    internal static void ConfigurePurchasing(ModelBuilder modelBuilder)
    {
        var order = modelBuilder.Entity<FleetPurchaseOrder>();
        Configure(order, "PurchaseOrders");
        order.Property(x => x.Supplier).HasMaxLength(200);
        order.Property(x => x.SupplierReference).HasMaxLength(200);
        order.Property(x => x.Currency).HasMaxLength(3);
        order.Property(x => x.Status).HasMaxLength(16);
        order.Property(x => x.UnitId).Metadata.SetAfterSaveBehavior(PropertySaveBehavior.Throw);
        order.Property(x => x.Supplier).Metadata.SetAfterSaveBehavior(PropertySaveBehavior.Throw);
        order.Property(x => x.SupplierReference).Metadata.SetAfterSaveBehavior(PropertySaveBehavior.Throw);
        order.Property(x => x.Currency).Metadata.SetAfterSaveBehavior(PropertySaveBehavior.Throw);
        order.ToTable("PurchaseOrders", table =>
        {
            table.HasCheckConstraint("CK_PurchaseOrders_Status", """
                "Status" IN ('draft', 'approved', 'cancelled')
                """);
            table.HasCheckConstraint("CK_PurchaseOrders_Currency", """
                "Currency" ~ '^[A-Z]{3}$'
                """);
        });

        var line = modelBuilder.Entity<FleetPurchaseOrderLine>();
        Configure(line, "PurchaseOrderLines");
        line.Property(x => x.StockUnit).HasMaxLength(30);
        line.HasOne<FleetPurchaseOrder>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.OrderId }).HasPrincipalKey(x => new { x.TenantId, x.Id })
            .OnDelete(DeleteBehavior.Restrict);
        line.HasOne<FleetPart>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.PartId }).HasPrincipalKey(x => new { x.TenantId, x.Id })
            .OnDelete(DeleteBehavior.Restrict);
        line.HasIndex(x => new { x.TenantId, x.OrderId, x.PartId }).IsUnique();
        line.ToTable("PurchaseOrderLines", table =>
        {
            table.HasCheckConstraint("CK_PurchaseOrderLines_Quantity", """
                "OrderedQuantity" > 0 AND "OrderedQuantity" <= 1000000000
                """);
            table.HasCheckConstraint("CK_PurchaseOrderLines_Price", """
                "UnitPrice" BETWEEN 0 AND 1000000000
                """);
        });
        foreach (var property in line.Metadata.GetProperties())
            property.SetAfterSaveBehavior(PropertySaveBehavior.Throw);

        var operation = modelBuilder.Entity<FleetPurchaseOrderOperation>();
        Configure(operation, "PurchaseOrderOperations");
        operation.Property(x => x.Action).HasMaxLength(16);
        operation.Property(x => x.RequestFingerprint).HasMaxLength(64);
        operation.Property(x => x.Reason).HasMaxLength(500);
        operation.HasOne<FleetPurchaseOrder>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.OrderId }).HasPrincipalKey(x => new { x.TenantId, x.Id })
            .OnDelete(DeleteBehavior.Restrict);
        operation.HasOne<FleetPurchaseOrderLine>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.OrderId, x.LineId }).HasPrincipalKey(x => new { x.TenantId, x.OrderId, x.Id })
            .OnDelete(DeleteBehavior.Restrict);
        operation.HasOne<FleetStockMovement>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.StockMovementId }).HasPrincipalKey(x => new { x.TenantId, x.Id })
            .OnDelete(DeleteBehavior.Restrict);
        operation.HasOne<FleetPurchaseOrderOperation>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.OrderId, x.ReversedReceiptId }).HasPrincipalKey(x => new { x.TenantId, x.OrderId, x.Id })
            .OnDelete(DeleteBehavior.Restrict);
        operation.HasIndex(x => new { x.TenantId, x.RequestId }).IsUnique();
        operation.HasIndex(x => new { x.TenantId, x.StockMovementId }).IsUnique();
        operation.HasIndex(x => new { x.TenantId, x.OrderId, x.OrderRevision }).IsUnique();
        operation.ToTable("PurchaseOrderOperations", table =>
        {
            table.HasCheckConstraint("CK_PurchaseOrderOperations_Request", """
                "RequestId" <> '00000000-0000-0000-0000-000000000000'::uuid
                AND "RequestFingerprint" ~ '^[0-9A-F]{64}$' AND "OrderRevision" > 0
                """);
            table.HasCheckConstraint("CK_PurchaseOrderOperations_Shape", """
                ("Action" IN ('created', 'approved', 'cancelled') AND "LineId" IS NULL AND "Quantity" IS NULL
                    AND "StockMovementId" IS NULL AND "ReversedReceiptId" IS NULL AND "Reason" IS NULL)
                OR
                ("Action" IN ('received', 'reversed') AND "LineId" IS NOT NULL AND "Quantity" IS NOT NULL
                    AND "Quantity" > 0 AND "Quantity" <= 1000000000 AND "StockMovementId" IS NOT NULL
                    AND (("Action" = 'received' AND "ReversedReceiptId" IS NULL AND "Reason" IS NULL)
                        OR ("Action" = 'reversed' AND "ReversedReceiptId" IS NOT NULL AND "Reason" IS NOT NULL AND btrim("Reason") <> '')))
                """);
        });
        foreach (var property in operation.Metadata.GetProperties())
            property.SetAfterSaveBehavior(PropertySaveBehavior.Throw);
    }
}
