using GhaylFleet.Framework.Shared.Auditing;
using GhaylFleet.Framework.Shared.Constants;
using GhaylFleet.Framework.Shared.Identity.Authorization;
using GhaylFleet.Modules.Fleet.Contracts;
using GhaylFleet.Modules.Fleet.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace GhaylFleet.Modules.Fleet;

internal static partial class FleetEndpoints
{
    internal static void MapCostSources(RouteGroupBuilder group)
    {
        group.MapPost("/cost-summary/sources", async (CostSourceQuery query, FleetService service, HttpContext context, CancellationToken ct) =>
            {
                context.Response.Headers.CacheControl = "no-store";
                if (context.User.HasClaim(c => c.Type == ClaimConstants.ActorSubject))
                    return Results.StatusCode(StatusCodes.Status403Forbidden);
                return Results.Ok(await service.GetCostSourcesAsync(query, ct).ConfigureAwait(false));
            })
            .WithName("ListFleetCostSources")
            .WithMetadata(new SensitiveHttpAuditAttribute())
            .RequirePermission(FleetPermissions.View);
    }
}
