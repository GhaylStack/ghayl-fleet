using GhaylFleet.Modules.Identity.Contracts.Services;
using GhaylFleet.Modules.Organizations.Authorization;
using GhaylFleet.Modules.Organizations.Contracts.v1;
using Mediator;
using P = GhaylFleet.Modules.Organizations.Contracts.Authorization.OrganizationsPermissions;

namespace GhaylFleet.Modules.Organizations.Features.v1.GetOrganizationCapabilities;

public sealed class GetOrganizationCapabilitiesQueryHandler(OrganizationAccess access, IUserPermissionService permissions)
    : IQueryHandler<GetOrganizationCapabilitiesQuery, OrganizationCapabilities>
{
    public async ValueTask<OrganizationCapabilities> Handle(GetOrganizationCapabilitiesQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        await access.RequireAsync(P.View, cancellationToken).ConfigureAwait(false);
        string actor = access.Actor.ToString();
        bool admin = await access.IsTenantAdminAsync(cancellationToken).ConfigureAwait(false);
        bool roots = admin && await permissions.HasPermissionAsync(actor, P.ManageHierarchy, cancellationToken).ConfigureAwait(false);
        bool grants = admin && await permissions.HasPermissionAsync(actor, P.ManageGrants, cancellationToken).ConfigureAwait(false);
        if (query.UnitId is not { } id) return new(false, false, grants, roots);
        if (!await access.CanAccessAsync(id, P.View, cancellationToken).ConfigureAwait(false)) throw OrganizationErrors.Missing();
        return new(await access.CanAccessAsync(id, P.ManageHierarchy, cancellationToken).ConfigureAwait(false),
            await access.CanAccessAsync(id, P.ManageMembers, cancellationToken).ConfigureAwait(false), grants, roots);
    }
}
