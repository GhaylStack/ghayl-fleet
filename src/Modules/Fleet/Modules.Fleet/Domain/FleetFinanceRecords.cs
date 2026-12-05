namespace GhaylFleet.Modules.Fleet.Domain;

public sealed class FleetExpense : FleetRecord
{
    public Guid VehicleId { get; internal set; }
    public string Category { get; internal set; } = "other";
    public DateOnly IncurredOn { get; internal set; }
    public decimal Amount { get; internal set; }
    public string Currency { get; internal set; } = string.Empty;
    public string? Vendor { get; internal set; }
    public string? Reference { get; internal set; }
    public string? Notes { get; internal set; }
}

public sealed class FleetWarranty : FleetRecord
{
    public string Scope { get; internal set; } = "vehicle";
    public Guid? VehicleId { get; internal set; }
    public Guid? PartId { get; internal set; }
    public string Provider { get; internal set; } = string.Empty;
    public string Title { get; internal set; } = string.Empty;
    public string? PolicyReference { get; internal set; }
    public DateOnly StartsOn { get; internal set; }
    public DateOnly? ExpiresOn { get; internal set; }
    public decimal? OdometerLimitKm { get; internal set; }
    public decimal WarningKm { get; internal set; } = 1000;
    public string? CoverageNotes { get; internal set; }
}
