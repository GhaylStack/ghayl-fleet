using System.Text;
using GhaylFleet.Modules.Fleet.Contracts;
using GhaylFleet.Modules.Fleet.Domain;
using Microsoft.EntityFrameworkCore;

namespace GhaylFleet.Modules.Fleet.Services;

public sealed partial class FleetService
{
    public async Task<FleetPage<FleetTireDto>> ListTiresAsync(FleetListQuery query, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(query);
        var tires = await access.ScopeAsync(db.Set<FleetTire>(), FleetPermissions.View, ct).ConfigureAwait(false);
        var vehicles = await access.ScopeAsync(db.Vehicles, FleetPermissions.View, ct).ConfigureAwait(false);
        if (query.VehicleId is { } vehicleId)
        {
            if (!await vehicles.AnyAsync(x => x.Id == vehicleId, ct).ConfigureAwait(false)) throw FleetRules.Missing();
            tires = tires.Where(x => x.ActiveVehicleId == vehicleId);
        }
        else
        {
            var vehicleIds = vehicles.Select(x => x.Id);
            tires = tires.Where(x => x.ActiveVehicleId == null || vehicleIds.Contains(x.ActiveVehicleId.Value));
        }
        if (!string.IsNullOrWhiteSpace(query.Status))
        {
            string status = FleetRules.Choice(query.Status, "tire status", "mounted", "unmounted");
            tires = status == "mounted" ? tires.Where(x => x.ActiveVehicleId != null) : tires.Where(x => x.ActiveVehicleId == null);
        }
        string search = Search(query);
        if (search.Length > 0) tires = tires.Where(x => EF.Functions.ILike(x.SerialNumber, search, "\\"));
        return await PageAsync(tires, query, TireDto, ct).ConfigureAwait(false);
    }

    public async Task<FleetPage<FleetTireEventDto>> ListTireHistoryAsync(Guid id, FleetListQuery query, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(query);
        if (query.Page is < 1 or > 1000000 || query.PageSize is < 1 or > 200)
            throw FleetRules.Invalid("Page must be positive and pageSize must be between 1 and 200.");
        var tires = await access.ScopeAsync(db.Set<FleetTire>(), FleetPermissions.View, ct).ConfigureAwait(false);
        if (!await tires.AnyAsync(x => x.Id == id, ct).ConfigureAwait(false)) throw FleetRules.Missing();
        var vehicles = await access.ScopeAsync(db.Vehicles, FleetPermissions.View, ct).ConfigureAwait(false);
        var vehicleIds = vehicles.Select(x => x.Id);
        var history = db.Set<FleetTireEvent>().AsNoTracking().Where(x => x.TireId == id && vehicleIds.Contains(x.VehicleId));
        int count = await history.CountAsync(ct).ConfigureAwait(false);
        var page = await history.OrderByDescending(x => x.TireRevision)
            .Skip((query.Page - 1) * query.PageSize).Take(query.PageSize).ToListAsync(ct).ConfigureAwait(false);
        return new(page.Select(TireEventDto).ToArray(), count, query.Page, query.PageSize);
    }

    public Task<FleetTireDto> RegisterTireAsync(RegisterFleetTireRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        string serial = FleetRules.Required(request.SerialNumber, "tire serial number", 100);
        string serialKey = FleetRules.Required(serial.Normalize(NormalizationForm.FormC).ToUpperInvariant(), "tire serial number", 100);
        string? externalReference = FleetRules.Optional(request.ExternalReference, 200);
        if (request.StockIssueId == Guid.Empty || (request.StockIssueId is null) == (externalReference is null))
            throw FleetRules.Invalid("Choose one tire source, either a stock issue or an external reference.");

        return writer.WriteAsync(async () =>
        {
            await access.UnitAsync(request.UnitId, FleetPermissions.Maintain, ct).ConfigureAwait(false);
            var existing = await db.Set<FleetTire>().AsNoTracking().SingleOrDefaultAsync(x => x.SerialKey == serialKey, ct).ConfigureAwait(false);
            if (existing is not null)
            {
                await access.UnitAsync(existing.UnitId, FleetPermissions.Maintain, ct).ConfigureAwait(false);
                throw FleetRules.Conflict("This tire serial number is already registered.");
            }
            if (request.StockIssueId is { } issueId)
            {
                var stock = await access.ScopeAsync(db.StockMovements, FleetPermissions.Maintain, ct).ConfigureAwait(false);
                var issue = await stock.AsNoTracking().SingleOrDefaultAsync(x => x.Id == issueId, ct).ConfigureAwait(false);
                if (issue is null || issue.UnitId != request.UnitId) throw FleetRules.Missing();
                if (issue.Type != "issue" || issue.Quantity != 1m)
                    throw FleetRules.Invalid("A stock-sourced tire requires an issue of exactly one unit.");
                if (await db.Set<FleetTire>().AnyAsync(x => x.StockIssueId == issueId, ct).ConfigureAwait(false))
                    throw FleetRules.Conflict("This stock issue is already linked to a tire.");
            }
            var tire = writer.New(new FleetTire
            {
                UnitId = request.UnitId, SerialNumber = serial, SerialKey = serialKey,
                StockIssueId = request.StockIssueId, ExternalReference = externalReference,
            });
            db.Set<FleetTire>().Add(tire);
            writer.Record(tire, "tire", "registered", tire.Id.ToString());
            return TireDto(tire);
        }, ct);
    }

    public Task<IReadOnlyList<FleetTireEventDto>> ChangeVehicleTiresAsync(Guid id, ChangeFleetTiresRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (id == Guid.Empty || request.WorkOrderId == Guid.Empty) throw FleetRules.Invalid("A valid tire vehicle or work order is required.");
        var changes = ValidateTireChanges(request.Changes);
        var tireIds = changes.Select(x => x.TireId).ToArray();
        var positions = changes.Select(x => x.Position).OfType<string>().ToArray();
        return writer.WriteAsync<IReadOnlyList<FleetTireEventDto>>(async () =>
        {
            var vehicles = await access.ScopeAsync(db.Vehicles, FleetPermissions.Maintain, ct).ConfigureAwait(false);
            var vehicle = await vehicles.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct).ConfigureAwait(false)
                ?? throw FleetRules.Missing();
            await access.UnitAsync(vehicle.UnitId, FleetPermissions.Maintain, ct).ConfigureAwait(false);
            var scopedTires = await access.ScopeAsync(db.Set<FleetTire>(), FleetPermissions.Maintain, ct).ConfigureAwait(false);
            var tires = await scopedTires.Where(x => tireIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, ct).ConfigureAwait(false);
            if (tires.Count != changes.Length) throw FleetRules.Missing();
            foreach (Guid? owner in tires.Values.Select(tire => tire.UnitId).Distinct())
                if (owner != vehicle.UnitId) await access.UnitAsync(owner, FleetPermissions.Maintain, ct).ConfigureAwait(false);
            await ValidateTireWorkOrderAsync(vehicle, request.WorkOrderId, ct).ConfigureAwait(false);
            ValidateTireFitment(vehicle, tires, changes);
            await ReserveTirePositionsAsync(id, tireIds, positions, tires.Values, ct).ConfigureAwait(false);

            var events = new List<FleetTireEventDto>(changes.Length);
            var batchId = Guid.NewGuid();
            foreach (var change in changes)
            {
                var tire = tires[change.TireId];
                string? previous = tire.ActivePosition;
                string action = change.Position is null ? "remove" : "rotate";
                if (previous is null) action = "install";
                tire.ActiveVehicleId = change.Position is null ? null : id;
                tire.ActivePosition = change.Position;
                writer.Changed(tire);
                var history = writer.New(new FleetTireEvent
                {
                    BatchId = batchId, TireId = tire.Id, VehicleId = id, UnitId = tire.UnitId, VehicleUnitId = vehicle.UnitId,
                    WorkOrderId = request.WorkOrderId, Action = action, PreviousPosition = previous,
                    NextPosition = change.Position, TireRevision = tire.Revision,
                });
                db.Set<FleetTireEvent>().Add(history);
                writer.Record(tire, "tire", action, tire.Id.ToString());
                events.Add(TireEventDto(history));
            }
            return events;
        }, ct);
    }

    private static FleetTirePositionChange[] ValidateTireChanges(IReadOnlyList<FleetTirePositionChange>? changes)
    {
        if (changes is null || changes.Count is < 1 or > 16)
            throw FleetRules.Invalid("A tire change requires between 1 and 16 positions.");
        var tireIds = new HashSet<Guid>();
        var positions = new HashSet<string>(StringComparer.Ordinal);
        var validated = new FleetTirePositionChange[changes.Count];
        for (int index = 0; index < changes.Count; index++)
        {
            var change = changes[index];
            if (change is null || change.TireId == Guid.Empty || change.Revision < 1 || !tireIds.Add(change.TireId))
                throw FleetRules.Invalid("Each tire change requires a unique tire and its revision.");
            string? position = change.Position is null ? null : FleetRules.Required(change.Position, "tire position", 32).ToUpperInvariant();
            if (position is not null && (!char.IsAsciiLetterOrDigit(position[0]) ||
                position.Any(character => !char.IsAsciiLetterOrDigit(character) && character != '-') || !positions.Add(position)))
                throw FleetRules.Invalid("Each target tire position must be a unique alphanumeric code.");
            validated[index] = change with { Position = position };
        }
        return validated;
    }

    private async Task ValidateTireWorkOrderAsync(FleetVehicle vehicle, Guid? workOrderId, CancellationToken ct)
    {
        if (workOrderId is not { } id) return;
        var scopedOrders = await access.ScopeAsync(db.WorkOrders, FleetPermissions.Maintain, ct).ConfigureAwait(false);
        var order = await scopedOrders.AsNoTracking().SingleOrDefaultAsync(
            x => x.Id == id && x.VehicleId == vehicle.Id && x.UnitId == vehicle.UnitId, ct).ConfigureAwait(false)
            ?? throw FleetRules.Missing();
        FleetRules.State(order.Status, "open", "in-progress");
    }

    private static void ValidateTireFitment(FleetVehicle vehicle, Dictionary<Guid, FleetTire> tires, FleetTirePositionChange[] changes)
    {
        foreach (var change in changes)
        {
            var tire = tires[change.TireId];
            if ((tire.ActiveVehicleId is { } current && current != vehicle.Id) ||
                (change.Position is not null && tire.UnitId != vehicle.UnitId)) throw FleetRules.Missing();
            FleetRules.Revision(tire.Revision, change.Revision);
            if (tire.ActivePosition == change.Position) throw FleetRules.Conflict("This tire is already in the requested position.");
            if (change.Position is not null && vehicle.TechnicalStatus == "retired")
                throw FleetRules.Conflict("A retired vehicle cannot receive a tire fitment.");
        }
    }

    private async Task ReserveTirePositionsAsync(Guid vehicleId, Guid[] tireIds, string[] positions,
        IEnumerable<FleetTire> changingTires, CancellationToken ct)
    {
        if (positions.Length == 0) return;
        var mounted = db.Set<FleetTire>().Where(x => x.ActiveVehicleId == vehicleId);
        var occupied = await mounted.Where(x => !tireIds.Contains(x.Id) && positions.Contains(x.ActivePosition!))
            .Select(x => x.UnitId).Distinct().ToArrayAsync(ct).ConfigureAwait(false);
        foreach (Guid? owner in occupied)
            await access.UnitAsync(owner, FleetPermissions.Maintain, ct).ConfigureAwait(false);
        if (occupied.Length > 0) throw FleetRules.Conflict("A target tire position is already occupied.");
        var moving = changingTires.Where(x => x.ActivePosition is { } position && positions.Contains(position)).ToArray();
        if (moving.Length == 0) return;

        // PostgreSQL checks the unique position index for each UPDATE. Vacate reused positions
        // inside the writer's transaction, then persist the final fitments and history together.
        var movingIds = moving.Select(x => x.Id).ToArray();
        int released = await mounted.Where(x => movingIds.Contains(x.Id)).ExecuteUpdateAsync(
            updates => updates.SetProperty(x => x.ActiveVehicleId, (Guid?)null).SetProperty(x => x.ActivePosition, (string?)null), ct)
            .ConfigureAwait(false);
        if (released != moving.Length) throw FleetRules.Conflict("This record changed. Refresh it before trying again.");
        foreach (var tire in moving)
        {
            // Keep current values for event attribution and synchronize EF's original values for SQL ordering.
            var entry = db.Entry(tire);
            entry.Property(x => x.ActiveVehicleId).OriginalValue = null;
            entry.Property(x => x.ActivePosition).OriginalValue = null;
        }
    }

    private static FleetTireDto TireDto(FleetTire tire) => new(tire.Id, tire.UnitId, tire.SerialNumber, tire.StockIssueId,
        tire.ExternalReference, tire.ActiveVehicleId, tire.ActivePosition, tire.Revision);

    private static FleetTireEventDto TireEventDto(FleetTireEvent history) => new(history.Id, history.BatchId, history.TireId,
        history.VehicleId, history.UnitId, history.VehicleUnitId, history.WorkOrderId, history.Action, history.PreviousPosition,
        history.NextPosition, history.TireRevision, history.CreatedOnUtc, history.CreatedBy);
}
