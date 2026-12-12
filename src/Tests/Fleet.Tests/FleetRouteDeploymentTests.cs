using GhaylFleet.Modules.Fleet.Contracts;
using GhaylFleet.Modules.Fleet.Services;
using Shouldly;
using Xunit;

namespace Fleet.Tests;

public sealed class FleetRouteDeploymentTests
{
    private static readonly FleetRouteStop[] Stops = [new(23.61m, 58.56m), new(23.62m, 58.57m)];

    private static FleetTripRouteScope Scope() => new("tenant", Guid.NewGuid(), Guid.NewGuid(), 1, null,
        "approved", null, DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch.AddHours(1), Guid.NewGuid(), 1, null, "ready");

    [Theory]
    [InlineData(null, null)]
    [InlineData("unknown", "tenant")]
    [InlineData("mutrah-20261209", "")]
    [InlineData("mutrah-20261209", "tenant,*")]
    [InlineData("mutrah-20261209", "other")]
    [InlineData("mutrah-20261209", "Tenant")]
    public void MissingOrUnapprovedDeploymentDeniesCoverageAndRequests(string? dataset, string? tenants)
    {
        using var policy = new FleetRouteDeployment(dataset, tenants);
        policy.Allows("tenant").ShouldBeFalse();
        policy.Resolve(Scope(), Stops).ShouldBeNull();
    }

    [Fact]
    public void EveryStopAndTheCurrentTenantMustRemainInTheSameApprovedDeployment()
    {
        var scope = Scope();
        using var policy = new FleetRouteDeployment("mutrah-20261209", "other, tenant");
        var grant = policy.Resolve(scope, Stops).ShouldNotBeNull();
        grant.DatasetRevision.ShouldBe("mutrah-20261209");
        grant.Attribution.ShouldContain("OpenStreetMap");
        FleetTripRouting.SameApproval(grant, policy.Resolve(scope, Stops)).ShouldBeTrue();
        policy.Resolve(scope with { TenantId = "third" }, Stops).ShouldBeNull();
        policy.Resolve(scope, [Stops[0], new(23.61m, 58.5811m), Stops[1]]).ShouldBeNull();
        policy.Resolve(scope, [Stops[0], new(23.6069m, 58.55m)]).ShouldBeNull();
        policy.Resolve(scope, [Stops[0]]).ShouldBeNull();
        using var changed = new FleetRouteDeployment("mutrah-20261209", "tenant");
        FleetTripRouting.SameApproval(grant, changed.Resolve(scope, Stops)).ShouldBeFalse();
    }
}
