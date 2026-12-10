using GhaylFleet.Modules.Fleet.Contracts;
using GhaylFleet.Modules.Fleet.Domain;
using Microsoft.EntityFrameworkCore;

namespace GhaylFleet.Modules.Fleet.Services;

public sealed partial class FleetService
{
    public async Task<FleetPage<FleetStockLocationDto>> ListStockLocationsAsync(FleetStockLocationListQuery query, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(query);
        if (query.Page is < 1 or > 1000000 || query.PageSize is < 1 or > 200)
            throw FleetRules.Invalid("Page must be positive and pageSize must be between 1 and 200.");
        var parts = await access.ScopeAsync(db.Parts, FleetPermissions.View, ct).ConfigureAwait(false);
        var locations = StockLocationRows(parts, Search(new(Search: query.Search)), query.LowStockOnly);
        int count = await locations.CountAsync(ct).ConfigureAwait(false);
        var rows = await locations.Skip((query.Page - 1) * query.PageSize).Take(query.PageSize).ToListAsync(ct).ConfigureAwait(false);
        return new(rows, count, query.Page, query.PageSize);
    }

    private static IQueryable<FleetStockLocationDto> StockLocationRows(IQueryable<FleetPart> parts, string search, bool lowStockOnly)
    {
        var located = parts.AsNoTracking().Select(part => new
        {
            part.UnitId,
            Location = part.Location == null || part.Location.Trim() == string.Empty ? null : part.Location.Trim(),
            LowStock = part.Quantity <= part.ReorderPoint
        });
        if (search.Length > 0)
            located = located.Where(x => x.Location != null && EF.Functions.ILike(x.Location, search, "\\"));
        var groups = located.GroupBy(x => new { x.UnitId, x.Location });
        if (lowStockOnly) groups = groups.Where(x => x.Count(part => part.LowStock) > 0);
        return groups.OrderBy(x => x.Key.UnitId).ThenBy(x => x.Key.Location).Select(group =>
            new FleetStockLocationDto(group.Key.UnitId, group.Key.Location, group.Count(), group.Count(x => x.LowStock)));
    }

    public async Task<FleetPage<FleetPartDto>> ListStockAtLocationAsync(FleetStockAtLocationQuery query, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(query);
        string? location = FleetRules.Optional(query.Location, 200);
        var page = new FleetListQuery(query.Page, query.PageSize, query.Search);
        string search = Search(page);
        var parts = await access.ScopeAsync(db.Parts, FleetPermissions.View, ct).ConfigureAwait(false);
        parts = parts.Where(part => part.UnitId == query.UnitId);
        parts = location is null
            ? parts.Where(part => part.Location == null || part.Location.Trim() == string.Empty)
            : parts.Where(part => part.Location != null && part.Location.Trim() == location);
        if (search.Length > 0)
            parts = parts.Where(part => EF.Functions.ILike(part.Name, search, "\\") || EF.Functions.ILike(part.Sku, search, "\\"));
        if (query.LowStockOnly) parts = parts.Where(part => part.Quantity <= part.ReorderPoint);
        return await PageAsync(parts, page, FleetProjection.Part, ct).ConfigureAwait(false);
    }
}
