using GhaylFleet.Modules.Auditing.Contracts;

namespace GhaylFleet.Modules.Fleet.Domain;

// Only this current row is a financial occurrence. Scoped revisions retain the
// original evidence without duplicating locations or reasons in generic audit.
public sealed class FleetChargingEvent : FleetRecord, IAuditExempt
{
    public Guid VehicleId { get; internal set; }
    public Guid TransactionId { get; internal set; }
    public string Source { get; internal set; } = "manual";
    public DateTimeOffset StartedOnUtc { get; internal set; }
    public DateTimeOffset EndedOnUtc { get; internal set; }
    public int StartOffsetMinutes { get; internal set; }
    public int EndOffsetMinutes { get; internal set; }
    public decimal EnergyKwh { get; internal set; }
    public decimal TotalCost { get; internal set; }
    public string Currency { get; internal set; } = string.Empty;
    public string? Location { get; internal set; }
}

public sealed class FleetChargingRevision : FleetRecord, IAuditExempt
{
    public Guid EventId { get; internal set; }
    public int EventRevision { get; internal set; }
    public DateTimeOffset StartedOnUtc { get; internal set; }
    public DateTimeOffset EndedOnUtc { get; internal set; }
    public int StartOffsetMinutes { get; internal set; }
    public int EndOffsetMinutes { get; internal set; }
    public decimal EnergyKwh { get; internal set; }
    public decimal TotalCost { get; internal set; }
    public string Currency { get; internal set; } = string.Empty;
    public string? Location { get; internal set; }
    public string? Reason { get; internal set; }
}
