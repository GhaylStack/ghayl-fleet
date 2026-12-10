using GhaylFleet.Framework.Shared.Auditing;
using GhaylFleet.Framework.Shared.Identity.Authorization;
using GhaylFleet.Modules.Fleet.Contracts;
using GhaylFleet.Modules.Fleet.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace GhaylFleet.Modules.Fleet;

internal static partial class FleetEndpoints
{
    internal static void MapTripCalendarReads(RouteGroupBuilder group)
    {
        group.MapGet("/trips/calendar", ([AsParameters] FleetTripCalendarQuery query, FleetService service, HttpContext context, CancellationToken ct) =>
            {
                context.Response.Headers.CacheControl = "no-store";
                return service.ListTripCalendarAsync(query, ct);
            })
            .WithName("ListFleetTripCalendar")
            .WithMetadata(new SensitiveHttpAuditAttribute())
            .RequirePermission(FleetPermissions.View);

        group.MapGet("/trips/availability", ([AsParameters] FleetTripAvailabilityQuery query, FleetService service, HttpContext context, CancellationToken ct) =>
            {
                context.Response.Headers.CacheControl = "no-store";
                return service.GetTripAvailabilityAsync(query, ct);
            })
            .WithName("GetFleetTripAvailability")
            .WithMetadata(new SensitiveHttpAuditAttribute())
            .RequirePermission(FleetPermissions.Dispatch);
    }
}
