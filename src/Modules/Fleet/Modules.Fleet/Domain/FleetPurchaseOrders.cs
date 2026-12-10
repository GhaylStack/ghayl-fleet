using GhaylFleet.Modules.Auditing.Contracts;

namespace GhaylFleet.Modules.Fleet.Domain;

public sealed class FleetPurchaseOrder : FleetRecord, IAuditExempt
{
    public string Supplier { get; init; } = string.Empty;
    public string? SupplierReference { get; init; }
    public string Currency { get; init; } = string.Empty;
    public string Status { get; internal set; } = "draft";
}

public sealed class FleetPurchaseOrderLine : FleetRecord, IAuditExempt
{
    public Guid OrderId { get; init; }
    public Guid PartId { get; init; }
    public string StockUnit { get; init; } = string.Empty;
    public decimal OrderedQuantity { get; init; }
    public decimal UnitPrice { get; init; }
}

public sealed class FleetPurchaseOrderOperation : FleetRecord, IAuditExempt
{
    private FleetPurchaseOrderOperation()
    {
    }

    internal FleetPurchaseOrderOperation(FleetPurchaseOrder order, Guid requestId, string action, string fingerprint)
    {
        OrderId = order.Id;
        UnitId = order.UnitId;
        OrderRevision = order.Revision;
        RequestId = requestId;
        Action = action;
        RequestFingerprint = fingerprint;
    }

    public Guid OrderId { get; init; }
    public Guid RequestId { get; init; }
    public string Action { get; init; } = string.Empty;
    public string RequestFingerprint { get; init; } = string.Empty;
    public int OrderRevision { get; init; }
    public Guid? LineId { get; init; }
    public Guid? StockMovementId { get; init; }
    public Guid? ReversedReceiptId { get; init; }
    public decimal? Quantity { get; init; }
    public string? Reason { get; init; }
}
