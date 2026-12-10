using GhaylFleet.Modules.Fleet.Contracts;
using GhaylFleet.Modules.Fleet.Domain;
using Microsoft.EntityFrameworkCore;

namespace GhaylFleet.Modules.Fleet.Services;

public sealed partial class FleetService
{
    private static readonly string[] ExpenseCategories = ["insurance", "registration", "tolls", "parking", "lease", "acquisition", "other"];

    public async Task<FleetPage<FleetExpenseDto>> ListExpensesAsync(FleetExpenseListQuery query, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(query);
        ValidateFinanceDateFilter(query.From, query.To);
        var rows = await ExpenseRowsAsync(FleetPermissions.View, ct).ConfigureAwait(false);
        if (query.VehicleId is { } vehicleId) rows = rows.Where(x => x.VehicleId == vehicleId);
        if (query.UnitId is { } unitId) rows = rows.Where(x => db.Vehicles.Any(v => v.Id == x.VehicleId && v.UnitId == unitId));
        if (query.From is { } from) rows = rows.Where(x => x.IncurredOn >= from);
        if (query.To is { } to) rows = rows.Where(x => x.IncurredOn <= to);
        if (!string.IsNullOrWhiteSpace(query.Category))
        {
            string category = FleetRules.Choice(query.Category, "expense category", ExpenseCategories);
            rows = rows.Where(x => x.Category == category);
        }
        var page = new FleetListQuery(query.Page, query.PageSize, query.Search);
        string search = Search(page);
        if (search.Length > 0) rows = rows.Where(x => EF.Functions.ILike(x.Category, search, "\\") ||
            (x.Vendor != null && EF.Functions.ILike(x.Vendor, search, "\\")) ||
            (x.Reference != null && EF.Functions.ILike(x.Reference, search, "\\")) ||
            (x.Notes != null && EF.Functions.ILike(x.Notes, search, "\\")));
        return await PageAsync(rows, page, ExpenseDto, ct).ConfigureAwait(false);
    }

    public async Task<FleetExpenseDto> GetExpenseAsync(Guid id, CancellationToken ct) =>
        ExpenseDto(await (await ExpenseRowsAsync(FleetPermissions.View, ct).ConfigureAwait(false))
            .AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct).ConfigureAwait(false) ?? throw FleetRules.Missing());

    public Task<FleetExpenseDto> CreateExpenseAsync(SaveFleetExpenseRequest request, CancellationToken ct) => SaveExpenseAsync(null, request, ct);
    public Task<FleetExpenseDto> UpdateExpenseAsync(Guid id, SaveFleetExpenseRequest request, CancellationToken ct) => SaveExpenseAsync(id, request, ct);

    private async Task<IQueryable<FleetExpense>> ExpenseRowsAsync(string permission, CancellationToken ct)
    {
        // Financial edits belong to the owner; a temporary vehicle assignment
        // does not grant authority to alter its acquisition/insurance ledger.
        var vehicles = permission == FleetPermissions.Manage
            ? await access.ScopeAsync(db.Vehicles, permission, ct).ConfigureAwait(false)
            : await access.VehiclesAsync(permission, ct).ConfigureAwait(false);
        var ids = vehicles.Select(x => x.Id);
        return db.Expenses.Where(x => ids.Contains(x.VehicleId));
    }

    private Task<FleetExpenseDto> SaveExpenseAsync(Guid? id, SaveFleetExpenseRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        FleetRules.Positive(request.Amount, "Expense amount");
        string category = FleetRules.Choice(request.Category, "expense category", ExpenseCategories);
        string currency = FleetRules.Required(request.Currency, "Currency", 3).ToUpperInvariant();
        if (currency.Length != 3 || currency.Any(x => x is < 'A' or > 'Z')) throw FleetRules.Invalid("Use a three-letter currency code.");
        string? vendor = FleetRules.Optional(request.Vendor, 200);
        string? reference = FleetRules.Optional(request.Reference, 120);
        string? notes = FleetRules.Optional(request.Notes);
        return writer.WriteAsync(async () =>
        {
            var owned = await access.ScopeAsync(db.Vehicles, FleetPermissions.Manage, ct).ConfigureAwait(false);
            var vehicle = await owned.SingleOrDefaultAsync(x => x.Id == request.VehicleId, ct).ConfigureAwait(false) ?? throw FleetRules.Missing();
            var settings = await SettingsAsync(ct).ConfigureAwait(false);
            if (currency != settings.Currency) throw FleetRules.Invalid("Expense currency must match the workspace currency.");
            if (!ValidFinanceDate(request.IncurredOn) || request.IncurredOn > LocalDate(Now, settings))
                throw FleetRules.Invalid("Expense date must be a valid past or present workspace date.");
            var expense = id.HasValue
                ? await (await ExpenseRowsAsync(FleetPermissions.Manage, ct).ConfigureAwait(false)).SingleOrDefaultAsync(x => x.Id == id.Value, ct).ConfigureAwait(false) ?? throw FleetRules.Missing()
                : writer.New(new FleetExpense());
            if (id.HasValue)
            {
                FleetRules.Revision(expense.Revision, request.Revision);
                writer.Changed(expense);
            }
            else db.Expenses.Add(expense);
            expense.VehicleId = vehicle.Id; expense.UnitId = vehicle.UnitId;
            expense.Category = category; expense.IncurredOn = request.IncurredOn;
            expense.Amount = request.Amount; expense.Currency = currency;
            expense.Vendor = vendor; expense.Reference = reference; expense.Notes = notes;
            writer.Record(expense, "expense", id.HasValue ? "updated" : "created", vehicle.Code);
            return ExpenseDto(expense);
        }, ct);
    }

    private static FleetExpenseDto ExpenseDto(FleetExpense row) => new(row.Id, row.VehicleId, row.UnitId,
        row.Category, row.IncurredOn, row.Amount, row.Currency, row.Vendor, row.Reference, row.Notes, row.Revision, row.CreatedOnUtc);

    public async Task<FleetPage<FleetWarrantyDto>> ListWarrantiesAsync(FleetWarrantyListQuery query, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(query);
        ValidateFinancePage(query.Page, query.PageSize);
        var rows = await WarrantyRowsAsync(FleetPermissions.View, ct).ConfigureAwait(false);
        if (query.VehicleId is { } vehicleId) rows = rows.Where(x => x.VehicleId == vehicleId);
        if (query.PartId is { } partId) rows = rows.Where(x => x.PartId == partId);
        if (query.UnitId is { } unitId) rows = rows.Where(x =>
            (x.VehicleId != null && db.Vehicles.Any(v => v.Id == x.VehicleId && v.UnitId == unitId)) ||
            (x.VehicleId == null && db.Parts.Any(p => p.Id == x.PartId && p.UnitId == unitId)));
        if (!string.IsNullOrWhiteSpace(query.Scope))
        {
            string scope = FleetRules.Choice(query.Scope, "warranty scope", "vehicle", "part");
            rows = rows.Where(x => x.Scope == scope);
        }
        string search = Search(new FleetListQuery(Search: query.Search));
        if (search.Length > 0) rows = rows.Where(x => EF.Functions.ILike(x.Title, search, "\\") ||
            EF.Functions.ILike(x.Provider, search, "\\") ||
            (x.PolicyReference != null && EF.Functions.ILike(x.PolicyReference, search, "\\")));
        var settings = await SettingsAsync(ct).ConfigureAwait(false);
        DateOnly today = LocalDate(Now, settings), soon = today.AddDays(settings.DueSoonDays);
        var snapshots = rows.Select(w => new
        {
            Warranty = w,
            Odometer = db.Vehicles.Where(v => v.Id == w.VehicleId).Select(v => (decimal?)v.OdometerKm).FirstOrDefault()
        }).Select(x => new
        {
            x.Warranty,
            x.Odometer,
            Status = (x.Warranty.ExpiresOn < today || x.Odometer >= x.Warranty.OdometerLimitKm) ? "expired" :
                x.Warranty.StartsOn > today ? "scheduled" :
                (x.Warranty.ExpiresOn <= soon || x.Odometer >= x.Warranty.OdometerLimitKm - x.Warranty.WarningKm) ? "expiring" : "active"
        });
        if (!string.IsNullOrWhiteSpace(query.Status))
        {
            string status = FleetRules.Choice(query.Status, "warranty status", "scheduled", "active", "expiring", "expired");
            snapshots = snapshots.Where(x => x.Status == status);
        }
        int count = await snapshots.CountAsync(ct).ConfigureAwait(false);
        var page = await snapshots.AsNoTracking().OrderByDescending(x => x.Warranty.CreatedOnUtc).ThenBy(x => x.Warranty.Id)
            .Skip((query.Page - 1) * query.PageSize).Take(query.PageSize).ToListAsync(ct).ConfigureAwait(false);
        var partIds = page.Where(x => x.Warranty.PartId.HasValue).Select(x => x.Warranty.PartId!.Value).Distinct().ToArray();
        var parts = await db.Parts.AsNoTracking().Where(x => partIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, ct).ConfigureAwait(false);
        return new(page.Select(x => WarrantyDto(x.Warranty, x.Odometer,
            x.Warranty.PartId is { } id ? parts.GetValueOrDefault(id) : null, today, settings.DueSoonDays)).ToArray(), count, query.Page, query.PageSize);
    }

    public async Task<FleetWarrantyDto> GetWarrantyAsync(Guid id, CancellationToken ct)
    {
        var warranty = await (await WarrantyRowsAsync(FleetPermissions.View, ct).ConfigureAwait(false))
            .AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct).ConfigureAwait(false) ?? throw FleetRules.Missing();
        var settings = await SettingsAsync(ct).ConfigureAwait(false);
        decimal? odometer = warranty.VehicleId is { } vehicleId
            ? await db.Vehicles.Where(x => x.Id == vehicleId).Select(x => (decimal?)x.OdometerKm).SingleAsync(ct).ConfigureAwait(false) : null;
        var part = warranty.PartId is { } partId ? await db.Parts.AsNoTracking().SingleAsync(x => x.Id == partId, ct).ConfigureAwait(false) : null;
        return WarrantyDto(warranty, odometer, part, LocalDate(Now, settings), settings.DueSoonDays);
    }

    public Task<FleetWarrantyDto> CreateWarrantyAsync(SaveFleetWarrantyRequest request, CancellationToken ct) => SaveWarrantyAsync(null, request, ct);
    public Task<FleetWarrantyDto> UpdateWarrantyAsync(Guid id, SaveFleetWarrantyRequest request, CancellationToken ct) => SaveWarrantyAsync(id, request, ct);

    private async Task<IQueryable<FleetWarranty>> WarrantyRowsAsync(string permission, CancellationToken ct)
    {
        var vehicles = await access.VehiclesAsync(permission, ct).ConfigureAwait(false);
        var parts = await access.ScopeAsync(db.Parts, permission, ct).ConfigureAwait(false);
        var vehicleIds = vehicles.Select(x => x.Id);
        var partIds = parts.Select(x => x.Id);
        // A part attached to a vehicle requires access to both resources. This
        // remains correct when a vehicle assignment expires or a unit changes.
        return db.Warranties.Where(x =>
            (x.Scope == "vehicle" && x.VehicleId != null && vehicleIds.Contains(x.VehicleId.Value)) ||
            (x.Scope == "part" && x.PartId != null && partIds.Contains(x.PartId.Value) &&
                (x.VehicleId == null || vehicleIds.Contains(x.VehicleId.Value))));
    }

    private Task<FleetWarrantyDto> SaveWarrantyAsync(Guid? id, SaveFleetWarrantyRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var input = ValidateWarrantyInput(request);
        return writer.WriteAsync(async () =>
        {
            await access.RequireAsync(FleetPermissions.Maintain, ct).ConfigureAwait(false);
            var vehicle = input.VehicleId is { } vehicleId ? await VehicleAsync(vehicleId, FleetPermissions.Maintain, ct).ConfigureAwait(false) : null;
            var part = input.PartId is { } partId ? await PartAsync(partId, FleetPermissions.Maintain, ct).ConfigureAwait(false) : null;
            if (vehicle is not null && part is not null && vehicle.UnitId != part.UnitId)
                throw FleetRules.Invalid("A warranty's vehicle and part must belong to the same organizational scope.");
            var warranty = id.HasValue
                ? await (await WarrantyRowsAsync(FleetPermissions.Maintain, ct).ConfigureAwait(false)).SingleOrDefaultAsync(x => x.Id == id.Value, ct).ConfigureAwait(false) ?? throw FleetRules.Missing()
                : writer.New(new FleetWarranty());
            if (id.HasValue)
            {
                FleetRules.Revision(warranty.Revision, input.Revision);
                writer.Changed(warranty);
            }
            else db.Warranties.Add(warranty);
            warranty.Scope = input.Scope; warranty.VehicleId = input.VehicleId; warranty.PartId = input.PartId;
            warranty.UnitId = vehicle?.UnitId ?? part?.UnitId;
            warranty.Provider = input.Provider; warranty.Title = input.Title; warranty.PolicyReference = input.PolicyReference;
            warranty.StartsOn = input.StartsOn; warranty.ExpiresOn = input.ExpiresOn;
            warranty.OdometerLimitKm = input.OdometerLimitKm; warranty.WarningKm = input.WarningKm;
            warranty.CoverageNotes = input.CoverageNotes;
            writer.Record(warranty, "warranty", id.HasValue ? "updated" : "created", warranty.Title);
            var settings = await SettingsAsync(ct).ConfigureAwait(false);
            return WarrantyDto(warranty, vehicle?.OdometerKm, part, LocalDate(Now, settings), settings.DueSoonDays);
        }, ct);
    }

    private static SaveFleetWarrantyRequest ValidateWarrantyInput(SaveFleetWarrantyRequest request)
    {
        string scope = FleetRules.Choice(request.Scope, "warranty scope", "vehicle", "part");
        if ((scope == "vehicle" && (request.VehicleId is null || request.PartId is not null)) ||
            (scope == "part" && request.PartId is null))
            throw FleetRules.Invalid("Select the vehicle or part required by the warranty scope.");
        if (!ValidFinanceDate(request.StartsOn) || (request.ExpiresOn is { } end && (!ValidFinanceDate(end) || end < request.StartsOn)))
            throw FleetRules.Invalid("Warranty dates must be valid and expiry cannot precede the start.");
        if (request.ExpiresOn is null && request.OdometerLimitKm is null)
            throw FleetRules.Invalid("Set an expiry date or odometer limit for the warranty.");
        if (request.OdometerLimitKm is { } limit)
        {
            FleetRules.Positive(limit, "Warranty odometer limit", 100000000);
            if (request.VehicleId is null) throw FleetRules.Invalid("An odometer warranty requires an associated vehicle.");
        }
        FleetRules.NonNegative(request.WarningKm, "Warranty warning distance", 100000000);
        return request with
        {
            Scope = scope, Provider = FleetRules.Required(request.Provider, "Warranty provider", 200),
            Title = FleetRules.Required(request.Title, "Warranty title", 200),
            PolicyReference = FleetRules.Optional(request.PolicyReference, 120),
            CoverageNotes = FleetRules.Optional(request.CoverageNotes)
        };
    }

    private static FleetWarrantyDto WarrantyDto(FleetWarranty row, decimal? odometer, FleetPart? part, DateOnly today, int dueSoonDays)
    {
        int? days = row.ExpiresOn?.DayNumber - today.DayNumber;
        decimal? remainingKm = row.OdometerLimitKm - odometer;
        var warnings = new List<string>();
        if (days < 0) warnings.Add("date-expired");
        else if (row.StartsOn <= today && days <= dueSoonDays) warnings.Add("date-expiring");
        if (remainingKm <= 0) warnings.Add("odometer-limit-reached");
        else if (row.StartsOn <= today && remainingKm <= row.WarningKm) warnings.Add("odometer-near-limit");
        string status;
        if (days < 0 || remainingKm <= 0) status = "expired";
        else if (row.StartsOn > today) status = "scheduled";
        else if (warnings.Count > 0) status = "expiring";
        else status = "active";
        return new(row.Id, row.Scope, row.Provider, row.Title, row.StartsOn, row.ExpiresOn, row.OdometerLimitKm,
            row.VehicleId, row.PartId, row.UnitId, row.PolicyReference, row.CoverageNotes, row.WarningKm,
            row.Revision, row.CreatedOnUtc, status, days, remainingKm, odometer, warnings, part?.Sku, part?.Name);
    }

    public Task<FleetCostSummaryDto> GetCostSummaryAsync(FleetCostQuery query, CancellationToken ct) =>
        ReadCostsAsync(query, null, ct);

    private async Task<FleetCostSummaryDto> ReadCostsAsync(FleetCostQuery query, ReportScope? scope, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(query);
        var vehicles = scope?.Vehicles ?? await access.VehiclesAsync(FleetPermissions.View, ct).ConfigureAwait(false);
        if (query.VehicleId is { } vehicleId) vehicles = vehicles.Where(x => x.Id == vehicleId);
        if (query.UnitId is { } unitId) vehicles = vehicles.Where(x => x.UnitId == unitId);
        var settings = await ReportSettingsAsync(ct).ConfigureAwait(false);
        DateOnly today = LocalDate(Now, settings);
        DateOnly from = query.From ?? new DateOnly(today.Year, today.Month, 1), to = query.To ?? today;
        if (!ValidFinanceDate(from) || !ValidFinanceDate(to) || to < from || to.DayNumber - from.DayNumber > 366)
            throw FleetRules.Invalid("Reports require an ordered date range of at most 367 days.");
        DateTimeOffset startUtc = DateBoundaryUtc(from, settings), endUtc = DateBoundaryUtc(to.AddDays(1), settings);
        var vehicleRows = await vehicles.AsNoTracking().OrderBy(x => x.Code).ThenBy(x => x.Id).Take((scope?.Limit ?? 50000) + 1)
            .Select(x => new { x.Id, x.Code, x.Registration, x.UnitId }).ToListAsync(ct).ConfigureAwait(false);
        CheckReportSize(vehicleRows.Count, scope);
        var ids = vehicles.Select(x => x.Id);
        var fuel = await db.FuelEntries.Where(x => ids.Contains(x.VehicleId) && x.FilledOnUtc >= startUtc && x.FilledOnUtc < endUtc)
            .GroupBy(x => x.VehicleId).Select(x => new { VehicleId = x.Key, Cost = x.Sum(y => y.TotalCost) }).ToDictionaryAsync(x => x.VehicleId, x => x.Cost, ct).ConfigureAwait(false);
        // A session belongs to the workspace date on which charging ended.
        // Count only current records. The correction history is evidence, not another cost.
        var charging = scope?.Charging ?? await ChargingRowsAsync(FleetPermissions.View, ct).ConfigureAwait(false);
        var chargingTotals = await charging.Where(x => ids.Contains(x.VehicleId) &&
                x.EndedOnUtc >= startUtc && x.EndedOnUtc < endUtc)
            .GroupBy(x => new { x.VehicleId, x.Currency })
            .Select(x => new { x.Key.VehicleId, x.Key.Currency, Cost = x.Sum(y => y.TotalCost), Energy = x.Sum(y => y.EnergyKwh) })
            .ToListAsync(ct).ConfigureAwait(false);
        if (chargingTotals.Any(x => x.Currency != settings.Currency))
            throw FleetRules.Conflict("Recorded charging currencies do not match the workspace currency.");
        var chargingByVehicle = chargingTotals.ToDictionary(x => x.VehicleId);
        // ActualCost is the completed work order's final recorded total. Parts
        // issues are inventory movements, not a second maintenance expense.
        var maintenance = await db.WorkOrders.Where(x => ids.Contains(x.VehicleId) && x.Status == "completed" && x.CompletedOnUtc >= startUtc && x.CompletedOnUtc < endUtc)
            .GroupBy(x => x.VehicleId).Select(x => new { VehicleId = x.Key, Cost = x.Sum(y => y.ActualCost) }).ToDictionaryAsync(x => x.VehicleId, x => x.Cost, ct).ConfigureAwait(false);
        var expenses = await db.Expenses.Where(x => ids.Contains(x.VehicleId) && x.IncurredOn >= from && x.IncurredOn <= to)
            .GroupBy(x => new { x.VehicleId, x.Category, x.Currency })
            .Select(x => new { x.Key.VehicleId, x.Key.Category, x.Key.Currency, Cost = x.Sum(y => y.Amount) }).ToListAsync(ct).ConfigureAwait(false);
        if (expenses.Any(x => x.Currency != settings.Currency))
            throw FleetRules.Conflict("Recorded expense currencies do not match the workspace currency. Review the ledger before reporting.");
        var scopedTrips = scope?.Trips ?? await access.ScopeAsync(db.Trips, FleetPermissions.View, ct).ConfigureAwait(false);
        var trips = await scopedTrips.Where(x => x.VehicleId != null && ids.Contains(x.VehicleId.Value) && x.Status == "completed" &&
            x.CompletedOnUtc >= startUtc && x.CompletedOnUtc < endUtc)
            .GroupBy(x => x.VehicleId!.Value).Select(x => new
            {
                VehicleId = x.Key, Count = x.Count(),
                Distance = x.Sum(t => t.StartOdometerKm != null && t.EndOdometerKm >= t.StartOdometerKm ? t.EndOdometerKm.Value - t.StartOdometerKm.Value : 0)
            }).ToDictionaryAsync(x => x.VehicleId, ct).ConfigureAwait(false);
        var additional = expenses.GroupBy(x => x.VehicleId).ToDictionary(x => x.Key, x => x.Sum(y => y.Cost));
        var rows = vehicleRows.Select(x =>
        {
            decimal fuelCost = fuel.GetValueOrDefault(x.Id), maintenanceCost = maintenance.GetValueOrDefault(x.Id), extra = additional.GetValueOrDefault(x.Id);
            var vehicleCharging = chargingByVehicle.GetValueOrDefault(x.Id);
            decimal chargingCost = vehicleCharging?.Cost ?? 0;
            decimal total = fuelCost + maintenanceCost + extra + chargingCost, distance = trips.GetValueOrDefault(x.Id)?.Distance ?? 0;
            return new FleetVehicleTotalCostDto(x.Id, x.Code, x.Registration, x.UnitId, trips.GetValueOrDefault(x.Id)?.Count ?? 0,
                distance, fuelCost, maintenanceCost, extra, total, CostPerKm(total, distance))
            {
                ChargingCost = chargingCost,
                ChargingEnergyKwh = vehicleCharging?.Energy ?? 0
            };
        }).ToArray();
        decimal totalCost = rows.Sum(x => x.TotalCost), distanceKm = rows.Sum(x => x.DistanceKm);
        var categories = ExpenseCategories.Select(category => new FleetExpenseCategoryCostDto(category,
            expenses.Where(x => x.Category == category).Sum(x => x.Cost))).ToArray();
        return new(from, to, settings.Currency, rows.Sum(x => x.CompletedTrips), distanceKm, rows.Sum(x => x.FuelCost),
            rows.Sum(x => x.MaintenanceCost), rows.Sum(x => x.AdditionalExpenseCost), totalCost,
            CostPerKm(totalCost, distanceKm), categories, rows)
        {
            ChargingCost = rows.Sum(x => x.ChargingCost),
            ChargingEnergyKwh = rows.Sum(x => x.ChargingEnergyKwh)
        };
    }

    private static decimal? CostPerKm(decimal total, decimal distance) =>
        distance > 0 ? decimal.Round(total / distance, 3, MidpointRounding.AwayFromZero) : null;

    private static bool ValidFinanceDate(DateOnly day) => day.Year is >= 1900 and <= 2200;

    private static void ValidateFinanceDateFilter(DateOnly? from, DateOnly? to)
    {
        if ((from is { } start && !ValidFinanceDate(start)) || (to is { } end && !ValidFinanceDate(end)) || to < from)
            throw FleetRules.Invalid("Expense filters require valid dates with the end on or after the start.");
    }

    private static void ValidateFinancePage(int page, int pageSize)
    {
        if (page < 1 || page > 1000000 || pageSize is < 1 or > 200)
            throw FleetRules.Invalid("Page must be positive and pageSize must be between 1 and 200.");
    }
}
