using GhaylFleet.Modules.Fleet.Contracts;

namespace GhaylFleet.Modules.Fleet.Services;

// This deployment ships one reviewed, reproducible graph. A new region must pair
// its own graph, bounds, provenance and UI label before accepting coordinates.
internal sealed class FleetRouteDeployment : IFleetTripRouteApproval, IDisposable
{
    internal const string Dataset = "mutrah-20261209";
    private const string Credit = "© OpenStreetMap contributors · ODbL 1.0 · https://www.openstreetmap.org/copyright";
    private readonly Guid installation = Guid.NewGuid();
    private readonly HashSet<string> tenants = new(StringComparer.Ordinal);
    private readonly FleetOsrmRouteProvider? provider;

    internal FleetRouteDeployment(string? dataset, string? approvedTenants)
    {
        if (dataset != Dataset || string.IsNullOrWhiteSpace(approvedTenants)) return;
        string[] identifiers = approvedTenants.Split(',', StringSplitOptions.TrimEntries);
        if (identifiers.Any(id => id.Length == 0 || id.Contains('*', StringComparison.Ordinal) || id.Any(char.IsControl))) return;
        tenants.UnionWith(identifiers);
        provider = new FleetOsrmRouteProvider(new FleetOsrmOptions(true, true, "http://127.0.0.1:5000", Dataset, Credit));
    }

    internal bool Allows(string tenant) => provider is not null && tenants.Contains(tenant);

    public FleetTripRouteGrant? Resolve(FleetTripRouteScope scope, IReadOnlyList<FleetRouteStop> stops)
    {
        if (provider is null || !Allows(scope.TenantId) || stops.Count is < 2 or > 20 ||
            stops.Any(stop => stop.Latitude is not (>= 23.607m and <= 23.632m) ||
                              stop.Longitude is not (>= 58.548m and <= 58.581m))) return null;
        return new(scope.TenantId, installation, 1, Dataset, Credit, provider);
    }

    public void Dispose() => provider?.Dispose();
}
