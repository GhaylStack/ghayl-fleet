using GhaylFleet.Modules.Fleet.Contracts;
using GhaylFleet.Modules.Fleet.Data;
using GhaylFleet.Modules.Fleet.Domain;
using Microsoft.EntityFrameworkCore;

namespace GhaylFleet.Modules.Fleet.Services;

public sealed partial class FleetService
{
    // Internal only. Approval is supplied by trusted server configuration. There is
    // no endpoint, registration, persisted itinerary or change to dispatch readiness.
    internal async Task<FleetRoutePreview> PreviewTripRouteAsync(Guid tripId, PreviewFleetTripRouteRequest request,
        IFleetTripRouteApproval? approval, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var before = await CurrentRouteScopeAsync(tripId, request, ct).ConfigureAwait(false);
        var stops = FleetTripRouting.CopyStops(request.Stops);
        if (stops is null) return new("invalid-stops");
        var grant = FleetTripRouting.Resolve(approval, before, stops);
        if (!FleetTripRouting.Approved(before, grant)) return new("unavailable");

        // Never hold a database transaction or tenant writer lock across provider I/O.
        var result = await FleetTripRouting.EstimateAsync(grant, stops, ct).ConfigureAwait(false);
        ct.ThrowIfCancellationRequested();
        var after = await CurrentRouteScopeAsync(tripId, request, ct).ConfigureAwait(false);
        if (before != after) throw FleetRules.Missing();
        var current = FleetTripRouting.Resolve(approval, after, stops);
        ct.ThrowIfCancellationRequested();
        return FleetTripRouting.SameApproval(grant, current) ? result : new("unavailable");
    }

    private async Task<FleetTripRouteScope> CurrentRouteScopeAsync(
        Guid tripId, PreviewFleetTripRouteRequest request, CancellationToken ct)
    {
        string tenant = access.Tenant;
        var scope = await RouteScopeQuery(db, tenant, access.Actor, tripId, request.VehicleId)
            .SingleOrDefaultAsync(ct).ConfigureAwait(false);
        await access.RequireCurrentOwnersAsync(scope?.TripUnitId, scope?.VehicleUnitId, FleetPermissions.Dispatch, ct)
            .ConfigureAwait(false);
        if (scope is null || !scope.Eligible(Now)) throw FleetRules.Missing();
        FleetRules.Revision(scope.TripRevision, request.TripRevision);
        FleetRules.Revision(scope.VehicleRevision, request.VehicleRevision);
        return scope;
    }

    internal static IQueryable<FleetTripRouteScope> RouteScopeQuery(
        FleetDbContext context, string tenant, Guid actor, Guid tripId, Guid vehicleId) =>
        from trip in context.Trips.AsNoTracking()
        join vehicle in context.Vehicles.AsNoTracking() on trip.TenantId equals vehicle.TenantId
        where trip.TenantId == tenant && trip.Id == tripId && vehicle.Id == vehicleId
        select new FleetTripRouteScope(trip.TenantId, actor, trip.Id, trip.Revision, trip.UnitId,
            trip.Status, trip.VehicleId, trip.StartUtc, trip.EndUtc, vehicle.Id, vehicle.Revision,
            vehicle.UnitId, vehicle.TechnicalStatus);
}
