using GhaylFleet.Modules.Fleet.Contracts;
using GhaylFleet.Modules.Fleet.Domain;
using Microsoft.EntityFrameworkCore;

namespace GhaylFleet.Modules.Fleet.Services;

public sealed partial class FleetService
{
    // Charging locations and correction history follow the current owner. A
    // temporary assignment must never confer access to historical evidence.
    private async Task<IQueryable<FleetChargingEvent>> ChargingRowsAsync(string permission, CancellationToken ct)
    {
        var (global, units) = await access.CurrentOwnerScopesAsync(permission, ct).ConfigureAwait(false);
        return ChargingRows(global, units);
    }

    private IQueryable<FleetChargingEvent> ChargingRows(bool global, Guid[] units)
    {
        if (global) return db.ChargingEvents;

        // Current unit grants cover both sources. Workspace-wide authority
        // remains required for imported evidence of shared vehicles.
        return db.ChargingEvents.Where(entry => db.Vehicles.Any(vehicle => vehicle.Id == entry.VehicleId &&
            (vehicle.UnitId != null ? units.Contains(vehicle.UnitId.Value) : entry.Source != ChargingImportSource)));
    }

    public async Task<FleetPage<FleetChargingEventDto>> ListChargingEventsAsync(FleetListQuery query, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(query);
        var rows = await ChargingRowsAsync(FleetPermissions.View, ct).ConfigureAwait(false);
        if (query.VehicleId is { } vehicleId) rows = rows.Where(x => x.VehicleId == vehicleId);
        string pattern = Search(query);
        if (pattern.Length > 0)
            rows = rows.Where(x => x.Location != null && EF.Functions.ILike(x.Location, pattern, "\\"));
        return await PageAsync(rows, query, ChargingDto, ct).ConfigureAwait(false);
    }

    public async Task<FleetChargingEventDto> GetChargingEventAsync(Guid id, CancellationToken ct)
    {
        var rows = await ChargingRowsAsync(FleetPermissions.View, ct).ConfigureAwait(false);
        var entry = await rows.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct).ConfigureAwait(false)
            ?? throw FleetRules.Missing();
        return ChargingDto(entry);
    }

    public async Task<FleetPage<FleetChargingRevisionDto>> ListChargingRevisionsAsync(Guid id, FleetListQuery query, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(query);
        var rows = await ChargingRowsAsync(FleetPermissions.View, ct).ConfigureAwait(false);
        if (!await rows.AnyAsync(x => x.Id == id, ct).ConfigureAwait(false)) throw FleetRules.Missing();
        if (query.Page is < 1 or > 1000000 || query.PageSize is < 1 or > 200)
            throw FleetRules.Invalid("Page must be positive and pageSize must be between 1 and 200.");
        var history = db.ChargingRevisions.AsNoTracking().Where(x => x.EventId == id && rows.Any(e => e.Id == x.EventId));
        int count = await history.CountAsync(ct).ConfigureAwait(false);
        var items = await history.OrderByDescending(x => x.EventRevision)
            .Skip((query.Page - 1) * query.PageSize).Take(query.PageSize)
            .Select(x => new FleetChargingRevisionDto(x.EventId, x.EventRevision, x.StartedOnUtc, x.EndedOnUtc,
                x.StartOffsetMinutes, x.EndOffsetMinutes, x.EnergyKwh, x.TotalCost, x.Currency, x.Location,
                x.Reason, x.CreatedBy, x.CreatedOnUtc)).ToListAsync(ct).ConfigureAwait(false);
        return new(items, count, query.Page, query.PageSize);
    }

    public Task<FleetChargingEventDto> CreateChargingEventAsync(CreateFleetChargingRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        return writer.WriteAsync(async () =>
        {
            var owned = await access.ScopeAsync(db.Vehicles, FleetPermissions.Manage, ct).ConfigureAwait(false);
            var vehicle = await owned.AsNoTracking().SingleOrDefaultAsync(x => x.Id == request.VehicleId, ct).ConfigureAwait(false)
                ?? throw FleetRules.Missing();
            if (request.TransactionId == Guid.Empty)
                throw FleetRules.Invalid("A charging transaction identifier is required.");
            var values = await ChargingValuesAsync(request.StartedOnUtc, request.EndedOnUtc, request.EnergyKwh,
                request.TotalCost, request.Currency, request.Location, ct).ConfigureAwait(false);

            // Compare with the immutable original. A delayed retry after correction
            // must neither revert the correction nor add a second occurrence.
            var matching = db.ChargingEvents.AsNoTracking().Where(x => x.TransactionId == request.TransactionId);
            var existing = await matching.SingleOrDefaultAsync(x => x.VehicleId == vehicle.Id, ct).ConfigureAwait(false);
            if (existing is not null)
            {
                if (existing.Source == "manual")
                {
                    var original = await db.ChargingRevisions.AsNoTracking()
                        .SingleAsync(x => x.EventId == existing.Id && x.EventRevision == 1, ct).ConfigureAwait(false);
                    if (values == new ChargingValues(original.StartedOnUtc, original.EndedOnUtc, original.StartOffsetMinutes,
                        original.EndOffsetMinutes, original.EnergyKwh, original.TotalCost, original.Currency, original.Location))
                        return ChargingDto(existing);
                }
                throw FleetRules.Conflict("This charging transaction identifier is already in use.");
            }

            if (await matching.AnyAsync(ct).ConfigureAwait(false))
                throw FleetRules.Conflict("This charging transaction identifier is already in use.");
            if (vehicle.FuelType is not ("electric" or "hybrid"))
                throw FleetRules.Invalid("Only electric and hybrid vehicles can receive charging entries.");
            if (vehicle.TechnicalStatus == "retired")
                throw FleetRules.Conflict("A retired vehicle cannot receive new charging entries.");

            var entry = writer.New(new FleetChargingEvent { VehicleId = vehicle.Id, UnitId = vehicle.UnitId, TransactionId = request.TransactionId });
            db.ChargingEvents.Add(entry);
            return SaveChargingRevision(entry, values, null);
        }, ct);
    }

    public Task<FleetChargingEventDto> CorrectChargingEventAsync(Guid id, CorrectFleetChargingRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        return writer.WriteAsync(async () =>
        {
            var rows = await ChargingRowsAsync(FleetPermissions.Manage, ct).ConfigureAwait(false);
            var entry = await rows.SingleOrDefaultAsync(x => x.Id == id, ct).ConfigureAwait(false) ?? throw FleetRules.Missing();
            // A caller may reuse a context across writes. Refresh under the tenant
            // lock before deciding whether this is a stale or unchanged correction.
            await db.Entry(entry).ReloadAsync(ct).ConfigureAwait(false);
            FleetRules.Revision(entry.Revision, request.ExpectedRevision);
            string reason = FleetRules.Required(request.Reason, "Correction reason", 500);
            var values = await ChargingValuesAsync(request.StartedOnUtc, request.EndedOnUtc, request.EnergyKwh,
                request.TotalCost, request.Currency, request.Location, ct).ConfigureAwait(false);
            if (values == new ChargingValues(entry.StartedOnUtc, entry.EndedOnUtc, entry.StartOffsetMinutes,
                entry.EndOffsetMinutes, entry.EnergyKwh, entry.TotalCost, entry.Currency, entry.Location))
                return ChargingDto(entry);

            entry.UnitId = await db.Vehicles.Where(x => x.Id == entry.VehicleId).Select(x => x.UnitId)
                .SingleAsync(ct).ConfigureAwait(false);
            writer.Changed(entry);
            return SaveChargingRevision(entry, values, reason);
        }, ct);
    }

    private sealed record ChargingValues(DateTimeOffset Start, DateTimeOffset End, int StartOffset, int EndOffset,
        decimal Energy, decimal Cost, string Currency, string? Location);

    private async Task<ChargingValues> ChargingValuesAsync(DateTimeOffset start, DateTimeOffset end, decimal energy,
        decimal? cost, string currency, string? location, CancellationToken ct)
    {
        string workspaceCurrency = await ChargingCurrencyAsync(ct).ConfigureAwait(false);
        return ValidateChargingValues(start, end, energy, cost, currency, location, workspaceCurrency, Now);
    }

    private async Task<string> ChargingCurrencyAsync(CancellationToken ct)
    {
        var settings = await db.Settings.AsNoTracking().SingleOrDefaultAsync(ct).ConfigureAwait(false);
        return (settings ?? new FleetSettings()).Currency;
    }

    private static ChargingValues ValidateChargingValues(DateTimeOffset start, DateTimeOffset end, decimal energy,
        decimal? cost, string currency, string? location, string workspaceCurrency, DateTimeOffset now)
    {
        if (start.UtcDateTime.Year < 1900 || end.UtcDateTime.Year < 1900 || end > now)
            throw FleetRules.Invalid("Charging times must be valid past or present dates.");
        // Match PostgreSQL timestamp precision before validation and replay comparison.
        var startUtc = new DateTimeOffset(start.UtcTicks - start.UtcTicks % 10, TimeSpan.Zero);
        var endUtc = new DateTimeOffset(end.UtcTicks - end.UtcTicks % 10, TimeSpan.Zero);
        FleetRules.Period(startUtc, endUtc);
        FleetRules.Positive(energy, "Energy kWh");
        decimal total = cost ?? throw FleetRules.Invalid("Enter the total charging cost, including zero for free charging.");
        FleetRules.NonNegative(total, "Total cost");
        string normalized = FleetRules.Required(currency, "Currency", 3).ToUpperInvariant();
        if (normalized.Length != 3 || normalized.Any(c => c is < 'A' or > 'Z'))
            throw FleetRules.Invalid("Use a three-letter currency code.");
        if (normalized != workspaceCurrency)
            throw FleetRules.Invalid("Charging currency must match the workspace currency.");
        if (location?.Contains('\0', StringComparison.Ordinal) is true)
            throw FleetRules.Invalid("Charging location contains an unsupported character.");
        return new(startUtc, endUtc, (int)start.Offset.TotalMinutes, (int)end.Offset.TotalMinutes,
            energy, total, normalized, FleetRules.Optional(location, 200));
    }

    private FleetChargingEventDto SaveChargingRevision(FleetChargingEvent entry, ChargingValues values, string? reason)
    {
        entry.StartedOnUtc = values.Start;
        entry.EndedOnUtc = values.End;
        entry.StartOffsetMinutes = values.StartOffset;
        entry.EndOffsetMinutes = values.EndOffset;
        entry.EnergyKwh = values.Energy;
        entry.TotalCost = values.Cost;
        entry.Currency = values.Currency;
        entry.Location = values.Location;
        db.ChargingRevisions.Add(writer.New(new FleetChargingRevision
        {
            EventId = entry.Id, UnitId = entry.UnitId, EventRevision = entry.Revision,
            StartedOnUtc = values.Start, EndedOnUtc = values.End,
            StartOffsetMinutes = values.StartOffset, EndOffsetMinutes = values.EndOffset,
            EnergyKwh = values.Energy, TotalCost = values.Cost, Currency = values.Currency,
            Location = values.Location, Reason = reason
        }));
        string newAction = entry.Source == ChargingImportSource ? "imported" : "created";
        string action = reason is not null ? "corrected" : newAction;
        writer.Record(entry, "charging", action, string.Empty);
        return ChargingDto(entry);
    }

    private static FleetChargingEventDto ChargingDto(FleetChargingEvent entry) =>
        new(entry.Id, entry.VehicleId, entry.UnitId, entry.TransactionId, entry.StartedOnUtc, entry.EndedOnUtc,
            entry.StartOffsetMinutes, entry.EndOffsetMinutes, entry.EnergyKwh, entry.TotalCost,
            entry.Currency, entry.Location, entry.Source, entry.Revision);
}
