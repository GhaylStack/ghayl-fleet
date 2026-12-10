using System.Net;
using System.Text.Json;
using GhaylFleet.Framework.Core.Exceptions;
using GhaylFleet.Modules.Fleet.Contracts;
using GhaylFleet.Modules.Fleet.Domain;
using Shouldly;
using Xunit;

namespace Fleet.Tests;

[Collection("fleet-postgres")]
public sealed class FleetTripCalendarTests(FleetDatabaseFixture database)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private DateTimeOffset Now => database.Clock.GetUtcNow();
    private static string Tenant() => "fleet-calendar-" + Guid.NewGuid().ToString("N");
    private static readonly string[] DispatchPermissions = [FleetPermissions.View, FleetPermissions.Dispatch];

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Calendar_applies_visibility_and_strict_overlap_before_start_order_and_paging()
    {
        string tenant = Tenant();
        Guid visible = Guid.NewGuid();
        Guid hidden = Guid.NewGuid();
        var from = Now.AddHours(4);
        var to = from.AddHours(2);
        var later = await BookAsync(tenant, "Later", visible, from.AddHours(1), to.AddMinutes(20));
        var earlier = await BookAsync(tenant, "Earlier", visible, from.AddMinutes(-30), from.AddMinutes(20));
        await BookAsync(tenant, "Left edge", visible, from.AddHours(-1), from);
        await BookAsync(tenant, "Right edge", visible, to, to.AddHours(1));
        await BookAsync(tenant, "Other unit", hidden, from, to);
        await BookAsync(Tenant(), "Other tenant", visible, from, to);
        await database.RunAsync(tenant, service => service.CreateTripAsync(new("Unbooked", "Warehouse", "Depot", from, to, visible), Ct));

        var request = new FleetTripCalendarQuery(from.ToOffset(TimeSpan.FromHours(4)), to, PageSize: 1);
        var first = await database.RunAsync(tenant, service => service.ListTripCalendarAsync(request, Ct), [visible]);
        var second = await database.RunAsync(tenant, service => service.ListTripCalendarAsync(request with { Page = 2 }, Ct), [visible]);
        first.TotalCount.ShouldBe(2);
        first.Items.Single().Id.ShouldBe(earlier.Id);
        second.TotalCount.ShouldBe(2);
        second.Items.Single().Id.ShouldBe(later.Id);
        first.Items.Single().StartUtc.ShouldBe(earlier.StartUtc);
        JsonSerializer.SerializeToElement(first.Items.Single()).EnumerateObject().Select(x => x.Name)
            .OrderBy(x => x, StringComparer.Ordinal).ShouldBe(["EndUtc", "Id", "StartUtc", "Status"]);
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Only_authorized_resources_reveal_busy_state_and_never_the_other_units_booking()
    {
        string tenant = Tenant();
        Guid owner = Guid.NewGuid();
        Guid operatorUnit = Guid.NewGuid();
        var vehicle = await CreateVehicleAsync(tenant, "Pool vehicle", owner);
        var driver = await database.RunAsync(tenant, service => service.CreateDriverAsync(
            new("Pool driver", "POOL-DRIVER", "B", new DateOnly(2028, 1, 1), UnitId: owner), Ct));
        var from = Now.AddHours(-1);
        var to = Now.AddHours(1);
        var booking = await BookAsync(tenant, "Other unit trip", operatorUnit, from, to, vehicle.Id, driver.Id);
        await database.RunAsync(tenant, service => service.StartTripAsync(booking.Id, new(100, booking.Revision), Ct));

        var vehicleQuery = new FleetTripAvailabilityQuery(from, to, VehicleId: vehicle.Id);
        var driverQuery = new FleetTripAvailabilityQuery(from, to, DriverId: driver.Id);
        (await database.RunAsync(tenant, service => service.ListTripCalendarAsync(new(from, to), Ct), [owner])).Items.ShouldBeEmpty();
        (await database.RunAsync(tenant, service => service.GetTripAvailabilityAsync(vehicleQuery, Ct), [owner], DispatchPermissions)).Busy.ShouldBeTrue();
        (await database.RunAsync(tenant, service => service.GetTripAvailabilityAsync(driverQuery, Ct), [owner], DispatchPermissions)).Busy.ShouldBeTrue();
        var next = vehicleQuery with { FromUtc = to, ToUtc = to.AddHours(1) };
        (await database.RunAsync(tenant, service => service.GetTripAvailabilityAsync(next, Ct), [owner], DispatchPermissions)).Busy.ShouldBeFalse();

        var deniedDriver = await Should.ThrowAsync<CustomException>(() => database.RunAsync(tenant,
            service => service.GetTripAvailabilityAsync(driverQuery, Ct), [operatorUnit], DispatchPermissions));
        var deniedVehicle = await Should.ThrowAsync<CustomException>(() => database.RunAsync(Tenant(),
            service => service.GetTripAvailabilityAsync(vehicleQuery, Ct), [owner], DispatchPermissions));
        await using var staleGlobal = database.Open(tenant, freshPermissions: DispatchPermissions);
        var deniedStaleGlobal = await Should.ThrowAsync<CustomException>(() => staleGlobal.Service.GetTripAvailabilityAsync(vehicleQuery, Ct));
        deniedDriver.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        deniedVehicle.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        deniedStaleGlobal.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        deniedDriver.MessageKey.ShouldBe(deniedVehicle.MessageKey);
        deniedDriver.MessageKey.ShouldBe(deniedStaleGlobal.MessageKey);
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task A_temporary_assignment_must_be_current_and_cover_the_complete_availability_interval()
    {
        string tenant = Tenant();
        Guid owner = Guid.NewGuid();
        Guid beneficiary = Guid.NewGuid();
        var vehicle = await CreateVehicleAsync(tenant, "Assigned vehicle", owner);
        var assignment = await database.RunAsync(tenant, service => service.CreateAssignmentAsync(
            new(vehicle.Id, beneficiary, Now.AddHours(-1), Now.AddHours(2)), Ct));
        var query = new FleetTripAvailabilityQuery(Now, assignment.EndUtc, VehicleId: vehicle.Id);
        (await database.RunAsync(tenant, service => service.GetTripAvailabilityAsync(query, Ct), [beneficiary], DispatchPermissions)).Busy.ShouldBeFalse();
        var outside = await Should.ThrowAsync<CustomException>(() => database.RunAsync(tenant,
            service => service.GetTripAvailabilityAsync(query with { ToUtc = query.ToUtc.AddMinutes(1) }, Ct), [beneficiary], DispatchPermissions));
        outside.StatusCode.ShouldBe(HttpStatusCode.NotFound);

        await database.RunAsync(tenant, service => service.ReturnAssignmentAsync(assignment.Id, new(assignment.Revision), Ct));
        var returned = await Should.ThrowAsync<CustomException>(() => database.RunAsync(tenant,
            service => service.GetTripAvailabilityAsync(query, Ct), [beneficiary], DispatchPermissions));
        returned.StatusCode.ShouldBe(HttpStatusCode.NotFound);

        var futureStart = Now.AddDays(1);
        var futureEnd = futureStart.AddHours(2);
        await database.RunAsync(tenant, service => service.CreateAssignmentAsync(new(vehicle.Id, beneficiary, futureStart, futureEnd), Ct));
        var future = await Should.ThrowAsync<CustomException>(() => database.RunAsync(tenant,
            service => service.GetTripAvailabilityAsync(query with { FromUtc = futureStart, ToUtc = futureEnd }, Ct), [beneficiary], DispatchPermissions));
        future.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Invalid_intervals_pages_and_resource_selectors_fail_before_database_access()
    {
        await using var session = database.Open(Tenant(), permissions: DispatchPermissions);
        var to = Now.AddHours(1);
        var start = Now;
        var id = Guid.NewGuid();
        var period = await Should.ThrowAsync<CustomException>(() => session.Service.ListTripCalendarAsync(new(start, start), Ct));
        var tooLong = await Should.ThrowAsync<CustomException>(() => session.Service.ListTripCalendarAsync(new(start, start.AddDays(32)), Ct));
        var page = await Should.ThrowAsync<CustomException>(() => session.Service.ListTripCalendarAsync(new(start, to, PageSize: 201), Ct));
        var none = await Should.ThrowAsync<CustomException>(() => session.Service.GetTripAvailabilityAsync(new(start, to), Ct));
        var both = await Should.ThrowAsync<CustomException>(() => session.Service.GetTripAvailabilityAsync(new(start, to, id, id), Ct));
        var empty = await Should.ThrowAsync<CustomException>(() => session.Service.GetTripAvailabilityAsync(new(start, to, VehicleId: Guid.Empty), Ct));
        new[] { period, tooLong, page, none, both, empty }.ShouldAllBe(x => x.StatusCode == HttpStatusCode.BadRequest);

        await using var viewOnly = database.Open(Tenant(), permissions: [FleetPermissions.View]);
        await Should.ThrowAsync<ForbiddenException>(() => viewOnly.Service.GetTripAvailabilityAsync(new(start, to, id), Ct));
    }

    private Task<FleetVehicleDto> CreateVehicleAsync(string tenant, string code, Guid? unit) =>
        database.RunAsync(tenant, service => service.CreateVehicleAsync(new(code, $"REG-{code}", "Toyota", "Hilux", 2025,
            OdometerKm: 100, UnitId: unit), Ct));

    private async Task<FleetTripDto> BookAsync(string tenant, string title, Guid unit, DateTimeOffset from, DateTimeOffset to,
        Guid? vehicleId = null, Guid? driverId = null)
    {
        vehicleId ??= (await CreateVehicleAsync(tenant, title, unit)).Id;
        var trip = await database.RunAsync(tenant, service => service.CreateTripAsync(new(title, "Warehouse", "Depot", from, to, unit), Ct));
        return await database.RunAsync(tenant, service => service.ScheduleTripAsync(trip.Id, new(vehicleId.Value, driverId, trip.Revision), Ct));
    }
}
