using GhaylFleet.Modules.Organizations.Authorization;
using GhaylFleet.Modules.Organizations.Contracts.v1;
using GhaylFleet.Modules.Organizations.Data;
using Mediator;
using Microsoft.EntityFrameworkCore;
using P = GhaylFleet.Modules.Organizations.Contracts.Authorization.OrganizationsPermissions;

namespace GhaylFleet.Modules.Organizations.Features.v1.GetMemberships;

public sealed class GetMembershipsQueryHandler(OrganizationsDbContext db, OrganizationAccess access)
    : IQueryHandler<GetMembershipsQuery, List<MemberDto>>
{
    public async ValueTask<List<MemberDto>> Handle(GetMembershipsQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var units = await access.VisibleAsync(P.ManageMembers, cancellationToken).ConfigureAwait(false);
        if (!await units.AnyAsync(u => u.Id == query.Id, cancellationToken).ConfigureAwait(false)) throw OrganizationErrors.Missing();
        return await db.Memberships.Where(m => m.OrganizationUnitId == query.Id && units.Any(u => u.Id == m.OrganizationUnitId))
            .OrderByDescending(m => m.ValidFromUtc).Select(m => new MemberDto(m.Id, m.UserId, m.IsPrimary,
                m.ValidFromUtc, m.ValidUntilUtc, m.EndedOnUtc)).ToListAsync(cancellationToken).ConfigureAwait(false);
    }
}
