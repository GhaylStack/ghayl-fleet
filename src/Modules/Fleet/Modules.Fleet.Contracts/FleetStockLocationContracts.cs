namespace GhaylFleet.Modules.Fleet.Contracts;

public sealed record FleetStockLocationListQuery(
    int Page = 1, int PageSize = 50, string? Search = null, bool LowStockOnly = false);

public sealed record FleetStockAtLocationQuery(
    Guid? UnitId, string? Location, int Page = 1, int PageSize = 50, string? Search = null, bool LowStockOnly = false);

public sealed record FleetStockLocationDto(Guid? UnitId, string? Location, int PartCount, int LowStockPartCount);
