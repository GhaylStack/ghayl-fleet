using GhaylFleet.Framework.Shared.Identity.Authorization;
using GhaylFleet.Modules.Organizations.Contracts.Authorization;
using GhaylFleet.Modules.Organizations.Contracts.v1;
using Mediator;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace GhaylFleet.Modules.Organizations.Features.v1.CreateUnit;

public static class CreateUnitEndpoint
{
    internal static RouteHandlerBuilder MapCreateUnitEndpoint(this IEndpointRouteBuilder endpoints) =>
        endpoints.MapPost("/units", async (CreateUnitCommand command, IMediator mediator, CancellationToken ct) =>
            Results.Ok(await mediator.Send(command, ct).ConfigureAwait(false)))
            .WithName("CreateUnit").RequirePermission(OrganizationsPermissions.ManageHierarchy);
}
