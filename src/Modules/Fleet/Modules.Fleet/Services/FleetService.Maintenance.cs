using System.Text.Json;
using GhaylFleet.Modules.Fleet.Contracts;
using GhaylFleet.Modules.Fleet.Domain;
using GhaylFleet.Modules.Fleet.Localization;
using Microsoft.EntityFrameworkCore;

namespace GhaylFleet.Modules.Fleet.Services;

public sealed partial class FleetService
{
    public async Task<FleetPage<FleetWorkOrderDto>> ListWorkOrdersAsync(FleetListQuery query, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(query);
        await access.RequireAsync(FleetPermissions.View, ct).ConfigureAwait(false);
        var rows = await access.VehicleRecordsAsync(db.WorkOrders, LookupPermission(query), ct).ConfigureAwait(false);
        string search = Search(query);
        if (search.Length > 0) rows = rows.Where(x => EF.Functions.ILike(x.Title, search, "\\") || EF.Functions.ILike(x.Reference, search, "\\"));
        if (query.VehicleId is { } vehicleId) rows = rows.Where(x => x.VehicleId == vehicleId);
        if (query.Status == "active") rows = rows.Where(x => x.Status == "open" || x.Status == "in-progress");
        else if (!string.IsNullOrWhiteSpace(query.Status)) rows = rows.Where(x => x.Status == query.Status);
        return await PageAsync(rows, query, FleetProjection.WorkOrder, ct).ConfigureAwait(false);
    }

    public Task<FleetWorkOrderDto> CreateWorkOrderAsync(CreateFleetWorkOrderRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        string title = FleetRules.Required(request.Title, "Work order title", 200);
        string priority = FleetRules.Choice(request.Priority, "priority", "low", "normal", "high", "critical");
        FleetRules.NonNegative(request.EstimatedCost, "Estimated cost");
        string? vendor = FleetRules.Optional(request.VendorName, 200);
        string? notes = FleetRules.Optional(request.Notes);
        return writer.WriteAsync(async () =>
        {
            var vehicle = await VehicleAsync(request.VehicleId, FleetPermissions.Maintain, ct).ConfigureAwait(false);
            if (vehicle.TechnicalStatus == "retired") throw FleetRules.Conflict("A retired vehicle cannot receive a new work order.");
            var order = await NewWorkOrderAsync(vehicle, title, priority, request.BlocksOperation, ct).ConfigureAwait(false);
            order.DueDate = request.DueDate; order.VendorName = vendor; order.EstimatedCost = request.EstimatedCost; order.Notes = notes;
            writer.Record(order, "work-order", "created", order.Reference);
            return FleetProjection.WorkOrder(order);
        }, ct);
    }

    private async Task<FleetWorkOrder> NewWorkOrderAsync(FleetVehicle vehicle, string title, string priority, bool blocksOperation, CancellationToken ct)
    {
        int sequence = await db.WorkOrders.CountAsync(ct).ConfigureAwait(false) + 1;
        var order = writer.New(new FleetWorkOrder
        {
            UnitId = vehicle.UnitId, VehicleId = vehicle.Id, Reference = $"WO-{sequence:D6}",
            Title = title, Priority = priority, BlocksOperation = blocksOperation
        });
        db.WorkOrders.Add(order);
        if (blocksOperation)
        {
            if (vehicle.TechnicalStatus == "ready") vehicle.TechnicalStatus = "maintenance";
            writer.Changed(vehicle);
        }
        return order;
    }

    public Task<FleetWorkOrderDto> StartWorkOrderAsync(Guid id, FleetDecisionRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        return writer.WriteAsync(async () =>
        {
            var order = await WorkOrderAsync(id, FleetPermissions.Maintain, ct).ConfigureAwait(false);
            FleetRules.Revision(order.Revision, request.Revision);
            FleetRules.State(order.Status, "open");
            if (await db.Trips.AnyAsync(x => x.VehicleId == order.VehicleId && x.Status == "in-progress", ct).ConfigureAwait(false))
                throw FleetRules.Conflict("Finish the in-progress trip before starting workshop service.");
            order.Status = "in-progress";
            writer.Changed(order);
            writer.Record(order, "work-order", "started", order.Reference);
            return FleetProjection.WorkOrder(order);
        }, ct);
    }

    public Task<FleetWorkOrderDto> CompleteWorkOrderAsync(Guid id, CompleteFleetWorkOrderRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        FleetRules.NonNegative(request.ActualCost, "Actual cost");
        string? notes = FleetRules.Optional(request.Notes);
        return writer.WriteAsync(async () =>
        {
            var order = await WorkOrderAsync(id, FleetPermissions.Maintain, ct).ConfigureAwait(false);
            FleetRules.Revision(order.Revision, request.Revision);
            FleetRules.State(order.Status, "open", "in-progress");
            if (order.BlocksOperation && !request.SafetyCheckPassed) throw FleetRules.Invalid("A safety check is required to close blocking maintenance.");
            if (await db.Trips.AnyAsync(x => x.VehicleId == order.VehicleId && x.Status == "in-progress", ct).ConfigureAwait(false))
                throw FleetRules.Conflict("Finish the in-progress trip before completing workshop service.");
            var vehicle = await VehicleAsync(order.VehicleId, FleetPermissions.Maintain, ct).ConfigureAwait(false);
            FleetRules.Odometer(vehicle.OdometerKm, request.OdometerKm);
            vehicle.OdometerKm = request.OdometerKm;
            order.Status = "completed"; order.ActualCost = request.ActualCost; order.CompletedOnUtc = Now;
            if (notes is not null) order.Notes = notes;
            if (order.BlocksOperation && request.SafetyCheckPassed && vehicle.TechnicalStatus != "retired" &&
                !await HasSafetyBlockAsync(vehicle.Id, order.Id, ct).ConfigureAwait(false)) vehicle.TechnicalStatus = "ready";
            await AdvanceAutomationAfterCompletionAsync(order, vehicle, request.EngineHours, ct).ConfigureAwait(false);
            writer.Changed(vehicle); writer.Changed(order);
            writer.Record(order, "work-order", "completed", order.Reference);
            return FleetProjection.WorkOrder(order);
        }, ct);
    }

    public Task<FleetWorkOrderDto> CancelWorkOrderAsync(Guid id, FleetDecisionRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        string reason = FleetRules.Required(request.Reason, "Cancellation reason", 2000);
        return writer.WriteAsync(async () =>
        {
            var order = await WorkOrderAsync(id, FleetPermissions.Maintain, ct).ConfigureAwait(false);
            FleetRules.Revision(order.Revision, request.Revision);
            FleetRules.State(order.Status, "open", "in-progress");
            if (await db.Inspections.AnyAsync(x => x.WorkOrderId == id && x.Result == "fail" && x.BlocksOperation, ct).ConfigureAwait(false))
                throw FleetRules.Conflict("Repair and safety-check inspection defects before closing their work order.");
            if (await db.StockMovements.AnyAsync(x => x.WorkOrderId == id && x.Type == "issue", ct).ConfigureAwait(false))
                throw FleetRules.Conflict("A work order with issued parts must be completed to preserve its cost history.");
            order.Status = "cancelled"; order.Notes = reason;
            writer.Changed(order);
            writer.Record(order, "work-order", "cancelled", order.Reference);
            return FleetProjection.WorkOrder(order);
        }, ct);
    }

    private async Task<bool> HasSafetyBlockAsync(Guid vehicleId, Guid? completedOrderId, CancellationToken ct)
    {
        if (await db.WorkOrders.AnyAsync(x => x.VehicleId == vehicleId && x.Id != completedOrderId && x.BlocksOperation &&
            (x.Status == "open" || x.Status == "in-progress"), ct).ConfigureAwait(false)) return true;
        return await db.Inspections.AnyAsync(x => x.VehicleId == vehicleId && x.Result == "fail" && x.BlocksOperation &&
            (x.WorkOrderId == null || (x.WorkOrderId != completedOrderId &&
                !db.WorkOrders.Any(w => w.Id == x.WorkOrderId && w.Status == "completed"))), ct).ConfigureAwait(false);
    }

    public async Task<FleetPage<FleetInspectionDto>> ListInspectionsAsync(FleetListQuery query, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(query);
        var rows = await access.VehicleRecordsAsync(db.Inspections, FleetPermissions.View, ct).ConfigureAwait(false);
        if (query.VehicleId is { } vehicleId) rows = rows.Where(x => x.VehicleId == vehicleId);
        if (!string.IsNullOrWhiteSpace(query.Status)) rows = rows.Where(x => x.Result == query.Status);
        return await PageAsync(rows, query, FleetProjection.Inspection, ct).ConfigureAwait(false);
    }

    public Task<FleetInspectionDto> CreateInspectionAsync(CreateFleetInspectionRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var input = PrepareInspection(request);
        return writer.WriteAsync(async () =>
        {
            var vehicle = await VehicleAsync(request.VehicleId, FleetPermissions.Maintain, ct).ConfigureAwait(false);
            return FleetProjection.Inspection(await RecordInspectionAsync(vehicle, input, ct).ConfigureAwait(false));
        }, ct);
    }

    private static PreparedInspection PrepareInspection(CreateFleetInspectionRequest request)
    {
        bool failed = FleetRules.InspectionFailed(request.Items);
        bool blocks = failed && request.BlocksOperation;
        if (blocks && !request.CreateWorkOrder) throw FleetRules.Invalid("A blocking inspection defect requires a work order so its repair can be verified.");
        var items = request.Items.Select(x => new FleetInspectionItem(x.Label.Trim(),
            FleetRules.Choice(x.Result, "inspection result", "pass", "fail", "not-applicable"), FleetRules.Optional(x.Notes))).ToArray();
        return new(request.OdometerKm, items, FleetRules.Optional(request.Notes), failed, blocks, failed && request.CreateWorkOrder);
    }

    private async Task<FleetInspection> RecordInspectionAsync(FleetVehicle vehicle, PreparedInspection input, CancellationToken ct)
    {
        if (vehicle.TechnicalStatus == "retired") throw FleetRules.Conflict("A retired vehicle cannot be inspected for active operation.");
        FleetRules.Odometer(vehicle.OdometerKm, input.OdometerKm);
        var inspection = writer.New(new FleetInspection
        {
            VehicleId = vehicle.Id, UnitId = vehicle.UnitId, InspectedOnUtc = Now,
            OdometerKm = input.OdometerKm, Result = input.Failed ? "fail" : "pass", BlocksOperation = input.Blocks,
            Notes = input.Notes, ItemsJson = JsonSerializer.Serialize(input.Items)
        });
        if (input.CreateWorkOrder)
        {
            var order = await NewWorkOrderAsync(vehicle, FleetMessages.Format("Fleet.InspectionWorkOrderTitle", vehicle.Code),
                input.Blocks ? "critical" : "normal", input.Blocks, ct).ConfigureAwait(false);
            order.Notes = string.Join("\n", input.Items.Where(x => x.Result == "fail").Select(x => $"{x.Label}: {x.Notes}"));
            inspection.WorkOrderId = order.Id;
            writer.Record(order, "work-order", "created", order.Reference);
        }
        if (input.Blocks) vehicle.TechnicalStatus = "out-of-service";
        vehicle.OdometerKm = input.OdometerKm;
        writer.Changed(vehicle);
        db.Inspections.Add(inspection);
        writer.Record(inspection, "inspection", "recorded", vehicle.Code);
        return inspection;
    }

    private sealed record PreparedInspection(decimal OdometerKm, IReadOnlyList<FleetInspectionItem> Items,
        string? Notes, bool Failed, bool Blocks, bool CreateWorkOrder);

    public async Task<FleetPage<FleetServicePlanDto>> ListServicePlansAsync(FleetListQuery query, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(query);
        var rows = await access.VehicleRecordsAsync(db.ServicePlans, FleetPermissions.View, ct).ConfigureAwait(false);
        if (query.AlertId is { } alertId) rows = rows.Where(x => x.Id == alertId);
        string search = Search(query);
        if (search.Length > 0) rows = rows.Where(x => EF.Functions.ILike(x.Name, search, "\\"));
        if (query.VehicleId is { } vehicleId) rows = rows.Where(x => x.VehicleId == vehicleId);
        if (query.Status == "completed") rows = rows.Where(x => x.Completed);
        if (query.Status == "open") rows = rows.Where(x => !x.Completed);
        return await PageAsync(rows, query, FleetProjection.ServicePlan, ct).ConfigureAwait(false);
    }

    public Task<FleetServicePlanDto> CreateServicePlanAsync(CreateFleetServicePlanRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        string name = FleetRules.Required(request.Name, "Service plan name", 200);
        if (request.DueDate is null && request.DueOdometerKm is null && request.DueEngineHours is null)
            throw FleetRules.Invalid("Set a date, odometer, or engine-hour threshold for this service.");
        if (request.DueOdometerKm is { } km) FleetRules.NonNegative(km, "Odometer threshold", 100000000);
        if (request.DueEngineHours is { } hours) FleetRules.NonNegative(hours, "Engine-hour threshold", 10000000);
        return writer.WriteAsync(async () =>
        {
            var vehicle = await VehicleAsync(request.VehicleId, FleetPermissions.Maintain, ct).ConfigureAwait(false);
            if (vehicle.TechnicalStatus == "retired") throw FleetRules.Conflict("A retired vehicle cannot receive a new service plan.");
            var plan = writer.New(new FleetServicePlan
            {
                VehicleId = vehicle.Id, UnitId = vehicle.UnitId, Name = name, DueDate = request.DueDate,
                DueOdometerKm = request.DueOdometerKm, DueEngineHours = request.DueEngineHours
            });
            db.ServicePlans.Add(plan);
            writer.Record(plan, "service-plan", "created", plan.Name);
            return FleetProjection.ServicePlan(plan);
        }, ct);
    }

    public Task<FleetServicePlanDto> CompleteServicePlanAsync(Guid id, FleetDecisionRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        return writer.WriteAsync(async () =>
        {
            var rows = await access.VehicleRecordsAsync(db.ServicePlans, FleetPermissions.Maintain, ct).ConfigureAwait(false);
            var plan = await rows.SingleOrDefaultAsync(x => x.Id == id, ct).ConfigureAwait(false) ?? throw FleetRules.Missing();
            FleetRules.Revision(plan.Revision, request.Revision);
            if (plan.Completed) throw FleetRules.Conflict("This service reminder was already completed.");
            plan.Completed = true;
            writer.Changed(plan);
            writer.Record(plan, "service-plan", "completed", plan.Name);
            return FleetProjection.ServicePlan(plan);
        }, ct);
    }
}
