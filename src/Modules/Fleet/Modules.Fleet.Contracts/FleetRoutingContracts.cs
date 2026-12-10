using System.Text.Json.Serialization;

namespace GhaylFleet.Modules.Fleet.Contracts;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record FleetRouteStop(decimal? Latitude, decimal? Longitude)
{
    public override string ToString() => nameof(FleetRouteStop);
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record FleetRouteRequest(IReadOnlyList<FleetRouteStop?>? Stops);

/// <summary>Ordered driving estimate only. Missing measurements must stay null.</summary>
public sealed record FleetRoutePreview(string Status, decimal? DistanceMetres = null, decimal? DurationSeconds = null,
    string? Profile = null, string? DatasetRevision = null, string? Attribution = null);

public interface IFleetRouteProvider
{
    Task<FleetRoutePreview> PreviewAsync(FleetRouteRequest request, CancellationToken ct);
}
