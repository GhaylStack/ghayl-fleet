using GhaylFleet.Framework.Core.Exceptions;
using GhaylFleet.Modules.Fleet.Contracts;
using Shouldly;
using Xunit;

namespace Fleet.Tests;

[Collection("fleet-postgres")]
public sealed class FleetLookupTests(FleetDatabaseFixture database)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Part_operation_lookup_requires_its_permission_and_scopes_before_paging()
    {
        string tenant = "fleet-lookup-" + Guid.NewGuid().ToString("N");
        Guid visibleUnit = Guid.NewGuid(), hiddenUnit = Guid.NewGuid();
        var visible = await database.RunAsync(tenant,
            service => service.CreatePartAsync(new("VISIBLE", "Visible warranty component", UnitId: visibleUnit), Ct));
        await database.RunAsync(tenant,
            service => service.CreatePartAsync(new("HIDDEN", "Hidden warranty component", UnitId: hiddenUnit), Ct));
        var query = new FleetListQuery(PageSize: 1, Permission: FleetPermissions.Maintain);

        await Should.ThrowAsync<ForbiddenException>(() => database.RunAsync(tenant,
            service => service.ListPartsAsync(query, Ct), [visibleUnit], [FleetPermissions.View]));
        await Should.ThrowAsync<ForbiddenException>(() => database.RunAsync(tenant,
            service => service.ListPartsAsync(query, Ct), [visibleUnit], [FleetPermissions.Maintain]));

        var result = await database.RunAsync(tenant, service => service.ListPartsAsync(query, Ct),
            [visibleUnit], [FleetPermissions.View, FleetPermissions.Maintain]);
        result.TotalCount.ShouldBe(1);
        result.Items.Single().Id.ShouldBe(visible.Id);
    }
}
