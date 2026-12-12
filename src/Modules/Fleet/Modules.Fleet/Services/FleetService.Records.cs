using GhaylFleet.Framework.Core.Exceptions;
using GhaylFleet.Modules.Fleet.Contracts;
using GhaylFleet.Modules.Fleet.Domain;
using GhaylFleet.Modules.Fleet.Localization;
using Microsoft.EntityFrameworkCore;

namespace GhaylFleet.Modules.Fleet.Services;

public sealed partial class FleetService
{
    public async Task<FleetPage<FleetVehicleDto>> ListVehiclesAsync(FleetListQuery query, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(query);
        await access.RequireAsync(FleetPermissions.View, ct).ConfigureAwait(false);
        string permission = LookupPermission(query);
        var rows = permission == FleetPermissions.Manage
            ? await access.ScopeAsync(db.Vehicles, permission, ct).ConfigureAwait(false)
            : await access.VehiclesAsync(permission, ct).ConfigureAwait(false);
        return await PageAsync(FilterVehicleRows(rows, query), query, FleetProjection.Vehicle, ct).ConfigureAwait(false);
    }

    private static IQueryable<FleetVehicle> FilterVehicleRows(IQueryable<FleetVehicle> rows, FleetListQuery query)
    {
        string search = Search(query);
        if (search.Length > 0) rows = rows.Where(x => EF.Functions.ILike(x.Code, search, "\\") || EF.Functions.ILike(x.Registration, search, "\\") ||
            EF.Functions.ILike(x.Make, search, "\\") || EF.Functions.ILike(x.Model, search, "\\"));
        if (!string.IsNullOrWhiteSpace(query.TechnicalStatus)) rows = rows.Where(x => x.TechnicalStatus == query.TechnicalStatus);
        return rows;
    }

    public async Task<FleetVehicleDto> GetVehicleAsync(Guid id, CancellationToken ct) =>
        FleetProjection.Vehicle(await VehicleAsync(id, FleetPermissions.View, ct).ConfigureAwait(false));

    public Task<FleetVehicleDto> CreateVehicleAsync(SaveFleetVehicleRequest request, CancellationToken ct)
    {
        FleetRules.VehicleInput(request);
        return writer.WriteAsync(async () =>
        {
            await access.UnitAsync(request.UnitId, FleetPermissions.Manage, ct).ConfigureAwait(false);
            await UniqueVehicleAsync(request, null, ct).ConfigureAwait(false);
            var vehicle = writer.New(new FleetVehicle());
            ApplyVehicle(vehicle, request);
            db.Vehicles.Add(vehicle);
            writer.Record(vehicle, "vehicle", "created", vehicle.Code);
            return FleetProjection.Vehicle(vehicle);
        }, ct);
    }

    public Task<FleetVehicleDto> UpdateVehicleAsync(Guid id, SaveFleetVehicleRequest request, CancellationToken ct)
    {
        FleetRules.VehicleInput(request);
        return writer.WriteAsync(async () =>
        {
            // A temporary beneficiary may dispatch a vehicle; ownership changes remain with its owner.
            var owned = await access.ScopeAsync(db.Vehicles, FleetPermissions.Manage, ct).ConfigureAwait(false);
            var vehicle = await owned.SingleOrDefaultAsync(x => x.Id == id, ct).ConfigureAwait(false) ?? throw FleetRules.Missing();
            await access.UnitAsync(request.UnitId, FleetPermissions.Manage, ct).ConfigureAwait(false);
            string nextStatus = FleetRules.Choice(request.TechnicalStatus, "technical status", "ready", "out-of-service", "maintenance", "retired");
            string nextOwnership = FleetRules.Choice(request.Ownership, "ownership", "owned", "leased", "rented");
            bool retires = nextStatus == "retired" && vehicle.TechnicalStatus != "retired";
            bool changesOwner = vehicle.UnitId != request.UnitId || vehicle.Ownership != nextOwnership;
            if (changesOwner || retires)
                await access.RequireCurrentSensitiveOwnersAsync([vehicle.UnitId, request.UnitId], FleetPermissions.Manage, ct).ConfigureAwait(false);
            FleetRules.Revision(vehicle.Revision, request.Revision);
            FleetRules.Odometer(vehicle.OdometerKm, request.OdometerKm);
            if (request.EngineHours < vehicle.EngineHours) throw FleetRules.Conflict("Engine hours cannot decrease.");
            await UniqueVehicleAsync(request, id, ct).ConfigureAwait(false);
            if (nextStatus == "ready" && await HasSafetyBlockAsync(id, null, ct).ConfigureAwait(false))
                throw FleetRules.Conflict("Resolve blocking maintenance and failed safety inspections before marking the vehicle ready.");
            if (vehicle.UnitId != request.UnitId && (await db.Assignments.AnyAsync(x => x.VehicleId == id && x.ReturnedOnUtc == null && x.EndUtc > Now, ct).ConfigureAwait(false) ||
                await db.Trips.AnyAsync(x => x.VehicleId == id && (x.Status == "scheduled" || x.Status == "in-progress"), ct).ConfigureAwait(false)))
                throw FleetRules.Conflict("Return active assignments and finish or cancel scheduled trips before changing the owner.");
            if (nextStatus == "retired" && await db.Trips.AnyAsync(x => x.VehicleId == id && x.Status == "in-progress", ct).ConfigureAwait(false))
                throw FleetRules.Conflict("An in-progress trip must be completed before retiring its vehicle.");
            ApplyVehicle(vehicle, request);
            if (changesOwner || retires)
                await CloseVehicleMappingsAsync(id, nextStatus == "retired" ? "retired" : "owner-changed", ct).ConfigureAwait(false);
            writer.Changed(vehicle);
            writer.Record(vehicle, "vehicle", "updated", vehicle.Code);
            return FleetProjection.Vehicle(vehicle);
        }, ct);
    }

    private async Task UniqueVehicleAsync(SaveFleetVehicleRequest request, Guid? except, CancellationToken ct)
    {
        string code = request.Code.Trim().ToUpperInvariant();
        string registration = request.Registration.Trim().ToUpperInvariant();
        if (await db.Vehicles.AnyAsync(x => x.Id != except && (x.Code == code || x.Registration == registration), ct).ConfigureAwait(false))
            throw FleetRules.Conflict("The vehicle code or registration already exists in this workspace.");
    }

    private static void ApplyVehicle(FleetVehicle vehicle, SaveFleetVehicleRequest request)
    {
        vehicle.Code = request.Code.Trim().ToUpperInvariant();
        vehicle.Registration = request.Registration.Trim().ToUpperInvariant();
        vehicle.Make = request.Make.Trim(); vehicle.Model = request.Model.Trim(); vehicle.Year = request.Year;
        vehicle.Kind = FleetRules.Choice(request.Kind, "vehicle kind", "car", "van", "truck", "bus", "motorcycle", "equipment", "other");
        vehicle.FuelType = FleetRules.Choice(request.FuelType, "fuel type", "petrol", "diesel", "electric", "hybrid", "other");
        vehicle.TechnicalStatus = FleetRules.Choice(request.TechnicalStatus, "technical status", "ready", "out-of-service", "maintenance", "retired");
        vehicle.OdometerKm = request.OdometerKm; vehicle.EngineHours = request.EngineHours;
        vehicle.UnitId = request.UnitId; vehicle.Ownership = FleetRules.Choice(request.Ownership, "ownership", "owned", "leased", "rented");
        vehicle.RegistrationExpiry = request.RegistrationExpiry; vehicle.InsuranceExpiry = request.InsuranceExpiry;
        vehicle.Seats = request.Seats; vehicle.Notes = FleetRules.Optional(request.Notes);
    }

    public async Task<FleetPage<FleetDriverDto>> ListDriversAsync(FleetListQuery query, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(query);
        await access.RequireAsync(FleetPermissions.View, ct).ConfigureAwait(false);
        var rows = await access.ScopeAsync(db.Drivers, LookupPermission(query), ct).ConfigureAwait(false);
        if (query.AlertId is { } alertId) rows = rows.Where(x => x.Id == alertId);
        string search = Search(query);
        if (search.Length > 0) rows = rows.Where(x => EF.Functions.ILike(x.Name, search, "\\") || EF.Functions.ILike(x.LicenseNumber, search, "\\"));
        if (query.Status == "active") rows = rows.Where(x => x.Active);
        if (query.Status == "inactive") rows = rows.Where(x => !x.Active);
        return await PageAsync(rows, query, FleetProjection.Driver, ct).ConfigureAwait(false);
    }

    public Task<FleetDriverDto> CreateDriverAsync(SaveFleetDriverRequest request, CancellationToken ct) => SaveDriverAsync(null, request, ct);
    public Task<FleetDriverDto> UpdateDriverAsync(Guid id, SaveFleetDriverRequest request, CancellationToken ct) => SaveDriverAsync(id, request, ct);

    private Task<FleetDriverDto> SaveDriverAsync(Guid? id, SaveFleetDriverRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        string name = FleetRules.Required(request.Name, "Driver name", 200);
        string license = FleetRules.Required(request.LicenseNumber, "Licence number", 100).ToUpperInvariant();
        string categories = FleetRules.Required(request.LicenseCategories, "Licence categories", 200);
        string? email = FleetRules.Optional(request.Email, 254);
        if (email is not null && !System.Net.Mail.MailAddress.TryCreate(email, out _)) throw FleetRules.Invalid("Email address is invalid.");
        string? phone = FleetRules.Optional(request.Phone, 40);
        if (request.LicenseExpiry.Year is < 1900 or > 2200) throw FleetRules.Invalid("Licence expiry is outside the allowed range.");
        return writer.WriteAsync(async () =>
        {
            await access.UnitAsync(request.UnitId, FleetPermissions.Manage, ct).ConfigureAwait(false);
            if (await db.Drivers.AnyAsync(x => x.Id != id && x.LicenseNumber == license, ct).ConfigureAwait(false))
                throw FleetRules.Conflict("The licence number already exists in this workspace.");
            var driver = id.HasValue ? await DriverAsync(id.Value, FleetPermissions.Manage, ct).ConfigureAwait(false) : writer.New(new FleetDriver());
            if (id.HasValue)
            {
                FleetRules.Revision(driver.Revision, request.Revision);
                if (driver.UnitId != request.UnitId && await db.Trips.AnyAsync(x => x.DriverId == driver.Id &&
                    (x.Status == "scheduled" || x.Status == "in-progress"), ct).ConfigureAwait(false))
                    throw FleetRules.Conflict("Finish or cancel this driver's scheduled trips before changing the unit.");
                writer.Changed(driver);
            }
            else db.Drivers.Add(driver);
            driver.Name = name; driver.Email = email; driver.Phone = phone; driver.LicenseNumber = license;
            driver.LicenseCategories = categories; driver.LicenseExpiry = request.LicenseExpiry;
            driver.Active = request.Active; driver.UnitId = request.UnitId;
            writer.Record(driver, "driver", id.HasValue ? "updated" : "created", driver.Name);
            return FleetProjection.Driver(driver);
        }, ct);
    }

    public async Task<FleetPage<FleetAssignmentDto>> ListAssignmentsAsync(FleetListQuery query, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(query);
        var rows = await access.VehicleRecordsAsync(db.Assignments, FleetPermissions.View, ct).ConfigureAwait(false);
        if (query.VehicleId is { } vehicleId) rows = rows.Where(x => x.VehicleId == vehicleId);
        return await PageAsync(rows, query, FleetProjection.Assignment, ct).ConfigureAwait(false);
    }

    public Task<FleetAssignmentDto> CreateAssignmentAsync(CreateFleetAssignmentRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        FleetRules.Period(request.StartUtc, request.EndUtc);
        DateTimeOffset startUtc = request.StartUtc.ToUniversalTime();
        DateTimeOffset endUtc = request.EndUtc.ToUniversalTime();
        string? purpose = FleetRules.Optional(request.Purpose);
        return writer.WriteAsync(async () =>
        {
            var owned = await access.ScopeAsync(db.Vehicles, FleetPermissions.Manage, ct).ConfigureAwait(false);
            var vehicle = await owned.SingleOrDefaultAsync(x => x.Id == request.VehicleId, ct).ConfigureAwait(false) ?? throw FleetRules.Missing();
            await access.UnitAsync(request.BeneficiaryUnitId, FleetPermissions.Manage, ct).ConfigureAwait(false);
            if (vehicle.UnitId == request.BeneficiaryUnitId) throw FleetRules.Invalid("A temporary assignment must have a different beneficiary from the owner.");
            if (endUtc <= Now) throw FleetRules.Invalid("A new assignment must end in the future.");
            if (vehicle.TechnicalStatus == "retired") throw FleetRules.Conflict("A retired vehicle cannot be assigned.");
            if (await db.Assignments.AnyAsync(x => x.VehicleId == vehicle.Id && x.ReturnedOnUtc == null &&
                x.StartUtc < endUtc && startUtc < x.EndUtc, ct).ConfigureAwait(false))
                throw FleetRules.Conflict("This vehicle already has an overlapping temporary assignment.");
            if (await db.Trips.AnyAsync(x => x.VehicleId == vehicle.Id && (x.Status == "scheduled" || x.Status == "in-progress") &&
                x.StartUtc < endUtc && startUtc < x.EndUtc && x.UnitId != request.BeneficiaryUnitId, ct).ConfigureAwait(false))
                throw FleetRules.Conflict("Existing trips conflict with the temporary assignment.");
            var assignment = writer.New(new FleetAssignment
            {
                VehicleId = vehicle.Id, UnitId = vehicle.UnitId, BeneficiaryUnitId = request.BeneficiaryUnitId,
                StartUtc = startUtc, EndUtc = endUtc, Purpose = purpose
            });
            db.Assignments.Add(assignment);
            writer.Record(assignment, "assignment", "created", vehicle.Code);
            return FleetProjection.Assignment(assignment);
        }, ct);
    }

    public Task<FleetAssignmentDto> ReturnAssignmentAsync(Guid id, FleetDecisionRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        return writer.WriteAsync(async () =>
        {
            var rows = await access.ScopeAsync(db.Assignments, FleetPermissions.Manage, ct).ConfigureAwait(false);
            var assignment = await rows.SingleOrDefaultAsync(x => x.Id == id, ct).ConfigureAwait(false) ?? throw FleetRules.Missing();
            FleetRules.Revision(assignment.Revision, request.Revision);
            if (assignment.ReturnedOnUtc.HasValue) throw FleetRules.Conflict("The assignment was already returned.");
            if (await db.Trips.AnyAsync(x => x.VehicleId == assignment.VehicleId && x.UnitId == assignment.BeneficiaryUnitId &&
                (x.Status == "in-progress" || (x.Status == "scheduled" && x.EndUtc > Now)), ct).ConfigureAwait(false))
                throw FleetRules.Conflict("Finish or cancel the beneficiary's active trips before returning this assignment.");
            assignment.ReturnedOnUtc = Now;
            writer.Changed(assignment);
            writer.Record(assignment, "assignment", "returned", assignment.Purpose ?? string.Empty);
            return FleetProjection.Assignment(assignment);
        }, ct);
    }

    public Task<FleetImportResult> ImportVehiclesAsync(ImportFleetVehiclesRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.Vehicles is null || request.Vehicles.Count is < 1 or > 500) throw FleetRules.Invalid("Import between 1 and 500 vehicles at a time.");
        return writer.WriteAsync(async () =>
        {
            await access.RequireAsync(FleetPermissions.Manage, ct).ConfigureAwait(false);
            var errors = new List<FleetImportError>();
            var codes = new HashSet<string>(StringComparer.Ordinal);
            var registrations = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < request.Vehicles.Count; i++)
            {
                var row = request.Vehicles[i];
                try
                {
                    if (row is null) throw FleetRules.Invalid("Vehicle row is missing.");
                    FleetRules.VehicleInput(row);
                    await access.UnitAsync(row.UnitId, FleetPermissions.Manage, ct).ConfigureAwait(false);
                    await UniqueVehicleAsync(row, null, ct).ConfigureAwait(false);
                    if (!codes.Add(row.Code.Trim().ToUpperInvariant()) || !registrations.Add(row.Registration.Trim().ToUpperInvariant()))
                        throw FleetRules.Invalid("Duplicate code or registration in the import.");
                }
                catch (CustomException ex) { errors.Add(new(i + 1, FleetMessages.Render(ex))); }
            }
            if (errors.Count > 0) return new FleetImportResult(false, false, 0, errors);
            if (request.ValidateOnly) return new FleetImportResult(true, false, request.Vehicles.Count, []);
            foreach (var row in request.Vehicles)
            {
                var vehicle = writer.New(new FleetVehicle());
                ApplyVehicle(vehicle, row);
                db.Vehicles.Add(vehicle);
                writer.Record(vehicle, "vehicle", "imported", vehicle.Code);
            }
            return new FleetImportResult(true, true, request.Vehicles.Count, []);
        }, ct);
    }
}
