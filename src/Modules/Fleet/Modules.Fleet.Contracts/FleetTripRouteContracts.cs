using System.Text.Json.Serialization;

namespace GhaylFleet.Modules.Fleet.Contracts;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record PreviewFleetTripRouteRequest(
    int TripRevision, Guid VehicleId, int VehicleRevision, IReadOnlyList<FleetRouteStop?>? Stops)
{
    public override string ToString() => nameof(PreviewFleetTripRouteRequest);
}
