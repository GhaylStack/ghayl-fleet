using GhaylFleet.Modules.Organizations.Contracts.v1;
using GhaylFleet.Modules.Organizations.Domain;

namespace GhaylFleet.Modules.Organizations.Features;

internal static class UnitProjection
{
    internal static IQueryable<UnitDto> Select(IQueryable<OrganizationUnit> rows, IQueryable<OrganizationUnit> visible) =>
        rows.Select(u => new UnitDto(u.Id, u.ParentId != null && visible.Any(p => p.Id == u.ParentId) ? u.ParentId : null,
            u.TypeId, u.Code, u.Name, u.ArabicName, u.Description, u.IsActive, u.SortOrder));
}
