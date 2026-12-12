using System.Text;
using System.Text.Json;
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
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Shouldly;
using Xunit;

namespace Fleet.Tests;

public sealed class FleetFuelCardEndpointTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private const string Prefix = "/api/v1/fleet";
    private const string Evidence = "9215ce57-0766-44ae-bd85-d15f01b67061";
    private const string Decision = """
        {"evidenceId":"9215ce57-0766-44ae-bd85-d15f01b67061","evidenceRevision":1,"vehicleRevision":2,
         "expectedSequence":0,"previousDecisionId":null,"requestId":"08b9b48a-ccbe-4707-9116-d01124161765",
         "action":"reject","reason":"disputed"}
        """;

    private static RouteEndpoint[] Routes(IEndpointRouteBuilder app) =>
        app.DataSources.SelectMany(x => x.Endpoints).OfType<RouteEndpoint>().ToArray();

    [Fact]
    public async Task Ordinary_fleet_composition_exposes_the_sensitive_fuel_card_routes()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Services.AddScoped<FleetService>(_ => throw new InvalidOperationException());
        // Offline inspection routes also require this service for binding inference.
        builder.Services.AddSingleton<IDataProtectionProvider>(_ => throw new InvalidOperationException());
        await using var app = builder.Build();
        app.MapGroup(Prefix).MapFleetEndpoints();
        var routes = Routes(app);
        routes.ShouldNotBeEmpty();
        var cards = routes.Where(x => x.RoutePattern.RawText!.Contains("/fuel-cards", StringComparison.OrdinalIgnoreCase)).ToArray();
        cards.Length.ShouldBe(7);
        foreach (var route in cards)
        {
            route.Metadata.GetMetadata<SensitiveHttpAuditAttribute>().ShouldNotBeNull();
            route.Metadata.GetMetadata<IRequiredPermissionMetadata>().ShouldNotBeNull().RequiredPermissions.Single()
                .ShouldBe(FleetPermissions.Manage);
        }
    }

    [Fact]
    public async Task Sensitive_manage_only_candidate_rechecks_revocation_before_reading_even_when_cache_allows()
    {
        await using var db = new FleetDbContextFactory().CreateDbContext([]);
        var caller = Substitute.For<ICurrentUser>();
        caller.IsAuthenticated().Returns(true);
        caller.GetTenant().Returns("design");
        var actor = Guid.NewGuid();
        caller.GetUserId().Returns(actor);
        var permissions = Substitute.For<IUserPermissionService>();
        // Simulate the ordinary permission policy admitting this actor from a stale cache.
        permissions.HasPermissionAsync(Arg.Any<string>(), FleetPermissions.Manage, Arg.Any<CancellationToken>()).Returns(true);
        permissions.GetActivePermissionsAsync(Arg.Any<string>(), Ct).Returns(new[] { FleetPermissions.View });
        (await permissions.HasPermissionAsync(actor.ToString(), FleetPermissions.Manage, Ct)).ShouldBeTrue();
        var access = new FleetAccess(db, caller, permissions, Substitute.For<IOrganizationParticipants>(), TimeProvider.System);
        var service = new FleetService(db, access, new FleetWriter(db, access, TimeProvider.System), TimeProvider.System);
        var builder = WebApplication.CreateSlimBuilder();
        builder.Services.AddSingleton(access);
        builder.Services.AddSingleton(service);
        await using var app = builder.Build();
        FleetEndpoints.MapFuelCards(app.MapGroup(Prefix));
        var routes = Routes(app);
        routes.Select(x => x.RoutePattern.RawText).Order(StringComparer.Ordinal).ToArray().ShouldBe(
            new[] { "decisions", "history", "import", "pending", "review", "reviewed", "validate" }.Select(x => Prefix + "/fuel-cards/" + x).ToArray());
        foreach (var route in routes)
        {
            route.Metadata.GetMetadata<IHttpMethodMetadata>().ShouldNotBeNull().HttpMethods.Single().ShouldBe("POST");
            route.Metadata.GetMetadata<IAuthorizeData>().ShouldNotBeNull();
            route.Metadata.GetMetadata<IAllowAnonymous>().ShouldBeNull();
            route.Metadata.GetMetadata<IRequiredPermissionMetadata>().ShouldNotBeNull().RequiredPermissions.Single()
                .ShouldBe(FleetPermissions.Manage);
            route.Metadata.GetMetadata<SensitiveHttpAuditAttribute>().ShouldNotBeNull();
            var context = new DefaultHttpContext { RequestServices = app.Services, RequestAborted = Ct };
            await using var body = new MemoryStream(Encoding.UTF8.GetBytes(Decision));
            context.Request.Body = body;
            context.Request.ContentType = "application/json";
            context.Request.Method = "POST";
            var invoke = route.RequestDelegate.ShouldNotBeNull();
            await Should.ThrowAsync<ForbiddenException>(() => invoke(context));
            context.Response.Headers.CacheControl.ToString().ShouldBe("no-store");
            body.Position.ShouldBe(0);
        }

        await permissions.Received(routes.Length).GetActivePermissionsAsync(actor.ToString(), Ct);
        permissions.GetActivePermissionsAsync(Arg.Any<string>(), Ct).Returns(new[] { FleetPermissions.Manage });
        var query = new DefaultHttpContext { RequestServices = app.Services, RequestAborted = Ct };
        query.Request.QueryString = new QueryString("?mode=import");
        await routes[0].RequestDelegate.ShouldNotBeNull()(query);
        query.Response.StatusCode.ShouldBe(StatusCodes.Status400BadRequest);
        query.Response.Headers.CacheControl.ToString().ShouldBe("no-store");
        var delegated = new DefaultHttpContext { RequestServices = app.Services, RequestAborted = Ct };
        delegated.User.AddIdentity(new System.Security.Claims.ClaimsIdentity(
            [new System.Security.Claims.Claim("act_sub", actor.ToString())], "Bearer"));
        await routes[0].RequestDelegate.ShouldNotBeNull()(delegated);
        delegated.Response.StatusCode.ShouldBe(StatusCodes.Status403Forbidden);
    }

    private static HttpRequest Request(Stream body)
    {
        var request = new DefaultHttpContext().Request;
        request.Body = body;
        request.ContentType = "application/json";
        return request;
    }

    [Fact]
    public async Task Pending_page_accepts_next_cursor_and_rejects_unbounded_or_foreign_inputs()
    {
        var vehicle = Guid.NewGuid();
        var cursor = new FuelCardPendingCursor(vehicle, 2, DateTimeOffset.UnixEpoch, Guid.Parse(Evidence));
        string json = JsonSerializer.Serialize(new { VehicleId = vehicle, Limit = 20, After = cursor }, JsonSerializerOptions.Web);
        await using var valid = new MemoryStream(Encoding.UTF8.GetBytes(json));
        var pending = await FleetFuelCardRequest.ReadPendingAsync(Request(valid), Ct);
        pending.VehicleId.ShouldBe(vehicle);
        pending.Limit.ShouldBe(20);
        pending.After.ShouldBe(cursor);

        foreach (string invalid in new[]
        {
            json.Replace("\"limit\":20", "\"limit\":51", StringComparison.Ordinal),
            json.Replace("\"after\":", "\"extra\":", StringComparison.Ordinal),
            JsonSerializer.Serialize(new { VehicleId = Guid.NewGuid(), Limit = 1, After = cursor }, JsonSerializerOptions.Web)
        })
        {
            await using var body = new MemoryStream(Encoding.UTF8.GetBytes(invalid));
            await Should.ThrowAsync<CustomException>(() => FleetFuelCardRequest.ReadPendingAsync(Request(body), Ct));
        }
    }

    [Fact]
    public async Task History_requires_a_strict_bounded_cursor()
    {
        string body = $$"""{"evidenceId":"{{Evidence}}","beforeSequence":null}""";
        await using var valid = new MemoryStream(Encoding.UTF8.GetBytes(body));
        var query = await FleetFuelCardRequest.ReadHistoryAsync(Request(valid), Ct);
        query.EvidenceId.ShouldBe(Guid.Parse(Evidence));
        query.BeforeSequence.ShouldBeNull();
        foreach (string invalid in new[] { "0", "1", "-5", "1.4", "null,\"extra\":1", "null,\"beforeSequence\":5" })
        {
            await using var stream = new MemoryStream(Encoding.UTF8.GetBytes(body.Replace("null", invalid, StringComparison.Ordinal)));
            await Should.ThrowAsync<CustomException>(() => FleetFuelCardRequest.ReadHistoryAsync(Request(stream), Ct));
        }
    }

    [Fact]
    public void Success_projections_only_emit_fields_required_for_the_next_review()
    {
        var decision = new FleetFuelCardDecisionDto(Guid.NewGuid(), Guid.Parse(Evidence), 2, Guid.NewGuid(),
            "correct", "wrong-link", "matched", Guid.NewGuid(), 1, Guid.NewGuid(), DateTimeOffset.UnixEpoch);
        var review = new FleetFuelCardReviewDto(decision.EvidenceId, 1, 2, decision, "single",
            [new(decision.FuelEntryId!.Value, 1, true)]);
        var preview = JsonSerializer.SerializeToElement(FleetEndpoints.FuelCardPreview(review), JsonSerializerOptions.Web);
        var receipt = JsonSerializer.SerializeToElement(FleetEndpoints.FuelCardReceipt(decision), JsonSerializerOptions.Web);
        static string[] Fields(JsonElement value) => value.EnumerateObject().Select(x => x.Name).Order(StringComparer.Ordinal).ToArray();
        Fields(preview).ShouldBe(new[] { "candidateStatus", "candidates", "evidenceId", "evidenceRevision", "latest", "vehicleRevision" });
        Fields(preview.GetProperty("candidates")[0]).ShouldBe(new[] { "alreadyLinked", "fuelEntryId", "revision" });
        Fields(receipt).ShouldBe(new[] { "fuelEntryId", "fuelRevision", "id", "sequence", "state" });
        JsonElement.DeepEquals(preview.GetProperty("latest"), receipt).ShouldBeTrue();
    }

    [Fact]
    public async Task Review_requires_strict_small_json_and_an_explicit_decision()
    {
        await using var preview = new MemoryStream(Encoding.UTF8.GetBytes("{\"evidenceId\":\"" + Evidence + "\"}"));
        (await FleetFuelCardRequest.ReadPreviewAsync(Request(preview), Ct)).ShouldBe(Guid.Parse(Evidence));
        await using var valid = new MemoryStream(Encoding.UTF8.GetBytes(Decision));
        (await FleetFuelCardRequest.ReadDecisionAsync(Request(valid), Ct)).Action.ShouldBe("reject");
        string[] invalid =
        [
            "null", "[]", "{}", Decision + "{}", Decision.PadRight(4097),
            Decision.Replace("\"expectedSequence\":0,", "", StringComparison.Ordinal),
            Decision.Replace("\"previousDecisionId\":null,", "", StringComparison.Ordinal),
            Decision.Replace("\"reject\"", "\"sensitive-marker\"", StringComparison.Ordinal),
            Decision.Replace("\"disputed\"", "\"sensitive-marker\"", StringComparison.Ordinal),
            Decision.Replace("\"disputed\"", "\"\\uD800\"", StringComparison.Ordinal),
            Decision.Replace("\"action\":", "\"\\u0061ction\":\"reject\",\"action\":", StringComparison.Ordinal),
            Decision.Replace("\"action\":", "\"pan\":\"sensitive-marker\",\"action\":", StringComparison.Ordinal),
            Decision.Replace("\"action\":", "\"tenantId\":\"sensitive-marker\",\"action\":", StringComparison.Ordinal),
            Decision.Replace("\"action\":", "\"Action\":", StringComparison.Ordinal),
            Decision.Replace("\"vehicleRevision\":2", "\"vehicleRevision\":\"2\"", StringComparison.Ordinal)
        ];
        foreach (string input in invalid)
        {
            await using var stream = new MemoryStream(Encoding.UTF8.GetBytes(input));
            var error = await Should.ThrowAsync<CustomException>(() => FleetFuelCardRequest.ReadDecisionAsync(Request(stream), Ct));
            error.InnerException.ShouldBeNull();
            error.ToString().ShouldNotContain("sensitive-marker");
        }
        valid.Position = 0;
        await Should.ThrowAsync<CustomException>(() => FleetFuelCardRequest.ReadPreviewAsync(Request(valid), Ct));
    }
}
