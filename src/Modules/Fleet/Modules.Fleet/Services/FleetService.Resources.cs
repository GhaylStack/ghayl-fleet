using GhaylFleet.Modules.Fleet.Contracts;
using GhaylFleet.Modules.Fleet.Domain;
using Microsoft.EntityFrameworkCore;

namespace GhaylFleet.Modules.Fleet.Services;

public sealed partial class FleetService
{
    public async Task<FleetPage<FleetFuelEntryDto>> ListFuelEntriesAsync(FleetListQuery query, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(query);
        var rows = await access.VehicleRecordsAsync(db.FuelEntries, FleetPermissions.View, ct).ConfigureAwait(false);
        if (query.VehicleId is { } vehicleId) rows = rows.Where(x => x.VehicleId == vehicleId);
        return await PageAsync(rows, query, FleetProjection.FuelEntry, ct).ConfigureAwait(false);
    }

    public Task<FleetFuelEntryDto> CreateFuelEntryAsync(CreateFleetFuelEntryRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        FleetRules.NonNegative(request.OdometerKm, "Odometer", 100000000);
        FleetRules.Positive(request.Litres, "Fuel litres", 100000);
        FleetRules.NonNegative(request.TotalCost, "Total cost");
        string fuelType = FleetRules.Choice(request.FuelType, "liquid fuel type", "petrol", "diesel", "hybrid", "other");
        string? station = FleetRules.Optional(request.Station, 200);
        string? notes = FleetRules.Optional(request.Notes);
        DateTimeOffset filledOnUtc = request.FilledOnUtc.ToUniversalTime();
        return writer.WriteAsync(async () =>
        {
            var vehicle = await VehicleAsync(request.VehicleId, FleetPermissions.Dispatch, ct).ConfigureAwait(false);
            if (vehicle.TechnicalStatus == "retired") throw FleetRules.Conflict("A retired vehicle cannot receive new fuel entries.");
            if (vehicle.FuelType == "electric") throw FleetRules.Invalid("Liquid-fuel entries do not apply to electric vehicles.");
            if (request.FilledOnUtc > Now.AddMinutes(5) || request.FilledOnUtc.Year < 1900)
                throw FleetRules.Invalid("Fuel date must be a valid past or present date.");
            if (vehicle.FuelType is "petrol" or "diesel" && fuelType != vehicle.FuelType)
                throw FleetRules.Invalid("Fuel type must match the vehicle.");
            if (await db.FuelEntries.AnyAsync(x => x.VehicleId == vehicle.Id &&
                ((x.FilledOnUtc <= filledOnUtc && x.OdometerKm > request.OdometerKm) ||
                 (x.FilledOnUtc >= filledOnUtc && x.OdometerKm < request.OdometerKm)), ct).ConfigureAwait(false))
                throw FleetRules.Conflict("The odometer conflicts with adjacent fuel readings.");
            if (await db.FuelEntries.AnyAsync(x => x.VehicleId == vehicle.Id && x.FilledOnUtc == filledOnUtc &&
                x.OdometerKm == request.OdometerKm && x.Litres == request.Litres && x.TotalCost == request.TotalCost, ct).ConfigureAwait(false))
                throw FleetRules.Conflict("This fuel entry appears to have been recorded already.");
            var entry = writer.New(new FleetFuelEntry
            {
                VehicleId = vehicle.Id, UnitId = vehicle.UnitId, FilledOnUtc = filledOnUtc,
                OdometerKm = request.OdometerKm, Litres = request.Litres, TotalCost = request.TotalCost,
                FuelType = fuelType, Station = station, FullTank = request.FullTank, Notes = notes
            });
            db.FuelEntries.Add(entry);
            if (request.OdometerKm > vehicle.OdometerKm)
            {
                vehicle.OdometerKm = request.OdometerKm;
                writer.Changed(vehicle);
            }
            writer.Record(entry, "fuel-entry", "recorded", vehicle.Code);
            return FleetProjection.FuelEntry(entry);
        }, ct);
    }

    public async Task<FleetPage<FleetPartDto>> ListPartsAsync(FleetListQuery query, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(query);
        await access.RequireAsync(FleetPermissions.View, ct).ConfigureAwait(false);
        var rows = await access.ScopeAsync(db.Parts, LookupPermission(query), ct).ConfigureAwait(false);
        if (query.AlertId is { } alertId) rows = rows.Where(x => x.Id == alertId);
        string search = Search(query);
        if (search.Length > 0) rows = rows.Where(x => EF.Functions.ILike(x.Sku, search, "\\") || EF.Functions.ILike(x.Name, search, "\\"));
        if (query.Status == "low-stock") rows = rows.Where(x => x.Quantity <= x.ReorderPoint);
        return await PageAsync(rows, query, FleetProjection.Part, ct).ConfigureAwait(false);
    }

    public Task<FleetPartDto> CreatePartAsync(SaveFleetPartRequest request, CancellationToken ct) => SavePartAsync(null, request, ct);
    public Task<FleetPartDto> UpdatePartAsync(Guid id, SaveFleetPartRequest request, CancellationToken ct) => SavePartAsync(id, request, ct);

    private Task<FleetPartDto> SavePartAsync(Guid? id, SaveFleetPartRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        string sku = FleetRules.Required(request.Sku, "Part SKU", 100).ToUpperInvariant();
        string name = FleetRules.Required(request.Name, "Part name", 200);
        string unit = FleetRules.Required(request.Unit, "Stock unit", 30);
        string? location = FleetRules.Optional(request.Location, 200);
        FleetRules.NonNegative(request.ReorderPoint, "Reorder point");
        FleetRules.NonNegative(request.UnitCost, "Unit cost");
        return writer.WriteAsync(async () =>
        {
            await access.UnitAsync(request.UnitId, FleetPermissions.Maintain, ct).ConfigureAwait(false);
            if (await db.Parts.AnyAsync(x => x.Id != id && x.Sku == sku, ct).ConfigureAwait(false))
                throw FleetRules.Conflict("The part SKU already exists in this workspace.");
            FleetPart part;
            if (id.HasValue)
            {
                part = await PartAsync(id.Value, FleetPermissions.Maintain, ct).ConfigureAwait(false);
                FleetRules.Revision(part.Revision, request.Revision);
                if (part.Unit != unit && await db.StockMovements.AnyAsync(x => x.PartId == id, ct).ConfigureAwait(false))
                    throw FleetRules.Conflict("The stock unit cannot change after movements are recorded.");
                if (part.UnitId != request.UnitId && (part.Quantity != 0 || await db.StockMovements.AnyAsync(x => x.PartId == id, ct).ConfigureAwait(false)))
                    throw FleetRules.Conflict("Create a new stock record for another organizational unit to preserve movement access and history.");
                writer.Changed(part);
            }
            else
            {
                part = writer.New(new FleetPart());
                db.Parts.Add(part);
            }
            part.Sku = sku; part.Name = name; part.Unit = unit; part.ReorderPoint = request.ReorderPoint;
            part.UnitCost = request.UnitCost; part.Location = location; part.UnitId = request.UnitId;
            writer.Record(part, "part", id.HasValue ? "updated" : "created", part.Sku);
            return FleetProjection.Part(part);
        }, ct);
    }

    private async Task<FleetPart> PartAsync(Guid id, string permission, CancellationToken ct) =>
        await (await access.ScopeAsync(db.Parts, permission, ct).ConfigureAwait(false)).SingleOrDefaultAsync(x => x.Id == id, ct).ConfigureAwait(false)
        ?? throw FleetRules.Missing();

    public async Task<FleetPage<FleetStockMovementDto>> ListStockMovementsAsync(Guid partId, FleetListQuery query, CancellationToken ct)
    {
        _ = await PartAsync(partId, FleetPermissions.View, ct).ConfigureAwait(false);
        return await PageAsync(db.StockMovements.Where(x => x.PartId == partId), query, FleetProjection.Movement, ct).ConfigureAwait(false);
    }

    public Task<FleetPartDto> CreateStockMovementAsync(Guid partId, CreateFleetStockMovementRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        string type = FleetRules.Choice(request.Type, "stock movement", "receipt", "issue", "return", "adjustment");
        string reason = FleetRules.Required(request.Reason, "Movement reason", 1000);
        if (request.UnitCost is { } cost) FleetRules.NonNegative(cost, "Unit cost");
        return writer.WriteAsync(async () =>
        {
            var part = await PartAsync(partId, FleetPermissions.Maintain, ct).ConfigureAwait(false);
            if (request.WorkOrderId is { } orderId)
            {
                var order = await WorkOrderAsync(orderId, FleetPermissions.Maintain, ct).ConfigureAwait(false);
                FleetRules.State(order.Status, "open", "in-progress");
                if (type is not ("issue" or "return")) throw FleetRules.Invalid("Only issue or return movements can be linked to a work order.");
                if (type == "return")
                {
                    decimal issued = await db.StockMovements.Where(x => x.PartId == partId && x.WorkOrderId == orderId && x.Type == "issue")
                        .SumAsync(x => x.Quantity, ct).ConfigureAwait(false);
                    decimal returned = await db.StockMovements.Where(x => x.PartId == partId && x.WorkOrderId == orderId && x.Type == "return")
                        .SumAsync(x => x.Quantity, ct).ConfigureAwait(false);
                    if (request.Quantity > issued - returned) throw FleetRules.Conflict("Cannot return more parts than this work order received.");
                }
            }
            decimal next = FleetRules.StockBalance(part.Quantity, type, request.Quantity);
            decimal unitCost = request.UnitCost ?? part.UnitCost;
            var movement = writer.New(new FleetStockMovement
            {
                PartId = part.Id, UnitId = part.UnitId, Type = type, Quantity = request.Quantity,
                UnitCost = unitCost, WorkOrderId = request.WorkOrderId, Reason = reason
            });
            db.StockMovements.Add(movement);
            if (type == "receipt" && next > 0)
                part.UnitCost = decimal.Round((part.Quantity * part.UnitCost + request.Quantity * unitCost) / next, 3, MidpointRounding.AwayFromZero);
            part.Quantity = next;
            writer.Changed(part);
            writer.Record(part, "part", "stock-movement", part.Sku);
            return FleetProjection.Part(part);
        }, ct);
    }
}
