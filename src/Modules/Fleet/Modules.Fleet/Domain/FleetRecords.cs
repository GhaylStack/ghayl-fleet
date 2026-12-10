using GhaylFleet.Framework.Shared.Auditing;
using GhaylFleet.Framework.Core.Domain;

namespace GhaylFleet.Modules.Fleet.Domain;

public abstract class FleetRecord : AggregateRoot<Guid>, IAuditableEntity
{
    protected FleetRecord() => Id = Guid.CreateVersion7();
    public string TenantId { get; internal set; } = string.Empty;
    public Guid? UnitId { get; internal set; }
    public int Revision { get; internal set; }
    public DateTimeOffset CreatedOnUtc { get; internal set; }
    public string? CreatedBy { get; internal set; }
    public DateTimeOffset? LastModifiedOnUtc { get; internal set; }
    public string? LastModifiedBy { get; internal set; }
}

public sealed class FleetVehicle : FleetRecord
{
    public string Code { get; internal set; } = string.Empty;
    public string Registration { get; internal set; } = string.Empty;
    public string Make { get; internal set; } = string.Empty;
    public string Model { get; internal set; } = string.Empty;
    public int Year { get; internal set; }
    public string Kind { get; internal set; } = "car";
    public string FuelType { get; internal set; } = "petrol";
    public decimal OdometerKm { get; internal set; }
    public decimal EngineHours { get; internal set; }
    public string TechnicalStatus { get; internal set; } = "ready";
    public string Ownership { get; internal set; } = "owned";
    public DateOnly? RegistrationExpiry { get; internal set; }
    public DateOnly? InsuranceExpiry { get; internal set; }
    public int Seats { get; internal set; } = 5;
    public string? Notes { get; internal set; }
}

public sealed class FleetDriver : FleetRecord
{
    public string Name { get; internal set; } = string.Empty;
    public string? Email { get; internal set; }
    public string? Phone { get; internal set; }
    public string LicenseNumber { get; internal set; } = string.Empty;
    public string LicenseCategories { get; internal set; } = string.Empty;
    public DateOnly LicenseExpiry { get; internal set; }
    public bool Active { get; internal set; } = true;
}

public sealed class FleetTrip : FleetRecord
{
    public string Reference { get; internal set; } = string.Empty;
    public string Title { get; internal set; } = string.Empty;
    public string Origin { get; internal set; } = string.Empty;
    public string Destination { get; internal set; } = string.Empty;
    public DateTimeOffset StartUtc { get; internal set; }
    public DateTimeOffset EndUtc { get; internal set; }
    public Guid? VehicleId { get; internal set; }
    public Guid? DriverId { get; internal set; }
    public Guid RequesterId { get; internal set; }
    public string Status { get; internal set; } = "approved";
    public decimal? StartOdometerKm { get; internal set; }
    public decimal? EndOdometerKm { get; internal set; }
    public DateTimeOffset? StartedOnUtc { get; internal set; }
    public DateTimeOffset? CompletedOnUtc { get; internal set; }
    public string? Notes { get; internal set; }
}

public sealed class FleetWorkOrder : FleetRecord
{
    public string Reference { get; internal set; } = string.Empty;
    public Guid VehicleId { get; internal set; }
    public string Title { get; internal set; } = string.Empty;
    public string Priority { get; internal set; } = "normal";
    public string Status { get; internal set; } = "open";
    public DateOnly? DueDate { get; internal set; }
    public bool BlocksOperation { get; internal set; }
    public string? VendorName { get; internal set; }
    public decimal EstimatedCost { get; internal set; }
    public decimal ActualCost { get; internal set; }
    [AuditIgnore]
    public string? Notes { get; internal set; }
    public DateTimeOffset? CompletedOnUtc { get; internal set; }
}

public sealed class FleetInspection : FleetRecord
{
    public Guid VehicleId { get; internal set; }
    public DateTimeOffset InspectedOnUtc { get; internal set; }
    public decimal OdometerKm { get; internal set; }
    public string Result { get; internal set; } = "pass";
    public bool BlocksOperation { get; internal set; }
    [AuditIgnore]
    public string? Notes { get; internal set; }
    [AuditIgnore]
    public string ItemsJson { get; internal set; } = "[]";
    public Guid? WorkOrderId { get; internal set; }
}

public sealed class FleetFuelEntry : FleetRecord
{
    public Guid VehicleId { get; internal set; }
    public DateTimeOffset FilledOnUtc { get; internal set; }
    public decimal OdometerKm { get; internal set; }
    public decimal Litres { get; internal set; }
    public decimal TotalCost { get; internal set; }
    public string FuelType { get; internal set; } = "petrol";
    public string? Station { get; internal set; }
    public bool FullTank { get; internal set; }
    public string? Notes { get; internal set; }
}

public sealed class FleetPart : FleetRecord
{
    public string Sku { get; internal set; } = string.Empty;
    public string Name { get; internal set; } = string.Empty;
    public string Unit { get; internal set; } = "piece";
    public decimal Quantity { get; internal set; }
    public decimal ReorderPoint { get; internal set; }
    public decimal UnitCost { get; internal set; }
    public string? Location { get; internal set; }
}

public sealed class FleetStockMovement : FleetRecord
{
    public Guid PartId { get; internal set; }
    public string Type { get; internal set; } = string.Empty;
    public decimal Quantity { get; internal set; }
    public decimal UnitCost { get; internal set; }
    public Guid? WorkOrderId { get; internal set; }
    public string Reason { get; internal set; } = string.Empty;
}

public sealed class FleetServicePlan : FleetRecord
{
    public Guid VehicleId { get; internal set; }
    public string Name { get; internal set; } = string.Empty;
    public DateOnly? DueDate { get; internal set; }
    public decimal? DueOdometerKm { get; internal set; }
    public decimal? DueEngineHours { get; internal set; }
    public bool Completed { get; internal set; }
}

public sealed class FleetAssignment : FleetRecord
{
    public Guid VehicleId { get; internal set; }
    public Guid BeneficiaryUnitId { get; internal set; }
    public DateTimeOffset StartUtc { get; internal set; }
    public DateTimeOffset EndUtc { get; internal set; }
    public string? Purpose { get; internal set; }
    public DateTimeOffset? ReturnedOnUtc { get; internal set; }
}

public sealed class FleetActivity : FleetRecord
{
    public string EntityType { get; internal set; } = string.Empty;
    public Guid EntityId { get; internal set; }
    public string Action { get; internal set; } = string.Empty;
    public string Summary { get; internal set; } = string.Empty;
}

public sealed class FleetSettings : FleetRecord
{
    public string Mode { get; internal set; } = "team";
    public string Currency { get; internal set; } = "OMR";
    public string TimeZone { get; internal set; } = "Asia/Muscat";
    public string DistanceUnit { get; internal set; } = "km";
    public string VolumeUnit { get; internal set; } = "litre";
    public bool RequireTripApproval { get; internal set; }
    public bool RequireDriverAssignment { get; internal set; }
    public int DueSoonDays { get; internal set; } = 30;
    public string WorkspaceName { get; internal set; } = "My fleet";
}
