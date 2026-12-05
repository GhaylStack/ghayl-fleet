using GhaylFleet.Framework.Web.Idempotency;
using GhaylFleet.Modules.Workflows.Contracts.v1;
using Mediator;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace GhaylFleet.Modules.Workflows.Features.v1.ActOnWorkflow;

public static class SetWorkflowDecisionEndpoint
{
    internal static RouteHandlerBuilder MapSetWorkflowDecisionEndpoint(this IEndpointRouteBuilder endpoints) =>
        endpoints.MapPost("/requests/act", async (ActOnWorkflowCommand command, IMediator mediator, CancellationToken ct) =>
            Results.Ok(await mediator.Send(command, ct).ConfigureAwait(false)))
            .WithName("SetWorkflowDecision")
            .WithIdempotency();
}
