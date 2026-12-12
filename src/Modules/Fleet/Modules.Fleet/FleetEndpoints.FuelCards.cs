using GhaylFleet.Framework.Shared.Auditing;
using GhaylFleet.Framework.Shared.Constants;
using GhaylFleet.Framework.Shared.Identity.Authorization;
using GhaylFleet.Modules.Fleet.Contracts;
using GhaylFleet.Modules.Fleet.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace GhaylFleet.Modules.Fleet;

internal static partial class FleetEndpoints
{
    internal static void MapFuelCards(RouteGroupBuilder fleet)
    {
        var group = fleet.MapGroup("/fuel-cards").RequireAuthorization().RequirePermission(FleetPermissions.Manage)
            .WithMetadata(new SensitiveHttpAuditAttribute())
            .AddEndpointFilter(ProtectFuelCardRequestAsync);

        group.MapPost("/validate", async (HttpRequest request, FleetService service, CancellationToken ct) =>
            Results.Ok(new { Validated = await service.ImportFuelCardRequestAsync(request, true, ct).ConfigureAwait(false) }))
            .WithName("ValidateFleetFuelCards");
        group.MapPost("/import", async (HttpRequest request, FleetService service, CancellationToken ct) =>
            Results.Ok(new { Imported = await service.ImportFuelCardRequestAsync(request, false, ct).ConfigureAwait(false) }))
            .WithName("ImportFleetFuelCards");
        group.MapPost("/pending", async (HttpRequest request, FleetService service, CancellationToken ct) =>
        {
            var page = await FleetFuelCardRequest.ReadPendingAsync(request, ct).ConfigureAwait(false);
            return Results.Ok(await service.GetPendingFuelCardsAsync(page.VehicleId, page.Limit, page.After, ct)
                .ConfigureAwait(false));
        }).WithName("ListPendingFleetFuelCards");
        group.MapPost("/reviewed", async (HttpRequest request, FleetService service, CancellationToken ct) =>
        {
            var page = await FleetFuelCardRequest.ReadPendingAsync(request, ct).ConfigureAwait(false);
            return Results.Ok(await service.GetReviewedFuelCardsAsync(page.VehicleId, page.Limit, page.After, ct)
                .ConfigureAwait(false));
        }).WithName("ListReviewedFleetFuelCards");
        group.MapPost("/review", async (HttpRequest request, FleetService service, CancellationToken ct) =>
        {
            var id = await FleetFuelCardRequest.ReadPreviewAsync(request, ct).ConfigureAwait(false);
            var review = await service.GetFuelCardReviewAsync(id, ct).ConfigureAwait(false);
            return Results.Ok(FuelCardPreview(review));
        }).WithName("PreviewFleetFuelCardReview");
        group.MapPost("/history", async (HttpRequest request, FleetService service, CancellationToken ct) =>
        {
            var page = await FleetFuelCardRequest.ReadHistoryAsync(request, ct).ConfigureAwait(false);
            return Results.Ok(await service.GetFuelCardHistoryAsync(page.EvidenceId, page.BeforeSequence, ct)
                .ConfigureAwait(false));
        }).WithName("ListFleetFuelCardHistory");
        group.MapPost("/decisions", async (HttpRequest request, FleetService service, CancellationToken ct) =>
        {
            var command = await FleetFuelCardRequest.ReadDecisionAsync(request, ct).ConfigureAwait(false);
            var decision = await service.ReviewFuelCardAsync(command, ct).ConfigureAwait(false);
            return Results.Ok(FuelCardReceipt(decision));
        }).WithName("DecideFleetFuelCardReview");
    }

    internal static object FuelCardPreview(FleetFuelCardReviewDto review) => new
    {
        review.EvidenceId, review.EvidenceRevision, review.VehicleRevision,
        Latest = review.Latest is null ? null : FuelCardReceipt(review.Latest),
        review.CandidateStatus,
        Candidates = review.Candidates.Select(x => new { x.FuelEntryId, x.Revision, x.AlreadyLinked }).ToArray()
    };

    internal static object FuelCardReceipt(FleetFuelCardDecisionDto decision) =>
        new { decision.Id, decision.Sequence, decision.State, decision.FuelEntryId, decision.FuelRevision };

    private static async ValueTask<object?> ProtectFuelCardRequestAsync(EndpointFilterInvocationContext invocation,
        EndpointFilterDelegate next)
    {
        var context = invocation.HttpContext;
        // The host must also cover errors before dispatch, including authentication.
        context.Response.Headers.CacheControl = "no-store";
        context.Response.OnStarting(static state =>
        {
            ((HttpResponse)state).Headers.CacheControl = "no-store";
            return Task.CompletedTask;
        }, context.Response);
        if (context.User.HasClaim(c => c.Type == ClaimConstants.ActorSubject))
            return Results.StatusCode(StatusCodes.Status403Forbidden);
        var access = context.RequestServices.GetRequiredService<FleetAccess>();
        await access.RequireCurrentPermissionAsync(FleetPermissions.Manage, context.RequestAborted).ConfigureAwait(false);
        if (context.Request.QueryString.HasValue) return Results.BadRequest();
        return await next(invocation).ConfigureAwait(false);
    }
}
