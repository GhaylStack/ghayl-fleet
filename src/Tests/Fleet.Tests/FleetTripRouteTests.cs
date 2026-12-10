using System.Text.Json;
using GhaylFleet.Modules.Fleet.Contracts;
using GhaylFleet.Modules.Fleet.Data;
using GhaylFleet.Modules.Fleet.Services;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using Xunit;

namespace Fleet.Tests;

public sealed class FleetTripRouteTests
{
    private const string Marker = "47.123456";
    private static readonly DateTimeOffset Now = DateTimeOffset.UnixEpoch;
    private static readonly FleetRouteStop[] Stops = [new(47.123456m, 12), new(48, 13)];

    private static FleetTripRouteScope Scope() => new("tenant", Guid.NewGuid(), Guid.NewGuid(), 1, null,
        "approved", null, Now, Now.AddHours(1), Guid.NewGuid(), 1, null, "ready");

    private static FleetTripRouteGrant Grant(IFleetRouteProvider provider) =>
        new("tenant", Guid.NewGuid(), 1, "regional-v1", "Local attribution", provider);

    [Fact]
    public void Scope_query_translates_without_selecting_text_or_locations()
    {
        using var db = new FleetDbContextFactory().CreateDbContext([]);
        string sql = FleetService.RouteScopeQuery(db, "tenant", Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid()).ToQueryString();
        sql.ShouldContain("INNER JOIN");
        sql.ShouldContain("TenantId");
        sql.ShouldContain("Revision");
        sql.ShouldContain("TechnicalStatus");
        sql.ShouldNotContain("Origin");
        sql.ShouldNotContain("Destination");
        sql.ShouldNotContain("Notes");
    }

    [Fact]
    public void Only_ready_selected_vehicles_and_active_planning_states_are_eligible()
    {
        var scope = Scope();
        scope.Eligible(Now).ShouldBeTrue();
        scope.Eligible(scope.EndUtc).ShouldBeFalse();
        (scope with { VehicleStatus = "maintenance" }).Eligible(Now).ShouldBeFalse();
        (scope with { TripStatus = "pending-approval" }).Eligible(Now).ShouldBeFalse();
        (scope with { TripStatus = "completed" }).Eligible(Now).ShouldBeFalse();
        (scope with { TripStatus = "scheduled", ScheduledVehicleId = Guid.NewGuid() }).Eligible(Now).ShouldBeFalse();
        (scope with { TripStatus = "scheduled", ScheduledVehicleId = scope.VehicleId }).Eligible(Now).ShouldBeTrue();
    }

    [Fact]
    public void Freeze_ordered_stops_and_exclude_provider_settings_from_input()
    {
        var supplied = Stops.ToArray();
        var request = new PreviewFleetTripRouteRequest(1, Guid.NewGuid(), 1, supplied);
        request.ToString().ShouldNotContain(Marker);
        request.Stops![0]!.ToString().ShouldNotContain(Marker);
        var frozen = FleetTripRouting.CopyStops(supplied).ShouldNotBeNull();
        supplied[0] = new(0, 0);
        frozen[0].ShouldBe(Stops[0]);
        frozen[1].ShouldBe(Stops[1]);
        FleetTripRouting.CopyStops([Stops[0]]).ShouldBeNull();
        FleetTripRouting.CopyStops([null, Stops[1]]).ShouldBeNull();
        FleetTripRouting.CopyStops([new(null, 1), Stops[1]]).ShouldBeNull();
        FleetTripRouting.CopyStops([new(90, 181), Stops[1]]).ShouldBeNull();
        FleetTripRouting.CopyStops(Enumerable.Repeat(Stops[0], 21).ToArray()).ShouldBeNull();
        Should.Throw<JsonException>(() => JsonSerializer.Deserialize<PreviewFleetTripRouteRequest>(
            """{"origin":"https://untrusted.invalid"}"""));
    }

    [Fact]
    public void Missing_wrong_tenant_or_changed_approval_cannot_release_an_estimate()
    {
        var scope = Scope();
        var grant = Grant(new Provider(_ => throw new InvalidOperationException()));
        FleetTripRouting.Resolve(null, scope, Stops).ShouldBeNull();
        FleetTripRouting.Approved(scope, null).ShouldBeFalse();
        FleetTripRouting.Approved(scope, grant).ShouldBeTrue();
        FleetTripRouting.Approved(scope with { TenantId = "other" }, grant).ShouldBeFalse();
        FleetTripRouting.SameApproval(grant, null).ShouldBeFalse();
        FleetTripRouting.SameApproval(grant, grant with { Revision = 2 }).ShouldBeFalse();
        FleetTripRouting.SameApproval(grant, grant with { InstallationId = Guid.NewGuid() }).ShouldBeFalse();
        FleetTripRouting.SameApproval(grant, grant with { Provider = new Provider(_ => throw new InvalidOperationException()) }).ShouldBeFalse();
        Should.Throw<InvalidOperationException>(() => FleetTripRouting.Resolve(new BrokenApproval(), scope, Stops))
            .ToString().ShouldNotContain(Marker);
    }

    [Fact]
    public async Task Omit_transport_details_and_preserve_caller_cancellation()
    {
        var ct = TestContext.Current.CancellationToken;
        var offline = Grant(new Provider(_ => throw new HttpRequestException(Marker)));
        (await FleetTripRouting.EstimateAsync(offline, Stops, ct)).ShouldBe(new FleetRoutePreview("unavailable"));
        var broken = Grant(new Provider(_ => throw new InvalidOperationException(Marker)));
        (await Should.ThrowAsync<InvalidOperationException>(() => FleetTripRouting.EstimateAsync(broken, Stops, ct)))
            .ToString().ShouldNotContain(Marker);

        using var cancelled = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var interrupted = Grant(new Provider(async token =>
        {
            await cancelled.CancelAsync();
            throw new OperationCanceledException(Marker, token);
        }));
        (await Should.ThrowAsync<OperationCanceledException>(() =>
            FleetTripRouting.EstimateAsync(interrupted, Stops, cancelled.Token))).ToString().ShouldNotContain(Marker);
    }

    [Fact]
    public async Task Return_only_complete_measurements_with_approved_attribution()
    {
        var ct = TestContext.Current.CancellationToken;
        FleetRoutePreview value = new("ok", 1200, 100, "driving", "regional-v1", "Local attribution");
        var grant = Grant(new Provider(_ => Task.FromResult(value)));
        (await FleetTripRouting.EstimateAsync(grant, Stops, ct)).ShouldBe(value);
        value = value with { Attribution = Marker };
        (await FleetTripRouting.EstimateAsync(grant, Stops, ct)).ShouldBe(new FleetRoutePreview("unavailable"));
        value = value with { Attribution = grant.Attribution, DurationSeconds = null };
        (await FleetTripRouting.EstimateAsync(grant, Stops, ct)).ShouldBe(new FleetRoutePreview("unavailable"));
        value = value with { Status = "no-route", Attribution = Marker };
        (await FleetTripRouting.EstimateAsync(grant, Stops, ct)).ShouldBe(new FleetRoutePreview("no-route"));
    }

    private sealed class BrokenApproval : IFleetTripRouteApproval
    {
        public FleetTripRouteGrant? Resolve(FleetTripRouteScope scope, IReadOnlyList<FleetRouteStop> stops) =>
            throw new InvalidOperationException(Marker);
    }

    private sealed class Provider(Func<CancellationToken, Task<FleetRoutePreview>> respond) : IFleetRouteProvider
    {
        public Task<FleetRoutePreview> PreviewAsync(FleetRouteRequest request, CancellationToken ct) => respond(ct);
    }
}
