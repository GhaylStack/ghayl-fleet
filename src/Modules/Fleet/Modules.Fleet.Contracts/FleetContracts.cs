namespace GhaylFleet.Modules.Fleet.Contracts;

public sealed record FleetPage<T>(IReadOnlyList<T> Items, int TotalCount, int Page, int PageSize);
public sealed record FleetUnitDto(Guid Id, string Name, string? ArabicName);
public sealed record FleetListQuery(int Page = 1, int PageSize = 50, string? Search = null,
    Guid? VehicleId = null, string? Status = null, string? TechnicalStatus = null, string? Permission = null,
    Guid? AlertId = null);
public sealed record FleetVehicleDto(Guid Id, string Code, string Registration, string Make, string Model,
    int Year, string Kind, string FuelType, decimal OdometerKm, decimal EngineHours, string TechnicalStatus,
    Guid? UnitId, string Ownership, DateOnly? RegistrationExpiry, DateOnly? InsuranceExpiry, int Seats,
    string? Notes, int Revision, DateTimeOffset CreatedOnUtc);
public sealed record SaveFleetVehicleRequest(string Code, string Registration, string Make, string Model,
    int Year, string Kind = "car", string FuelType = "petrol", decimal OdometerKm = 0, decimal EngineHours = 0,
    string TechnicalStatus = "ready", Guid? UnitId = null, string Ownership = "owned",
    DateOnly? RegistrationExpiry = null, DateOnly? InsuranceExpiry = null, int Seats = 5,
    string? Notes = null, int? Revision = null);
public sealed record FleetDriverDto(Guid Id, string Name, string? Email, string? Phone, string LicenseNumber,
    string LicenseCategories, DateOnly LicenseExpiry, bool Active, Guid? UnitId, int Revision);
public sealed record SaveFleetDriverRequest(string Name, string LicenseNumber, string LicenseCategories,
    DateOnly LicenseExpiry, string? Email = null, string? Phone = null, bool Active = true,
    Guid? UnitId = null, int? Revision = null);
public sealed record FleetTripDto(Guid Id, string Reference, string Title, string Origin, string Destination,
    DateTimeOffset StartUtc, DateTimeOffset EndUtc, Guid? VehicleId, Guid? DriverId, string Status,
    Guid? UnitId, string? Notes, decimal? StartOdometerKm, decimal? EndOdometerKm, int Revision);
public sealed record CreateFleetTripRequest(string Title, string Origin, string Destination,
    DateTimeOffset StartUtc, DateTimeOffset EndUtc, Guid? UnitId = null, string? Notes = null);
public sealed record ScheduleFleetTripRequest(Guid VehicleId, Guid? DriverId, int Revision);
public sealed record StartFleetTripRequest(decimal OdometerKm, int Revision);
public sealed record CompleteFleetTripRequest(decimal OdometerKm, int Revision, string? Notes = null);
public sealed record FleetDecisionRequest(int Revision, string? Reason = null);
public sealed record FleetWorkOrderDto(Guid Id, string Reference, Guid VehicleId, string Title, string Priority,
    string Status, DateOnly? DueDate, bool BlocksOperation, string? VendorName, decimal EstimatedCost,
    decimal ActualCost, string? Notes, int Revision, DateTimeOffset CreatedOnUtc, DateTimeOffset? CompletedOnUtc);
public sealed record CreateFleetWorkOrderRequest(Guid VehicleId, string Title, string Priority = "normal",
    DateOnly? DueDate = null, bool BlocksOperation = true, string? VendorName = null,
    decimal EstimatedCost = 0, string? Notes = null);
public sealed record CompleteFleetWorkOrderRequest(int Revision, decimal ActualCost, decimal OdometerKm,
    bool SafetyCheckPassed, string? Notes = null, decimal? EngineHours = null);
public sealed record FleetInspectionItem(string Label, string Result, string? Notes = null);
public sealed record FleetInspectionDto(Guid Id, Guid VehicleId, DateTimeOffset InspectedOnUtc, decimal OdometerKm,
    string Result, bool BlocksOperation, string? Notes, IReadOnlyList<FleetInspectionItem> Items, Guid? WorkOrderId);
public sealed record CreateFleetInspectionRequest(Guid VehicleId, decimal OdometerKm,
    IReadOnlyList<FleetInspectionItem> Items, bool BlocksOperation = true, bool CreateWorkOrder = true,
    string? Notes = null);
public sealed record FleetFuelEntryDto(Guid Id, Guid VehicleId, DateTimeOffset FilledOnUtc, decimal OdometerKm,
    decimal Litres, decimal TotalCost, string FuelType, string? Station, bool FullTank, string? Notes);
public sealed record CreateFleetFuelEntryRequest(Guid VehicleId, DateTimeOffset FilledOnUtc, decimal OdometerKm,
    decimal Litres, decimal TotalCost, string FuelType = "petrol", string? Station = null,
    bool FullTank = true, string? Notes = null);
public sealed record FleetPartDto(Guid Id, string Sku, string Name, string Unit, decimal Quantity,
    decimal ReorderPoint, decimal UnitCost, string? Location, Guid? UnitId, int Revision);
public sealed record SaveFleetPartRequest(string Sku, string Name, string Unit = "piece", decimal ReorderPoint = 0,
    decimal UnitCost = 0, string? Location = null, Guid? UnitId = null, int? Revision = null);
public sealed record FleetStockMovementDto(Guid Id, Guid PartId, string Type, decimal Quantity, decimal UnitCost,
    Guid? WorkOrderId, string Reason, DateTimeOffset CreatedOnUtc);
public sealed record CreateFleetStockMovementRequest(string Type, decimal Quantity, string Reason,
    decimal? UnitCost = null, Guid? WorkOrderId = null);
public sealed record FleetServicePlanDto(Guid Id, Guid VehicleId, string Name, DateOnly? DueDate,
    decimal? DueOdometerKm, decimal? DueEngineHours, bool Completed, int Revision);
public sealed record CreateFleetServicePlanRequest(Guid VehicleId, string Name, DateOnly? DueDate = null,
    decimal? DueOdometerKm = null, decimal? DueEngineHours = null);
public sealed record FleetAssignmentDto(Guid Id, Guid VehicleId, Guid BeneficiaryUnitId, DateTimeOffset StartUtc,
    DateTimeOffset EndUtc, string? Purpose, DateTimeOffset? ReturnedOnUtc, int Revision);
public sealed record CreateFleetAssignmentRequest(Guid VehicleId, Guid BeneficiaryUnitId,
    DateTimeOffset StartUtc, DateTimeOffset EndUtc, string? Purpose = null);
public sealed record FleetActivityDto(Guid Id, string EntityType, Guid EntityId, string Action,
    string Summary, DateTimeOffset CreatedOnUtc);
public sealed record FleetSettingsDto(string Mode, string Currency, string TimeZone, string DistanceUnit,
    string VolumeUnit, bool RequireTripApproval, bool RequireDriverAssignment, int DueSoonDays,
    string WorkspaceName, int Revision);
public sealed record SaveFleetSettingsRequest(string Mode, string Currency, string TimeZone,
    string DistanceUnit, string VolumeUnit, bool RequireTripApproval, bool RequireDriverAssignment,
    int DueSoonDays, string WorkspaceName, int Revision);
public sealed record FleetMetricDto(string Key, string Label, decimal Value);
public sealed record FleetAlertDto(string Kind, string Severity, string Title, Guid EntityId,
    string EntityType, DateOnly? DueDate);
public sealed record FleetSummaryDto(int TotalVehicles, int ReadyVehicles, int AvailableVehicles,
    int ActiveTrips, int PendingTrips, int OpenWorkOrders, int OverdueServices, int LowStockParts,
    decimal FuelCostThisMonth, decimal MaintenanceCostThisMonth, decimal ReadinessPercent,
    string Currency, IReadOnlyList<FleetAlertDto> Alerts, IReadOnlyList<FleetActivityDto> RecentActivity);
public sealed record FleetReportDto(DateOnly From, DateOnly To, string Currency, int CompletedTrips,
    decimal DistanceKm, decimal FuelLitres, decimal FuelCost, decimal MaintenanceCost,
    IReadOnlyList<FleetVehicleCostDto> Vehicles);
public sealed record FleetVehicleCostDto(Guid VehicleId, string Code, string Registration,
    decimal DistanceKm, decimal FuelLitres, decimal FuelCost, decimal MaintenanceCost);
public sealed record ImportFleetVehiclesRequest(IReadOnlyList<SaveFleetVehicleRequest> Vehicles, bool ValidateOnly = true);
public sealed record FleetImportError(int Row, string Message);
public sealed record FleetImportResult(bool Valid, bool Imported, int Count, IReadOnlyList<FleetImportError> Errors);
