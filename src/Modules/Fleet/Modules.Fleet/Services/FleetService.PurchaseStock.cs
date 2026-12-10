using GhaylFleet.Modules.Fleet.Contracts;
using GhaylFleet.Modules.Fleet.Domain;
using Microsoft.EntityFrameworkCore;

namespace GhaylFleet.Modules.Fleet.Services;

public sealed partial class FleetService
{
    public Task<FleetPurchaseOrderOperationDto> ReceivePurchaseOrderLineAsync(
        Guid id, ReceiveFleetPurchaseOrderLineRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        RequirePurchaseRequestId(request.RequestId);
        FleetRules.Positive(request.Quantity, "Quantity");
        if (request.LineId == Guid.Empty) throw FleetRules.Invalid("A purchase order line is required.");
        string fingerprint = PurchaseFingerprint(new { request.Revision, request.LineId, Quantity = PurchaseNumber(request.Quantity) });
        return writer.WriteAsync(async () =>
        {
            var order = await OwnedPurchaseOrderAsync(id, FleetPermissions.Maintain, ct).ConfigureAwait(false);
            var replay = await PurchaseReplayAsync(request.RequestId, "received", fingerprint, order.Id, FleetPermissions.Maintain, ct)
                .ConfigureAwait(false);
            if (replay is not null) return PurchaseOrderOperation(replay);
            FleetRules.Revision(order.Revision, request.Revision);
            FleetRules.State(order.Status, "approved");
            await RequirePurchaseCurrencyAsync(order.Currency, ct).ConfigureAwait(false);
            var line = await PurchaseOrderLineAsync(order, request.LineId, ct).ConfigureAwait(false);
            decimal net = await PurchaseOrderOperations(order.Id).Where(x => x.LineId == line.Id)
                .SumAsync(x => x.Action == "reversed" ? -x.Quantity : x.Quantity, ct).ConfigureAwait(false) ?? 0m;
            if (request.Quantity > line.OrderedQuantity - net)
                throw FleetRules.Conflict("The receipt exceeds the remaining purchase quantity.");
            var part = await PurchaseStockPartAsync(order, line, ct).ConfigureAwait(false);
            var movement = PostPurchaseStockMovement(part, "receipt", request.Quantity, line.UnitPrice, "Purchase order receipt");
            writer.Changed(order);
            return RecordPurchaseOperation(order, new(order, request.RequestId, "received", fingerprint)
            {
                LineId = line.Id, Quantity = request.Quantity, StockMovementId = movement.Id
            });
        }, ct);
    }

    public Task<FleetPurchaseOrderOperationDto> ReversePurchaseOrderReceiptAsync(
        Guid id, ReverseFleetPurchaseOrderReceiptRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        RequirePurchaseRequestId(request.RequestId);
        FleetRules.Positive(request.Quantity, "Quantity");
        if (request.ReceiptOperationId == Guid.Empty) throw FleetRules.Invalid("A purchase receipt is required.");
        string reason = FleetRules.Required(request.Reason, "Movement reason", 500);
        string fingerprint = PurchaseFingerprint(new
        {
            request.Revision, request.ReceiptOperationId, Quantity = PurchaseNumber(request.Quantity), Reason = reason
        });
        return writer.WriteAsync(async () =>
        {
            var order = await OwnedPurchaseOrderAsync(id, FleetPermissions.Maintain, ct).ConfigureAwait(false);
            var replay = await PurchaseReplayAsync(request.RequestId, "reversed", fingerprint, order.Id, FleetPermissions.Maintain, ct)
                .ConfigureAwait(false);
            if (replay is not null) return PurchaseOrderOperation(replay);
            FleetRules.Revision(order.Revision, request.Revision);
            FleetRules.State(order.Status, "approved");
            var receipt = await PurchaseOrderOperations(order.Id).AsNoTracking()
                .SingleOrDefaultAsync(x => x.Id == request.ReceiptOperationId && x.Action == "received", ct).ConfigureAwait(false);
            if (receipt is not { LineId: { } lineId, Quantity: { } received }) throw FleetRules.Missing();
            decimal reversed = await PurchaseOrderOperations(order.Id).Where(x => x.ReversedReceiptId == receipt.Id)
                .SumAsync(x => x.Quantity, ct).ConfigureAwait(false) ?? 0m;
            if (request.Quantity > received - reversed)
                throw FleetRules.Conflict("The reversal exceeds the unreversed receipt quantity.");
            var line = await PurchaseOrderLineAsync(order, lineId, ct).ConfigureAwait(false);
            var part = await PurchaseStockPartAsync(order, line, ct).ConfigureAwait(false);
            // Stock leaves at its current carrying cost. Commercial history retains the original order price.
            var movement = PostPurchaseStockMovement(part, "adjustment", -request.Quantity, part.UnitCost, "Purchase order receipt reversal");
            writer.Changed(order);
            return RecordPurchaseOperation(order, new(order, request.RequestId, "reversed", fingerprint)
            {
                LineId = line.Id, Quantity = request.Quantity, StockMovementId = movement.Id,
                ReversedReceiptId = receipt.Id, Reason = reason
            });
        }, ct);
    }

    private async Task<FleetPurchaseOrderLine> PurchaseOrderLineAsync(FleetPurchaseOrder order, Guid lineId, CancellationToken ct) =>
        await PurchaseOrderLines(order.Id).AsNoTracking().SingleOrDefaultAsync(x => x.Id == lineId, ct).ConfigureAwait(false)
        ?? throw FleetRules.Missing();

    private async Task<FleetPart> PurchaseStockPartAsync(FleetPurchaseOrder order, FleetPurchaseOrderLine line, CancellationToken ct)
    {
        var part = await PartAsync(line.PartId, FleetPermissions.Maintain, ct).ConfigureAwait(false);
        if (part.UnitId != order.UnitId) throw FleetRules.Missing();
        if (part.Unit != line.StockUnit) throw FleetRules.Conflict("A stock unit changed after the purchase order was created.");
        return part;
    }

    private FleetStockMovement PostPurchaseStockMovement(FleetPart part, string type, decimal quantity, decimal unitCost, string reason)
    {
        decimal next = FleetRules.StockBalance(part.Quantity, type, quantity);
        var movement = writer.New(new FleetStockMovement
        {
            UnitId = part.UnitId, PartId = part.Id, Type = type, Quantity = quantity, UnitCost = unitCost, Reason = reason
        });
        db.StockMovements.Add(movement);
        if (type == "receipt")
            part.UnitCost = decimal.Round((part.Quantity * part.UnitCost + quantity * unitCost) / next, 3, MidpointRounding.AwayFromZero);
        part.Quantity = next;
        writer.Changed(part);
        writer.Record(part, "part", "stock-movement", part.Sku);
        return movement;
    }
}
