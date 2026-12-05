using GhaylFleet.Framework.Shared.Identity.Authorization;
using GhaylFleet.Modules.Organizations.Contracts.Authorization;
using GhaylFleet.Modules.Organizations.Contracts.v1;
using Mediator;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace GhaylFleet.Modules.Organizations.Features.v1.AddMembership;

public static class AddMembershipEndpoint
{
    internal static RouteHandlerBuilder MapAddMembershipEndpoint(this IEndpointRouteBuilder endpoints) =>
        endpoints.MapPost("/units/{id:guid}/memberships", async (Guid id, AddMembershipCommand command, IMediator mediator, CancellationToken ct) =>
            Results.Ok(await mediator.Send(command with { Id = id }, ct).ConfigureAwait(false)))
            .WithName("AddMembership").RequirePermission(OrganizationsPermissions.ManageMembers);
}
