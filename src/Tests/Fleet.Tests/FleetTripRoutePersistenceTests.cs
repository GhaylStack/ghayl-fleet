using System.Net;
using GhaylFleet.Framework.Core.Exceptions;
using GhaylFleet.Modules.Fleet.Contracts;
using GhaylFleet.Modules.Fleet.Services;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using Xunit;

namespace Fleet.Tests;

[Collection("fleet-postgres")]
public sealed class FleetTripRoutePersistenceTests(FleetDatabaseFixture database)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private static string Tenant() => "route-" + Guid.NewGuid().ToString("N");

    private async Task<(string Tenant, Guid TripUnit, Guid Owner, Guid Trip, PreviewFleetTripRouteRequest Request)> SeedAsync()
    {
        string tenant = Tenant();
        var tripUnit = Guid.NewGuid();
        var owner = Guid.NewGuid();
        var now = database.Clock.GetUtcNow();
        var vehicle = await database.RunAsync(tenant, s => s.CreateVehicleAsync(
            new("ROUTE", "REG-ROUTE", "Make", "Model", 2025, UnitId: owner), Ct));
        var trip = await database.RunAsync(tenant, s => s.CreateTripAsync(
            new("Plan", "Private origin", "Private destination", now.AddHours(1), now.AddHours(2), tripUnit), Ct));
        if (trip.Status == "pending-approval")
            trip = await database.RunAsync(tenant, s => s.ApproveTripAsync(trip.Id, new(trip.Revision), Ct));
        return (tenant, tripUnit, owner, trip.Id, new(trip.Revision, vehicle.Id, vehicle.Revision,
            [new(23.1m, 58.1m), new(23.2m, 58.2m)]));
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Only_authorized_trip_and_vehicle_owners_can_preview_without_mutating_dispatch()
    {
        var (tenant, tripUnit, owner, trip, request) = await SeedAsync();
        var now = database.Clock.GetUtcNow();
        await database.RunAsync(tenant, s => s.CreateAssignmentAsync(
            new(request.VehicleId, tripUnit, now.AddHours(-1), now.AddHours(3)), Ct));
        var policy = new LocalApproval(tenant);
        foreach (var units in new[] { new[] { tripUnit }, new[] { owner } })
        {
            var denied = await Should.ThrowAsync<CustomException>(() => database.RunAsync(tenant,
                s => s.PreviewTripRouteAsync(trip, request, policy, Ct), units, [FleetPermissions.Dispatch]));
            denied.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        }

        await Should.ThrowAsync<CustomException>(() => database.RunAsync(Tenant(),
            s => s.PreviewTripRouteAsync(trip, request, policy, Ct), permissions: [FleetPermissions.Dispatch]));
        await Should.ThrowAsync<ForbiddenException>(() => database.RunAsync(tenant,
            s => s.PreviewTripRouteAsync(trip, request, policy, Ct), [tripUnit, owner], [FleetPermissions.View]));
        await using var reader = database.Open(tenant, [tripUnit, owner], [FleetPermissions.Dispatch]);
        var count = await reader.Db.Activity.CountAsync(Ct);
        await Should.ThrowAsync<CustomException>(() => reader.Service.PreviewTripRouteAsync(
            trip, request with { VehicleRevision = request.VehicleRevision + 1 }, policy, Ct));
        (await reader.Service.PreviewTripRouteAsync(trip, request, null, Ct)).Status.ShouldBe("unavailable");
        (await reader.Service.PreviewTripRouteAsync(trip, request with { Stops = [] }, policy, Ct)).Status.ShouldBe("invalid-stops");
        policy.Calls.ShouldBe(0);
        var result = await reader.Service.PreviewTripRouteAsync(trip, request, policy, Ct);
        result.Status.ShouldBe("ok");
        policy.Calls.ShouldBe(1);
        reader.Db.ChangeTracker.Entries().ShouldBeEmpty();
        (await reader.Db.Activity.CountAsync(Ct)).ShouldBe(count);
        (await reader.Db.Trips.SingleAsync(x => x.Id == trip, Ct)).Revision.ShouldBe(request.TripRevision);
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Active_permission_owner_and_policy_revocation_during_provider_io_suppress_the_response()
    {
        var (tenant, tripUnit, owner, trip, request) = await SeedAsync();
        string[] fresh = [FleetPermissions.Dispatch];
        Guid[] units = [tripUnit, owner];
        await using var reader = database.Open(tenant, units, [FleetPermissions.Dispatch], freshPermissions: fresh);
        var policy = new LocalApproval(tenant);
        policy.DuringRead = () =>
        {
            reader.Db.Database.CurrentTransaction.ShouldBeNull();
            fresh[0] = FleetPermissions.View;
            return Task.CompletedTask;
        };
        await Should.ThrowAsync<ForbiddenException>(() => reader.Service.PreviewTripRouteAsync(trip, request, policy, Ct));
        fresh[0] = FleetPermissions.Dispatch;
        policy.DuringRead = () =>
        {
            units[1] = Guid.NewGuid();
            return Task.CompletedTask;
        };
        await Should.ThrowAsync<CustomException>(() => reader.Service.PreviewTripRouteAsync(trip, request, policy, Ct));
        units[1] = owner;
        policy.DuringRead = () =>
        {
            policy.Revision++;
            return Task.CompletedTask;
        };
        (await reader.Service.PreviewTripRouteAsync(trip, request, policy, Ct)).ShouldBe(new FleetRoutePreview("unavailable"));
        policy.Calls.ShouldBe(3);
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Reread_database_revisions_and_status_even_when_context_tracks_the_previous_rows()
    {
        var (tenant, tripUnit, owner, trip, request) = await SeedAsync();
        await using var reader = database.Open(tenant, [tripUnit, owner], [FleetPermissions.Dispatch]);
        _ = await reader.Db.Trips.SingleAsync(Ct);
        _ = await reader.Db.Vehicles.SingleAsync(Ct);
        var policy = new LocalApproval(tenant)
        {
            DuringRead = async () =>
            {
                await using var change = database.Open(tenant);
                var vehicle = await change.Db.Vehicles.SingleAsync(Ct);
                vehicle.Revision++;
                await change.Db.SaveChangesAsync(Ct);
            }
        };
        await Should.ThrowAsync<CustomException>(() => reader.Service.PreviewTripRouteAsync(trip, request, policy, Ct));
        policy.DuringRead = async () =>
        {
            await using var change = database.Open(tenant);
            var row = await change.Db.Trips.SingleAsync(Ct);
            row.Status = "cancelled";
            row.Revision++;
            await change.Db.SaveChangesAsync(Ct);
        };
        await Should.ThrowAsync<CustomException>(() => reader.Service.PreviewTripRouteAsync(
            trip, request with { VehicleRevision = request.VehicleRevision + 1 }, policy, Ct));
        policy.Calls.ShouldBe(2);
    }

    private sealed class LocalApproval(string tenant) : IFleetTripRouteApproval, IFleetRouteProvider
    {
        private readonly Guid installation = Guid.NewGuid();
        internal int Calls { get; private set; }
        internal long Revision { get; set; } = 1;
        internal Func<Task>? DuringRead { get; set; }

        public FleetTripRouteGrant? Resolve(FleetTripRouteScope scope, IReadOnlyList<FleetRouteStop> stops) =>
            scope.TenantId == tenant && stops.Count == 2 ? new(tenant, installation, Revision, "test", "Test only", this) : null;

        public async Task<FleetRoutePreview> PreviewAsync(FleetRouteRequest request, CancellationToken ct)
        {
            Calls++;
            if (DuringRead is { } change) await change();
            return new("ok", 1200, 60, "driving", "test", "Test only");
        }
    }
}
