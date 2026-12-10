namespace GhaylFleet.Modules.Fleet.Contracts;

public sealed record FleetPurchaseOrderLineInput(Guid PartId, decimal Quantity, decimal UnitPrice);

public sealed record CreateFleetPurchaseOrderRequest(
    Guid RequestId,
    Guid? UnitId,
    string Supplier,
    string? SupplierReference,
    string Currency,
    IReadOnlyList<FleetPurchaseOrderLineInput> Lines);

public sealed record FleetPurchaseOrderDecisionRequest(Guid RequestId, int Revision);

public sealed record ReceiveFleetPurchaseOrderLineRequest(Guid RequestId, int Revision, Guid LineId, decimal Quantity);

public sealed record ReverseFleetPurchaseOrderReceiptRequest(
    Guid RequestId, int Revision, Guid ReceiptOperationId, decimal Quantity, string Reason);

public sealed record FleetPurchaseOrderSummaryDto(
    Guid Id, Guid? UnitId, string Supplier, string? SupplierReference, string Currency, string Status, int Revision,
    DateTimeOffset CreatedOnUtc);

public sealed record FleetPurchaseOrderLineDto(
    Guid Id, Guid PartId, string StockUnit, decimal OrderedQuantity, decimal NetReceivedQuantity, decimal UnitPrice);

public sealed record FleetPurchaseOrderDto(FleetPurchaseOrderSummaryDto Order, IReadOnlyList<FleetPurchaseOrderLineDto> Lines);

public sealed record FleetPurchaseOrderOperationDto(
    Guid Id, Guid RequestId, Guid OrderId, string Action, int OrderRevision, Guid? LineId,
    Guid? StockMovementId, Guid? ReversedReceiptId, decimal? Quantity, string? Reason);

public sealed record FleetPurchaseOrderHistoryDto(FleetPurchaseOrderOperationDto Operation, DateTimeOffset RecordedOnUtc);
