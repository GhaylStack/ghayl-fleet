using System.Net;
using GhaylFleet.Framework.Core.Exceptions;
using GhaylFleet.Modules.Fleet.Contracts;

namespace GhaylFleet.Modules.Fleet.Services;

// Project only normalized, bounded fields. Private mapping and capture references
// remain inside storage. The operator cannot post observations or select a source.
internal sealed record FleetDiagnosticView(string Origin, DateTimeOffset EventTimeUtc, DateTimeOffset ProviderReceivedUtc,
    DateTimeOffset FirstObservedUtc, DateTimeOffset ExpiresUtc, IReadOnlyList<FleetPidReading> Readings,
    string TroubleCodeStatus, IReadOnlyList<FleetTroubleCode> TroubleCodes, string FreezeFrameStatus,
    IReadOnlyList<FleetFreezeFrame> FreezeFrames)
{
    public override string ToString() => nameof(FleetDiagnosticView);
}

internal sealed record FleetDiagnosticViewResult(string Status, FleetDiagnosticView? Capture = null)
{
    public override string ToString() => nameof(FleetDiagnosticViewResult);
}

public sealed partial class FleetService
{
    // Server composition only. Latest is a local read and never invokes the source.
    internal DiagnosticOperator Diagnostics(ApprovedFleetInstallation installation,
        IFleetDeviceApprovalRegistry? registry, IFleetDiagnosticStoragePolicy? sources) =>
        new(this, installation, registry, sources);

    internal sealed class DiagnosticOperator(FleetService service, ApprovedFleetInstallation installation,
        IFleetDeviceApprovalRegistry? registry, IFleetDiagnosticStoragePolicy? sources)
    {
        // Trusted ingestion only. Keep the committed reference and binding in the
        // private coverage ledger. A receipt alone never confers driver attribution.
        internal Task<FleetDiagnosticImport> ImportEvidenceAsync(Guid vehicleId, DateTimeOffset fromUtc,
            DateTimeOffset toUtc, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            if (vehicleId == Guid.Empty || registry is null || sources is null || service.HasDiagnosticTransaction)
                return Task.FromResult(new FleetDiagnosticImport(new("unavailable"), null));

            return service.ImportDiagnosticEvidenceAsync(installation, vehicleId, fromUtc, toUtc,
                new OperatorPolicy(service, registry, sources, fromUtc, toUtc), ct);
        }

        internal async Task<FleetDriverSpeedViewResult> DriverSpeedAsync(Guid driverId, Guid vehicleId,
            DateTimeOffset fromInclusive, DateTimeOffset untilExclusive, decimal? thresholdKmh,
            IFleetDriverCoveragePolicy? coverage, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            if (registry is null || sources is null || coverage is null || service.HasDiagnosticTransaction)
                return new("unavailable");
            if (untilExclusive <= fromInclusive || untilExclusive.UtcTicks < TimeSpan.TicksPerMicrosecond)
                return new("invalid-window");

            // StoredDriverSpeedAsync validates the half-open window and verifies
            // both policies twice under the tenant lock. Registry bounds are closed.
            var start = fromInclusive.ToUniversalTime();
            var last = untilExclusive.ToUniversalTime().AddTicks(-TimeSpan.TicksPerMicrosecond);
            var policy = new OperatorPolicy(service, registry, sources, start, last);
            var result = await service.StoredDriverSpeedAsync(installation, driverId, vehicleId, start,
                untilExclusive, thresholdKmh, policy, coverage, ct).ConfigureAwait(false);
            if (result.Summary is null) return new(result.Status);
            if (policy.Last is not { Origin: { } origin, Authority: { } approval } ||
                !approval.Covers(FleetDeviceCapability.Diagnostics, start, last, service.MappingClock()))
                return new("unavailable");

            return new(result.Status, FleetDriverSpeedView.Project(origin, result.Summary));
        }

        internal Task<FleetDiagnosticViewResult> ImportAsync(Guid vehicleId, DateTimeOffset fromUtc,
            DateTimeOffset toUtc, CancellationToken ct) => ExecuteAsync(vehicleId, fromUtc, toUtc, true, ct);

        internal Task<FleetDiagnosticViewResult> LatestAsync(Guid vehicleId, DateTimeOffset fromUtc,
            DateTimeOffset toUtc, CancellationToken ct) => ExecuteAsync(vehicleId, fromUtc, toUtc, false, ct);

        private async Task<FleetDiagnosticViewResult> ExecuteAsync(Guid vehicleId, DateTimeOffset fromUtc,
            DateTimeOffset toUtc, bool import, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            if (vehicleId == Guid.Empty || registry is null || sources is null || service.HasDiagnosticTransaction)
                return new("unavailable");

            var policy = new OperatorPolicy(service, registry, sources, fromUtc, toUtc);
            try
            {
                var result = await (import
                    ? service.ImportDiagnosticCaptureAsync(installation, vehicleId, fromUtc, toUtc, policy, ct)
                    : service.LatestDiagnosticCaptureAsync(installation, vehicleId, fromUtc, toUtc, policy, ct))
                    .ConfigureAwait(false);
                if (result.Snapshot is not { } snapshot || policy.Last is not { Origin: { } origin } approved)
                    return new("unavailable");

                // Recheck disclosure after commit. A withdrawn grant can hide even
                // an already committed capture. Retrying the import remains safe.
                var current = await service.DiagnosticApprovalAsync(installation, vehicleId, fromUtc, toUtc, policy, ct)
                    .ConfigureAwait(false);
                var expires = FleetDiagnosticStorage.EarliestEvent(snapshot) + approved.Retention;
                var now = service.MappingClock();
                if (!FleetDiagnosticStorage.SameApproval(approved, current) || expires <= now ||
                    approved.Authority?.Covers(FleetDeviceCapability.Diagnostics, fromUtc, toUtc, now) != true)
                    return new("unavailable");

                return new("ok", new(origin, snapshot.EventTimeUtc, snapshot.ProviderReceivedUtc,
                    snapshot.ObservedOnUtc, expires, snapshot.Readings, snapshot.TroubleCodeStatus,
                    snapshot.TroubleCodes, snapshot.FreezeFrameStatus, snapshot.FreezeFrames));
            }
            catch (CustomException error) when (error.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.NotFound
                or HttpStatusCode.BadRequest or HttpStatusCode.UnprocessableEntity or HttpStatusCode.Conflict)
            {
                ct.ThrowIfCancellationRequested();
                return new(error.StatusCode switch
                {
                    HttpStatusCode.Conflict => "conflict",
                    HttpStatusCode.BadRequest or HttpStatusCode.UnprocessableEntity => "invalid",
                    _ => "unavailable"
                });
            }
        }
    }

    private bool HasDiagnosticTransaction => db.Database.CurrentTransaction is not null;

    // One instance per operation. Both lookups are trusted local policy checks.
    private sealed class OperatorPolicy(FleetService service, IFleetDeviceApprovalRegistry registry,
        IFleetDiagnosticStoragePolicy sources, DateTimeOffset fromUtc, DateTimeOffset toUtc) : IFleetDiagnosticStoragePolicy
    {
        internal ApprovedDiagnosticSource? Last { get; private set; }

        public ApprovedDiagnosticSource? Resolve(FleetDeviceAuthorization mapping)
        {
            var approval = registry.Resolve(mapping);
            if (approval is null || approval.Mapping != mapping ||
                !approval.Covers(FleetDeviceCapability.Diagnostics, fromUtc, toUtc, service.MappingClock())) return null;
            var source = sources.Resolve(mapping);
            if (source is null || source.Origin is not ("synthetic" or "device") ||
                (source.Authority is not null && source.Authority != approval)) return null;
            Last = source with { Authority = approval };
            return Last;
        }
    }
}
