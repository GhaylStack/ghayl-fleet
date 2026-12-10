namespace GhaylFleet.Modules.Fleet.Contracts;

public sealed record FleetTripCalendarQuery(DateTimeOffset FromUtc, DateTimeOffset ToUtc, int Page = 1, int PageSize = 50);

public sealed record FleetTripBookingDto(Guid Id, DateTimeOffset StartUtc, DateTimeOffset EndUtc, string Status);

public sealed record FleetTripAvailabilityQuery(DateTimeOffset FromUtc, DateTimeOffset ToUtc,
    Guid? VehicleId = null, Guid? DriverId = null);

public sealed record FleetTripAvailabilityDto(bool Busy);
