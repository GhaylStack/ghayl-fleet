using GhaylFleet.Modules.Fleet.Contracts;

namespace GhaylFleet.Modules.Fleet.Services;

public sealed record FleetDriverEvidenceGrant(string TenantId, Guid DriverId, Guid VehicleId, Guid InstallationId,
    long DeviceId, long MappingRevision, long AttributionRevision, Guid MappingId, Guid AttributionId,
    DateTimeOffset VerifiedFromInclusiveUtc, DateTimeOffset VerifiedUntilExclusiveUtc)
{
    internal bool Covers(Guid driverId, Guid vehicleId, DateTimeOffset start, DateTimeOffset end) =>
        !string.IsNullOrWhiteSpace(TenantId) && driverId != Guid.Empty && vehicleId != Guid.Empty &&
        DriverId == driverId && VehicleId == vehicleId && start != default && start < end &&
        InstallationId != Guid.Empty && DeviceId > 0 && MappingId != Guid.Empty && MappingRevision > 0 &&
        AttributionId != Guid.Empty && AttributionRevision > 0 && VerifiedFromInclusiveUtc != default &&
        VerifiedFromInclusiveUtc <= start && end <= VerifiedUntilExclusiveUtc;

    public override string ToString() => nameof(FleetDriverEvidenceGrant);
}

public sealed record FleetDriverEvidenceWindow(FleetDriverEvidenceGrant Grant, DateTimeOffset FromInclusiveUtc,
    DateTimeOffset UntilExclusiveUtc, bool Complete, IReadOnlyList<FleetDiagnosticSnapshot> Captures)
{
    public override string ToString() => nameof(FleetDriverEvidenceWindow);
}

public interface IFleetDriverEvidenceAccess
{
    // Resolve from authenticated tenant, current owner scope, diagnostics and driver
    // reporting grants. Require one verified driver attribution for every instant
    // in the window. A scheduled trip or temporary vehicle grant is insufficient.
    Task<FleetDriverEvidenceGrant?> ResolveAsync(Guid driverId, Guid vehicleId, DateTimeOffset fromInclusiveUtc,
        DateTimeOffset untilExclusiveUtc, CancellationToken ct);
}

public interface IFleetDiagnosticHistory
{
    // Return only normalized authorized captures for this mapping. Null means
    // unavailable or incomplete. Never silently truncate at the requested bound.
    Task<FleetDriverEvidenceWindow?> ReadAsync(FleetDriverEvidenceGrant grant,
        DateTimeOffset fromInclusiveUtc, DateTimeOffset untilExclusiveUtc, int limit, CancellationToken ct);
}

public sealed class FleetDriverSpeedReader(IFleetDriverEvidenceAccess? access, IFleetDiagnosticHistory? history,
    TimeProvider clock) : IFleetDriverSpeedReader
{
    internal const int MaxCaptures = 1000;
    private static readonly FleetDriverSpeedResult Unavailable = new("unavailable");

    public async Task<FleetDriverSpeedResult> ReadAsync(Guid driverId, Guid vehicleId, DateTimeOffset fromInclusive,
        DateTimeOffset untilExclusive, decimal? thresholdKmh, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (access is null || history is null || driverId == Guid.Empty || vehicleId == Guid.Empty) return Unavailable;
        var start = fromInclusive.ToUniversalTime();
        var end = untilExclusive.ToUniversalTime();
        if (start == default || end <= start || end > clock.GetUtcNow() || end - start > TimeSpan.FromDays(1))
            return new("invalid-window");
        if (thresholdKmh is null or < 0 or > 255) return new("invalid-threshold");

        var grant = await access.ResolveAsync(driverId, vehicleId, start, end, ct).ConfigureAwait(false);
        ct.ThrowIfCancellationRequested();
        if (grant is null || !grant.Covers(driverId, vehicleId, start, end)) return Unavailable;

        var window = await history.ReadAsync(grant, start, end, MaxCaptures + 1, ct).ConfigureAwait(false);
        ct.ThrowIfCancellationRequested();
        var result = Summarize(grant, window, start, end, thresholdKmh.Value, clock.GetUtcNow());
        var current = await access.ResolveAsync(driverId, vehicleId, start, end, ct).ConfigureAwait(false);
        ct.ThrowIfCancellationRequested();
        return current == grant ? result : Unavailable;
    }

    internal static FleetDriverSpeedResult Summarize(FleetDriverEvidenceGrant grant, FleetDriverEvidenceWindow? window,
        DateTimeOffset start, DateTimeOffset end, decimal thresholdKmh, DateTimeOffset now)
    {
        if (!grant.Covers(grant.DriverId, grant.VehicleId, start, end) || end > now ||
            end - start > TimeSpan.FromDays(1) || thresholdKmh is < 0 or > 255 ||
            window is not { Complete: true } || window.Grant != grant ||
            window.FromInclusiveUtc != start || window.UntilExclusiveUtc != end ||
            window.Captures is not { Count: <= MaxCaptures } captures) return Unavailable;
        var unique = new Dictionary<string, FleetDriverSpeedObservation>(StringComparer.Ordinal);
        foreach (var capture in captures)
        {
            if (capture is null || capture.TenantId != grant.TenantId || capture.InstallationId != grant.InstallationId ||
                capture.VehicleId != grant.VehicleId || capture.DeviceId != grant.DeviceId ||
                capture.MappingId != grant.MappingId || capture.MappingRevision != grant.MappingRevision ||
                string.IsNullOrWhiteSpace(capture.CaptureId) || capture.CaptureId.Length > 100 ||
                capture.CaptureId.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not ('-' or '_' or '.')) ||
                capture.EventTimeUtc < start || capture.EventTimeUtc >= end ||
                capture.ProviderReceivedUtc < capture.EventTimeUtc || capture.ObservedOnUtc < capture.ProviderReceivedUtc ||
                capture.ObservedOnUtc > now) return Unavailable;

            var observation = Project(capture, thresholdKmh);
            if (observation is null) return Unavailable;
            if (!unique.TryAdd(capture.CaptureId, observation))
            {
                // A replay can have a later local observation time. Keep the first
                // receipt deterministically, but reject conflicting source evidence.
                var prior = unique[capture.CaptureId];
                if (prior != (observation with { ObservedOnUtc = prior.ObservedOnUtc })) return Unavailable;
                if (observation.ObservedOnUtc < prior.ObservedOnUtc) unique[capture.CaptureId] = observation;
            }
        }

        var ordered = unique.Values.OrderBy(x => x.EventTimeUtc).ThenBy(x => x.CaptureId, StringComparer.Ordinal).ToArray();
        int reported = ordered.Count(x => x.Status == "reported");
        var summary = new FleetDriverSpeedSummary(grant.DriverId, grant.VehicleId, grant.InstallationId, grant.DeviceId,
            grant.MappingId, grant.MappingRevision, grant.AttributionId, grant.AttributionRevision, start, end, thresholdKmh, reported,
            ordered.Count(x => x.Status == "missing"), ordered.Count(x => x.Status == "unsupported"),
            ordered.Count(x => x.Status == "invalid"), ordered.Max(x => x.SpeedKmh),
            reported == 0 ? null : ordered.Count(x => x.AboveThreshold == true), ordered);

        return new(reported == 0 ? "insufficient-data" : "ok", summary);
    }

    private static FleetDriverSpeedObservation? Project(FleetDiagnosticSnapshot capture, decimal threshold)
    {
        // Only the live vehicle speed PID belongs here. A freeze frame belongs to
        // its historical trigger and cannot be attributed to this driver by proximity.
        if (capture.Readings is null || capture.Readings.Count > 35) return null;
        var speeds = capture.Readings.Where(x => string.Equals(x?.Pid, "0D", StringComparison.OrdinalIgnoreCase)).ToArray();
        if (speeds.Length > 1) return null;
        var reading = speeds.SingleOrDefault();
        string status = reading?.Status ?? "missing";
        decimal? speed = reading?.Value;
        if (status == "reported")
        {
            if (reading?.Unit != "km/h" || speed is null or < 0 or > 255 ||
                reading.SourceValue is not decimal raw || raw is < 0 or > 255 ||
                reading.SourceUnit is not ("km/h" or "mph")) return null;
            decimal expected = reading.SourceUnit == "mph" ? raw * 1.609344m : raw;
            if (speed.Value != expected) return null;
        }
        else if (status is not ("missing" or "unsupported" or "invalid") || speed is not null ||
            reading?.SourceValue is not null || reading?.SourceUnit is not null) return null;

        return new(capture.CaptureId, capture.EventTimeUtc.ToUniversalTime(), capture.ProviderReceivedUtc.ToUniversalTime(),
            capture.ObservedOnUtc.ToUniversalTime(), status, speed, speed.HasValue ? speed.Value > threshold : null,
            reading?.SourceValue, reading?.SourceUnit);
    }
}
