using System.Diagnostics.CodeAnalysis;
using GhaylFleet.Modules.Fleet.Contracts;
using GhaylFleet.Modules.Fleet.Domain;
using Microsoft.EntityFrameworkCore;

namespace GhaylFleet.Modules.Fleet.Services;

internal sealed record FleetStoredCaptureReference(Guid Id, string SourceDigest)
{
    public override string ToString() => nameof(FleetStoredCaptureReference);
}

// Only returned after commit. The normalized snapshot binds this private reference
// to its tenant, vehicle, installation, mapping revision and event instant.
internal sealed record FleetDiagnosticImport(FleetDiagnosticResult Result, FleetStoredCaptureReference? Reference)
{
    public override string ToString() => nameof(FleetDiagnosticImport);
}

public sealed partial class FleetService
{
    // The caller selects a vehicle and a bounded window. Only the approved server
    // source supplies an observation. Never accept a posted mapping or capture.
    internal async Task<FleetDiagnosticResult> ImportDiagnosticCaptureAsync(
        ApprovedFleetInstallation installation, Guid vehicleId, DateTimeOffset fromUtc, DateTimeOffset toUtc,
        IFleetDiagnosticStoragePolicy? policy, CancellationToken ct) =>
        (await ImportDiagnosticEvidenceAsync(installation, vehicleId, fromUtc, toUtc, policy, ct).ConfigureAwait(false)).Result;

    internal async Task<FleetDiagnosticImport> ImportDiagnosticEvidenceAsync(
        ApprovedFleetInstallation installation, Guid vehicleId, DateTimeOffset fromUtc, DateTimeOffset toUtc,
        IFleetDiagnosticStoragePolicy? policy, CancellationToken ct)
    {
        var approved = await DiagnosticApprovalAsync(installation, vehicleId, fromUtc, toUtc, policy, ct).ConfigureAwait(false);
        if (approved is null) return new(new("unavailable"), null);
        var capture = await ReadApprovedCaptureAsync(approved, fromUtc, toUtc, ct).ConfigureAwait(false);
        ct.ThrowIfCancellationRequested();
        if (capture is null) return new(new("unavailable"), null);
        var row = FleetDiagnosticStorage.Prepare(approved, capture, fromUtc, toUtc, MappingClock());

        return await writer.WriteAsync(async () =>
        {
            var current = await DiagnosticApprovalAsync(installation, vehicleId, fromUtc, toUtc, policy, ct).ConfigureAwait(false);
            if (!FleetDiagnosticStorage.SameApproval(approved, current)) throw FleetRules.Missing();
            var existing = await db.StoredDiagnostics.AsNoTracking().SingleOrDefaultAsync(x =>
                x.MappingId == row.MappingId && x.MappingRevision == row.MappingRevision && x.CaptureId == row.CaptureId, ct)
                .ConfigureAwait(false);
            if (existing is not null)
            {
                var original = FleetDiagnosticStorage.Restore(existing, approved, MappingClock());
                if (existing.SourceDigest != row.SourceDigest)
                    throw FleetRules.Conflict("Diagnostic capture conflicts with stored evidence.");
                return new FleetDiagnosticImport(new("ok", original), new(existing.Id, existing.SourceDigest));
            }

            writer.New(row);
            var snapshot = FleetDiagnosticStorage.Restore(row, approved, MappingClock());
            db.StoredDiagnostics.Add(row);
            return new FleetDiagnosticImport(new("ok", snapshot), new(row.Id, row.SourceDigest));
        }, ct).ConfigureAwait(false);
    }

    internal Task<FleetDiagnosticResult> LatestDiagnosticCaptureAsync(
        ApprovedFleetInstallation installation, Guid vehicleId, DateTimeOffset fromUtc, DateTimeOffset toUtc,
        IFleetDiagnosticStoragePolicy? policy, CancellationToken ct) =>
        writer.ReadLockedAsync<FleetDiagnosticResult>(async () =>
        {
            var approved = await DiagnosticApprovalAsync(installation, vehicleId, fromUtc, toUtc, policy, ct).ConfigureAwait(false);
            if (approved is null) return new("unavailable");
            var mapping = approved.Mapping;
            var now = MappingClock();
            var row = await db.StoredDiagnostics.AsNoTracking().Where(x =>
                    x.MappingId == mapping.MappingId && x.MappingRevision == mapping.Revision &&
                    x.EarliestEventUtc >= fromUtc && x.EventTimeUtc <= toUtc && x.ExpiresUtc > now)
                .OrderByDescending(x => x.EventTimeUtc).ThenByDescending(x => x.Id)
                .FirstOrDefaultAsync(ct).ConfigureAwait(false);
            if (row is null) return new("unavailable");
            var current = await DiagnosticApprovalAsync(installation, vehicleId, fromUtc, toUtc, policy, ct).ConfigureAwait(false);
            if (!FleetDiagnosticStorage.SameApproval(approved, current)) throw FleetRules.Missing();
            return new("ok", FleetDiagnosticStorage.Restore(row, approved, MappingClock()));
        }, ct);

    private async Task<ApprovedDiagnosticSource?> DiagnosticApprovalAsync(
        ApprovedFleetInstallation installation, Guid vehicleId, DateTimeOffset fromUtc, DateTimeOffset toUtc,
        IFleetDiagnosticStoragePolicy? policy, CancellationToken ct)
    {
        if (fromUtc == default || fromUtc.Offset != TimeSpan.Zero || toUtc.Offset != TimeSpan.Zero ||
            toUtc < fromUtc || toUtc - fromUtc > TimeSpan.FromDays(1)) return null;
        async Task<ApprovedDiagnosticSource?> ResolveAsync()
        {
            var mapping = await ResolveDeviceMappingAsync(installation, vehicleId, FleetDeviceCapability.Diagnostics,
                fromUtc, toUtc, ct).ConfigureAwait(false);
            return FleetDiagnosticStorage.Resolve(policy, mapping);
        }

        return await (db.Database.CurrentTransaction is null
            ? writer.ReadLockedAsync(ResolveAsync, ct)
            : ResolveAsync()).ConfigureAwait(false);
    }

    [SuppressMessage("Major Code Smell", "S1166:Exception handlers should preserve the original exceptions",
        Justification = "Never copy a source exception containing private device or capture identifiers.")]
    private static async Task<FleetDiagnosticCapture?> ReadApprovedCaptureAsync(ApprovedDiagnosticSource approved,
        DateTimeOffset fromUtc, DateTimeOffset toUtc, CancellationToken ct)
    {
        try
        {
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
            deadline.CancelAfter(TimeSpan.FromSeconds(5));
            return await approved.Source.ReadAsync(approved.Grant, fromUtc, toUtc, deadline.Token)
                .WaitAsync(deadline.Token).ConfigureAwait(false);
        }
        catch (Exception error) when (error is OperationCanceledException or IOException or HttpRequestException or TimeoutException)
        {
            ct.ThrowIfCancellationRequested();
            return null;
        }
        catch (Exception)
        {
            ct.ThrowIfCancellationRequested();
            throw new InvalidOperationException("Diagnostic source failed.");
        }
    }
}
