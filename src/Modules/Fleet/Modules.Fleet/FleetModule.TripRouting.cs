using GhaylFleet.Framework.Shared.Auditing;
using GhaylFleet.Framework.Shared.Identity.Authorization;
using GhaylFleet.Modules.Fleet.Contracts;
using GhaylFleet.Modules.Fleet.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace GhaylFleet.Modules.Fleet;

public sealed partial class FleetModule
{
    private static void ConfigureTripRouting(IHostApplicationBuilder builder)
    {
        // Apply changes on restart. Neither a tenant setting nor a request may select a provider.
        string? dataset = builder.Configuration["FleetRouting:Dataset"];
        string? tenants = builder.Configuration["FleetRouting:Tenants"];
        builder.Services.AddSingleton(_ => new FleetRouteDeployment(dataset, tenants));
    }

    private static void MapTripRouting(RouteGroupBuilder group, IEndpointRouteBuilder endpoints)
    {
        var deployment = endpoints.ServiceProvider.GetRequiredService<FleetRouteDeployment>();
        group.MapGet("/trips/route-coverage", async (HttpContext context, [Microsoft.AspNetCore.Mvc.FromServices] FleetAccess access, CancellationToken ct) =>
        {
            context.Response.Headers.CacheControl = "no-store";
            await access.RequireCurrentPermissionAsync(FleetPermissions.Dispatch, ct).ConfigureAwait(false);
            bool enabled = deployment.Allows(access.Tenant) && !context.User.HasClaim(c => c.Type == "act_sub");
            return Results.Ok(new { enabled, dataset = enabled ? FleetRouteDeployment.Dataset : null });
        }).WithName("FleetTripRouteCoverage")
          .WithMetadata(new SensitiveHttpAuditAttribute())
          .RequirePermission(FleetPermissions.Dispatch);
        FleetEndpoints.MapApprovedTripRouting(group, deployment);
    }
}
