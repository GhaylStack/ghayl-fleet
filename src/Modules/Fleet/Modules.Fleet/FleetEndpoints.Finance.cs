using GhaylFleet.Framework.Shared.Identity.Authorization;
using GhaylFleet.Modules.Fleet.Contracts;
using GhaylFleet.Modules.Fleet.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace GhaylFleet.Modules.Fleet;

internal static partial class FleetEndpoints
{
    static partial void MapFinance(RouteGroupBuilder group)
    {
        group.MapGet("/expenses", ([AsParameters] FleetExpenseListQuery query, FleetService service, CancellationToken ct) => service.ListExpensesAsync(query, ct))
            .WithName("ListFleetExpenses").RequirePermission(FleetPermissions.View);
        group.MapGet("/expenses/{id:guid}", (Guid id, FleetService service, CancellationToken ct) => service.GetExpenseAsync(id, ct))
            .WithName("GetFleetExpense").RequirePermission(FleetPermissions.View);
        group.MapPost("/expenses", (SaveFleetExpenseRequest request, FleetService service, CancellationToken ct) => service.CreateExpenseAsync(request, ct))
            .WithName("CreateFleetExpense").RequirePermission(FleetPermissions.Manage);
        group.MapPut("/expenses/{id:guid}", (Guid id, SaveFleetExpenseRequest request, FleetService service, CancellationToken ct) => service.UpdateExpenseAsync(id, request, ct))
            .WithName("UpdateFleetExpense").RequirePermission(FleetPermissions.Manage);
        group.MapGet("/warranties", ([AsParameters] FleetWarrantyListQuery query, FleetService service, CancellationToken ct) => service.ListWarrantiesAsync(query, ct))
            .WithName("ListFleetWarranties").RequirePermission(FleetPermissions.View);
        group.MapGet("/warranties/{id:guid}", (Guid id, FleetService service, CancellationToken ct) => service.GetWarrantyAsync(id, ct))
            .WithName("GetFleetWarranty").RequirePermission(FleetPermissions.View);
        group.MapPost("/warranties", (SaveFleetWarrantyRequest request, FleetService service, CancellationToken ct) => service.CreateWarrantyAsync(request, ct))
            .WithName("CreateFleetWarranty").RequirePermission(FleetPermissions.Maintain);
        group.MapPut("/warranties/{id:guid}", (Guid id, SaveFleetWarrantyRequest request, FleetService service, CancellationToken ct) => service.UpdateWarrantyAsync(id, request, ct))
            .WithName("UpdateFleetWarranty").RequirePermission(FleetPermissions.Maintain);
        group.MapGet("/cost-summary", ([AsParameters] FleetCostQuery query, FleetService service, CancellationToken ct) => service.GetCostSummaryAsync(query, ct))
            .WithName("FleetCostSummary").RequirePermission(FleetPermissions.View);
    }
}
