using GhaylFleet.Framework.Shared.Identity.Authorization;
using GhaylFleet.Modules.Fleet.Contracts;
using GhaylFleet.Modules.Fleet.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace GhaylFleet.Modules.Fleet;

internal static partial class FleetEndpoints
{
    internal static void MapFleetEndpoints(this RouteGroupBuilder group)
    {
        group.MapGet("/summary", (FleetService service, CancellationToken ct) => service.GetSummaryAsync(ct))
            .WithName("FleetSummary").RequirePermission(FleetPermissions.View);
        group.MapGet("/settings", (FleetService service, CancellationToken ct) => service.GetSettingsAsync(ct))
            .WithName("FleetSettings").RequirePermission(FleetPermissions.View);
        group.MapGet("/units", (string? permission, FleetService service, CancellationToken ct) => service.ListUnitsAsync(permission, ct))
            .WithName("FleetUnits").RequirePermission(FleetPermissions.View);
        group.MapPut("/settings", (SaveFleetSettingsRequest request, FleetService service, CancellationToken ct) => service.SaveSettingsAsync(request, ct))
            .WithName("SaveFleetSettings").RequirePermission(FleetPermissions.Settings);
        group.MapGet("/activity", ([AsParameters] FleetListQuery query, FleetService service, CancellationToken ct) => service.ListActivityAsync(query, ct))
            .WithName("FleetActivity").RequirePermission(FleetPermissions.View);
        group.MapGet("/reports", (DateOnly? from, DateOnly? to, FleetService service, CancellationToken ct) => service.GetReportAsync(from, to, ct))
            .WithName("FleetReport").RequirePermission(FleetPermissions.View);
        group.MapGet("/exports/vehicles.csv", async (string? search, string? technicalStatus, FleetService service, CancellationToken ct) =>
            Results.File(await service.ExportVehiclesAsync(search, technicalStatus, ct).ConfigureAwait(false), "text/csv; charset=utf-8", "fleet-vehicles.csv"))
            .WithName("ExportFleetVehicles").RequirePermission(FleetPermissions.View);
        MapVehicles(group);
        MapTrips(group);
        MapTripCalendarReads(group);
        MapMaintenance(group);
        MapInventory(group);
        MapAutomation(group);
        MapFinance(group);
        MapCharging(group);
        MapFuelCards(group);
        MapDevices(group);
        MapCostSources(group);
        MapMaintenanceTemplates(group);
        MapPurchasing(group);
        MapTires(group);
        MapOfflineInspections(group);
    }

    static partial void MapAutomation(RouteGroupBuilder group);
    static partial void MapFinance(RouteGroupBuilder group);

    private static void MapVehicles(RouteGroupBuilder group)
    {
        group.MapGet("/vehicles", ([AsParameters] FleetListQuery query, FleetService service, CancellationToken ct) => service.ListVehiclesAsync(query, ct))
            .WithName("ListFleetVehicles").RequirePermission(FleetPermissions.View);
        group.MapGet("/vehicles/{id:guid}", (Guid id, FleetService service, CancellationToken ct) => service.GetVehicleAsync(id, ct))
            .WithName("GetFleetVehicle").RequirePermission(FleetPermissions.View);
        group.MapPost("/vehicles", (SaveFleetVehicleRequest request, FleetService service, CancellationToken ct) => service.CreateVehicleAsync(request, ct))
            .WithName("CreateFleetVehicle").RequirePermission(FleetPermissions.Manage);
        group.MapPut("/vehicles/{id:guid}", (Guid id, SaveFleetVehicleRequest request, FleetService service, CancellationToken ct) => service.UpdateVehicleAsync(id, request, ct))
            .WithName("UpdateFleetVehicle").RequirePermission(FleetPermissions.Manage);
        group.MapPost("/vehicles/import", (ImportFleetVehiclesRequest request, FleetService service, CancellationToken ct) => service.ImportVehiclesAsync(request, ct))
            .WithName("ImportFleetVehicles").RequirePermission(FleetPermissions.Manage);
        group.MapGet("/drivers", ([AsParameters] FleetListQuery query, FleetService service, CancellationToken ct) => service.ListDriversAsync(query, ct))
            .WithName("ListFleetDrivers").RequirePermission(FleetPermissions.View);
        group.MapPost("/drivers", (SaveFleetDriverRequest request, FleetService service, CancellationToken ct) => service.CreateDriverAsync(request, ct))
            .WithName("CreateFleetDriver").RequirePermission(FleetPermissions.Manage);
        group.MapPut("/drivers/{id:guid}", (Guid id, SaveFleetDriverRequest request, FleetService service, CancellationToken ct) => service.UpdateDriverAsync(id, request, ct))
            .WithName("UpdateFleetDriver").RequirePermission(FleetPermissions.Manage);
        group.MapGet("/assignments", ([AsParameters] FleetListQuery query, FleetService service, CancellationToken ct) => service.ListAssignmentsAsync(query, ct))
            .WithName("ListFleetAssignments").RequirePermission(FleetPermissions.View);
        group.MapPost("/assignments", (CreateFleetAssignmentRequest request, FleetService service, CancellationToken ct) => service.CreateAssignmentAsync(request, ct))
            .WithName("CreateFleetAssignment").RequirePermission(FleetPermissions.Manage);
        group.MapPost("/assignments/{id:guid}/return", (Guid id, FleetDecisionRequest request, FleetService service, CancellationToken ct) => service.ReturnAssignmentAsync(id, request, ct))
            .WithName("ReturnFleetAssignment").RequirePermission(FleetPermissions.Manage);
        group.MapGet("/fuel-entries", ([AsParameters] FleetListQuery query, FleetService service, CancellationToken ct) => service.ListFuelEntriesAsync(query, ct))
            .WithName("ListFleetFuelEntries").RequirePermission(FleetPermissions.View);
        group.MapPost("/fuel-entries", (CreateFleetFuelEntryRequest request, FleetService service, CancellationToken ct) => service.CreateFuelEntryAsync(request, ct))
            .WithName("CreateFleetFuelEntry").RequirePermission(FleetPermissions.Dispatch);
    }

    private static void MapTrips(RouteGroupBuilder group)
    {
        group.MapGet("/trips", ([AsParameters] FleetListQuery query, FleetService service, CancellationToken ct) => service.ListTripsAsync(query, ct))
            .WithName("ListFleetTrips").RequirePermission(FleetPermissions.View);
        group.MapPost("/trips", (CreateFleetTripRequest request, FleetService service, CancellationToken ct) => service.CreateTripAsync(request, ct))
            .WithName("CreateFleetTrip").RequirePermission(FleetPermissions.Dispatch);
        group.MapPost("/trips/{id:guid}/approve", (Guid id, FleetDecisionRequest request, FleetService service, CancellationToken ct) => service.ApproveTripAsync(id, request, ct))
            .WithName("ApproveFleetTrip").RequirePermission(FleetPermissions.Approve);
        group.MapPost("/trips/{id:guid}/schedule", (Guid id, ScheduleFleetTripRequest request, FleetService service, CancellationToken ct) => service.ScheduleTripAsync(id, request, ct))
            .WithName("ScheduleFleetTrip").RequirePermission(FleetPermissions.Dispatch);
        group.MapPost("/trips/{id:guid}/start", (Guid id, StartFleetTripRequest request, FleetService service, CancellationToken ct) => service.StartTripAsync(id, request, ct))
            .WithName("StartFleetTrip").RequirePermission(FleetPermissions.Dispatch);
        group.MapPost("/trips/{id:guid}/complete", (Guid id, CompleteFleetTripRequest request, FleetService service, CancellationToken ct) => service.CompleteTripAsync(id, request, ct))
            .WithName("CompleteFleetTrip").RequirePermission(FleetPermissions.Dispatch);
        group.MapPost("/trips/{id:guid}/cancel", (Guid id, FleetDecisionRequest request, FleetService service, CancellationToken ct) => service.CancelTripAsync(id, request, ct))
            .WithName("CancelFleetTrip").RequirePermission(FleetPermissions.Dispatch);
    }

    private static void MapMaintenance(RouteGroupBuilder group)
    {
        group.MapGet("/work-orders", ([AsParameters] FleetListQuery query, FleetService service, CancellationToken ct) => service.ListWorkOrdersAsync(query, ct))
            .WithName("ListFleetWorkOrders").RequirePermission(FleetPermissions.View);
        group.MapPost("/work-orders", (CreateFleetWorkOrderRequest request, FleetService service, CancellationToken ct) => service.CreateWorkOrderAsync(request, ct))
            .WithName("CreateFleetWorkOrder").RequirePermission(FleetPermissions.Maintain);
        group.MapPost("/work-orders/{id:guid}/start", (Guid id, FleetDecisionRequest request, FleetService service, CancellationToken ct) => service.StartWorkOrderAsync(id, request, ct))
            .WithName("StartFleetWorkOrder").RequirePermission(FleetPermissions.Maintain);
        group.MapPost("/work-orders/{id:guid}/complete", (Guid id, CompleteFleetWorkOrderRequest request, FleetService service, CancellationToken ct) => service.CompleteWorkOrderAsync(id, request, ct))
            .WithName("CompleteFleetWorkOrder").RequirePermission(FleetPermissions.Maintain);
        group.MapPost("/work-orders/{id:guid}/cancel", (Guid id, FleetDecisionRequest request, FleetService service, CancellationToken ct) => service.CancelWorkOrderAsync(id, request, ct))
            .WithName("CancelFleetWorkOrder").RequirePermission(FleetPermissions.Maintain);
        group.MapGet("/inspections", ([AsParameters] FleetListQuery query, FleetService service, CancellationToken ct) => service.ListInspectionsAsync(query, ct))
            .WithName("ListFleetInspections").RequirePermission(FleetPermissions.View);
        group.MapPost("/inspections", (CreateFleetInspectionRequest request, FleetService service, CancellationToken ct) => service.CreateInspectionAsync(request, ct))
            .WithName("CreateFleetInspection").RequirePermission(FleetPermissions.Maintain);
        group.MapGet("/service-plans", ([AsParameters] FleetListQuery query, FleetService service, CancellationToken ct) => service.ListServicePlansAsync(query, ct))
            .WithName("ListFleetServicePlans").RequirePermission(FleetPermissions.View);
        group.MapPost("/service-plans", (CreateFleetServicePlanRequest request, FleetService service, CancellationToken ct) => service.CreateServicePlanAsync(request, ct))
            .WithName("CreateFleetServicePlan").RequirePermission(FleetPermissions.Maintain);
        group.MapPost("/service-plans/{id:guid}/complete", (Guid id, FleetDecisionRequest request, FleetService service, CancellationToken ct) => service.CompleteServicePlanAsync(id, request, ct))
            .WithName("CompleteFleetServicePlan").RequirePermission(FleetPermissions.Maintain);
    }

    private static void MapInventory(RouteGroupBuilder group)
    {
        group.MapGet("/parts", ([AsParameters] FleetListQuery query, FleetService service, CancellationToken ct) => service.ListPartsAsync(query, ct))
            .WithName("ListFleetParts").RequirePermission(FleetPermissions.View);
        group.MapPost("/parts", (SaveFleetPartRequest request, FleetService service, CancellationToken ct) => service.CreatePartAsync(request, ct))
            .WithName("CreateFleetPart").RequirePermission(FleetPermissions.Maintain);
        group.MapPut("/parts/{id:guid}", (Guid id, SaveFleetPartRequest request, FleetService service, CancellationToken ct) => service.UpdatePartAsync(id, request, ct))
            .WithName("UpdateFleetPart").RequirePermission(FleetPermissions.Maintain);
        group.MapGet("/parts/{id:guid}/movements", (Guid id, [AsParameters] FleetListQuery query, FleetService service, CancellationToken ct) => service.ListStockMovementsAsync(id, query, ct))
            .WithName("ListFleetStockMovements").RequirePermission(FleetPermissions.View);
        group.MapPost("/parts/{id:guid}/movements", (Guid id, CreateFleetStockMovementRequest request, FleetService service, CancellationToken ct) => service.CreateStockMovementAsync(id, request, ct))
            .WithName("CreateFleetStockMovement").RequirePermission(FleetPermissions.Maintain);
    }
}
