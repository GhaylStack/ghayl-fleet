using System.Text.Json.Serialization;
using GhaylFleet.Modules.Fleet.Contracts;
using GhaylFleet.Modules.Fleet.Domain;
using Microsoft.EntityFrameworkCore;

namespace GhaylFleet.Modules.Fleet.Services;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
internal sealed record CostSourceQuery(Guid VehicleId, DateOnly From, DateOnly To, string Source, int Page);
internal sealed record CostSourceItem(Guid Id, DateTimeOffset? OccurredOnUtc, DateOnly? IncurredOn,
    decimal Amount, string Currency, decimal? Litres, decimal? EnergyKwh, string? Category);
internal sealed record CostSourcePage(IReadOnlyList<CostSourceItem> Items, bool HasMore);

public sealed partial class FleetService
{
    // Keep the workspace calendar and the ledger cutoffs aligned with ReadCostsAsync.
    // A temporary booking can expose summary totals, but never grants historical owner detail.
    internal Task<CostSourcePage> GetCostSourcesAsync(CostSourceQuery query, CancellationToken ct) =>
        writer.ReadLockedAsync(async () =>
        {
            const int limit = 20;
            await access.CurrentOwnerAsync(query.VehicleId, FleetPermissions.View, requireAllForShared: false, ct)
                .ConfigureAwait(false);
            ValidateFinancePage(query.Page, limit);
            if (!ValidFinanceDate(query.From) || !ValidFinanceDate(query.To) ||
                query.To < query.From || query.To.DayNumber - query.From.DayNumber > 366)
                throw FleetRules.Invalid("Reports require an ordered date range of at most 367 days.");
            var settings = await ReportSettingsAsync(ct).ConfigureAwait(false);
            var start = DateBoundaryUtc(query.From, settings);
            var end = DateBoundaryUtc(query.To.AddDays(1), settings);
            IQueryable<CostSourceItem> source;
            switch (query.Source)
            {
                case "fuel":
                    source = db.FuelEntries.AsNoTracking().Where(x => x.VehicleId == query.VehicleId &&
                            x.FilledOnUtc >= start && x.FilledOnUtc < end)
                        .OrderByDescending(x => x.FilledOnUtc).ThenByDescending(x => x.Id)
                        .Select(x => new CostSourceItem(x.Id, x.FilledOnUtc, null, x.TotalCost,
                            settings.Currency, x.Litres, null, null));
                    break;
                case "charging":
                    var charges = await ChargingRowsAsync(FleetPermissions.View, ct).ConfigureAwait(false);
                    source = charges.AsNoTracking().Where(x => x.VehicleId == query.VehicleId &&
                            x.EndedOnUtc >= start && x.EndedOnUtc < end)
                        .OrderByDescending(x => x.EndedOnUtc).ThenByDescending(x => x.Id)
                        .Select(x => new CostSourceItem(x.Id, x.EndedOnUtc, null, x.TotalCost,
                            x.Currency, null, x.EnergyKwh, null));
                    break;
                case "maintenance":
                    source = db.WorkOrders.AsNoTracking().Where(x => x.VehicleId == query.VehicleId &&
                            x.Status == "completed" && x.CompletedOnUtc >= start && x.CompletedOnUtc < end)
                        .OrderByDescending(x => x.CompletedOnUtc).ThenByDescending(x => x.Id)
                        .Select(x => new CostSourceItem(x.Id, x.CompletedOnUtc, null, x.ActualCost,
                            settings.Currency, null, null, null));
                    break;
                case "expenses":
                    source = db.Expenses.AsNoTracking().Where(x => x.VehicleId == query.VehicleId &&
                            x.IncurredOn >= query.From && x.IncurredOn <= query.To)
                        .OrderByDescending(x => x.IncurredOn).ThenByDescending(x => x.Id)
                        .Select(x => new CostSourceItem(x.Id, null, x.IncurredOn, x.Amount,
                            x.Currency, null, null, x.Category));
                    break;
                default:
                    throw FleetRules.Missing();
            }
            var rows = await source.Skip((query.Page - 1) * limit).Take(limit + 1).ToArrayAsync(ct).ConfigureAwait(false);
            if (rows.Any(x => x.Currency != settings.Currency))
                throw FleetRules.Conflict("Recorded expense currencies do not match the workspace currency. Review the ledger before reporting.");
            return new CostSourcePage(rows.Length > limit ? rows[..limit] : rows, rows.Length > limit);
        }, ct);
}
