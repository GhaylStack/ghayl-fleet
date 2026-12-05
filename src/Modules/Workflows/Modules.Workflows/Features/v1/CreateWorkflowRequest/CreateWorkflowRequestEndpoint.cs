using GhaylFleet.Framework.Web.Idempotency;
using GhaylFleet.Framework.Shared.Identity.Authorization;
using GhaylFleet.Modules.Workflows.Contracts;
using GhaylFleet.Modules.Workflows.Contracts.v1;
using Mediator;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace GhaylFleet.Modules.Workflows.Features.v1.CreateWorkflowRequest;

public static class CreateWorkflowRequestEndpoint
{
    internal static RouteHandlerBuilder MapCreateWorkflowRequestEndpoint(this IEndpointRouteBuilder endpoints) =>
        endpoints.MapPost("/requests", async (CreateWorkflowRequestCommand command, IMediator mediator, CancellationToken ct) =>
            Results.Ok(await mediator.Send(command, ct).ConfigureAwait(false)))
            .WithName("CreateWorkflowRequest").RequirePermission(WorkflowPermissions.Request)
            .WithIdempotency();
}
