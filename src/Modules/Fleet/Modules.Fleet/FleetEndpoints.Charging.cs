using GhaylFleet.Framework.Shared.Auditing;
using GhaylFleet.Framework.Shared.Identity.Authorization;
using GhaylFleet.Modules.Fleet.Contracts;
using GhaylFleet.Modules.Fleet.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

namespace GhaylFleet.Modules.Fleet;

internal static partial class FleetEndpoints
{
    private static void MapCharging(RouteGroupBuilder group)
    {
        var charging = group.MapGroup("/charging-events").WithMetadata(new SensitiveHttpAuditAttribute());
        charging.MapGet("", ([AsParameters] FleetListQuery query, FleetService service, CancellationToken ct) =>
                service.ListChargingEventsAsync(query, ct))
            .WithName("ListFleetChargingEvents").RequirePermission(FleetPermissions.View);
        charging.MapGet("/{id:guid}", (Guid id, FleetService service, CancellationToken ct) =>
                service.GetChargingEventAsync(id, ct))
            .WithName("GetFleetChargingEvent").RequirePermission(FleetPermissions.View);
        charging.MapGet("/{id:guid}/revisions", (Guid id, [AsParameters] FleetListQuery query, FleetService service, CancellationToken ct) =>
                service.ListChargingRevisionsAsync(id, query, ct))
            .WithName("ListFleetChargingRevisions").RequirePermission(FleetPermissions.View);
        charging.MapPost("", (CreateFleetChargingRequest request, FleetService service, CancellationToken ct) =>
                service.CreateChargingEventAsync(request, ct))
            .WithName("CreateFleetChargingEvent").RequirePermission(FleetPermissions.Manage);
        charging.MapPost("/import/validate", (ImportFleetChargingRequest request, FleetService service, CancellationToken ct) =>
                service.ImportChargingEventsAsync(request, validateOnly: true, ct))
            .WithName("ValidateFleetChargingImport").RequirePermission(FleetPermissions.Manage)
            .WithMetadata(new RequestSizeLimitAttribute(128 * 1024));
        charging.MapPost("/import", (ImportFleetChargingRequest request, FleetService service, CancellationToken ct) =>
                service.ImportChargingEventsAsync(request, validateOnly: false, ct))
            .WithName("ImportFleetChargingEvents").RequirePermission(FleetPermissions.Manage)
            .WithMetadata(new RequestSizeLimitAttribute(128 * 1024));
        charging.MapPut("/{id:guid}", (Guid id, CorrectFleetChargingRequest request, FleetService service, CancellationToken ct) =>
                service.CorrectChargingEventAsync(id, request, ct))
            .WithName("CorrectFleetChargingEvent").RequirePermission(FleetPermissions.Manage);
    }
}
