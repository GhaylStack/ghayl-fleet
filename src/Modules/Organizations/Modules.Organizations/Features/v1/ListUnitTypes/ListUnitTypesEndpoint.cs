using GhaylFleet.Framework.Shared.Identity.Authorization;
using GhaylFleet.Modules.Organizations.Contracts.Authorization;
using GhaylFleet.Modules.Organizations.Contracts.v1;
using Mediator;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace GhaylFleet.Modules.Organizations.Features.v1.ListUnitTypes;

public static class ListUnitTypesEndpoint
{
    internal static RouteHandlerBuilder MapListUnitTypesEndpoint(this IEndpointRouteBuilder endpoints) =>
        endpoints.MapGet("/types", async (IMediator mediator, CancellationToken ct) =>
            Results.Ok(await mediator.Send(new ListUnitTypesQuery(), ct).ConfigureAwait(false)))
            .WithName("ListUnitTypes").RequirePermission(OrganizationsPermissions.View);
}
