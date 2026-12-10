using System.Globalization;
using System.Text;
using GhaylFleet.Modules.Fleet.Contracts;
using GhaylFleet.Modules.Fleet.Domain;
using Microsoft.EntityFrameworkCore;

namespace GhaylFleet.Modules.Fleet.Services;

public sealed partial class FleetService
{
    public async Task<FleetPage<FleetActivityDto>> ListActivityAsync(FleetListQuery query, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(query);
        var rows = await access.ScopeAsync(db.Activity, FleetPermissions.View, ct).ConfigureAwait(false);
        string search = Search(query);
        if (search.Length > 0) rows = rows.Where(x => EF.Functions.ILike(x.Summary, search, "\\") || EF.Functions.ILike(x.EntityType, search, "\\"));
        return await PageAsync(rows, query, FleetProjection.Activity, ct).ConfigureAwait(false);
    }

    public async Task<FleetSummaryDto> GetSummaryAsync(CancellationToken ct)
    {
        var vehicles = await access.VehiclesAsync(FleetPermissions.View, ct).ConfigureAwait(false);
        var trips = await access.ScopeAsync(db.Trips, FleetPermissions.View, ct).ConfigureAwait(false);
        var orders = await access.VehicleRecordsAsync(db.WorkOrders, FleetPermissions.View, ct).ConfigureAwait(false);
        var plans = await access.VehicleRecordsAsync(db.ServicePlans, FleetPermissions.View, ct).ConfigureAwait(false);
        var parts = await access.ScopeAsync(db.Parts, FleetPermissions.View, ct).ConfigureAwait(false);
        var fuel = await access.VehicleRecordsAsync(db.FuelEntries, FleetPermissions.View, ct).ConfigureAwait(false);
        var settings = await SettingsAsync(ct).ConfigureAwait(false);
        DateOnly today = LocalDate(Now, settings);
        DateOnly soon = today.AddDays(settings.DueSoonDays);
        DateOnly month = new(today.Year, today.Month, 1);
        DateTimeOffset monthStart = DateBoundaryUtc(month, settings);
        DateTimeOffset monthEnd = DateBoundaryUtc(month.AddMonths(1), settings);
        int total = await vehicles.CountAsync(ct).ConfigureAwait(false);
        var readyVehicles = vehicles.Where(x => x.TechnicalStatus == "ready" &&
            (x.RegistrationExpiry == null || x.RegistrationExpiry >= today) && (x.InsuranceExpiry == null || x.InsuranceExpiry >= today) &&
            !db.WorkOrders.Any(w => w.VehicleId == x.Id && w.BlocksOperation && (w.Status == "open" || w.Status == "in-progress")));
        int ready = await readyVehicles.CountAsync(ct).ConfigureAwait(false);
        // Use all tenant bookings when calculating a visible vehicle's availability, without exposing other units' trip details.
        int available = await readyVehicles.CountAsync(x => !db.Trips.Any(t => t.VehicleId == x.Id &&
            (t.Status == "in-progress" || (t.Status == "scheduled" && t.StartUtc <= Now && t.EndUtc > Now))), ct).ConfigureAwait(false);
        int active = await trips.CountAsync(x => x.Status == "in-progress", ct).ConfigureAwait(false);
        int pending = await trips.CountAsync(x => x.Status == "pending-approval", ct).ConfigureAwait(false);
        int openOrders = await orders.CountAsync(x => x.Status == "open" || x.Status == "in-progress", ct).ConfigureAwait(false);
        var duePlans = from plan in plans
                       join vehicle in vehicles on plan.VehicleId equals vehicle.Id
                       where !plan.Completed && ((plan.DueDate != null && plan.DueDate <= today) ||
                           (plan.DueOdometerKm != null && plan.DueOdometerKm <= vehicle.OdometerKm) ||
                           (plan.DueEngineHours != null && plan.DueEngineHours <= vehicle.EngineHours))
                       select plan;
        int overdue = await duePlans.CountAsync(ct).ConfigureAwait(false);
        int lowStock = await parts.CountAsync(x => x.Quantity <= x.ReorderPoint, ct).ConfigureAwait(false);
        decimal fuelCost = await fuel.Where(x => x.FilledOnUtc >= monthStart && x.FilledOnUtc < monthEnd).SumAsync(x => x.TotalCost, ct).ConfigureAwait(false);
        decimal maintenanceCost = await orders.Where(x => x.Status == "completed" && x.CompletedOnUtc >= monthStart && x.CompletedOnUtc < monthEnd)
            .SumAsync(x => x.ActualCost, ct).ConfigureAwait(false);
        var alerts = await BuildAlertsAsync(vehicles, plans, parts, soon, today, ct).ConfigureAwait(false);
        var activity = await ListActivityAsync(new FleetListQuery(PageSize: 8), ct).ConfigureAwait(false);
        return new(total, ready, available, active, pending, openOrders, overdue, lowStock, fuelCost, maintenanceCost,
            total == 0 ? 0 : decimal.Round(ready * 100m / total, 1), settings.Currency, alerts, activity.Items);
    }

    private async Task<IReadOnlyList<FleetAlertDto>> BuildAlertsAsync(IQueryable<FleetVehicle> vehicles, IQueryable<FleetServicePlan> plans,
        IQueryable<FleetPart> parts, DateOnly soon, DateOnly today, CancellationToken ct)
    {
        var alerts = new List<FleetAlertDto>();
        var documents = await vehicles.AsNoTracking().Where(x => x.TechnicalStatus != "retired" &&
            (x.RegistrationExpiry <= soon || x.InsuranceExpiry <= soon)).OrderBy(x => x.RegistrationExpiry).ThenBy(x => x.InsuranceExpiry)
            .Take(30).ToListAsync(ct).ConfigureAwait(false);
        foreach (var vehicle in documents)
        {
            if (vehicle.RegistrationExpiry is { } registration && registration <= soon)
                alerts.Add(new("registration", registration < today ? "critical" : "warning", vehicle.Code, vehicle.Id, "vehicle", registration));
            if (vehicle.InsuranceExpiry is { } insurance && insurance <= soon)
                alerts.Add(new("insurance", insurance < today ? "critical" : "warning", vehicle.Code, vehicle.Id, "vehicle", insurance));
        }
        var drivers = await access.ScopeAsync(db.Drivers, FleetPermissions.View, ct).ConfigureAwait(false);
        var licences = await drivers.AsNoTracking().Where(x => x.Active && x.LicenseExpiry <= soon).OrderBy(x => x.LicenseExpiry).Take(20).ToListAsync(ct).ConfigureAwait(false);
        alerts.AddRange(licences.Select(x => new FleetAlertDto("licence", x.LicenseExpiry < today ? "critical" : "warning", x.Name, x.Id, "driver", x.LicenseExpiry)));
        var duePlans = await (from plan in plans.AsNoTracking()
                              join vehicle in vehicles on plan.VehicleId equals vehicle.Id
                              where !plan.Completed && ((plan.DueDate != null && plan.DueDate <= soon) ||
                                  (plan.DueOdometerKm != null && plan.DueOdometerKm <= vehicle.OdometerKm) ||
                                  (plan.DueEngineHours != null && plan.DueEngineHours <= vehicle.EngineHours))
                              orderby plan.DueDate
                              select new { Plan = plan, vehicle.Code, vehicle.OdometerKm, vehicle.EngineHours }).Take(30).ToListAsync(ct).ConfigureAwait(false);
        foreach (var item in duePlans)
        {
            bool due = item.Plan.DueDate <= today || item.Plan.DueOdometerKm <= item.OdometerKm || item.Plan.DueEngineHours <= item.EngineHours;
            alerts.Add(new("service", due ? "critical" : "warning", $"{item.Code} · {item.Plan.Name}", item.Plan.Id, "service-plan", item.Plan.DueDate));
        }
        var lowStock = await parts.AsNoTracking().Where(x => x.Quantity <= x.ReorderPoint).OrderBy(x => x.Quantity).Take(20).ToListAsync(ct).ConfigureAwait(false);
        alerts.AddRange(lowStock.Select(x => new FleetAlertDto("stock", x.Quantity == 0 ? "critical" : "warning", x.Name, x.Id, "part", null)));
        return alerts.OrderBy(x => x.Severity == "critical" ? 0 : 1).ThenBy(x => x.DueDate).ThenBy(x => x.Title, StringComparer.Ordinal).Take(50).ToArray();
    }

    public Task<FleetReportDto> GetReportAsync(DateOnly? from, DateOnly? to, CancellationToken ct) =>
        ReadSummaryAsync(from, to, scope: null, ct);

    private async Task<FleetReportDto> ReadSummaryAsync(DateOnly? from, DateOnly? to, ReportScope? scope, CancellationToken ct)
    {
        var vehicles = scope?.Vehicles ?? await access.VehiclesAsync(FleetPermissions.View, ct).ConfigureAwait(false);
        var settings = await ReportSettingsAsync(ct).ConfigureAwait(false);
        DateOnly today = LocalDate(Now, settings);
        DateOnly start = from ?? new DateOnly(today.Year, today.Month, 1);
        DateOnly end = to ?? today;
        if (end < start || end.DayNumber - start.DayNumber > 366 || start.Year < 1900 || end.Year > 2200)
            throw FleetRules.Invalid("Reports require an ordered date range of at most 367 days.");
        DateTimeOffset startUtc = DateBoundaryUtc(start, settings);
        DateTimeOffset endUtc = DateBoundaryUtc(end.AddDays(1), settings);
        var rows = await vehicles.AsNoTracking().OrderBy(x => x.Code).ThenBy(x => x.Id).Take((scope?.Limit ?? 50000) + 1)
            .Select(x => new { x.Id, x.Code, x.Registration }).ToListAsync(ct).ConfigureAwait(false);
        CheckReportSize(rows.Count, scope);
        var vehicleIds = vehicles.Select(x => x.Id);
        var fuel = db.FuelEntries.Where(x => vehicleIds.Contains(x.VehicleId));
        var orders = db.WorkOrders.Where(x => vehicleIds.Contains(x.VehicleId));
        var trips = scope?.Trips ?? await access.ScopeAsync(db.Trips, FleetPermissions.View, ct).ConfigureAwait(false);
        var fuelCosts = await fuel.Where(x => x.FilledOnUtc >= startUtc && x.FilledOnUtc < endUtc).GroupBy(x => x.VehicleId)
            .Select(x => new { VehicleId = x.Key, Litres = x.Sum(y => y.Litres), Cost = x.Sum(y => y.TotalCost) }).ToListAsync(ct).ConfigureAwait(false);
        var maintenanceCosts = await orders.Where(x => x.Status == "completed" && x.CompletedOnUtc >= startUtc && x.CompletedOnUtc < endUtc)
            .GroupBy(x => x.VehicleId).Select(x => new { VehicleId = x.Key, Cost = x.Sum(y => y.ActualCost) }).ToListAsync(ct).ConfigureAwait(false);
        var distances = await trips.Where(x => x.Status == "completed" && x.CompletedOnUtc >= startUtc && x.CompletedOnUtc < endUtc &&
            x.VehicleId != null && vehicleIds.Contains(x.VehicleId.Value)).GroupBy(x => x.VehicleId)
            .Select(x => new { VehicleId = x.Key, Count = x.Count(), Distance = x.Sum(y => (y.EndOdometerKm ?? 0) - (y.StartOdometerKm ?? 0)) }).ToListAsync(ct).ConfigureAwait(false);
        var fuelLookup = fuelCosts.ToDictionary(x => x.VehicleId);
        var maintenanceLookup = maintenanceCosts.ToDictionary(x => x.VehicleId);
        var distanceLookup = distances.Where(x => x.VehicleId.HasValue).ToDictionary(x => x.VehicleId!.Value);
        var costs = rows.Select(x => new FleetVehicleCostDto(x.Id, x.Code, x.Registration,
            distanceLookup.GetValueOrDefault(x.Id)?.Distance ?? 0, fuelLookup.GetValueOrDefault(x.Id)?.Litres ?? 0,
            fuelLookup.GetValueOrDefault(x.Id)?.Cost ?? 0, maintenanceLookup.GetValueOrDefault(x.Id)?.Cost ?? 0)).ToArray();
        return new(start, end, settings.Currency, distances.Sum(x => x.Count), costs.Sum(x => x.DistanceKm), costs.Sum(x => x.FuelLitres),
            costs.Sum(x => x.FuelCost), costs.Sum(x => x.MaintenanceCost), costs);
    }

    public Task<byte[]> ExportVehiclesAsync(CancellationToken ct) => ExportVehiclesAsync(null, null, ct);

    public async Task<byte[]> ExportVehiclesAsync(string? search, string? technicalStatus, CancellationToken ct)
    {
        var scoped = await access.VehiclesAsync(FleetPermissions.View, ct).ConfigureAwait(false);
        var filtered = FilterVehicleRows(scoped, new(Search: search, TechnicalStatus: technicalStatus));
        var vehicles = await filtered.AsNoTracking().OrderBy(x => x.Code).Take(50001).ToListAsync(ct).ConfigureAwait(false);
        if (vehicles.Count > 50000) throw FleetRules.Invalid("Narrow the organizational scope before exporting more than 50,000 vehicles.");
        var csv = new StringBuilder("code,registration,make,model,year,kind,fuelType,odometerKm,engineHours,technicalStatus,ownership,registrationExpiry,insuranceExpiry,seats\r\n");
        foreach (var vehicle in vehicles)
        {
            string?[] fields = [vehicle.Code, vehicle.Registration, vehicle.Make, vehicle.Model, vehicle.Year.ToString(CultureInfo.InvariantCulture),
                vehicle.Kind, vehicle.FuelType, vehicle.OdometerKm.ToString(CultureInfo.InvariantCulture), vehicle.EngineHours.ToString(CultureInfo.InvariantCulture),
                vehicle.TechnicalStatus, vehicle.Ownership, vehicle.RegistrationExpiry?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                vehicle.InsuranceExpiry?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), vehicle.Seats.ToString(CultureInfo.InvariantCulture)];
            csv.AppendJoin(',', fields.Select(FleetRules.CsvCell)).Append("\r\n");
        }
        return Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(csv.ToString())).ToArray();
    }

    private static DateTimeOffset DateBoundaryUtc(DateOnly day, FleetSettings settings)
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById(settings.TimeZone);
        var local = day.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
        // Some zones advance their clock at midnight. Begin at the first valid local instant.
        while (zone.IsInvalidTime(local)) local = local.AddMinutes(30);
        // A repeated midnight starts at its earlier UTC occurrence, so both occurrences belong
        // to the same local report date (for example, Cuba's autumn transition).
        if (zone.IsAmbiguousTime(local)) return new DateTimeOffset(local, zone.GetAmbiguousTimeOffsets(local).Max()).ToUniversalTime();
        return new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(local, zone));
    }
}
