using GhaylFleet.Modules.Fleet.Contracts;
using GhaylFleet.Modules.Fleet.Domain;
using Microsoft.EntityFrameworkCore;

namespace GhaylFleet.Modules.Fleet.Services;

public sealed partial class FleetService
{
    public async Task<FleetPage<FleetTripBookingDto>> ListTripCalendarAsync(FleetTripCalendarQuery query, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(query);
        var (global, units) = await access.CurrentOwnerScopesAsync(FleetPermissions.View, ct).ConfigureAwait(false);
        var (from, to) = CalendarInterval(query.FromUtc, query.ToUtc);
        if (query.Page is < 1 or > 1000000 || query.PageSize is < 1 or > 200)
            throw FleetRules.Invalid("Page must be positive and pageSize must be between 1 and 200.");

        var bookings = OverlappingBookings(from, to);
        if (!global) bookings = bookings.Where(x => x.UnitId == null || units.Contains(x.UnitId.Value));
        int total = await bookings.CountAsync(ct).ConfigureAwait(false);
        var items = await bookings.OrderBy(x => x.StartUtc).ThenBy(x => x.Id)
            .Skip((query.Page - 1) * query.PageSize).Take(query.PageSize)
            .Select(x => new FleetTripBookingDto(x.Id, x.StartUtc, x.EndUtc, x.Status))
            .ToListAsync(ct).ConfigureAwait(false);
        return new(items, total, query.Page, query.PageSize);
    }

    public async Task<FleetTripAvailabilityDto> GetTripAvailabilityAsync(FleetTripAvailabilityQuery query, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(query);
        await access.RequireCurrentPermissionAsync(FleetPermissions.View, ct).ConfigureAwait(false);
        var (global, units) = await access.CurrentOwnerScopesAsync(FleetPermissions.Dispatch, ct).ConfigureAwait(false);
        var (from, to) = CalendarInterval(query.FromUtc, query.ToUtc);
        if (query.VehicleId.HasValue == query.DriverId.HasValue || query.VehicleId == Guid.Empty || query.DriverId == Guid.Empty)
            throw FleetRules.Invalid("Specify exactly one vehicle or driver.");

        // Keep authorization and the tenant-wide conflict check in the same database statement.
        // An authorized resource's conflict is visible, but the other booking's details are not returned.
        var bookings = OverlappingBookings(from, to);
        bool? busy;
        if (query.VehicleId is { } vehicleId)
        {
            var vehicles = db.Vehicles.Where(x => x.Id == vehicleId);
            if (!global)
            {
                var now = Now;
                var currentAssignments = db.Assignments.Where(x => x.VehicleId == vehicleId && x.ReturnedOnUtc == null &&
                    x.StartUtc <= now && x.EndUtc > now && x.StartUtc <= from && x.EndUtc >= to &&
                    units.Contains(x.BeneficiaryUnitId));
                vehicles = vehicles.Where(x => x.UnitId == null || units.Contains(x.UnitId.Value) || currentAssignments.Any());
            }
            busy = await vehicles.Select(x => (bool?)bookings.Any(t => t.VehicleId == x.Id)).SingleOrDefaultAsync(ct).ConfigureAwait(false);
        }
        else
        {
            var drivers = db.Drivers.Where(x => x.Id == query.DriverId);
            if (!global) drivers = drivers.Where(x => x.UnitId == null || units.Contains(x.UnitId.Value));
            busy = await drivers.Select(x => (bool?)bookings.Any(t => t.DriverId == x.Id)).SingleOrDefaultAsync(ct).ConfigureAwait(false);
        }
        return new(busy ?? throw FleetRules.Missing());
    }

    private IQueryable<FleetTrip> OverlappingBookings(DateTimeOffset from, DateTimeOffset to) =>
        db.Trips.Where(x => (x.Status == "scheduled" || x.Status == "in-progress") && x.StartUtc < to && from < x.EndUtc);

    private static (DateTimeOffset From, DateTimeOffset To) CalendarInterval(DateTimeOffset from, DateTimeOffset to)
    {
        if (from == default || to == default || to <= from || to - from > TimeSpan.FromDays(31))
            throw FleetRules.Invalid("Enter an ordered calendar interval of at most 31 days.");
        return (from.ToUniversalTime(), to.ToUniversalTime());
    }
}
