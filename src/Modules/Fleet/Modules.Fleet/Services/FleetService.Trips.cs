using GhaylFleet.Modules.Fleet.Contracts;
using GhaylFleet.Modules.Fleet.Domain;
using Microsoft.EntityFrameworkCore;

namespace GhaylFleet.Modules.Fleet.Services;

public sealed partial class FleetService
{
    public async Task<FleetPage<FleetTripDto>> ListTripsAsync(FleetListQuery query, CancellationToken ct)
    {
        var rows = await access.ScopeAsync(db.Trips, FleetPermissions.View, ct).ConfigureAwait(false);
        string search = Search(query);
        if (search.Length > 0) rows = rows.Where(x => x.Title.ToLower().Contains(search) || x.Reference.ToLower().Contains(search) ||
            x.Origin.ToLower().Contains(search) || x.Destination.ToLower().Contains(search));
        if (query.VehicleId is { } vehicleId) rows = rows.Where(x => x.VehicleId == vehicleId);
        if (!string.IsNullOrWhiteSpace(query.Status)) rows = rows.Where(x => x.Status == query.Status);
        return await PageAsync(rows, query, FleetProjection.Trip, ct).ConfigureAwait(false);
    }

    public Task<FleetTripDto> CreateTripAsync(CreateFleetTripRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        FleetRules.Period(request.StartUtc, request.EndUtc);
        string title = FleetRules.Required(request.Title, "Trip title", 200);
        string origin = FleetRules.Required(request.Origin, "Origin", 300);
        string destination = FleetRules.Required(request.Destination, "Destination", 300);
        string? notes = FleetRules.Optional(request.Notes);
        return writer.WriteAsync(async () =>
        {
            await access.UnitAsync(request.UnitId, FleetPermissions.Dispatch, ct).ConfigureAwait(false);
            if (request.EndUtc <= Now) throw FleetRules.Invalid("A new trip must end in the future.");
            var settings = await SettingsAsync(ct).ConfigureAwait(false);
            int sequence = await db.Trips.CountAsync(ct).ConfigureAwait(false) + 1;
            var trip = writer.New(new FleetTrip
            {
                Reference = $"TR-{sequence:D6}", Title = title, Origin = origin, Destination = destination,
                StartUtc = request.StartUtc.ToUniversalTime(), EndUtc = request.EndUtc.ToUniversalTime(),
                UnitId = request.UnitId, Notes = notes, RequesterId = access.Actor,
                Status = settings.RequireTripApproval ? "pending-approval" : "approved"
            });
            db.Trips.Add(trip);
            writer.Record(trip, "trip", "created", $"Trip {trip.Reference} created");
            return FleetProjection.Trip(trip);
        }, ct);
    }

    public Task<FleetTripDto> ApproveTripAsync(Guid id, FleetDecisionRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        return writer.WriteAsync(async () =>
        {
            var trip = await TripAsync(id, FleetPermissions.Approve, ct).ConfigureAwait(false);
            FleetRules.Revision(trip.Revision, request.Revision);
            FleetRules.State(trip.Status, "pending-approval");
            if (trip.EndUtc <= Now) throw FleetRules.Conflict("The requested trip period has already ended.");
            trip.Status = "approved";
            writer.Changed(trip);
            writer.Record(trip, "trip", "approved", $"Trip {trip.Reference} approved");
            return FleetProjection.Trip(trip);
        }, ct);
    }

    public Task<FleetTripDto> ScheduleTripAsync(Guid id, ScheduleFleetTripRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        return writer.WriteAsync(async () =>
        {
            var trip = await TripAsync(id, FleetPermissions.Dispatch, ct).ConfigureAwait(false);
            FleetRules.Revision(trip.Revision, request.Revision);
            FleetRules.State(trip.Status, "approved", "scheduled");
            if (trip.EndUtc <= Now) throw FleetRules.Conflict("The trip period has already ended.");
            var settings = await SettingsAsync(ct).ConfigureAwait(false);
            var vehicle = await VehicleAsync(request.VehicleId, FleetPermissions.Dispatch, ct).ConfigureAwait(false);
            await ValidateDispatchAsync(trip, vehicle, request.DriverId, settings, ct).ConfigureAwait(false);
            if (await db.Trips.AnyAsync(x => x.Id != id && (x.Status == "scheduled" || x.Status == "in-progress") &&
                x.StartUtc < trip.EndUtc && trip.StartUtc < x.EndUtc &&
                (x.VehicleId == vehicle.Id || (request.DriverId != null && x.DriverId == request.DriverId)), ct).ConfigureAwait(false))
                throw FleetRules.Conflict("The vehicle or driver is already scheduled during this period.");
            trip.VehicleId = vehicle.Id; trip.DriverId = request.DriverId; trip.Status = "scheduled";
            writer.Changed(trip);
            writer.Record(trip, "trip", "scheduled", $"Trip {trip.Reference} scheduled with {vehicle.Code}");
            return FleetProjection.Trip(trip);
        }, ct);
    }

    public Task<FleetTripDto> StartTripAsync(Guid id, StartFleetTripRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        return writer.WriteAsync(async () =>
        {
            var trip = await TripAsync(id, FleetPermissions.Dispatch, ct).ConfigureAwait(false);
            FleetRules.Revision(trip.Revision, request.Revision);
            FleetRules.State(trip.Status, "scheduled");
            if (trip.StartUtc > Now) throw FleetRules.Conflict("The trip's scheduled start has not arrived.");
            if (trip.EndUtc <= Now) throw FleetRules.Conflict("The scheduled trip period has ended. Create a new trip with the correct period.");
            var vehicle = await VehicleAsync(trip.VehicleId ?? throw FleetRules.Conflict("Assign a vehicle first."), FleetPermissions.Dispatch, ct).ConfigureAwait(false);
            await ValidateDispatchAsync(trip, vehicle, trip.DriverId, await SettingsAsync(ct).ConfigureAwait(false), ct).ConfigureAwait(false);
            if (await db.Trips.AnyAsync(x => x.Id != id && x.Status == "in-progress" &&
                (x.VehicleId == trip.VehicleId || (trip.DriverId != null && x.DriverId == trip.DriverId)), ct).ConfigureAwait(false))
                throw FleetRules.Conflict("The vehicle or driver is still on another trip.");
            FleetRules.Odometer(vehicle.OdometerKm, request.OdometerKm);
            vehicle.OdometerKm = request.OdometerKm;
            trip.StartOdometerKm = request.OdometerKm; trip.StartedOnUtc = Now; trip.Status = "in-progress";
            writer.Changed(vehicle); writer.Changed(trip);
            writer.Record(trip, "trip", "started", $"Trip {trip.Reference} started");
            return FleetProjection.Trip(trip);
        }, ct);
    }

    public Task<FleetTripDto> CompleteTripAsync(Guid id, CompleteFleetTripRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        string? notes = FleetRules.Optional(request.Notes);
        return writer.WriteAsync(async () =>
        {
            var trip = await TripAsync(id, FleetPermissions.Dispatch, ct).ConfigureAwait(false);
            FleetRules.Revision(trip.Revision, request.Revision);
            FleetRules.State(trip.Status, "in-progress");
            // An assignment may expire while a trip is in progress. The authorized trip operator
            // still needs to record its return; this lookup retains tenant isolation.
            var vehicle = await db.Vehicles.SingleOrDefaultAsync(x => x.Id == trip.VehicleId, ct).ConfigureAwait(false) ?? throw FleetRules.Missing();
            FleetRules.Odometer(Math.Max(vehicle.OdometerKm, trip.StartOdometerKm ?? 0), request.OdometerKm);
            vehicle.OdometerKm = request.OdometerKm;
            trip.EndOdometerKm = request.OdometerKm; trip.CompletedOnUtc = Now; trip.Status = "completed";
            if (notes is not null) trip.Notes = notes;
            writer.Changed(vehicle); writer.Changed(trip);
            writer.Record(trip, "trip", "completed", $"Trip {trip.Reference} completed");
            return FleetProjection.Trip(trip);
        }, ct);
    }

    public Task<FleetTripDto> CancelTripAsync(Guid id, FleetDecisionRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        string reason = FleetRules.Required(request.Reason, "Cancellation reason", 2000);
        return writer.WriteAsync(async () =>
        {
            var trip = await TripAsync(id, FleetPermissions.Dispatch, ct).ConfigureAwait(false);
            FleetRules.Revision(trip.Revision, request.Revision);
            FleetRules.State(trip.Status, "pending-approval", "approved", "scheduled");
            trip.Status = "cancelled"; trip.Notes = reason;
            writer.Changed(trip);
            writer.Record(trip, "trip", "cancelled", $"Trip {trip.Reference} cancelled");
            return FleetProjection.Trip(trip);
        }, ct);
    }

    private async Task ValidateDispatchAsync(FleetTrip trip, FleetVehicle vehicle, Guid? driverId, FleetSettings settings, CancellationToken ct)
    {
        DateOnly end = LocalDate(trip.EndUtc, settings);
        FleetRules.VehicleForTrip(vehicle.TechnicalStatus, vehicle.RegistrationExpiry, vehicle.InsuranceExpiry, end);
        if (await HasSafetyBlockAsync(vehicle.Id, null, ct).ConfigureAwait(false)) throw FleetRules.Conflict("The vehicle has an unresolved safety restriction.");
        await access.VehiclePeriodAsync(vehicle.Id, trip.StartUtc, trip.EndUtc, FleetPermissions.Dispatch, ct).ConfigureAwait(false);
        if (await db.Assignments.AnyAsync(x => x.VehicleId == vehicle.Id && x.ReturnedOnUtc == null &&
            x.StartUtc < trip.EndUtc && trip.StartUtc < x.EndUtc && x.BeneficiaryUnitId != trip.UnitId, ct).ConfigureAwait(false))
            throw FleetRules.Conflict("The vehicle is assigned to another unit during this trip.");
        if (settings.RequireDriverAssignment && driverId is null) throw FleetRules.Invalid("Assign a driver before scheduling this trip.");
        if (driverId is { } id)
        {
            var driver = await DriverAsync(id, FleetPermissions.Dispatch, ct).ConfigureAwait(false);
            FleetRules.DriverForTrip(driver.Active, driver.LicenseExpiry, end);
        }
    }

    private static DateOnly LocalDate(DateTimeOffset value, FleetSettings settings) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(value, TimeZoneInfo.FindSystemTimeZoneById(settings.TimeZone)).DateTime);
}
