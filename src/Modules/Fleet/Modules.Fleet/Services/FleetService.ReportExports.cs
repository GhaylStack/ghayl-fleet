using System.Globalization;
using GhaylFleet.Modules.Fleet.Contracts;
using GhaylFleet.Modules.Fleet.Domain;
using GhaylFleet.Modules.Reporting.Contracts;
using Microsoft.EntityFrameworkCore;

namespace GhaylFleet.Modules.Fleet.Services;

internal sealed class FleetSummaryReportProvider(FleetService fleet) : IReportDataProvider
{
    public string Id => "fleet-summary";
    public IReadOnlyList<string> Permissions { get; } = [FleetPermissions.View];
    public Task<ReportResult> ReadAsync(ReportParameters parameters, ReportWindow window, CancellationToken cancellationToken = default) =>
        fleet.ReadReportRowsAsync(parameters, window, costs: false, cancellationToken);
}

internal sealed class FleetCostsReportProvider(FleetService fleet) : IReportDataProvider
{
    public string Id => "fleet-costs";
    public IReadOnlyList<string> Permissions { get; } = [FleetPermissions.View];
    public Task<ReportResult> ReadAsync(ReportParameters parameters, ReportWindow window, CancellationToken cancellationToken = default) =>
        fleet.ReadReportRowsAsync(parameters, window, costs: true, cancellationToken);
}

public sealed partial class FleetService
{
    private sealed record ReportScope(IQueryable<FleetVehicle> Vehicles, IQueryable<FleetTrip> Trips,
        IQueryable<FleetChargingEvent> Charging, int Limit);

    // A second read in the same request must observe any workspace settings changes.
    private async Task<FleetSettings> ReportSettingsAsync(CancellationToken ct) =>
        await db.Settings.AsNoTracking().SingleOrDefaultAsync(ct).ConfigureAwait(false) ?? new FleetSettings();

    private static void CheckReportSize(int count, ReportScope? scope)
    {
        if (scope is not null && count > scope.Limit) throw new ReportLimitException();
        if (count > 50000) throw FleetRules.Invalid("Narrow the organizational scope before exporting more than 50,000 vehicles.");
    }

    // Resolve current grants and collect all aggregates under the same tenant lock as transfers.
    // Rendering, branding and file delivery happen after this read transaction ends.
    internal Task<ReportResult> ReadReportRowsAsync(ReportParameters parameters, ReportWindow window, bool costs, CancellationToken ct) =>
        writer.ReadLockedAsync(async () =>
        {
            await access.RequireCurrentPermissionAsync(ReportPermissions.View, ct).ConfigureAwait(false);
            if (window.IsExport)
                await access.RequireCurrentPermissionAsync(ReportPermissions.Export, ct).ConfigureAwait(false);
            var (global, units) = await access.CurrentReportScopesAsync(window.ScopeLimit + 1, ct).ConfigureAwait(false);
            if (units.Length > window.ScopeLimit) throw new ReportLimitException();
            var scope = new ReportScope(global ? db.Vehicles : access.VisibleVehicles(units),
                global ? db.Trips : db.Trips.Where(x => x.UnitId == null || units.Contains(x.UnitId.Value)),
                ChargingRows(global, units), window.MaxRows);
            if (costs)
            {
                var query = new FleetCostQuery(parameters.From, parameters.To, parameters.VehicleId, parameters.UnitId);
                return CostRows(await ReadCostsAsync(query, scope, ct).ConfigureAwait(false), window);
            }
            if (parameters.VehicleId.HasValue) throw new ReportParameterException();
            if (parameters.UnitId is { } unitId)
                scope = scope with { Vehicles = scope.Vehicles.Where(vehicle => vehicle.UnitId == unitId) };
            return SummaryRows(await ReadSummaryAsync(parameters.From, parameters.To, scope, ct).ConfigureAwait(false), window);
        }, ct);

    private static string ReportDate(DateOnly value) => value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    internal static ReportResult SummaryRows(FleetReportDto data, ReportWindow window) =>
        new(data.Vehicles.Skip(window.Offset).Take(window.Size).Select(x => new object?[]
        {
            x.Code, x.Registration, x.DistanceKm, x.FuelLitres, x.FuelCost, x.MaintenanceCost,
            data.Currency, ReportDate(data.From), ReportDate(data.To)
        }).ToArray(), data.Vehicles.Count, []) {
            EffectiveFrom = data.From,
            EffectiveTo = data.To,
            RecheckRowIds = window.IsExport ? data.Vehicles.Select(x => x.VehicleId).ToArray() : null
        };

    internal static ReportResult CostRows(FleetCostSummaryDto data, ReportWindow window) =>
        new(data.Vehicles.Skip(window.Offset).Take(window.Size).Select(x => new object?[]
        {
            x.Code, x.Registration, data.Currency, x.DistanceKm, x.FuelCost, x.MaintenanceCost,
            x.AdditionalExpenseCost, x.TotalCost, x.CostPerKm, x.ChargingEnergyKwh, x.ChargingCost,
            ReportDate(data.From), ReportDate(data.To)
        }).ToArray(), data.Vehicles.Count, []) {
            EffectiveFrom = data.From,
            EffectiveTo = data.To,
            RecheckRowIds = window.IsExport ? data.Vehicles.Select(x => x.VehicleId).ToArray() : null
        };
}
