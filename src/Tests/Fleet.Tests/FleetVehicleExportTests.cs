using System.Text;
using GhaylFleet.Modules.Fleet.Contracts;
using Shouldly;
using Xunit;

namespace Fleet.Tests;

[Collection("fleet-postgres")]
public sealed class FleetVehicleExportTests(FleetDatabaseFixture database)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Export_matches_all_filtered_list_pages_with_the_same_vehicle_visibility()
    {
        string tenant = "vehicle-export-" + Guid.NewGuid().ToString("N");
        var owner = Guid.NewGuid();
        var other = Guid.NewGuid();
        await AddAsync(tenant, "MATCH-1", "Needle% literal", owner);
        await AddAsync(tenant, "MATCH-2", "Needle% literal", owner);
        await AddAsync(tenant, "WRONG-STATUS", "Needle% literal", owner, "maintenance");
        await AddAsync(tenant, "WILDCARD", "NeedleX", owner);
        await AddAsync(tenant, "HIDDEN", "Needle% literal", other);
        var assigned = await AddAsync(tenant, "ASSIGNED", "Needle% literal", other);
        await AddAsync(tenant + "-other", "CROSS-TENANT", "Needle% literal", owner);
        var now = database.Clock.GetUtcNow();
        await database.RunAsync(tenant, service => service.CreateAssignmentAsync(
            new(assigned.Id, owner, now.AddHours(-1), now.AddHours(1)), Ct));

        var filters = new FleetListQuery(PageSize: 2, Search: "needle%", TechnicalStatus: "ready");
        var first = await database.RunAsync(tenant, service => service.ListVehiclesAsync(filters, Ct), units: [owner]);
        var second = await database.RunAsync(tenant,
            service => service.ListVehiclesAsync(filters with { Page = 2 }, Ct), units: [owner]);
        first.TotalCount.ShouldBe(3);
        second.TotalCount.ShouldBe(3);
        first.Items.Count.ShouldBe(2);
        second.Items.Count.ShouldBe(1);

        var filteredCsv = await database.RunAsync(tenant,
            service => service.ExportVehiclesAsync(filters.Search, filters.TechnicalStatus, Ct), units: [owner]);
        var expected = new[] { "ASSIGNED", "MATCH-1", "MATCH-2" };
        Codes(filteredCsv).ShouldBe(expected);
        Codes(filteredCsv).ShouldBe(first.Items.Concat(second.Items).Select(x => x.Code).Order(StringComparer.Ordinal).ToArray());
        var unfilteredCsv = await database.RunAsync(tenant, service => service.ExportVehiclesAsync(Ct), units: [owner]);
        Codes(unfilteredCsv).ShouldBe(["ASSIGNED", "MATCH-1", "MATCH-2", "WILDCARD", "WRONG-STATUS"]);
        var emptyCsv = await database.RunAsync(tenant,
            service => service.ExportVehiclesAsync("no match", "ready", Ct), units: [owner]);
        Codes(emptyCsv).ShouldBeEmpty();
    }

    private Task<FleetVehicleDto> AddAsync(string tenant, string code, string model, Guid unit, string status = "ready") =>
        database.RunAsync(tenant, service => service.CreateVehicleAsync(new(code, "REG-" + code, "Toyota", model, 2025,
            TechnicalStatus: status, UnitId: unit), Ct));

    private static string[] Codes(byte[] csv)
    {
        var lines = Encoding.UTF8.GetString(csv).Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
        lines[0].ShouldStartWith("\uFEFFcode,registration,make,model,year,");
        return lines.Skip(1).Select(line => line.Split(',')[0].Trim('"')).ToArray();
    }
}
