using GhaylFleet.Framework.Shared.Auditing;
using GhaylFleet.Framework.Shared.Identity.Authorization;
using GhaylFleet.Modules.Fleet;
using GhaylFleet.Modules.Fleet.Contracts;
using GhaylFleet.Modules.Fleet.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;

namespace Fleet.Tests;

public sealed class FleetTripCalendarEndpointTests
{
    [Fact]
    public async Task Ordinary_fleet_routes_offer_calendar_reads_with_distinct_permissions_and_sensitive_metadata()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Services.AddScoped<FleetService>(_ => throw new InvalidOperationException());
        builder.Services.AddSingleton<IDataProtectionProvider>(_ => throw new InvalidOperationException());
        await using var app = builder.Build();
        app.MapGroup("/api/v1/fleet").MapFleetEndpoints();
        var routes = ((IEndpointRouteBuilder)app).DataSources.SelectMany(x => x.Endpoints).OfType<RouteEndpoint>();
        foreach (var (path, permission) in new[]
        {
            ("calendar", FleetPermissions.View),
            ("availability", FleetPermissions.Dispatch)
        })
        {
            var route = routes.Single(x => x.RoutePattern.RawText == "/api/v1/fleet/trips/" + path);
            route.Metadata.GetMetadata<IHttpMethodMetadata>().ShouldNotBeNull().HttpMethods.Single().ShouldBe("GET");
            route.Metadata.GetMetadata<IRequiredPermissionMetadata>().ShouldNotBeNull().RequiredPermissions.Single()
                .ShouldBe(permission);
            route.Metadata.GetMetadata<SensitiveHttpAuditAttribute>().ShouldNotBeNull();
        }
    }
}
