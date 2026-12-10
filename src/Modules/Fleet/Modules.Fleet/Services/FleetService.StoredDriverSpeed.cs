using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Text;
using GhaylFleet.Framework.Core.Exceptions;
using GhaylFleet.Modules.Fleet.Contracts;
using GhaylFleet.Modules.Fleet.Data;
using GhaylFleet.Modules.Fleet.Domain;
using Microsoft.EntityFrameworkCore;

namespace GhaylFleet.Modules.Fleet.Services;

// These references must come from independently verified ingestion coverage.
// Enumerating the local table cannot establish that all expected evidence arrived.
internal sealed record FleetDriverCoverage(
    FleetDeviceAuthorization Mapping, int DriverRevision, FleetDriverEvidenceGrant Grant,
    DateTimeOffset FromInclusiveUtc, DateTimeOffset UntilExclusiveUtc, bool Complete,
    IReadOnlyList<FleetStoredCaptureReference> Sources)
{
    // The independent attribution authority must classify its own evidence.
    // Unclassified legacy coverage cannot authorize a labeled operator report.
    internal string? Origin { get; init; }

    public override string ToString() => nameof(FleetDriverCoverage);

    internal FleetDriverCoverage? Verified(FleetDeviceAuthorization mapping, Guid driverId, int driverRevision,
        DateTimeOffset start, DateTimeOffset end)
    {
        if (!Complete || Mapping != mapping || mapping.Capability != FleetDeviceCapability.Diagnostics ||
            mapping.ActorId == Guid.Empty || mapping.ApprovalId == Guid.Empty || mapping.RetentionPolicyId == Guid.Empty ||
            DriverRevision != driverRevision || driverRevision <= 0 ||
            FromInclusiveUtc != start || UntilExclusiveUtc != end || Grant is null ||
            !Grant.Covers(driverId, mapping.VehicleId, start, end) || Grant.TenantId != mapping.TenantId ||
            Grant.InstallationId != mapping.InstallationId || Grant.DeviceId != mapping.DeviceId ||
            Grant.MappingId != mapping.MappingId || Grant.MappingRevision != mapping.Revision ||
            Sources is not { Count: <= FleetDriverSpeedReader.MaxCaptures }) return null;
        var references = new FleetStoredCaptureReference[Sources.Count];
        var ids = new HashSet<Guid>();
        for (int i = 0; i < references.Length; i++)
        {
            var item = Sources[i];
            if (item is null || item.Id == Guid.Empty || !ids.Add(item.Id) ||
                item.SourceDigest is not { Length: 64 } || !item.SourceDigest.All(char.IsAsciiHexDigitUpper)) return null;
            references[i] = item;
        }

        Array.Sort(references, static (a, b) => a.Id.CompareTo(b.Id));
        return this with { Sources = Array.AsReadOnly(references) };
    }

    internal bool SameEvidence(FleetDriverCoverage? current) =>
        current is not null && (this with { Sources = current.Sources }) == current && Sources.SequenceEqual(current.Sources);
}

internal interface IFleetDriverCoveragePolicy
{
    // Local, server-only, non-network lookup under the tenant lock. Require active
    // driver-reporting rights and verified attribution for the whole half-open window.
    // Return null on gaps, overlap, unconfirmed coverage, revocation or late arrivals.
    FleetDriverCoverage? Resolve(FleetDeviceAuthorization mapping, Guid driverId, int driverRevision,
        DateTimeOffset fromInclusiveUtc, DateTimeOffset untilExclusiveUtc);
}

public sealed partial class FleetService
{
    internal async Task<FleetDriverSpeedResult> StoredDriverSpeedAsync(ApprovedFleetInstallation installation,
        Guid driverId, Guid vehicleId, DateTimeOffset fromInclusive, DateTimeOffset untilExclusive,
        decimal? thresholdKmh, IFleetDiagnosticStoragePolicy? diagnostics, IFleetDriverCoveragePolicy? coverage,
        CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var unavailable = new FleetDriverSpeedResult("unavailable");
        if (diagnostics is null || coverage is null || driverId == Guid.Empty || vehicleId == Guid.Empty)
            return unavailable;
        var start = fromInclusive.ToUniversalTime();
        var end = untilExclusive.ToUniversalTime();
        if (start == default || end <= start || end > Now || end - start > TimeSpan.FromDays(1) ||
            start.UtcTicks % TimeSpan.TicksPerMicrosecond != 0 || end.UtcTicks % TimeSpan.TicksPerMicrosecond != 0)
            return new("invalid-window");
        if (thresholdKmh is null or < 0 or > 255) return new("invalid-threshold");

        // The mapping resolver uses inclusive PostgreSQL timestamps.
        var last = end.AddTicks(-TimeSpan.TicksPerMicrosecond);
        try
        {
            return await writer.ReadLockedAsync(async () =>
            {
                var policy = await DiagnosticApprovalAsync(installation, vehicleId, start, last, diagnostics, ct).ConfigureAwait(false);
                if (policy is null) return unavailable;
                var approved = await DriverCoverageAsync(policy.Mapping, driverId, start, end, coverage, ct).ConfigureAwait(false);
                if (approved is null || approved.Origin != policy.Origin) return unavailable;
                var remaining = approved.Sources.ToDictionary(x => x.Id, x => x.SourceDigest);
                var observations = new List<FleetDiagnosticSnapshot>();
                var expires = DateTimeOffset.MaxValue;
                int bytesLeft = 4 * 1024 * 1024;
                var rows = DriverEvidenceRows(db, policy.Mapping, start, end);
                await foreach (var row in rows.AsAsyncEnumerable().WithCancellation(ct).ConfigureAwait(false))
                {
                    bytesLeft -= Encoding.UTF8.GetByteCount(row.SnapshotJson);
                    if (bytesLeft < 0 || !remaining.Remove(row.Id, out string? expected) || row.SourceDigest != expected)
                        return unavailable;
                    var item = FleetDiagnosticStorage.Restore(row, policy, MappingClock());
                    if (item.Readings is not { Count: <= 35 } || item.Readings.Any(x => x is null))
                        return unavailable;
                    if (row.ExpiresUtc < expires) expires = row.ExpiresUtc;
                    // Keep only live speed for attribution. A historical freeze frame
                    // can predate the verified driver interval.
                    observations.Add(item with
                    {
                        Readings = item.Readings.Where(x => string.Equals(x.Pid, "0D", StringComparison.OrdinalIgnoreCase)).ToArray(),
                        TroubleCodes = [], FreezeFrames = []
                    });
                }
                if (remaining.Count != 0) return unavailable;
                var window = new FleetDriverEvidenceWindow(approved.Grant, start, end, true, observations);
                var result = FleetDriverSpeedReader.Summarize(approved.Grant, window, start, end, thresholdKmh.Value, Now);
                var current = await DiagnosticApprovalAsync(installation, vehicleId, start, last, diagnostics, ct).ConfigureAwait(false);
                if (!FleetDiagnosticStorage.SameApproval(policy, current)) return unavailable;
                var confirmed = await DriverCoverageAsync(policy.Mapping, driverId, start, end, coverage, ct).ConfigureAwait(false);
                ct.ThrowIfCancellationRequested();
                return approved.SameEvidence(confirmed) && Now < expires ? result : unavailable;
            }, ct).ConfigureAwait(false);
        }
        catch (CustomException error) when (error.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.NotFound)
        {
            return unavailable;
        }
    }

    internal static IQueryable<FleetStoredDiagnostic> DriverEvidenceRows(FleetDbContext context,
        FleetDeviceAuthorization mapping, DateTimeOffset start, DateTimeOffset end) =>
        context.StoredDiagnostics.AsNoTracking().Where(x =>
                x.TenantId == mapping.TenantId && x.MappingId == mapping.MappingId && x.MappingRevision == mapping.Revision &&
                x.VehicleId == mapping.VehicleId && x.EventTimeUtc >= start && x.EventTimeUtc < end)
            .OrderBy(x => x.EventTimeUtc).ThenBy(x => x.Id).Take(FleetDriverSpeedReader.MaxCaptures + 1);

    [SuppressMessage("Major Code Smell", "S1166:Exception handlers should preserve the original exceptions",
        Justification = "The policy can include restricted driver and evidence identifiers in failures.")]
    private async Task<FleetDriverCoverage?> DriverCoverageAsync(FleetDeviceAuthorization mapping, Guid driverId,
        DateTimeOffset start, DateTimeOffset end, IFleetDriverCoveragePolicy coverage, CancellationToken ct)
    {
        // Restrict this initial path to drivers in the same freshly authorized owner
        // unit. Shared vehicles already require current unrestricted organization access.
        var revision = await db.Drivers.AsNoTracking().Where(x => x.Id == driverId && x.Active && x.UnitId == mapping.UnitId)
            .Select(x => (int?)x.Revision).SingleOrDefaultAsync(ct).ConfigureAwait(false);
        if (revision is not { } value) return null;
        try
        {
            return coverage.Resolve(mapping, driverId, value, start, end)?.Verified(mapping, driverId, value, start, end);
        }
        catch (Exception)
        {
            ct.ThrowIfCancellationRequested();
            throw new InvalidOperationException("Driver evidence policy lookup failed.");
        }
    }
}
