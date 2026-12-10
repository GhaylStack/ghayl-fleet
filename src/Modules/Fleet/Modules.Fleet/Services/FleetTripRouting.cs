using System.Diagnostics.CodeAnalysis;
using GhaylFleet.Modules.Fleet.Contracts;

namespace GhaylFleet.Modules.Fleet.Services;

internal sealed record FleetTripRouteScope(
    string TenantId, Guid Actor, Guid TripId, int TripRevision, Guid? TripUnitId,
    string TripStatus, Guid? ScheduledVehicleId, DateTimeOffset StartUtc, DateTimeOffset EndUtc,
    Guid VehicleId, int VehicleRevision, Guid? VehicleUnitId, string VehicleStatus)
{
    internal bool Eligible(DateTimeOffset now) =>
        Actor != Guid.Empty && TripId != Guid.Empty && VehicleId != Guid.Empty &&
        TripRevision > 0 && VehicleRevision > 0 && VehicleStatus == "ready" &&
        StartUtc < EndUtc && EndUtc > now &&
        ((TripStatus == "approved" && ScheduledVehicleId is null) ||
         (TripStatus == "scheduled" && ScheduledVehicleId == VehicleId));
}

// A trusted local resolver must authorize the deployment, region and every ordered
// stop for this exact scope. No user-supplied origin or public provider fallback.
internal interface IFleetTripRouteApproval
{
    FleetTripRouteGrant? Resolve(FleetTripRouteScope scope, IReadOnlyList<FleetRouteStop> stops);
}

internal sealed record FleetTripRouteGrant(
    string TenantId, Guid InstallationId, long Revision, string DatasetRevision, string Attribution,
    IFleetRouteProvider Provider)
{
    public override string ToString() => nameof(FleetTripRouteGrant);
}

internal static class FleetTripRouting
{
    internal static IReadOnlyList<FleetRouteStop>? CopyStops(IReadOnlyList<FleetRouteStop?>? supplied)
    {
        if (supplied is null || supplied.Count is < 2 or > 20) return null;
        var copy = new FleetRouteStop[supplied.Count];
        for (int i = 0; i < copy.Length; i++)
        {
            var stop = supplied[i];
            if (stop?.Latitude is not (>= -90 and <= 90) || stop.Longitude is not (>= -180 and <= 180))
                return null;
            copy[i] = stop;
        }

        return Array.AsReadOnly(copy);
    }

    [SuppressMessage("Major Code Smell", "S1166:Exception handlers should preserve the original exceptions",
        Justification = "Policy failures can contain private coordinates.")]
    internal static FleetTripRouteGrant? Resolve(IFleetTripRouteApproval? approval, FleetTripRouteScope scope,
        IReadOnlyList<FleetRouteStop> stops)
    {
        try
        {
            return approval?.Resolve(scope, stops);
        }
        catch (Exception)
        {
            throw new InvalidOperationException("Route approval failed.");
        }
    }

    internal static bool Approved(FleetTripRouteScope scope, [NotNullWhen(true)] FleetTripRouteGrant? grant) =>
        grant is not null && grant.TenantId == scope.TenantId && grant.InstallationId != Guid.Empty &&
        grant.Revision > 0 && grant.Provider is not null &&
        !string.IsNullOrWhiteSpace(grant.DatasetRevision) && grant.DatasetRevision.Length <= 128 &&
        !string.IsNullOrWhiteSpace(grant.Attribution) && grant.Attribution.Length <= 512;

    internal static bool SameApproval(FleetTripRouteGrant previous, FleetTripRouteGrant? current) =>
        current is not null && ReferenceEquals(previous.Provider, current.Provider) && previous == current;

    // Provider exceptions may contain a request URI with the full itinerary. Never
    // propagate the transport exception, including cancellation messages, to callers.
    [SuppressMessage("Design", "CA1031:Do not catch general exception types",
        Justification = "An unexpected provider failure is rethrown without sensitive transport details.")]
    [SuppressMessage("Major Code Smell", "S1166:Exception handlers should preserve the original exceptions",
        Justification = "Provider diagnostics can include private coordinates and must not escape this boundary.")]
    internal static async Task<FleetRoutePreview> EstimateAsync(
        FleetTripRouteGrant grant, IReadOnlyList<FleetRouteStop> stops, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        FleetRoutePreview result;
        try
        {
            result = await grant.Provider.PreviewAsync(new(stops), ct).ConfigureAwait(false);
        }
        catch (Exception error) when (error is OperationCanceledException or HttpRequestException or IOException or TimeoutException)
        {
            ct.ThrowIfCancellationRequested();
            return new("unavailable");
        }
        catch (Exception)
        {
            ct.ThrowIfCancellationRequested();
            throw new InvalidOperationException("The route provider failed.");
        }

        ct.ThrowIfCancellationRequested();
        return result switch
        {
            { Status: "ok", Profile: "driving", DistanceMetres: >= 0, DurationSeconds: >= 0 }
                when result.DatasetRevision == grant.DatasetRevision && result.Attribution == grant.Attribution => result,
            { Status: "no-route" } => new("no-route"),
            { Status: "invalid-stops" } => new("invalid-stops"),
            _ => new("unavailable")
        };
    }
}
