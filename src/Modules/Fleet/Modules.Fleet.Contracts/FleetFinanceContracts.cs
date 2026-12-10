namespace GhaylFleet.Modules.Fleet.Contracts;

public sealed record FleetExpenseListQuery(int Page = 1, int PageSize = 50, string? Search = null,
    Guid? VehicleId = null, Guid? UnitId = null, string? Category = null, DateOnly? From = null, DateOnly? To = null);
public sealed record SaveFleetExpenseRequest(Guid VehicleId, string Category, DateOnly IncurredOn,
    decimal Amount, string Currency, string? Vendor = null, string? Reference = null,
    string? Notes = null, int? Revision = null);
public sealed record FleetExpenseDto(Guid Id, Guid VehicleId, Guid? UnitId, string Category,
    DateOnly IncurredOn, decimal Amount, string Currency, string? Vendor, string? Reference,
    string? Notes, int Revision, DateTimeOffset CreatedOnUtc);

public sealed record FleetWarrantyListQuery(int Page = 1, int PageSize = 50, string? Search = null,
    Guid? VehicleId = null, Guid? PartId = null, Guid? UnitId = null, string? Status = null, string? Scope = null);
public sealed record SaveFleetWarrantyRequest(string Scope, string Provider, string Title, DateOnly StartsOn,
    DateOnly? ExpiresOn = null, decimal? OdometerLimitKm = null, Guid? VehicleId = null, Guid? PartId = null,
    string? PolicyReference = null, string? CoverageNotes = null, decimal WarningKm = 1000, int? Revision = null);
public sealed record FleetWarrantyDto(Guid Id, string Scope, string Provider, string Title, DateOnly StartsOn,
    DateOnly? ExpiresOn, decimal? OdometerLimitKm, Guid? VehicleId, Guid? PartId, Guid? UnitId,
    string? PolicyReference, string? CoverageNotes, decimal WarningKm, int Revision, DateTimeOffset CreatedOnUtc,
    string Status, int? RemainingDays, decimal? RemainingKm, decimal? CurrentOdometerKm, IReadOnlyList<string> Warnings,
    string? PartSku, string? PartName);

public sealed record FleetCostQuery(DateOnly? From = null, DateOnly? To = null, Guid? VehicleId = null, Guid? UnitId = null);
public sealed record FleetExpenseCategoryCostDto(string Category, decimal Amount);
public sealed record FleetVehicleTotalCostDto(Guid VehicleId, string Code, string Registration, Guid? UnitId,
    int CompletedTrips, decimal DistanceKm, decimal FuelCost, decimal MaintenanceCost,
    decimal AdditionalExpenseCost, decimal TotalCost, decimal? CostPerKm)
{
    public decimal ChargingCost { get; init; }
    public decimal ChargingEnergyKwh { get; init; }
}
public sealed record FleetCostSummaryDto(DateOnly From, DateOnly To, string Currency, int CompletedTrips,
    decimal DistanceKm, decimal FuelCost, decimal MaintenanceCost, decimal AdditionalExpenseCost,
    decimal TotalCost, decimal? CostPerKm, IReadOnlyList<FleetExpenseCategoryCostDto> Categories,
    IReadOnlyList<FleetVehicleTotalCostDto> Vehicles)
{
    public decimal ChargingCost { get; init; }
    public decimal ChargingEnergyKwh { get; init; }
}
