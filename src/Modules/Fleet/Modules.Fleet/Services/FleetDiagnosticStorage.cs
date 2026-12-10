using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using GhaylFleet.Modules.Fleet.Contracts;
using GhaylFleet.Modules.Fleet.Domain;

namespace GhaylFleet.Modules.Fleet.Services;

// Server policy resolves actual approval and retention references. Mapping permission
// alone never licenses a source, selects a device profile or supplies a retention default.
internal interface IFleetDiagnosticStoragePolicy
{
    ApprovedDiagnosticSource? Resolve(FleetDeviceAuthorization mapping);
}

internal sealed record ApprovedDiagnosticSource(
    FleetDeviceAuthorization Mapping, FleetPidSupport Live, bool TroubleCodes, FleetPidSupport? FreezeFrame,
    TimeSpan Retention, IFleetDiagnosticSource Source)
{
    internal string? Origin { get; init; }
    internal FleetLiveDeviceApproval? Authority { get; init; }

    // Preserve the old digest for unclassified evidence. It can never appear
    // under an operator label or a different approval revision.
    internal string ProfileDigest => Convert.ToHexString(SHA256.HashData(
        Origin is null && Authority is null
            ? JsonSerializer.SerializeToUtf8Bytes(new { Live, TroubleCodes, FreezeFrame })
            : JsonSerializer.SerializeToUtf8Bytes(new { Live, TroubleCodes, FreezeFrame, Origin, PolicyRevision = Authority?.PolicyRevision })));

    internal FleetDiagnosticGrant Grant => new(Mapping.TenantId, Mapping.InstallationId, Mapping.VehicleId,
        Mapping.DeviceId, Mapping.Revision, Live, TroubleCodes, FreezeFrame)
        { MappingId = Mapping.MappingId, Authority = Authority };

    public override string ToString() => nameof(ApprovedDiagnosticSource);
}

internal static class FleetDiagnosticStorage
{
    [SuppressMessage("Major Code Smell", "S1166:Exception handlers should preserve the original exceptions",
        Justification = "An external policy failure can include private mapping and approval identifiers.")]
    internal static ApprovedDiagnosticSource? Resolve(IFleetDiagnosticStoragePolicy? policy, FleetDeviceAuthorization mapping)
    {
        try
        {
            var candidate = policy?.Resolve(mapping);
            return Approved(mapping, candidate) ? candidate : null;
        }
        catch (Exception)
        {
            throw new InvalidOperationException("Diagnostic policy lookup failed.");
        }
    }

    internal static bool Approved(FleetDeviceAuthorization mapping, ApprovedDiagnosticSource? policy) =>
        policy is not null && policy.Mapping == mapping && mapping.Capability == FleetDeviceCapability.Diagnostics &&
        mapping.MappingId != Guid.Empty && mapping.ApprovalId != Guid.Empty && mapping.RetentionPolicyId != Guid.Empty &&
        ((policy.Origin is null && policy.Authority is null) ||
            (policy.Origin is "synthetic" or "device" && policy.Authority?.Mapping == mapping && policy.Authority.PolicyRevision > 0)) &&
        policy.Live is not null && policy.Source is not null && policy.Retention > TimeSpan.Zero &&
        policy.Retention <= TimeSpan.FromDays(365) && policy.Retention.Ticks % TimeSpan.TicksPerMicrosecond == 0;

    internal static bool SameApproval(ApprovedDiagnosticSource first, ApprovedDiagnosticSource? second) =>
        second is not null && ReferenceEquals(first.Source, second.Source) && first == second;

    internal static FleetStoredDiagnostic Prepare(ApprovedDiagnosticSource policy, FleetDiagnosticCapture supplied,
        DateTimeOffset start, DateTimeOffset end, DateTimeOffset observed)
    {
        if (!Approved(policy.Mapping, policy) || !ExactTime(observed)) throw InvalidCapture();
        var capture = BoundedCopy(supplied);
        var snapshot = FleetDiagnosticReader.Normalize(capture, policy.Grant, start, end, observed)
            ?? throw InvalidCapture();
        var source = JsonSerializer.SerializeToUtf8Bytes(capture);
        string payload = JsonSerializer.Serialize(snapshot);
        if (source.Length > 65536 || Encoding.UTF8.GetByteCount(payload) > 131072) throw InvalidCapture();
        var earliest = EarliestEvent(snapshot);
        if (earliest > DateTimeOffset.MaxValue - policy.Retention || earliest + policy.Retention <= observed)
            throw InvalidCapture();

        var binding = policy.Mapping;
        return new FleetStoredDiagnostic
        {
            RecordedById = binding.ActorId, ProfileDigest = policy.ProfileDigest,
            UnitId = binding.UnitId, MappingId = binding.MappingId, MappingRevision = binding.Revision,
            InstallationId = binding.InstallationId, VehicleId = binding.VehicleId, DeviceId = binding.DeviceId,
            ApprovalId = binding.ApprovalId, RetentionPolicyId = binding.RetentionPolicyId, CaptureId = capture.CaptureId,
            EarliestEventUtc = earliest, EventTimeUtc = snapshot.EventTimeUtc,
            ProviderReceivedUtc = snapshot.ProviderReceivedUtc, FirstObservedUtc = observed,
            ExpiresUtc = earliest + policy.Retention, SourceDigest = Convert.ToHexString(SHA256.HashData(source)),
            SnapshotJson = payload
        };
    }

    internal static FleetDiagnosticSnapshot Restore(FleetStoredDiagnostic row, ApprovedDiagnosticSource policy, DateTimeOffset now)
    {
        var mapping = policy.Mapping;
        if (!Approved(mapping, policy) || row.ProfileDigest != policy.ProfileDigest ||
            row.TenantId != mapping.TenantId || row.UnitId != mapping.UnitId || row.MappingId != mapping.MappingId ||
            row.MappingRevision != mapping.Revision || row.VehicleId != mapping.VehicleId ||
            row.InstallationId != mapping.InstallationId || row.DeviceId != mapping.DeviceId ||
            row.ApprovalId != mapping.ApprovalId || row.RetentionPolicyId != mapping.RetentionPolicyId ||
            row.ExpiresUtc - row.EarliestEventUtc != policy.Retention || row.ExpiresUtc <= now || row.FirstObservedUtc > now ||
            Encoding.UTF8.GetByteCount(row.SnapshotJson) > 131072) throw FleetRules.Missing();

        FleetDiagnosticSnapshot? snapshot;
        try
        {
            snapshot = JsonSerializer.Deserialize<FleetDiagnosticSnapshot>(row.SnapshotJson);
        }
        catch (JsonException)
        {
            throw FleetRules.Missing();
        }

        if (snapshot is null || snapshot.TenantId != row.TenantId || snapshot.MappingId != row.MappingId ||
            snapshot.MappingRevision != row.MappingRevision || snapshot.InstallationId != row.InstallationId ||
            snapshot.DeviceId != row.DeviceId || snapshot.VehicleId != row.VehicleId || snapshot.CaptureId != row.CaptureId ||
            snapshot.EventTimeUtc != row.EventTimeUtc || snapshot.ProviderReceivedUtc != row.ProviderReceivedUtc ||
            snapshot.ObservedOnUtc != row.FirstObservedUtc) throw FleetRules.Missing();
        return snapshot;
    }

    internal static DateTimeOffset EarliestEvent(FleetDiagnosticSnapshot snapshot) =>
        snapshot.FreezeFrames.Aggregate(snapshot.EventTimeUtc,
            static (time, frame) => frame.EventTimeUtc < time ? frame.EventTimeUtc : time);

    private static FleetDiagnosticCapture BoundedCopy(FleetDiagnosticCapture capture)
    {
        if (capture.TenantId is not { Length: > 0 and <= 64 } || capture.CaptureId is not { Length: > 0 and <= 100 } ||
            !ExactTime(capture.EventTime) || !ExactTime(capture.ProviderReceived)) throw InvalidCapture();
        return capture with
        {
            Readings = Samples(capture.Readings),
            TroubleCodes = Copy(capture.TroubleCodes, 64, static code =>
                code.Code is { Length: 5 } && code.ReportedState is { Length: <= 12 } ? code : throw InvalidCapture()),
            FreezeFrames = Copy(capture.FreezeFrames, 16, static frame =>
                frame.TriggerCode is { Length: 5 } && ExactTime(frame.EventTime)
                    ? frame with { Readings = Samples(frame.Readings) } : throw InvalidCapture())
        };
    }

    private static FleetPidSample[]? Samples(IReadOnlyList<FleetPidSample?>? values) =>
        Copy(values, 32, static sample =>
            sample.Pid is { Length: 2 } && sample.Unit?.Length is not > 16 ? sample : throw InvalidCapture());

    private static T[]? Copy<T>(IReadOnlyList<T?>? values, int maximum, Func<T, T> copy) where T : class
    {
        if (values is null) return null;
        int count = values.Count;
        if (count < 0 || count > maximum) throw InvalidCapture();
        var result = new T[count];
        for (int i = 0; i < result.Length; i++) result[i] = copy(values[i] ?? throw InvalidCapture());
        return result;
    }

    private static bool ExactTime(DateTimeOffset value) =>
        value != default && value.UtcTicks % TimeSpan.TicksPerMicrosecond == 0;

    private static GhaylFleet.Framework.Core.Exceptions.CustomException InvalidCapture() =>
        FleetRules.Invalid("Invalid diagnostic capture.");
}
