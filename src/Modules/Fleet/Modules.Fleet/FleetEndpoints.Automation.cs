using GhaylFleet.Framework.Shared.Identity.Authorization;
using GhaylFleet.Modules.Fleet.Contracts;
using GhaylFleet.Modules.Fleet.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace GhaylFleet.Modules.Fleet;

internal static partial class FleetEndpoints
{
    static partial void MapAutomation(RouteGroupBuilder group)
    {
        group.MapGet("/maintenance-rules", ([AsParameters] FleetListQuery query, Guid? activeWorkOrderId, FleetService service, CancellationToken ct) => service.ListMaintenanceRulesAsync(query, activeWorkOrderId, ct))
            .WithName("ListFleetMaintenanceRules").RequirePermission(FleetPermissions.View);
        group.MapGet("/maintenance-rules/{id:guid}", (Guid id, FleetService service, CancellationToken ct) => service.GetMaintenanceRuleAsync(id, ct))
            .WithName("GetFleetMaintenanceRule").RequirePermission(FleetPermissions.View);
        group.MapPost("/maintenance-rules", (SaveFleetMaintenanceRuleRequest request, FleetService service, CancellationToken ct) => service.CreateMaintenanceRuleAsync(request, ct))
            .WithName("CreateFleetMaintenanceRule").RequirePermission(FleetPermissions.Maintain);
        group.MapPut("/maintenance-rules/{id:guid}", (Guid id, SaveFleetMaintenanceRuleRequest request, FleetService service, CancellationToken ct) => service.UpdateMaintenanceRuleAsync(id, request, ct))
            .WithName("UpdateFleetMaintenanceRule").RequirePermission(FleetPermissions.Maintain);
        group.MapPost("/maintenance-rules/{id:guid}/pause", (Guid id, FleetDecisionRequest request, FleetService service, CancellationToken ct) => service.PauseMaintenanceRuleAsync(id, request, ct))
            .WithName("PauseFleetMaintenanceRule").RequirePermission(FleetPermissions.Maintain);
        group.MapPost("/maintenance-rules/{id:guid}/resume", (Guid id, FleetDecisionRequest request, FleetService service, CancellationToken ct) => service.ResumeMaintenanceRuleAsync(id, request, ct))
            .WithName("ResumeFleetMaintenanceRule").RequirePermission(FleetPermissions.Maintain);
        group.MapPost("/maintenance-rules/run-due", (RunFleetMaintenanceRulesRequest request, FleetService service, CancellationToken ct) => service.RunMaintenanceRulesAsync(request, ct))
            .WithName("RunFleetMaintenanceRules").RequirePermission(FleetPermissions.Maintain);
    }
}
