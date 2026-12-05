using GhaylFleet.Modules.Organizations.Authorization;
using GhaylFleet.Modules.Organizations.Contracts.v1;
using GhaylFleet.Modules.Organizations.Data;
using Mediator;
using Microsoft.EntityFrameworkCore;
using P = GhaylFleet.Modules.Organizations.Contracts.Authorization.OrganizationsPermissions;

namespace GhaylFleet.Modules.Organizations.Features.v1.ListUnitTypes;

public sealed class ListUnitTypesQueryHandler(OrganizationsDbContext db, OrganizationAccess access)
    : IQueryHandler<ListUnitTypesQuery, List<UnitTypeDto>>
{
    public async ValueTask<List<UnitTypeDto>> Handle(ListUnitTypesQuery query, CancellationToken cancellationToken)
    {
        await access.RequireAsync(P.View, cancellationToken).ConfigureAwait(false);
        return await db.UnitTypes.OrderBy(t => t.Name).Select(t => new UnitTypeDto(t.Id, t.Name, t.ArabicName))
            .ToListAsync(cancellationToken).ConfigureAwait(false);
    }
}
