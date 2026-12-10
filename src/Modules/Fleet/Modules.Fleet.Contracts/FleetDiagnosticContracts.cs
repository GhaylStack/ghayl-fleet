namespace GhaylFleet.Modules.Fleet.Contracts;

/// <summary>Reads one existing capture. There is no diagnostic command surface.</summary>
public interface IFleetDiagnosticReader
{
    Task<FleetDiagnosticResult> ReadAsync(Guid vehicleId, DateTimeOffset fromTime, DateTimeOffset toTime, CancellationToken ct);
}

public sealed record FleetDiagnosticResult(string Status, FleetDiagnosticSnapshot? Snapshot = null);

public sealed record FleetDiagnosticSnapshot(string TenantId, Guid InstallationId, Guid VehicleId, long DeviceId,
    long MappingRevision, string CaptureId, DateTimeOffset EventTimeUtc, DateTimeOffset ProviderReceivedUtc,
    DateTimeOffset ObservedOnUtc, IReadOnlyList<FleetPidReading> Readings, string TroubleCodeStatus,
    IReadOnlyList<FleetTroubleCode> TroubleCodes, string FreezeFrameStatus, IReadOnlyList<FleetFreezeFrame> FreezeFrames)
{
    public Guid? MappingId { get; init; }
    public override string ToString() => nameof(FleetDiagnosticSnapshot);
}

public sealed record FleetPidReading(string Pid, string Status, decimal? Value = null, string? Unit = null,
    decimal? SourceValue = null, string? SourceUnit = null)
{
    public override string ToString() => nameof(FleetPidReading);
}

public sealed record FleetTroubleCode(string Code, string ReportedState)
{
    public override string ToString() => nameof(FleetTroubleCode);
}

public sealed record FleetFreezeFrame(int FrameNumber, string TriggerCode, DateTimeOffset EventTimeUtc,
    IReadOnlyList<FleetPidReading> Readings)
{
    public override string ToString() => nameof(FleetFreezeFrame);
}
