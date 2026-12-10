using GhaylFleet.Framework.Shared.Identity.Authorization;
using GhaylFleet.Modules.Fleet.Contracts;
using GhaylFleet.Modules.Fleet.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace GhaylFleet.Modules.Fleet;

internal static partial class FleetEndpoints
{
    internal static void MapTires(RouteGroupBuilder group)
    {
        group.MapGet("/tires", ([AsParameters] FleetListQuery query, FleetService service, CancellationToken ct) =>
            service.ListTiresAsync(query, ct))
            .WithName("ListFleetTires").RequirePermission(FleetPermissions.View);
        group.MapGet("/tires/{id:guid}/history", (Guid id, [AsParameters] FleetListQuery query, FleetService service, CancellationToken ct) =>
            service.ListTireHistoryAsync(id, query, ct))
            .WithName("ListFleetTireHistory").RequirePermission(FleetPermissions.View);
        group.MapPost("/tires", (RegisterFleetTireRequest request, FleetService service, CancellationToken ct) =>
            service.RegisterTireAsync(request, ct))
            .WithName("RegisterFleetTire").RequirePermission(FleetPermissions.Maintain);
        group.MapPost("/vehicles/{id:guid}/tire-fitments", (Guid id, ChangeFleetTiresRequest request, FleetService service, CancellationToken ct) =>
            service.ChangeVehicleTiresAsync(id, request, ct))
            .WithName("ChangeFleetTireFitments").RequirePermission(FleetPermissions.Maintain);
    }
}
