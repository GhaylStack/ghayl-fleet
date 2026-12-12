using System.Text.Json;
using GhaylFleet.Modules.Fleet.Contracts;

namespace GhaylFleet.Modules.Fleet.Services;

// The operator's read-only mount supplies independent consent and capabilities.
// An HTTP client can select a vehicle, never a file, origin, device or grant.
internal sealed record DeviceProfile(string Tenant, Guid Installation, Guid Vehicle, long Device,
    Guid? PositionConsent, Guid? DiagnosticConsent, Guid RetentionPolicy, int RetentionHours,
    long Revision, DateTimeOffset ValidFrom, DateTimeOffset ValidUntil, string Origin,
    string? TraccarOrigin, FleetPidSupport? Pids, bool TroubleCodes, DriverAuthority? Driver)
{
    internal bool Valid(string tenant, Guid vehicle, DateTimeOffset now) =>
        Tenant == tenant && Vehicle == vehicle && vehicle != Guid.Empty && Installation != Guid.Empty &&
        Device > 0 && Revision > 0 && ValidFrom != default && ValidUntil.UtcTicks % TimeSpan.TicksPerMicrosecond == 0 && ValidFrom <= now && now < ValidUntil &&
        RetentionPolicy != Guid.Empty && RetentionHours is >= 1 and <= 8760 &&
        Origin is "synthetic" or "device" && PositionConsent != Guid.Empty && DiagnosticConsent != Guid.Empty &&
        (PositionConsent.HasValue || DiagnosticConsent.HasValue) &&
        (!PositionConsent.HasValue || !string.IsNullOrWhiteSpace(TraccarOrigin)) &&
        (!DiagnosticConsent.HasValue || Pids is not null);
    public override string ToString() => nameof(DeviceProfile);
}

internal sealed record DriverAuthority(Guid Id, int Revision, Guid Attribution, long RevisionOfConsent,
    DateTimeOffset From, DateTimeOffset Until);
internal sealed record DeviceBatch(Guid MappingId, int MappingRevision, DateTimeOffset From,
    DateTimeOffset Until, bool Complete, FleetDiagnosticCapture[] Captures);

internal static class DeviceFiles
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        MaxDepth = 12, UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow,
        AllowDuplicateProperties = false
    };

    // Bounded local policy lookup only, including inside the final transaction.
    internal static bool StillAuthorized(string directory, DeviceProfile policy)
    {
        try
        {
            using var stream = new FileStream(Path.Combine(directory, $"{policy.Vehicle:D}.policy.json"),
                FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
            if (stream.Length is < 2 or > 262144) return false;
            var bytes = new byte[stream.Length];
            stream.ReadExactly(bytes);
            return JsonSerializer.Deserialize<DeviceProfile>(bytes, Json) == policy;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return false;
        }
    }

    internal static async Task<T?> ReadAsync<T>(string? directory, Guid vehicle, string suffix, CancellationToken ct)
        where T : class
    {
        if (string.IsNullOrEmpty(directory) || !Path.IsPathFullyQualified(directory)) return null;
        try
        {
            var path = Path.Combine(directory, $"{vehicle:D}.{suffix}.json");
            await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete,
                4096, FileOptions.Asynchronous | FileOptions.SequentialScan);
            if (stream.Length is < 2 or > 262144) return null;
            var bytes = new byte[stream.Length];
            await stream.ReadExactlyAsync(bytes, ct).ConfigureAwait(false);
            return JsonSerializer.Deserialize<T>(bytes, Json);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            // File names, provider payloads and parse errors are private.
            return null;
        }
    }
}

internal sealed class FleetDeviceFeed(DeviceProfile profile, FleetDeviceMappingView binding, string directory) :
    IFleetDeviceApprovalRegistry, IFleetDiagnosticStoragePolicy, IFleetDiagnosticSource, IFleetDriverCoveragePolicy
{
    internal FleetDiagnosticCapture? Current { get; private set; }
    private readonly List<FleetStoredCaptureReference> references = [];
    private DeviceBatch? verified;

    public FleetLiveDeviceApproval? Resolve(FleetDeviceAuthorization mapping)
    {
        if (!DeviceFiles.StillAuthorized(directory, profile)) return null;
        var expected = mapping.Capability == FleetDeviceCapability.Position ? profile.PositionConsent : profile.DiagnosticConsent;
        return mapping.TenantId == profile.Tenant && mapping.InstallationId == profile.Installation &&
            mapping.VehicleId == profile.Vehicle && mapping.DeviceId == profile.Device &&
            mapping.Revision == binding.Revision && mapping.MappingId == binding.Id &&
            mapping.ApprovalId == expected && mapping.RetentionPolicyId == profile.RetentionPolicy
            ? new(mapping, profile.Revision, profile.ValidFrom, profile.ValidUntil) : null;
    }

    public FleetDriverCoverage? Resolve(FleetDeviceAuthorization mapping, Guid driverId, int driverRevision,
        DateTimeOffset fromInclusiveUtc, DateTimeOffset untilExclusiveUtc)
    {
        if (verified is not { Complete: true } batch || profile.Driver is not { } d ||
            driverId != d.Id || d.Revision != driverRevision || Resolve(mapping) is null ||
            fromInclusiveUtc != batch.From || untilExclusiveUtc != batch.Until) return null;
        var grant = new FleetDriverEvidenceGrant(profile.Tenant, driverId, profile.Vehicle, profile.Installation,
            profile.Device, binding.Revision, d.RevisionOfConsent, binding.Id, d.Attribution, d.From, d.Until);
        return new(mapping, driverRevision, grant, batch.From, batch.Until, true, references) { Origin = profile.Origin };
    }

    ApprovedDiagnosticSource? IFleetDiagnosticStoragePolicy.Resolve(FleetDeviceAuthorization mapping) =>
        profile.Pids is { } pids && Resolve(mapping) is not null
            ? new ApprovedDiagnosticSource(mapping, pids, profile.TroubleCodes, null,
                TimeSpan.FromHours(profile.RetentionHours), this) { Origin = profile.Origin } : null;

    public Task<FleetDiagnosticCapture?> ReadAsync(FleetDiagnosticGrant grant, DateTimeOffset fromUtc,
        DateTimeOffset toUtc, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        return Task.FromResult(Current);
    }

    internal async Task<string> ImportAsync(DeviceBatch? batch, FleetService.DiagnosticOperator op,
        DateTimeOffset earliest, DateTimeOffset now, CancellationToken ct)
    {
        if (batch is not { Captures.Length: > 0 and <= 50 } || batch.MappingId != binding.Id ||
            batch.MappingRevision != binding.Revision || batch.From < earliest || batch.Until > now ||
            batch.Until <= batch.From || batch.Until - batch.From > TimeSpan.FromDays(1) ||
            batch.From.UtcTicks % 10 != 0 || batch.Until.UtcTicks % 10 != 0) return "unavailable";
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var grant = new FleetDiagnosticGrant(profile.Tenant, profile.Installation, profile.Vehicle, profile.Device,
            binding.Revision, profile.Pids!, profile.TroubleCodes, null) { MappingId = binding.Id };
        foreach (var sample in batch.Captures)
        {
            if (sample is null || !seen.Add(sample.CaptureId) || sample.EventTime.UtcTicks % 10 != 0 ||
                FleetDiagnosticReader.Normalize(sample, grant, batch.From, batch.Until.AddTicks(-1), now) is null)
                return "invalid-capture";
        }
        foreach (var sample in batch.Captures)
        {
            Current = sample;
            var receipt = await op.ImportEvidenceAsync(profile.Vehicle, batch.From.ToUniversalTime(),
                batch.Until.ToUniversalTime().AddTicks(-10), ct).ConfigureAwait(false);
            if (receipt.Reference is null) return "unavailable";
            references.Add(receipt.Reference);
        }
        verified = batch;
        return "ok";
    }
}
