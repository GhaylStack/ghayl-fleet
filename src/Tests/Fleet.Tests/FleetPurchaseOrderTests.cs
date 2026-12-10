using System.Globalization;
using System.Net;
using System.Resources;
using GhaylFleet.Framework.Core.Exceptions;
using GhaylFleet.Modules.Fleet.Contracts;
using GhaylFleet.Modules.Fleet.Domain;
using GhaylFleet.Modules.Fleet.Localization;
using GhaylFleet.Modules.Fleet.Services;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using Xunit;

namespace Fleet.Tests;

[Collection("fleet-postgres")]
public sealed class FleetPurchaseOrderTests(FleetDatabaseFixture database)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private static string Tenant() => "purchasing-" + Guid.NewGuid().ToString("N");

    [Fact]
    public async Task Purchase_commands_reject_invalid_identifiers_duplicate_parts_and_invalid_precision_before_writing()
    {
        await using var session = database.Open(Tenant());
        var line = new FleetPurchaseOrderLineInput(Guid.NewGuid(), 2, 1.5m);
        var request = new CreateFleetPurchaseOrderRequest(Guid.Empty, null, "Supplier", null, "OMR", [line]);
        var noRequestId = await Should.ThrowAsync<CustomException>(() => session.Service.CreatePurchaseOrderAsync(request, Ct));
        noRequestId.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        noRequestId.MessageKey.ShouldBe("Fleet.PurchaseRequestRequired");
        var duplicate = await Should.ThrowAsync<CustomException>(() => session.Service.CreatePurchaseOrderAsync(
            request with { RequestId = Guid.NewGuid(), Lines = [line, line] }, Ct));
        duplicate.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        duplicate.MessageKey.ShouldBe("Fleet.PurchaseLinePart");
        var precision = await Should.ThrowAsync<CustomException>(() => session.Service.ReceivePurchaseOrderLineAsync(
            Guid.NewGuid(), new(Guid.NewGuid(), 2, Guid.NewGuid(), 1.0001m), Ct));
        precision.MessageKey.ShouldBe("Fleet.NumberPrecision");
        var reason = await Should.ThrowAsync<CustomException>(() => session.Service.ReversePurchaseOrderReceiptAsync(
            Guid.NewGuid(), new(Guid.NewGuid(), 2, Guid.NewGuid(), 1, " "), Ct));
        reason.MessageKey.ShouldBe("Fleet.Required");
    }

    [Fact]
    public void Purchase_validation_and_conflict_details_have_Arabic_and_English_resources()
    {
        var resources = new ResourceManager(typeof(FleetResources));
        string[] keys =
        [
            "Fleet.PurchaseStockUnitChanged", "Fleet.PurchaseCancelOutstandingReceipts", "Fleet.PurchaseCurrencyMismatch",
            "Fleet.PurchaseRequestConflict", "Fleet.PurchaseRequestRequired", "Fleet.PurchaseLineCount", "Fleet.PurchaseLinePart",
            "Fleet.PurchaseLineRequired", "Fleet.PurchaseReceiptExceedsRemaining", "Fleet.PurchaseReceiptRequired",
            "Fleet.PurchaseReversalExceedsRemaining", "FleetField.Supplier", "FleetField.PurchaseOrderStatus"
        ];
        foreach (string key in keys)
        {
            string? english = resources.GetString(key, CultureInfo.GetCultureInfo("en-US"));
            string? arabic = resources.GetString(key, CultureInfo.GetCultureInfo("ar-OM"));
            english.ShouldNotBeNullOrWhiteSpace();
            arabic.ShouldNotBeNullOrWhiteSpace();
            arabic.ShouldNotBe(english);
        }
        FleetMessages.Field("Supplier").ShouldBe(FleetField.Supplier);
        FleetMessages.Field("purchase order status").ShouldBe(FleetField.PurchaseOrderStatus);
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Partial_receipts_and_replay_post_one_stock_movement_each_and_reversal_keeps_history()
    {
        string tenant = Tenant();
        var part = await CreatePartAsync(tenant);
        await database.RunAsync(tenant, service => service.CreateStockMovementAsync(part.Id, new("receipt", 10, "Opening stock", 2), Ct));
        var request = new CreateFleetPurchaseOrderRequest(Guid.NewGuid(), null, " Supplier ", " ref ", "omr", [new(part.Id, 10, 5)]);
        var created = await database.RunAsync(tenant, service => service.CreatePurchaseOrderAsync(request, Ct));
        var order = await ReadOrderAsync(tenant, created.OrderId);
        var line = order.Lines.Single();
        var approve = new FleetPurchaseOrderDecisionRequest(Guid.NewGuid(), created.OrderRevision);
        var approved = await database.RunAsync(tenant, service => service.ApprovePurchaseOrderAsync(created.OrderId, approve, Ct));
        var first = new ReceiveFleetPurchaseOrderLineRequest(Guid.NewGuid(), approved.OrderRevision, line.Id, 4);
        var receipt = await database.RunAsync(tenant, service => service.ReceivePurchaseOrderLineAsync(created.OrderId, first, Ct));
        var partial = await ReadOrderAsync(tenant, created.OrderId);
        partial.Lines.Single().NetReceivedQuantity.ShouldBe(4);
        (await database.RunAsync(tenant, service => service.ListPartsAsync(new(), Ct))).Items.Single().UnitCost.ShouldBe(2.857m);

        var over = await Should.ThrowAsync<CustomException>(() => database.RunAsync(tenant, service =>
            service.ReceivePurchaseOrderLineAsync(created.OrderId, new(Guid.NewGuid(), receipt.OrderRevision, line.Id, 7), Ct)));
        over.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var final = await database.RunAsync(tenant, service => service.ReceivePurchaseOrderLineAsync(
            created.OrderId, new(Guid.NewGuid(), receipt.OrderRevision, line.Id, 6), Ct));
        var exactFirst = await database.RunAsync(tenant, service => service.ReceivePurchaseOrderLineAsync(
            created.OrderId, first with { Quantity = 4.00m }, Ct));
        exactFirst.ShouldBe(receipt);
        (await database.RunAsync(tenant, service => service.ApprovePurchaseOrderAsync(created.OrderId, approve, Ct))).ShouldBe(approved);
        (await database.RunAsync(tenant, service => service.CreatePurchaseOrderAsync(request with
        {
            Supplier = "Supplier", SupplierReference = "ref", Currency = "OMR", Lines = [new(part.Id, 10.000m, 5.00m)]
        }, Ct))).ShouldBe(created);
        var reverse = new ReverseFleetPurchaseOrderReceiptRequest(Guid.NewGuid(), final.OrderRevision, receipt.Id, 2, "Damaged in delivery");
        var reversed = await database.RunAsync(tenant, service => service.ReversePurchaseOrderReceiptAsync(created.OrderId, reverse, Ct));
        (await database.RunAsync(tenant, service => service.ReversePurchaseOrderReceiptAsync(created.OrderId, reverse, Ct))).ShouldBe(reversed);
        var settled = await ReadOrderAsync(tenant, created.OrderId);
        settled.Lines.Single().NetReceivedQuantity.ShouldBe(8);
        settled.Lines.Single().UnitPrice.ShouldBe(5);
        settled.Order.Revision.ShouldBe(reversed.OrderRevision);

        var history = await database.RunAsync(tenant, service => service.ListPurchaseOrderOperationsAsync(created.OrderId, new(), Ct));
        history.TotalCount.ShouldBe(5);
        history.Items.ShouldContain(item => item.Operation == receipt);
        await using var read = database.Open(tenant);
        var movements = await read.Db.StockMovements.ToArrayAsync(Ct);
        movements.Length.ShouldBe(4);
        movements.Single(x => x.Id == receipt.StockMovementId).Quantity.ShouldBe(4);
        var debit = movements.Single(x => x.Id == reversed.StockMovementId);
        debit.Quantity.ShouldBe(-2);
        debit.Type.ShouldBe("adjustment");
        debit.UnitCost.ShouldBe(3.5m);
        debit.Reason.ShouldBe("Purchase order receipt reversal");
        var audit = await read.Db.Activity.Where(x => x.EntityType == "purchase-order").ToArrayAsync(Ct);
        audit.Length.ShouldBe(5);
        audit.All(x => x.Summary == created.OrderId.ToString()).ShouldBeTrue();
        var storedPart = await read.Db.Parts.SingleAsync(Ct);
        storedPart.Quantity.ShouldBe(18);
        storedPart.UnitCost.ShouldBe(3.5m);
        (await read.Db.Expenses.CountAsync(Ct)).ShouldBe(0);
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Approvals_are_scoped_and_replay_rechecks_the_orders_current_access()
    {
        string tenant = Tenant();
        var owner = Guid.NewGuid();
        var other = Guid.NewGuid();
        var part = await CreatePartAsync(tenant, owner);
        var foreignPart = await CreatePartAsync(tenant, other, "GASKET");
        var bad = await Should.ThrowAsync<CustomException>(() => database.RunAsync(tenant, service =>
            service.CreatePurchaseOrderAsync(new(Guid.NewGuid(), owner, "Supplier", null, "OMR", [new(foreignPart.Id, 1, 5)]), Ct)));
        bad.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        var create = new CreateFleetPurchaseOrderRequest(Guid.NewGuid(), owner, "Supplier", null, "OMR", [new(part.Id, 4, 5)]);
        var created = await database.RunAsync(tenant, service => service.CreatePurchaseOrderAsync(create, Ct), units: [owner]);
        await Should.ThrowAsync<CustomException>(() => database.RunAsync(tenant, service => service.CreatePurchaseOrderAsync(create, Ct), units: [other]));
        var decision = new FleetPurchaseOrderDecisionRequest(Guid.NewGuid(), created.OrderRevision);
        await Should.ThrowAsync<ForbiddenException>(() => database.RunAsync(tenant,
            service => service.ApprovePurchaseOrderAsync(created.OrderId, decision, Ct),
            units: [owner], permissions: [FleetPermissions.Maintain]));
        var approved = await database.RunAsync(tenant, service => service.ApprovePurchaseOrderAsync(created.OrderId, decision, Ct),
            units: [owner], permissions: [FleetPermissions.Approve]);
        var line = (await ReadOrderAsync(tenant, created.OrderId)).Lines.Single();
        var request = new ReceiveFleetPurchaseOrderLineRequest(Guid.NewGuid(), approved.OrderRevision, line.Id, 3);
        await database.RunAsync(tenant, service => service.ReceivePurchaseOrderLineAsync(created.OrderId, request, Ct), units: [owner]);
        var denied = await Should.ThrowAsync<CustomException>(() => database.RunAsync(tenant,
            service => service.ReceivePurchaseOrderLineAsync(created.OrderId, request, Ct), units: [other]));
        denied.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        await Should.ThrowAsync<CustomException>(() => database.RunAsync(Tenant(),
            service => service.ReceivePurchaseOrderLineAsync(created.OrderId, request, Ct)));
        var list = await database.RunAsync(tenant, service => service.ListPurchaseOrdersAsync(new(Search: "supplier"), Ct), units: [other]);
        list.TotalCount.ShouldBe(0);
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Replay_collision_outside_the_current_owner_scope_uses_the_unavailable_record_result()
    {
        string tenant = Tenant();
        var originalOwner = Guid.NewGuid();
        var otherOwner = Guid.NewGuid();
        var originalPart = await CreatePartAsync(tenant, originalOwner);
        var otherPart = await CreatePartAsync(tenant, otherOwner, "BOLT");
        var original = new CreateFleetPurchaseOrderRequest(Guid.NewGuid(), originalOwner, "Supplier A", null, "OMR",
            [new(originalPart.Id, 1, 2)]);
        var recorded = await database.RunAsync(tenant, service => service.CreatePurchaseOrderAsync(original, Ct), units: [originalOwner]);
        var other = new CreateFleetPurchaseOrderRequest(Guid.NewGuid(), otherOwner, "Supplier B", null, "OMR",
            [new(otherPart.Id, 1, 2)]);
        var otherOrder = await database.RunAsync(tenant, service => service.CreatePurchaseOrderAsync(other, Ct), units: [otherOwner]);

        var inaccessible = await Should.ThrowAsync<CustomException>(() => database.RunAsync(tenant,
            service => service.GetPurchaseOrderAsync(recorded.OrderId, Ct), units: [otherOwner]));
        var createCollision = await Should.ThrowAsync<CustomException>(() => database.RunAsync(tenant,
            service => service.CreatePurchaseOrderAsync(other with { RequestId = original.RequestId }, Ct), units: [otherOwner]));
        var decisionCollision = await Should.ThrowAsync<CustomException>(() => database.RunAsync(tenant,
            service => service.ApprovePurchaseOrderAsync(otherOrder.OrderId, new(original.RequestId, otherOrder.OrderRevision), Ct),
            units: [otherOwner], permissions: [FleetPermissions.Approve]));
        inaccessible.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        inaccessible.MessageKey.ShouldBe("Fleet.RecordMissing");
        createCollision.StatusCode.ShouldBe(inaccessible.StatusCode);
        createCollision.MessageKey.ShouldBe(inaccessible.MessageKey);
        decisionCollision.StatusCode.ShouldBe(inaccessible.StatusCode);
        decisionCollision.MessageKey.ShouldBe(inaccessible.MessageKey);

        (await database.RunAsync(tenant, service => service.CreatePurchaseOrderAsync(original, Ct), units: [originalOwner]))
            .ShouldBe(recorded);
        var visibleConflict = await Should.ThrowAsync<CustomException>(() => database.RunAsync(tenant,
            service => service.CreatePurchaseOrderAsync(other with { RequestId = original.RequestId }, Ct),
            units: [originalOwner, otherOwner]));
        visibleConflict.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        visibleConflict.MessageKey.ShouldBe("Fleet.PurchaseRequestConflict");
        await using var read = database.Open(tenant);
        (await read.Db.Set<FleetPurchaseOrderOperation>().CountAsync(Ct)).ShouldBe(2);
        (await read.Db.StockMovements.CountAsync(Ct)).ShouldBe(0);
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Concurrent_replay_is_stable_and_stale_distinct_requests_cannot_overreceive()
    {
        string tenant = Tenant();
        var part = await CreatePartAsync(tenant);
        var (order, line) = await ApprovedOrderAsync(tenant, part.Id, 4);
        var request = new ReceiveFleetPurchaseOrderLineRequest(Guid.NewGuid(), order.OrderRevision, line.Id, 3);
        var results = await Task.WhenAll(ReceiveAsync(request), ReceiveAsync(request));
        results[0].ShouldBe(results[1]);
        var mismatched = await Should.ThrowAsync<CustomException>(() => ReceiveAsync(request with { Quantity = 2 }));
        mismatched.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var stale = await Should.ThrowAsync<CustomException>(() => ReceiveAsync(request with { RequestId = Guid.NewGuid() }));
        stale.MessageKey.ShouldBe("Fleet.StaleRevision");
        var concurrent = await Task.WhenAll(TryFinalAsync(), TryFinalAsync());
        concurrent.Count(success => success).ShouldBe(1);
        (await ReadOrderAsync(tenant, order.OrderId)).Lines.Single().NetReceivedQuantity.ShouldBe(4);
        await using var read = database.Open(tenant);
        (await read.Db.StockMovements.CountAsync(Ct)).ShouldBe(2);

        Task<FleetPurchaseOrderOperationDto> ReceiveAsync(ReceiveFleetPurchaseOrderLineRequest input) =>
            database.RunAsync(tenant, service => service.ReceivePurchaseOrderLineAsync(order.OrderId, input, Ct));

        async Task<bool> TryFinalAsync()
        {
            try
            {
                await ReceiveAsync(new(Guid.NewGuid(), results[0].OrderRevision, line.Id, 1));
                return true;
            }
            catch (CustomException exception) when (exception.MessageKey == "Fleet.StaleRevision")
            {
                return false;
            }
        }
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Reversal_respects_unreversed_quantity_and_available_stock_without_changing_prior_rows()
    {
        string tenant = Tenant();
        var part = await CreatePartAsync(tenant);
        var (order, line) = await ApprovedOrderAsync(tenant, part.Id, 5);
        var receipt = await database.RunAsync(tenant, service => service.ReceivePurchaseOrderLineAsync(
            order.OrderId, new(Guid.NewGuid(), order.OrderRevision, line.Id, 3), Ct));
        var reversed = await database.RunAsync(tenant, service => service.ReversePurchaseOrderReceiptAsync(
            order.OrderId, new(Guid.NewGuid(), receipt.OrderRevision, receipt.Id, 2, "Correction"), Ct));
        var tooMany = await Should.ThrowAsync<CustomException>(() => database.RunAsync(tenant, service => service.ReversePurchaseOrderReceiptAsync(
            order.OrderId, new(Guid.NewGuid(), reversed.OrderRevision, receipt.Id, 2, "Correction"), Ct)));
        tooMany.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        await database.RunAsync(tenant, service => service.CreateStockMovementAsync(part.Id, new("issue", 1, "Used"), Ct));
        var negative = await Should.ThrowAsync<CustomException>(() => database.RunAsync(tenant, service => service.ReversePurchaseOrderReceiptAsync(
            order.OrderId, new(Guid.NewGuid(), reversed.OrderRevision, receipt.Id, 1, "Correction"), Ct)));
        negative.MessageKey.ShouldBe("Fleet.InsufficientStock");
        var current = await ReadOrderAsync(tenant, order.OrderId);
        current.Order.Revision.ShouldBe(reversed.OrderRevision);
        current.Lines.Single().NetReceivedQuantity.ShouldBe(1);
        await using var read = database.Open(tenant);
        var prior = await read.Db.StockMovements.AsNoTracking().SingleAsync(x => x.Id == receipt.StockMovementId, Ct);
        prior.Quantity.ShouldBe(3);
        (await read.Db.Set<FleetPurchaseOrderOperation>().CountAsync(Ct)).ShouldBe(4);
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Cancellation_requires_a_clear_receipt_balance_and_closes_further_stock_posting()
    {
        string tenant = Tenant();
        var part = await CreatePartAsync(tenant);
        var (order, line) = await ApprovedOrderAsync(tenant, part.Id, 5);
        var receipt = await database.RunAsync(tenant, service => service.ReceivePurchaseOrderLineAsync(
            order.OrderId, new(Guid.NewGuid(), order.OrderRevision, line.Id, 2), Ct));
        var rejected = await Should.ThrowAsync<CustomException>(() => database.RunAsync(tenant,
            service => service.CancelPurchaseOrderAsync(order.OrderId, new(Guid.NewGuid(), receipt.OrderRevision), Ct)));
        rejected.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var reversal = await database.RunAsync(tenant, service => service.ReversePurchaseOrderReceiptAsync(
            order.OrderId, new(Guid.NewGuid(), receipt.OrderRevision, receipt.Id, 2, "Receipt cancelled"), Ct));
        var cancelled = await database.RunAsync(tenant, service => service.CancelPurchaseOrderAsync(
            order.OrderId, new(Guid.NewGuid(), reversal.OrderRevision), Ct));
        (await ReadOrderAsync(tenant, order.OrderId)).Order.Status.ShouldBe("cancelled");
        await Should.ThrowAsync<CustomException>(() => database.RunAsync(tenant, service => service.ReceivePurchaseOrderLineAsync(
            order.OrderId, new(Guid.NewGuid(), cancelled.OrderRevision, line.Id, 1), Ct)));
        await using var read = database.Open(tenant);
        (await read.Db.StockMovements.CountAsync(Ct)).ShouldBe(2);
        (await read.Db.Parts.SingleAsync(Ct)).Quantity.ShouldBe(0);
    }

    private Task<FleetPartDto> CreatePartAsync(string tenant, Guid? unit = null, string sku = "FILTER") =>
        database.RunAsync(tenant, service => service.CreatePartAsync(new(sku, sku, UnitId: unit), Ct));

    private Task<FleetPurchaseOrderDto> ReadOrderAsync(string tenant, Guid orderId) =>
        database.RunAsync(tenant, service => service.GetPurchaseOrderAsync(orderId, Ct));

    private async Task<(FleetPurchaseOrderOperationDto Order, FleetPurchaseOrderLineDto Line)> ApprovedOrderAsync(
        string tenant, Guid partId, decimal quantity)
    {
        var created = await database.RunAsync(tenant, service => service.CreatePurchaseOrderAsync(
            new(Guid.NewGuid(), null, "Supplier", null, "OMR", [new(partId, quantity, 5)]), Ct));
        var approved = await database.RunAsync(tenant, service => service.ApprovePurchaseOrderAsync(
            created.OrderId, new(Guid.NewGuid(), created.OrderRevision), Ct));
        var line = (await ReadOrderAsync(tenant, created.OrderId)).Lines.Single();
        return (approved, line);
    }
}
