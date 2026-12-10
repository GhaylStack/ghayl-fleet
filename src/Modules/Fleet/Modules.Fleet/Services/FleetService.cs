using GhaylFleet.Modules.Fleet.Contracts;
using GhaylFleet.Modules.Fleet.Data;
using GhaylFleet.Modules.Fleet.Domain;
using GhaylFleet.Modules.Fleet.Localization;
using Microsoft.EntityFrameworkCore;

namespace GhaylFleet.Modules.Fleet.Services;

public sealed partial class FleetService(FleetDbContext db, FleetAccess access, FleetWriter writer, TimeProvider clock)
{
    private DateTimeOffset Now => clock.GetUtcNow();

    private static async Task<FleetPage<TDto>> PageAsync<T, TDto>(IQueryable<T> source,
        FleetListQuery query, Func<T, TDto> project, CancellationToken ct) where T : FleetRecord
    {
        ArgumentNullException.ThrowIfNull(query);
        if (query.Page < 1 || query.Page > 1000000 || query.PageSize is < 1 or > 200)
            throw FleetRules.Invalid("Page must be positive and pageSize must be between 1 and 200.");
        int count = await source.CountAsync(ct).ConfigureAwait(false);
        var rows = await source.AsNoTracking().OrderByDescending(x => x.CreatedOnUtc).ThenBy(x => x.Id)
            .Skip((query.Page - 1) * query.PageSize).Take(query.PageSize).ToListAsync(ct).ConfigureAwait(false);
        return new(rows.Select(project).ToArray(), count, query.Page, query.PageSize);
    }

    private static string Search(FleetListQuery query)
    {
        string? search = FleetRules.Optional(query.Search, 200);
        return search is null ? string.Empty : "%" + search.Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("%", "\\%", StringComparison.Ordinal).Replace("_", "\\_", StringComparison.Ordinal) + "%";
    }

    private static string LookupPermission(FleetListQuery query)
    {
        string permission = query.Permission ?? FleetPermissions.View;
        if (permission is not (FleetPermissions.View or FleetPermissions.Manage or FleetPermissions.Dispatch or FleetPermissions.Maintain or FleetPermissions.Approve))
            throw FleetRules.Invalid("Invalid organization lookup permission.");
        return permission;
    }
    private async Task<FleetVehicle> VehicleAsync(Guid id, string permission, CancellationToken ct) =>
        await (await access.VehiclesAsync(permission, ct).ConfigureAwait(false)).SingleOrDefaultAsync(x => x.Id == id, ct).ConfigureAwait(false)
        ?? throw FleetRules.Missing();
    private async Task<FleetDriver> DriverAsync(Guid id, string permission, CancellationToken ct) =>
        await (await access.ScopeAsync(db.Drivers, permission, ct).ConfigureAwait(false)).SingleOrDefaultAsync(x => x.Id == id, ct).ConfigureAwait(false)
        ?? throw FleetRules.Missing();
    private async Task<FleetTrip> TripAsync(Guid id, string permission, CancellationToken ct) =>
        await (await access.ScopeAsync(db.Trips, permission, ct).ConfigureAwait(false)).SingleOrDefaultAsync(x => x.Id == id, ct).ConfigureAwait(false)
        ?? throw FleetRules.Missing();
    private async Task<FleetWorkOrder> WorkOrderAsync(Guid id, string permission, CancellationToken ct) =>
        await (await access.VehicleRecordsAsync(db.WorkOrders, permission, ct).ConfigureAwait(false)).SingleOrDefaultAsync(x => x.Id == id, ct).ConfigureAwait(false)
        ?? throw FleetRules.Missing();

    private async Task<FleetSettings> SettingsAsync(CancellationToken ct) =>
        await db.Settings.SingleOrDefaultAsync(ct).ConfigureAwait(false)
        ?? new FleetSettings { WorkspaceName = FleetMessages.Format("Fleet.DefaultWorkspaceName") };

    public async Task<IReadOnlyList<FleetUnitDto>> ListUnitsAsync(string? permission, CancellationToken ct)
    {
        await access.RequireAsync(FleetPermissions.View, ct).ConfigureAwait(false);
        return await access.UnitsAsync(permission ?? FleetPermissions.View, ct).ConfigureAwait(false);
    }

    public async Task<FleetSettingsDto> GetSettingsAsync(CancellationToken ct)
    {
        await access.RequireAsync(FleetPermissions.View, ct).ConfigureAwait(false);
        return FleetProjection.Settings(await SettingsAsync(ct).ConfigureAwait(false));
    }

    public Task<FleetSettingsDto> SaveSettingsAsync(SaveFleetSettingsRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        return writer.WriteAsync(async () =>
        {
            await access.RequireAsync(FleetPermissions.Settings, ct).ConfigureAwait(false);
            string mode = FleetRules.Choice(request.Mode, "workspace mode", "personal", "team", "organization");
            string currency = FleetRules.Required(request.Currency, "Currency", 3).ToUpperInvariant();
            if (currency.Length != 3 || currency.Any(x => x is < 'A' or > 'Z')) throw FleetRules.Invalid("Use a three-letter currency code.");
            string zone = FleetRules.Required(request.TimeZone, "Time zone", 100);
            try { _ = TimeZoneInfo.FindSystemTimeZoneById(zone); }
            catch (TimeZoneNotFoundException) { throw FleetRules.Invalid("Time zone is not supported."); }
            catch (InvalidTimeZoneException) { throw FleetRules.Invalid("Time zone is not supported."); }
            string distance = FleetRules.Choice(request.DistanceUnit, "distance unit", "km", "mi");
            string volume = FleetRules.Choice(request.VolumeUnit, "volume unit", "litre", "gallon");
            if (request.DueSoonDays is < 1 or > 365) throw FleetRules.Invalid("Reminder days must be between 1 and 365.");
            var settings = await SettingsAsync(ct).ConfigureAwait(false);
            FleetRules.Revision(settings.Revision, request.Revision);
            if (settings.Currency != currency && (await db.FuelEntries.AnyAsync(ct).ConfigureAwait(false) ||
                await db.WorkOrders.AnyAsync(ct).ConfigureAwait(false) || await db.StockMovements.AnyAsync(ct).ConfigureAwait(false) ||
                await db.Expenses.AnyAsync(ct).ConfigureAwait(false) || await db.FuelCardTransactions.AnyAsync(ct).ConfigureAwait(false) ||
                await db.ChargingEvents.AnyAsync(ct).ConfigureAwait(false)))
                throw FleetRules.Conflict("Currency cannot change after financial entries exist. Export and migrate monetary data explicitly.");
            if (settings.Revision == 0) db.Settings.Add(writer.New(settings));
            else writer.Changed(settings);
            settings.Mode = mode; settings.Currency = currency; settings.TimeZone = zone;
            settings.DistanceUnit = distance; settings.VolumeUnit = volume;
            settings.RequireTripApproval = request.RequireTripApproval;
            settings.RequireDriverAssignment = request.RequireDriverAssignment;
            settings.DueSoonDays = request.DueSoonDays;
            settings.WorkspaceName = FleetRules.Required(request.WorkspaceName, "Workspace name", 120);
            writer.Record(settings, "settings", "updated", settings.WorkspaceName);
            return FleetProjection.Settings(settings);
        }, ct);
    }
}
