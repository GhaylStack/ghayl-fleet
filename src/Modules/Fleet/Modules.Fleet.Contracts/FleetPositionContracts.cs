namespace GhaylFleet.Modules.Fleet.Contracts;

/// <summary>Read-only history for one vehicle. Both time boundaries are inclusive.</summary>
public interface IFleetPositionReader
{
    Task<FleetPositionBatch> ReadAsync(Guid vehicleId, DateTimeOffset fromTime, DateTimeOffset toTime, CancellationToken ct);
}

public sealed record FleetPositionBatch(string Status, IReadOnlyList<FleetPosition> Positions);

/// <summary>Event, upstream receipt and Fleet observation are separate instants.</summary>
public sealed record FleetPosition(Guid InstallationId, Guid VehicleId, Guid MappingId, long MappingRevision, long DeviceId,
    long PositionId, DateTimeOffset EventTimeUtc, DateTimeOffset ProviderReceivedUtc,
    DateTimeOffset ObservedOnUtc, decimal Latitude, decimal Longitude)
{
    public override string ToString() => nameof(FleetPosition);
}
