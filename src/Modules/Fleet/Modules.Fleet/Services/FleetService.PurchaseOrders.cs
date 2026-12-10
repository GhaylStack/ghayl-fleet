using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using GhaylFleet.Modules.Fleet.Contracts;
using GhaylFleet.Modules.Fleet.Domain;
using Microsoft.EntityFrameworkCore;

namespace GhaylFleet.Modules.Fleet.Services;

public sealed partial class FleetService
{
    public async Task<FleetPage<FleetPurchaseOrderSummaryDto>> ListPurchaseOrdersAsync(FleetListQuery query, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(query);
        var orders = await access.ScopeAsync(db.Set<FleetPurchaseOrder>(), FleetPermissions.View, ct).ConfigureAwait(false);
        string search = Search(query);
        if (search.Length > 0)
            orders = orders.Where(x => EF.Functions.ILike(x.Supplier, search, "\\") ||
                (x.SupplierReference != null && EF.Functions.ILike(x.SupplierReference, search, "\\")));
        if (!string.IsNullOrWhiteSpace(query.Status))
        {
            string status = FleetRules.Choice(query.Status, "purchase order status", "draft", "approved", "cancelled");
            orders = orders.Where(x => x.Status == status);
        }
        return await PageAsync(orders, query, PurchaseOrderSummary, ct).ConfigureAwait(false);
    }

    public async Task<FleetPurchaseOrderDto> GetPurchaseOrderAsync(Guid id, CancellationToken ct)
    {
        var order = await PurchaseOrderAsync(id, FleetPermissions.View, ct).ConfigureAwait(false);
        var lines = await PurchaseOrderLines(order.Id).AsNoTracking().OrderBy(x => x.Id).ToListAsync(ct).ConfigureAwait(false);
        var received = await PurchaseOrderOperations(order.Id).Where(x => x.LineId != null && x.OrderRevision <= order.Revision)
            .GroupBy(x => x.LineId!.Value)
            .Select(x => new { LineId = x.Key, NetQuantity = x.Sum(row => row.Action == "reversed" ? -row.Quantity : row.Quantity) ?? 0m })
            .ToDictionaryAsync(x => x.LineId, x => x.NetQuantity, ct).ConfigureAwait(false);
        return new(PurchaseOrderSummary(order), lines.Select(line => new FleetPurchaseOrderLineDto(
            line.Id, line.PartId, line.StockUnit, line.OrderedQuantity, received.GetValueOrDefault(line.Id), line.UnitPrice)).ToArray());
    }

    public async Task<FleetPage<FleetPurchaseOrderHistoryDto>> ListPurchaseOrderOperationsAsync(
        Guid id, FleetListQuery query, CancellationToken ct)
    {
        var order = await PurchaseOrderAsync(id, FleetPermissions.View, ct).ConfigureAwait(false);
        return await PageAsync(PurchaseOrderOperations(order.Id).Where(x => x.OrderRevision <= order.Revision), query,
            x => new FleetPurchaseOrderHistoryDto(PurchaseOrderOperation(x), x.CreatedOnUtc), ct).ConfigureAwait(false);
    }

    public Task<FleetPurchaseOrderOperationDto> CreatePurchaseOrderAsync(CreateFleetPurchaseOrderRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        RequirePurchaseRequestId(request.RequestId);
        string supplier = FleetRules.Required(request.Supplier, "Supplier", 200);
        string? reference = FleetRules.Optional(request.SupplierReference, 200);
        string currency = FleetRules.Required(request.Currency, "Currency", 3).ToUpperInvariant();
        if (currency.Length != 3 || currency.Any(character => character is < 'A' or > 'Z'))
            throw FleetRules.Invalid("Use a three-letter currency code.");
        var lines = ValidatePurchaseOrderLines(request.Lines);
        string fingerprint = PurchaseFingerprint(new
        {
            request.UnitId, Supplier = supplier, Reference = reference, Currency = currency,
            Lines = lines.Select(line => new
            {
                line.PartId, Quantity = PurchaseNumber(line.Quantity), Price = PurchaseNumber(line.UnitPrice)
            })
        });
        return writer.WriteAsync(async () =>
        {
            await access.UnitAsync(request.UnitId, FleetPermissions.Maintain, ct).ConfigureAwait(false);
            var replay = await PurchaseReplayAsync(request.RequestId, "created", fingerprint, null, FleetPermissions.Maintain, ct)
                .ConfigureAwait(false);
            if (replay is not null) return PurchaseOrderOperation(replay);
            await RequirePurchaseCurrencyAsync(currency, ct).ConfigureAwait(false);
            var parts = await PurchasePartsAsync(lines.Select(x => x.PartId).ToArray(),
                request.UnitId, FleetPermissions.Maintain, ct).ConfigureAwait(false);
            var order = writer.New(new FleetPurchaseOrder
            {
                UnitId = request.UnitId, Supplier = supplier, SupplierReference = reference, Currency = currency
            });
            db.Set<FleetPurchaseOrder>().Add(order);
            foreach (var line in lines)
            {
                db.Set<FleetPurchaseOrderLine>().Add(writer.New(new FleetPurchaseOrderLine
                {
                    OrderId = order.Id, UnitId = order.UnitId, PartId = line.PartId, StockUnit = parts[line.PartId].Unit,
                    OrderedQuantity = line.Quantity, UnitPrice = line.UnitPrice
                }));
            }
            return RecordPurchaseOperation(order, new(order, request.RequestId, "created", fingerprint));
        }, ct);
    }

    public Task<FleetPurchaseOrderOperationDto> ApprovePurchaseOrderAsync(
        Guid id, FleetPurchaseOrderDecisionRequest request, CancellationToken ct) =>
        DecidePurchaseOrderAsync(id, request, "approved", ct);

    public Task<FleetPurchaseOrderOperationDto> CancelPurchaseOrderAsync(
        Guid id, FleetPurchaseOrderDecisionRequest request, CancellationToken ct) =>
        DecidePurchaseOrderAsync(id, request, "cancelled", ct);

    private Task<FleetPurchaseOrderOperationDto> DecidePurchaseOrderAsync(
        Guid id, FleetPurchaseOrderDecisionRequest request, string action, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        RequirePurchaseRequestId(request.RequestId);
        string fingerprint = PurchaseFingerprint(request.Revision);
        return writer.WriteAsync(async () =>
        {
            var order = await OwnedPurchaseOrderAsync(id, FleetPermissions.Approve, ct).ConfigureAwait(false);
            var replay = await PurchaseReplayAsync(request.RequestId, action, fingerprint, order.Id, FleetPermissions.Approve, ct)
                .ConfigureAwait(false);
            if (replay is not null) return PurchaseOrderOperation(replay);
            FleetRules.Revision(order.Revision, request.Revision);
            if (action == "approved")
            {
                FleetRules.State(order.Status, "draft");
                await RequirePurchaseCurrencyAsync(order.Currency, ct).ConfigureAwait(false);
                var lines = await PurchaseOrderLines(order.Id).AsNoTracking().ToListAsync(ct).ConfigureAwait(false);
                var parts = await PurchasePartsAsync(lines.Select(x => x.PartId).ToArray(), order.UnitId, FleetPermissions.Approve, ct)
                    .ConfigureAwait(false);
                if (lines.Any(line => parts[line.PartId].Unit != line.StockUnit))
                    throw FleetRules.Conflict("A stock unit changed after the purchase order was created.");
            }
            else
            {
                FleetRules.State(order.Status, "draft", "approved");
                if (await PurchaseOrderOperations(order.Id).Where(x => x.LineId != null).GroupBy(x => x.LineId)
                    .Select(group => group.Sum(row => row.Action == "reversed" ? -row.Quantity : row.Quantity))
                    .AnyAsync(net => net > 0, ct).ConfigureAwait(false))
                    throw FleetRules.Conflict("Reverse outstanding receipts before cancelling this purchase order.");
            }
            order.Status = action;
            writer.Changed(order);
            return RecordPurchaseOperation(order, new(order, request.RequestId, action, fingerprint));
        }, ct);
    }

    private async Task<FleetPurchaseOrder> PurchaseOrderAsync(Guid id, string permission, CancellationToken ct) =>
        await (await access.ScopeAsync(db.Set<FleetPurchaseOrder>(), permission, ct).ConfigureAwait(false))
            .SingleOrDefaultAsync(x => x.Id == id, ct).ConfigureAwait(false) ?? throw FleetRules.Missing();

    private async Task<FleetPurchaseOrder> OwnedPurchaseOrderAsync(Guid id, string permission, CancellationToken ct)
    {
        var order = await PurchaseOrderAsync(id, permission, ct).ConfigureAwait(false);
        await access.UnitAsync(order.UnitId, permission, ct).ConfigureAwait(false);
        return order;
    }

    private IQueryable<FleetPurchaseOrderLine> PurchaseOrderLines(Guid orderId) =>
        db.Set<FleetPurchaseOrderLine>().Where(x => x.OrderId == orderId);

    private IQueryable<FleetPurchaseOrderOperation> PurchaseOrderOperations(Guid orderId) =>
        db.Set<FleetPurchaseOrderOperation>().Where(x => x.OrderId == orderId);

    private async Task<Dictionary<Guid, FleetPart>> PurchasePartsAsync(Guid[] ids, Guid? unit, string permission, CancellationToken ct)
    {
        var parts = await access.ScopeAsync(db.Parts, permission, ct).ConfigureAwait(false);
        var matched = await parts.AsNoTracking().Where(x => ids.Contains(x.Id) && x.UnitId == unit)
            .ToDictionaryAsync(x => x.Id, ct).ConfigureAwait(false);
        if (matched.Count != ids.Length) throw FleetRules.Missing();
        return matched;
    }

    private async Task RequirePurchaseCurrencyAsync(string currency, CancellationToken ct)
    {
        var settings = await SettingsAsync(ct).ConfigureAwait(false);
        if (currency != settings.Currency)
            throw FleetRules.Conflict("Purchase order currency must match the workspace currency.");
    }

    private async Task<FleetPurchaseOrderOperation?> PurchaseReplayAsync(
        Guid requestId, string action, string fingerprint, Guid? authorizedOrderId, string permission, CancellationToken ct)
    {
        var prior = await db.Set<FleetPurchaseOrderOperation>().AsNoTracking()
            .SingleOrDefaultAsync(x => x.RequestId == requestId, ct).ConfigureAwait(false);
        if (prior is null) return null;

        // Only compare a remembered request after checking the caller's current access to its order.
        if (prior.OrderId != authorizedOrderId)
            _ = await OwnedPurchaseOrderAsync(prior.OrderId, permission, ct).ConfigureAwait(false);
        if (prior.Action != action || prior.RequestFingerprint != fingerprint ||
            (authorizedOrderId is { } expectedOrder && prior.OrderId != expectedOrder))
            throw FleetRules.Conflict("This purchase request identifier has already been used.");
        return prior;
    }

    private FleetPurchaseOrderOperationDto RecordPurchaseOperation(FleetPurchaseOrder order, FleetPurchaseOrderOperation operation)
    {
        db.Set<FleetPurchaseOrderOperation>().Add(writer.New(operation));
        writer.Record(order, "purchase-order", operation.Action, order.Id.ToString());
        return PurchaseOrderOperation(operation);
    }

    private static FleetPurchaseOrderSummaryDto PurchaseOrderSummary(FleetPurchaseOrder order) =>
        new(order.Id, order.UnitId, order.Supplier, order.SupplierReference, order.Currency, order.Status,
            order.Revision, order.CreatedOnUtc);

    private static FleetPurchaseOrderOperationDto PurchaseOrderOperation(FleetPurchaseOrderOperation operation) =>
        new(operation.Id, operation.RequestId, operation.OrderId, operation.Action, operation.OrderRevision, operation.LineId,
            operation.StockMovementId, operation.ReversedReceiptId, operation.Quantity, operation.Reason);

    private static void RequirePurchaseRequestId(Guid id)
    {
        if (id == Guid.Empty) throw FleetRules.Invalid("A purchase request identifier is required.");
    }

    private static FleetPurchaseOrderLineInput[] ValidatePurchaseOrderLines(IReadOnlyList<FleetPurchaseOrderLineInput>? lines)
    {
        if (lines is null || lines.Count is < 1 or > 100)
            throw FleetRules.Invalid("A purchase order requires between 1 and 100 lines.");
        var parts = new HashSet<Guid>();
        foreach (var line in lines)
        {
            if (line is null || line.PartId == Guid.Empty || !parts.Add(line.PartId))
                throw FleetRules.Invalid("Choose one purchase line per part.");
            FleetRules.Positive(line.Quantity, "Quantity");
            FleetRules.NonNegative(line.UnitPrice, "Unit cost");
        }
        return lines.OrderBy(x => x.PartId).ToArray();
    }

    private static string PurchaseNumber(decimal quantity) => quantity.ToString("G29", CultureInfo.InvariantCulture);

    private static string PurchaseFingerprint<T>(T value) =>
        Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(value)));
}
