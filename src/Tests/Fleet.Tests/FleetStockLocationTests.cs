using GhaylFleet.Framework.Core.Exceptions;
using GhaylFleet.Modules.Fleet.Contracts;
using Shouldly;
using Xunit;

namespace Fleet.Tests;

[Collection("fleet-postgres")]
public sealed class FleetStockLocationTests(FleetDatabaseFixture database)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private static string Tenant() => "stock-location-" + Guid.NewGuid().ToString("N");

    [Fact]
    public async Task Location_group_paging_is_validated_before_a_database_query()
    {
        await using var session = database.Open(Tenant());
        var invalid = await Should.ThrowAsync<CustomException>(() => session.Service.ListStockLocationsAsync(new(PageSize: 201), Ct));
        invalid.MessageKey.ShouldBe("Fleet.PageInvalid");
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Location_groups_use_owner_scope_and_count_low_parts_without_mixing_quantities()
    {
        string tenant = Tenant();
        var owner = Guid.NewGuid();
        var hidden = Guid.NewGuid();
        var low = await PartAsync(tenant, "FILTER", " Rack % ", owner);
        var ready = await PartAsync(tenant, "OIL", "Rack %", owner, "litre");
        await database.RunAsync(tenant, service => service.CreateStockMovementAsync(ready.Id, new("receipt", 5, "Opening stock"), Ct));
        await PartAsync(tenant, "OTHER", "Rack AA", owner);
        await PartAsync(tenant, "HIDDEN", "Rack %", hidden);
        await PartAsync(tenant, "UNASSIGNED", null, owner);
        await PartAsync(tenant, "SHARED", "Rack %", null);

        var visible = await database.RunAsync(tenant, service => service.ListStockLocationsAsync(new(Search: "rack %", PageSize: 1), Ct),
            units: [owner]);
        visible.TotalCount.ShouldBe(2);
        var all = await database.RunAsync(tenant, service => service.ListStockLocationsAsync(new(), Ct), units: [owner]);
        all.TotalCount.ShouldBe(4);
        all.Items.ShouldContain(new FleetStockLocationDto(owner, "Rack %", 2, 1));
        all.Items.ShouldContain(new FleetStockLocationDto(null, "Rack %", 1, 1));
        all.Items.ShouldContain(new FleetStockLocationDto(owner, null, 1, 1));
        all.Items.Any(x => x.UnitId == hidden).ShouldBeFalse();

        var lowAtRack = await database.RunAsync(tenant, service => service.ListStockAtLocationAsync(new(owner, " Rack % ", LowStockOnly: true), Ct),
            units: [owner]);
        lowAtRack.TotalCount.ShouldBe(1);
        lowAtRack.Items.Single().Id.ShouldBe(low.Id);
        var inaccessible = await database.RunAsync(tenant, service => service.ListStockAtLocationAsync(new(hidden, "Rack %"), Ct),
            units: [owner]);
        inaccessible.TotalCount.ShouldBe(0);
        await PartAsync(Tenant(), "OUTSIDE-TENANT", "Rack %", owner);
        var ownRack = await database.RunAsync(tenant, service => service.ListStockAtLocationAsync(new(owner, "Rack %"), Ct), units: [owner]);
        ownRack.TotalCount.ShouldBe(2);
        ownRack.Items.Any(x => x.Sku == "OUTSIDE-TENANT").ShouldBeFalse();
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Low_stock_only_filters_groups_before_paging_and_unassigned_drilldown_is_explicit()
    {
        string tenant = Tenant();
        var available = await PartAsync(tenant, "READY", "Rack A", null);
        await database.RunAsync(tenant, service => service.CreateStockMovementAsync(available.Id, new("receipt", 2, "Opening stock"), Ct));
        await PartAsync(tenant, "LOW", "Rack B", null);
        var unassigned = await PartAsync(tenant, "UNASSIGNED", null, null);
        var groups = await database.RunAsync(tenant, service => service.ListStockLocationsAsync(new(PageSize: 1, LowStockOnly: true), Ct));
        groups.TotalCount.ShouldBe(2);
        groups.Items.Single().Location.ShouldBe("Rack B");
        var next = await database.RunAsync(tenant, service => service.ListStockLocationsAsync(new(Page: 2, PageSize: 1, LowStockOnly: true), Ct));
        next.Items.Single().Location.ShouldBeNull();
        var parts = await database.RunAsync(tenant, service => service.ListStockAtLocationAsync(new(null, null, Search: "unassigned"), Ct));
        parts.Items.Single().Id.ShouldBe(unassigned.Id);
    }

    private Task<FleetPartDto> PartAsync(string tenant, string sku, string? location, Guid? unit, string stockUnit = "piece") =>
        database.RunAsync(tenant, service => service.CreatePartAsync(new(sku, sku, stockUnit, ReorderPoint: 1, Location: location, UnitId: unit), Ct));
}
