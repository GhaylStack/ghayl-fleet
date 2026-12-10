using System.Text;
using GhaylFleet.Framework.Core.Context;
using GhaylFleet.Framework.Core.Exceptions;
using GhaylFleet.Framework.Shared.Auditing;
using GhaylFleet.Framework.Shared.Identity.Authorization;
using GhaylFleet.Modules.Fleet;
using GhaylFleet.Modules.Fleet.Contracts;
using GhaylFleet.Modules.Fleet.Data;
using GhaylFleet.Modules.Fleet.Services;
using GhaylFleet.Modules.Identity.Contracts.Services;
using GhaylFleet.Modules.Organizations.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Http;
using NSubstitute;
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
        builder.Services.AddScoped<FleetAccess>(_ => throw new InvalidOperationException());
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

    [Fact]
    public async Task Withdrawn_dispatch_is_denied_before_reading_the_preview_body()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var db = new FleetDbContextFactory().CreateDbContext([]);
        var caller = Substitute.For<ICurrentUser>();
        caller.IsAuthenticated().Returns(true);
        caller.GetTenant().Returns("design");
        var actor = Guid.NewGuid();
        caller.GetUserId().Returns(actor);
        var permissions = Substitute.For<IUserPermissionService>();
        permissions.HasPermissionAsync(actor.ToString(), FleetPermissions.Dispatch, ct).Returns(true);
        permissions.GetActivePermissionsAsync(actor.ToString(), ct).Returns(new[] { FleetPermissions.View });
        (await permissions.HasPermissionAsync(actor.ToString(), FleetPermissions.Dispatch, ct)).ShouldBeTrue();
        var access = new FleetAccess(db, caller, permissions, Substitute.For<IOrganizationParticipants>(), TimeProvider.System);
        var builder = WebApplication.CreateSlimBuilder();
        builder.Services.AddSingleton(access);
        builder.Services.AddSingleton(new FleetService(db, access, new FleetWriter(db, access, TimeProvider.System), TimeProvider.System));
        await using var app = builder.Build();
        FleetEndpoints.MapApprovedTripRouting(app.MapGroup("/fleet"), new Deny());
        var endpoint = ((IEndpointRouteBuilder)app).DataSources.SelectMany(source => source.Endpoints).Single();
        var context = new DefaultHttpContext { RequestServices = app.Services, RequestAborted = ct };
        context.Request.Method = HttpMethods.Post;
        context.Request.RouteValues["id"] = Guid.NewGuid().ToString();
        context.Request.ContentType = "application/json";
        await using var body = new MemoryStream(Encoding.UTF8.GetBytes("{}"));
        context.Request.Body = body;
        context.Request.ContentLength = body.Length;
        await Should.ThrowAsync<ForbiddenException>(() => endpoint.RequestDelegate!(context));
        body.Position.ShouldBe(0);
        context.Response.Headers.CacheControl.ToString().ShouldBe("no-store");
        await permissions.Received(1).GetActivePermissionsAsync(actor.ToString(), ct);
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
