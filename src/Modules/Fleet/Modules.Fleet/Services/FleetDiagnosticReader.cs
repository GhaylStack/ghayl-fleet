using GhaylFleet.Modules.Fleet.Contracts;

namespace GhaylFleet.Modules.Fleet.Services;

// These types belong to the trusted server boundary. An HTTP caller must never
// choose a device, forge capabilities or supply an authorization decision.
public sealed record FleetPidSupport(bool CoolantTemperature, bool EngineSpeed, bool VehicleSpeed);

public sealed record FleetDiagnosticGrant(string TenantId, Guid InstallationId, Guid VehicleId, long DeviceId,
    long MappingRevision, FleetPidSupport Live, bool TroubleCodes, FleetPidSupport? FreezeFrame)
{
    public Guid? MappingId { get; init; }
    internal FleetLiveDeviceApproval? Authority { get; init; }
    public override string ToString() => nameof(FleetDiagnosticGrant);
}

public interface IFleetDiagnosticAccess
{
    // Derive tenant and current owner scope from authentication. Require explicit
    // diagnostics permission, consent and one compatible mapping for the entire window.
    Task<FleetDiagnosticGrant?> ResolveAsync(Guid vehicleId, DateTimeOffset fromUtc, DateTimeOffset toUtc, CancellationToken ct);
}

public interface IFleetDiagnosticSource
{
    // Only previously captured observations from this approved installation.
    // Return null when offline or unavailable. Never query arbitrary device addresses.
    Task<FleetDiagnosticCapture?> ReadAsync(FleetDiagnosticGrant grant, DateTimeOffset fromUtc,
        DateTimeOffset toUtc, CancellationToken ct);
}

public sealed record FleetDiagnosticCapture(string TenantId, Guid InstallationId, Guid VehicleId, long DeviceId,
    long MappingRevision, string CaptureId, DateTimeOffset EventTime, DateTimeOffset ProviderReceived,
    IReadOnlyList<FleetPidSample?>? Readings, IReadOnlyList<FleetTroubleCode?>? TroubleCodes,
    IReadOnlyList<FleetFreezeCapture?>? FreezeFrames)
{
    public Guid? MappingId { get; init; }
    public override string ToString() => nameof(FleetDiagnosticCapture);
}

public sealed record FleetPidSample(string Pid, decimal? Value, string? Unit)
{
    public override string ToString() => nameof(FleetPidSample);
}

public sealed record FleetFreezeCapture(int FrameNumber, string TriggerCode, DateTimeOffset EventTime,
    IReadOnlyList<FleetPidSample?>? Readings)
{
    public override string ToString() => nameof(FleetFreezeCapture);
}

public sealed class FleetDiagnosticReader(string? configuredTenant, Guid approvedInstallation,
    IFleetDiagnosticAccess? access, IFleetDiagnosticSource? source, TimeProvider clock) : IFleetDiagnosticReader
{
    private static readonly FleetDiagnosticResult Unavailable = new("unavailable");

    public async Task<FleetDiagnosticResult> ReadAsync(Guid vehicleId, DateTimeOffset fromTime, DateTimeOffset toTime, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (access is null || source is null || string.IsNullOrWhiteSpace(configuredTenant) ||
            approvedInstallation == Guid.Empty || vehicleId == Guid.Empty) return Unavailable;
        var start = fromTime.ToUniversalTime();
        var end = toTime.ToUniversalTime();
        if (start == default || end <= start || end - start > TimeSpan.FromDays(1) || end > clock.GetUtcNow())
            return new("invalid-window");
        var grant = await access.ResolveAsync(vehicleId, start, end, ct).ConfigureAwait(false);
        ct.ThrowIfCancellationRequested();
        if (grant is null || grant.TenantId != configuredTenant || grant.InstallationId != approvedInstallation ||
            grant.VehicleId != vehicleId || grant.DeviceId <= 0 || grant.Live is null || grant.Authority is not { } approval ||
            !approval.Matches(grant.TenantId, grant.InstallationId, vehicleId, grant.DeviceId, grant.MappingId, grant.MappingRevision) ||
            !approval.Covers(FleetDeviceCapability.Diagnostics, start, end, clock.GetUtcNow()))
            return Unavailable;

        // Keep actor, owner and registry decisions inside the authorization boundary.
        var capture = await source.ReadAsync(grant with { Authority = null }, start, end, ct).ConfigureAwait(false);
        ct.ThrowIfCancellationRequested();
        if (capture is null || !MatchesGrant(capture, grant)) return Unavailable;
        var observed = clock.GetUtcNow();
        var snapshot = Normalize(capture, grant, start, end, observed);
        var current = await access.ResolveAsync(vehicleId, start, end, ct).ConfigureAwait(false);
        ct.ThrowIfCancellationRequested();
        if (current != grant || !approval.Covers(FleetDeviceCapability.Diagnostics, start, end, clock.GetUtcNow()))
            return Unavailable;
        return snapshot is null ? new("invalid-capture") : new("ok", snapshot);
    }

    private static bool MatchesGrant(FleetDiagnosticCapture capture, FleetDiagnosticGrant grant) =>
        capture.TenantId == grant.TenantId && capture.InstallationId == grant.InstallationId &&
        capture.VehicleId == grant.VehicleId && capture.DeviceId == grant.DeviceId &&
        grant.MappingId is { } mappingId && mappingId != Guid.Empty &&
        capture.MappingRevision == grant.MappingRevision && capture.MappingId == mappingId;

    internal static FleetDiagnosticSnapshot? Normalize(FleetDiagnosticCapture capture, FleetDiagnosticGrant grant,
        DateTimeOffset start, DateTimeOffset end, DateTimeOffset observed)
    {
        if (!MatchesGrant(capture, grant)) return null;
        if (string.IsNullOrWhiteSpace(capture.CaptureId) || capture.CaptureId.Length > 100 ||
            capture.CaptureId.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not ('-' or '_' or '.')) ||
            capture.EventTime < start || capture.EventTime > end || capture.ProviderReceived < capture.EventTime ||
            capture.ProviderReceived > observed) return null;
        var readings = NormalizeReadings(capture.Readings, grant.Live);
        if (readings is null || capture.TroubleCodes?.Count > 64 || capture.FreezeFrames?.Count > 16) return null;

        var codes = new List<FleetTroubleCode>();
        if (grant.TroubleCodes && capture.TroubleCodes is { } suppliedCodes)
        {
            foreach (var item in suppliedCodes)
            {
                if (item is null || !ValidCode(item.Code) || item.ReportedState is not ("pending" or "confirmed" or "permanent"))
                    return null;
                var code = item with { Code = item.Code.ToUpperInvariant() };
                if (!codes.Contains(code)) codes.Add(code);
            }
        }

        var frames = new List<FleetFreezeFrame>();
        if (grant.FreezeFrame is { } support && capture.FreezeFrames is { } suppliedFrames)
        {
            var numbers = new HashSet<int>();
            foreach (var frame in suppliedFrames)
            {
                if (frame is null || frame.FrameNumber is < 0 or > 255 || !numbers.Add(frame.FrameNumber) ||
                    !ValidCode(frame.TriggerCode) || frame.EventTime < start || frame.EventTime > capture.EventTime)
                    return null;
                var frozen = NormalizeReadings(frame.Readings, support);
                if (frozen is null) return null;
                // A historical trigger is independent of the current code list.
                frames.Add(new(frame.FrameNumber, frame.TriggerCode.ToUpperInvariant(), frame.EventTime.ToUniversalTime(), frozen));
            }
        }

        return new(grant.TenantId, grant.InstallationId, grant.VehicleId, grant.DeviceId, grant.MappingRevision,
            capture.CaptureId, capture.EventTime.ToUniversalTime(), capture.ProviderReceived.ToUniversalTime(), observed,
            readings, Section(grant.TroubleCodes, capture.TroubleCodes?.Count), codes,
            Section(grant.FreezeFrame is not null, capture.FreezeFrames?.Count), frames) { MappingId = grant.MappingId };
    }

    private static string Section(bool supported, int? count)
    {
        if (!supported) return "unsupported";
        return count switch { null => "missing", 0 => "empty", _ => "reported" };
    }

    private static bool ValidCode(string? value) => value is { Length: 5 } &&
        !value.Equals("P0000", StringComparison.OrdinalIgnoreCase) &&
        char.ToUpperInvariant(value[0]) is 'P' or 'B' or 'C' or 'U' && value[1] is >= '0' and <= '3' &&
        char.IsAsciiHexDigit(value[2]) && char.IsAsciiHexDigit(value[3]) && char.IsAsciiHexDigit(value[4]);

    private static List<FleetPidReading>? NormalizeReadings(IReadOnlyList<FleetPidSample?>? supplied, FleetPidSupport support)
    {
        if (supplied?.Count > 32) return null;
        var inputs = new Dictionary<string, FleetPidSample>(StringComparer.Ordinal);
        for (int index = 0; supplied is not null && index < supplied.Count; index++)
        {
            var sample = supplied[index];
            if (sample?.Pid is not { Length: 2 } || !sample.Pid.All(char.IsAsciiHexDigit) ||
                !inputs.TryAdd(sample.Pid.ToUpperInvariant(), sample)) return null;
        }
        var result = new List<FleetPidReading>
        {
            Reading("05", support.CoolantTemperature, inputs.GetValueOrDefault("05")),
            Reading("0C", support.EngineSpeed, inputs.GetValueOrDefault("0C")),
            Reading("0D", support.VehicleSpeed, inputs.GetValueOrDefault("0D"))
        };
        result.AddRange(inputs.Keys.Where(pid => pid is not ("05" or "0C" or "0D"))
            .Order(StringComparer.Ordinal).Select(pid => new FleetPidReading(pid, "unsupported")));
        return result;
    }

    private static FleetPidReading Reading(string pid, bool supported, FleetPidSample? sample)
    {
        if (!supported) return new(pid, "unsupported");
        if (sample?.Value is not decimal raw) return new(pid, "missing");
        // Bounds here describe representable decoded PID values, never a vehicle
        // safety threshold. Retain the supplied amount and unit alongside conversion.
        return (pid, sample.Unit) switch
        {
            ("05", "degC") when raw is >= -40 and <= 215 => new(pid, "reported", raw, "degC", raw, sample.Unit),
            ("05", "degF") when raw is >= -40 and <= 419 => new(pid, "reported", (raw - 32m) * 5m / 9m, "degC", raw, sample.Unit),
            ("0C", "rpm") when raw is >= 0 and <= 16383.75m => new(pid, "reported", raw, "rpm", raw, sample.Unit),
            ("0D", "km/h") when raw is >= 0 and <= 255 => new(pid, "reported", raw, "km/h", raw, sample.Unit),
            ("0D", "mph") when raw is >= 0 and <= 255 && raw * 1.609344m <= 255 =>
                new(pid, "reported", raw * 1.609344m, "km/h", raw, sample.Unit),
            _ => new(pid, "invalid")
        };
    }
}
