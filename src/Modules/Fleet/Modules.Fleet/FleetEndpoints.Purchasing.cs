using GhaylFleet.Framework.Shared.Identity.Authorization;
using GhaylFleet.Modules.Fleet.Contracts;
using GhaylFleet.Modules.Fleet.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace GhaylFleet.Modules.Fleet;

internal static partial class FleetEndpoints
{
    internal static void MapPurchasing(RouteGroupBuilder group)
    {
        group.MapGet("/purchase-orders", ([AsParameters] FleetListQuery query, FleetService service, CancellationToken ct) =>
            service.ListPurchaseOrdersAsync(query, ct))
            .WithName("ListFleetPurchaseOrders").RequirePermission(FleetPermissions.View);
        group.MapGet("/purchase-orders/{id:guid}", (Guid id, FleetService service, CancellationToken ct) =>
            service.GetPurchaseOrderAsync(id, ct))
            .WithName("GetFleetPurchaseOrder").RequirePermission(FleetPermissions.View);
        group.MapGet("/purchase-orders/{id:guid}/operations", (Guid id, [AsParameters] FleetListQuery query, FleetService service, CancellationToken ct) =>
            service.ListPurchaseOrderOperationsAsync(id, query, ct))
            .WithName("ListFleetPurchaseOrderOperations").RequirePermission(FleetPermissions.View);
        group.MapPost("/purchase-orders", (CreateFleetPurchaseOrderRequest request, FleetService service, CancellationToken ct) =>
            service.CreatePurchaseOrderAsync(request, ct))
            .WithName("CreateFleetPurchaseOrder").RequirePermission(FleetPermissions.Maintain);
        group.MapPost("/purchase-orders/{id:guid}/approve", (Guid id, FleetPurchaseOrderDecisionRequest request, FleetService service, CancellationToken ct) =>
            service.ApprovePurchaseOrderAsync(id, request, ct))
            .WithName("ApproveFleetPurchaseOrder").RequirePermission(FleetPermissions.Approve);
        group.MapPost("/purchase-orders/{id:guid}/cancel", (Guid id, FleetPurchaseOrderDecisionRequest request, FleetService service, CancellationToken ct) =>
            service.CancelPurchaseOrderAsync(id, request, ct))
            .WithName("CancelFleetPurchaseOrder").RequirePermission(FleetPermissions.Approve);
        group.MapPost("/purchase-orders/{id:guid}/receipts", (Guid id, ReceiveFleetPurchaseOrderLineRequest request, FleetService service, CancellationToken ct) =>
            service.ReceivePurchaseOrderLineAsync(id, request, ct))
            .WithName("ReceiveFleetPurchaseOrderLine").RequirePermission(FleetPermissions.Maintain);
        group.MapPost("/purchase-orders/{id:guid}/receipt-reversals", (Guid id, ReverseFleetPurchaseOrderReceiptRequest request, FleetService service, CancellationToken ct) =>
            service.ReversePurchaseOrderReceiptAsync(id, request, ct))
            .WithName("ReverseFleetPurchaseOrderReceipt").RequirePermission(FleetPermissions.Maintain);
        group.MapGet("/stock-locations", ([AsParameters] FleetStockLocationListQuery query, FleetService service, CancellationToken ct) =>
            service.ListStockLocationsAsync(query, ct))
            .WithName("ListFleetStockLocations").RequirePermission(FleetPermissions.View);
        group.MapGet("/stock-locations/parts", ([AsParameters] FleetStockAtLocationQuery query, FleetService service, CancellationToken ct) =>
            service.ListStockAtLocationAsync(query, ct))
            .WithName("ListFleetStockAtLocation").RequirePermission(FleetPermissions.View);
    }
}
