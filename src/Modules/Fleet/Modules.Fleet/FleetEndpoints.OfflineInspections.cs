using GhaylFleet.Framework.Shared.Auditing;
using GhaylFleet.Framework.Shared.Identity.Authorization;
using GhaylFleet.Modules.Fleet.Contracts;
using GhaylFleet.Modules.Fleet.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace GhaylFleet.Modules.Fleet;

internal static partial class FleetEndpoints
{
    private static void MapOfflineInspections(RouteGroupBuilder group)
    {
        group.MapPost("/inspections/offline-grants/{vehicleId:guid}",
                (Guid vehicleId, FleetService service, IDataProtectionProvider protection, HttpContext context, CancellationToken ct) =>
                {
                    context.Response.Headers.CacheControl = "no-store";
                    return service.GrantOfflineInspectionAsync(vehicleId, protection, ct);
                })
            .WithName("GrantFleetOfflineInspection")
            .WithMetadata(new SensitiveHttpAuditAttribute())
            .RequirePermission(FleetPermissions.Maintain);
        group.MapPost("/inspections/offline-submissions",
                (SubmitFleetInspectionRequest request, FleetService service, IDataProtectionProvider protection, HttpContext context, CancellationToken ct) =>
                {
                    context.Response.Headers.CacheControl = "no-store";
                    return service.SubmitOfflineInspectionAsync(request, protection, ct);
                })
            .WithName("SubmitFleetOfflineInspection")
            .WithMetadata(new SensitiveHttpAuditAttribute())
            .RequirePermission(FleetPermissions.Maintain);
    }
}
