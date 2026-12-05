using System.Text.Json;
using GhaylFleet.Modules.Fleet.Contracts;
using GhaylFleet.Modules.Fleet.Domain;

namespace GhaylFleet.Modules.Fleet.Services;

internal static class FleetProjection
{
    internal static FleetVehicleDto Vehicle(FleetVehicle x) => new(x.Id, x.Code, x.Registration, x.Make, x.Model,
        x.Year, x.Kind, x.FuelType, x.OdometerKm, x.EngineHours, x.TechnicalStatus, x.UnitId, x.Ownership,
        x.RegistrationExpiry, x.InsuranceExpiry, x.Seats, x.Notes, x.Revision, x.CreatedOnUtc);
    internal static FleetDriverDto Driver(FleetDriver x) => new(x.Id, x.Name, x.Email, x.Phone, x.LicenseNumber,
        x.LicenseCategories, x.LicenseExpiry, x.Active, x.UnitId, x.Revision);
    internal static FleetTripDto Trip(FleetTrip x) => new(x.Id, x.Reference, x.Title, x.Origin, x.Destination,
        x.StartUtc, x.EndUtc, x.VehicleId, x.DriverId, x.Status, x.UnitId, x.Notes, x.StartOdometerKm,
        x.EndOdometerKm, x.Revision);
    internal static FleetWorkOrderDto WorkOrder(FleetWorkOrder x) => new(x.Id, x.Reference, x.VehicleId,
        x.Title, x.Priority, x.Status, x.DueDate, x.BlocksOperation, x.VendorName, x.EstimatedCost,
        x.ActualCost, x.Notes, x.Revision, x.CreatedOnUtc, x.CompletedOnUtc);
    internal static FleetInspectionDto Inspection(FleetInspection x) => new(x.Id, x.VehicleId, x.InspectedOnUtc,
        x.OdometerKm, x.Result, x.BlocksOperation, x.Notes,
        JsonSerializer.Deserialize<FleetInspectionItem[]>(x.ItemsJson) ?? [], x.WorkOrderId);
    internal static FleetFuelEntryDto FuelEntry(FleetFuelEntry x) => new(x.Id, x.VehicleId, x.FilledOnUtc,
        x.OdometerKm, x.Litres, x.TotalCost, x.FuelType, x.Station, x.FullTank, x.Notes);
    internal static FleetPartDto Part(FleetPart x) => new(x.Id, x.Sku, x.Name, x.Unit, x.Quantity,
        x.ReorderPoint, x.UnitCost, x.Location, x.UnitId, x.Revision);
    internal static FleetStockMovementDto Movement(FleetStockMovement x) => new(x.Id, x.PartId, x.Type,
        x.Quantity, x.UnitCost, x.WorkOrderId, x.Reason, x.CreatedOnUtc);
    internal static FleetServicePlanDto ServicePlan(FleetServicePlan x) => new(x.Id, x.VehicleId, x.Name,
        x.DueDate, x.DueOdometerKm, x.DueEngineHours, x.Completed, x.Revision);
    internal static FleetAssignmentDto Assignment(FleetAssignment x) => new(x.Id, x.VehicleId,
        x.BeneficiaryUnitId, x.StartUtc, x.EndUtc, x.Purpose, x.ReturnedOnUtc, x.Revision);
    internal static FleetActivityDto Activity(FleetActivity x) => new(x.Id, x.EntityType, x.EntityId,
        x.Action, x.Summary, x.CreatedOnUtc);
    internal static FleetSettingsDto Settings(FleetSettings x) => new(x.Mode, x.Currency, x.TimeZone,
        x.DistanceUnit, x.VolumeUnit, x.RequireTripApproval, x.RequireDriverAssignment,
        x.DueSoonDays, x.WorkspaceName, x.Revision);
}
