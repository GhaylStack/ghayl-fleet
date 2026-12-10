using System.Text;
using GhaylFleet.Framework.Shared.Auditing;
using GhaylFleet.Framework.Shared.Identity.Authorization;
using GhaylFleet.Modules.Fleet;
using GhaylFleet.Modules.Fleet.Contracts;
using GhaylFleet.Modules.Fleet.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Http;
using Shouldly;
using Xunit;

namespace Fleet.Tests;

public sealed class FleetTripRouteBindingTests
{
    private sealed class Deny : IFleetTripRouteApproval
    {
        public FleetTripRouteGrant? Resolve(FleetTripRouteScope scope, IReadOnlyList<FleetRouteStop> stops) => null;
    }

    [Fact]
    public async Task ExplicitMapperRequiresDispatchAndSensitiveAudit()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Services.AddScoped<FleetService>(_ => throw new InvalidOperationException());
        await using var app = builder.Build();
        var group = app.MapGroup("/fleet");
        FleetEndpoints.MapApprovedTripRouting(group, new Deny());
        var endpoint = ((IEndpointRouteBuilder)app).DataSources.SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>().Single();
        endpoint.RoutePattern.RawText.ShouldBe("/fleet/trips/{id:guid}/route-preview");
        endpoint.Metadata.GetMetadata<HttpMethodMetadata>()!.HttpMethods.ShouldBe(["POST"]);
        endpoint.Metadata.GetMetadata<SensitiveHttpAuditAttribute>().ShouldNotBeNull();
        endpoint.Metadata.GetMetadata<RequiredPermissionAttribute>()!.RequiredPermission.ShouldBe(FleetPermissions.Dispatch);
    }

    private static HttpRequest Request(string body)
    {
        var request = new DefaultHttpContext().Request;
        request.ContentType = "application/json";
        request.Body = new MemoryStream(Encoding.UTF8.GetBytes(body));
        return request;
    }

    [Fact]
    public async Task ReadsOnlyBoundedJsonWithoutQueryOrParserDiagnostics()
    {
        const string body = """
            {"tripRevision":3,"vehicleId":"11111111-1111-1111-1111-111111111111","vehicleRevision":2,
             "stops":[{"latitude":1,"longitude":2},{"latitude":3,"longitude":4}]}
            """;
        var ct = TestContext.Current.CancellationToken;
        var valid = await FleetEndpoints.ReadRoutePreviewAsync(Request(body), ct);
        valid.ShouldNotBeNull();
        valid.TripRevision.ShouldBe(3);
        valid.VehicleRevision.ShouldBe(2);
        valid.Stops!.Count.ShouldBe(2);
        foreach (string invalid in new[]
                 {
                     "{", """{"origin":"private"}""", """{"tripRevision":1,"tripRevision":2}""",
                     """{"stops":[{"latitude":"private"}]}""", body + new string(' ', 8192)
                 })
        {
            (await FleetEndpoints.ReadRoutePreviewAsync(Request(invalid), ct)).ShouldBeNull();
        }

        var query = Request(body);
        query.QueryString = new QueryString("?unexpected=value");
        (await FleetEndpoints.ReadRoutePreviewAsync(query, ct)).ShouldBeNull();
        var text = Request(body);
        text.ContentType = "text/plain";
        (await FleetEndpoints.ReadRoutePreviewAsync(text, ct)).ShouldBeNull();
    }
}
