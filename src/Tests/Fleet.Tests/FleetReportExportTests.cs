using GhaylFleet.Framework.Core.Exceptions;
using GhaylFleet.Modules.Fleet.Contracts;
using GhaylFleet.Modules.Fleet.Services;
using GhaylFleet.Modules.Reporting.Contracts;
using Shouldly;
using Xunit;

namespace Fleet.Tests;

[Collection("fleet-postgres")]
public sealed class FleetReportExportTests(FleetDatabaseFixture database)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private static readonly string[] Rights = [FleetPermissions.View, ReportPermissions.View, ReportPermissions.Export];
    private static readonly ReportWindow Export = new(0, 11, 100) { IsExport = true, MaxRows = 10 };

    [Fact]
    public void Costs_preserve_the_nine_columns_then_add_energy_price_and_actual_workspace_dates()
    {
        var row = new FleetVehicleTotalCostDto(Guid.NewGuid(), "=Literal", "REG", null, 0, 0, 2, 3, 4, 14, null)
            { ChargingEnergyKwh = 15.125m, ChargingCost = 5 };
        var report = new FleetCostSummaryDto(new(2026, 12, 1), new(2026, 12, 5), "OMR", 0, 0, 2, 3, 4, 14, null, [], [row]);
        FleetService.CostRows(report, Export).Rows.Single().ShouldBe(new object?[]
            { "=Literal", "REG", "OMR", 0m, 2m, 3m, 4m, 14m, null, 15.125m, 5m, "2026-12-01", "2026-12-05" });
    }

    [Fact]
    public void Summary_preview_keeps_the_full_count_and_returns_only_the_requested_window()
    {
        var row = new FleetVehicleCostDto(Guid.NewGuid(), "A", "REG", 100, 10, 3, 2);
        var report = new FleetReportDto(new(2026, 12, 1), new(2026, 12, 5), "OMR", 2, 200, 20, 6, 4, [row, row with { Code = "B" }]);
        var result = FleetService.SummaryRows(report, new(1, 1, 100));
        result.TotalCount.ShouldBe(2);
        result.Rows.Single().ShouldBe(new object?[] { "B", "REG", 100m, 10m, 3m, 2m, "OMR", "2026-12-01", "2026-12-05" });
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Both_providers_apply_current_scope_assignment_filters_limits_and_fresh_export_permission()
    {
        string tenant = "report-" + Guid.NewGuid().ToString("N");
        var owner = Guid.NewGuid();
        var other = Guid.NewGuid();
        var owned = await AddAsync(tenant, "A", owner);
        var assigned = await AddAsync(tenant, "B", other);
        var hidden = await AddAsync(tenant, "C", other);
        await AddAsync(tenant + "-other", "D", owner);
        var now = database.Clock.GetUtcNow();
        await database.RunAsync(tenant, service => service.CreateAssignmentAsync(
            new(assigned.Id, owner, now.AddHours(-1), now.AddHours(1)), Ct));

        await using var session = database.Open(tenant, [owner], Rights);
        var summary = new FleetSummaryReportProvider(session.Service);
        var costs = new FleetCostsReportProvider(session.Service);
        (await summary.ReadAsync(new(), Export, Ct)).Rows.Select(row => row[0]).ShouldBe(new object?[] { "A", "B" });
        (await costs.ReadAsync(new(VehicleId: owned.Id, UnitId: owner), Export, Ct)).TotalCount.ShouldBe(1);
        (await costs.ReadAsync(new(VehicleId: hidden.Id), Export, Ct)).Rows.ShouldBeEmpty();
        (await costs.ReadAsync(new(VehicleId: owned.Id, UnitId: other), Export, Ct)).Rows.ShouldBeEmpty();
        await Should.ThrowAsync<ReportLimitException>(() => summary.ReadAsync(new(), Export with { MaxRows = 1 }, Ct));
        var limited = Export with { MaxRows = 1 };
        (await summary.ReadAsync(new(UnitId: owner), limited, Ct)).RecheckRowIds!.ShouldBe([owned.Id]);
        // Narrow the already visible set. An assignment exposes only the assigned vehicle in the other unit.
        (await summary.ReadAsync(new(UnitId: other), limited, Ct)).RecheckRowIds!.ShouldBe([assigned.Id]);
        (await summary.ReadAsync(new(UnitId: Guid.NewGuid()), limited, Ct)).Rows.ShouldBeEmpty();
        await Should.ThrowAsync<ReportParameterException>(() => summary.ReadAsync(new(VehicleId: owned.Id), Export, Ct));
        await Should.ThrowAsync<ReportLimitException>(() => costs.ReadAsync(new(), Export with { MaxRows = 1 }, Ct));

        await using var revoked = database.Open(tenant, [owner], Rights, freshPermissions: [FleetPermissions.View, ReportPermissions.View]);
        var reader = new FleetCostsReportProvider(revoked.Service);
        (await reader.ReadAsync(new(), new(0, 1, 100), Ct)).TotalCount.ShouldBe(2);
        await Should.ThrowAsync<ForbiddenException>(() => reader.ReadAsync(new(), Export, Ct));
    }

    private Task<FleetVehicleDto> AddAsync(string tenant, string code, Guid unit) =>
        database.RunAsync(tenant, service => service.CreateVehicleAsync(new(code, "REG-" + code, "Toyota", "Test", 2025, UnitId: unit), Ct));
}
