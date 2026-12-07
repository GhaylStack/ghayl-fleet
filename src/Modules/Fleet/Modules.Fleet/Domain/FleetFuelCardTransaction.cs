using GhaylFleet.Modules.Auditing.Contracts;

namespace GhaylFleet.Modules.Fleet.Domain;

/// <summary>Validated imported liquid-fuel evidence, not a fuel entry or a payment instruction.</summary>
// Keep source values in the scoped evidence table, not in a second general-purpose
// property-diff audit store. The import service writes its own transactional,
// value-free FleetActivity with actor, evidence ID and organizational unit.
public sealed class FleetFuelCardTransaction : FleetRecord, IAuditExempt
{
    public Guid VehicleId { get; internal set; }
    public string Provider { get; internal set; } = string.Empty;
    public string TransactionId { get; internal set; } = string.Empty;
    public DateTimeOffset OccurredOnUtc { get; internal set; }
    public decimal Amount { get; internal set; }
    public string Currency { get; internal set; } = string.Empty;
    public decimal Litres { get; internal set; }
    public decimal? OdometerKm { get; internal set; }
}
