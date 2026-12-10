namespace GhaylFleet.Modules.Fleet.Contracts;

public interface IFleetDriverSpeedReader
{
    Task<FleetDriverSpeedResult> ReadAsync(Guid driverId, Guid vehicleId, DateTimeOffset fromInclusive,
        DateTimeOffset untilExclusive, decimal? thresholdKmh, CancellationToken ct);
}

public sealed record FleetDriverSpeedResult(string Status, FleetDriverSpeedSummary? Summary = null);

/// <summary>Counts distinct captures. A threshold crossing here is an observed sample, never a duration or a violation.</summary>
public sealed record FleetDriverSpeedSummary(Guid DriverId, Guid VehicleId, Guid InstallationId, long DeviceId,
    Guid MappingId, long MappingRevision, Guid AttributionId, long AttributionRevision,
    DateTimeOffset FromInclusiveUtc, DateTimeOffset UntilExclusiveUtc,
    decimal ThresholdKmh, int ReportedCount, int MissingCount, int UnsupportedCount, int InvalidCount,
    decimal? HighestObservedKmh, int? AboveThresholdCount, IReadOnlyList<FleetDriverSpeedObservation> Observations)
{
    public override string ToString() => nameof(FleetDriverSpeedSummary);
}

public sealed record FleetDriverSpeedObservation(string CaptureId, DateTimeOffset EventTimeUtc, DateTimeOffset ProviderReceivedUtc,
    DateTimeOffset ObservedOnUtc, string Status, decimal? SpeedKmh, bool? AboveThreshold, decimal? SourceValue, string? SourceUnit)
{
    public override string ToString() => nameof(FleetDriverSpeedObservation);
}
