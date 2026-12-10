using GhaylFleet.Modules.Fleet.Contracts;
using GhaylFleet.Modules.Fleet.Domain;
using Shouldly;
using Xunit;

namespace Fleet.Tests;

public sealed class FleetMaintenanceOutlookTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 5, 9, 0, 0, TimeSpan.Zero);

    private static FleetOutlookEvidenceDto Example() => new(
        Now, Now.AddDays(-90),
        new(Guid.NewGuid(), 2, Guid.NewGuid(), 8, true, false, true, new(2026, 12, 6), 250, 50, 200, 25),
        [
            new(Guid.NewGuid(), 2, Now.AddDays(-10), 100, Now.AddDays(-9), 120),
            new(Guid.NewGuid(), 3, Now.AddDays(-6), 120, Now.AddDays(-5), 150),
            new(Guid.NewGuid(), 4, Now.AddDays(-1), 150, Now, 200)
        ],
        [new(Guid.NewGuid(), 1, Now.AddDays(-4), 150)]);

    private static void Abstains(FleetOutlookEvidenceDto input, string status)
    {
        var result = FleetMaintenanceOutlook.Evaluate(input);
        result.OdometerStatus.ShouldBe(status);
        result.OdometerProjection.ShouldBeNull();
        result.AiStatus.ShouldBe("unavailable");
    }

    [Fact]
    public void Reproducible_crossing_includes_idle_time_and_preserves_every_citation()
    {
        var input = Example();
        var result = FleetMaintenanceOutlook.Evaluate(input);
        result.ShouldBe(FleetMaintenanceOutlook.Evaluate(input));
        result.Method.ShouldBe("elapsed-distance-v1");
        result.OdometerStatus.ShouldBe("estimated");
        result.Evidence.ShouldBe(input);
        result.Evidence.Rule.NextDueDate.ShouldBe(new DateOnly(2026, 12, 6));
        result.Evidence.Rule.NextDueEngineHours.ShouldBe(50);
        result.Evidence.Rule.HasActiveWorkOrder.ShouldBeTrue();
        result.AiStatus.ShouldBe("unavailable");
        var projection = result.OdometerProjection.ShouldNotBeNull();
        projection.ObservedKm.ShouldBe(100);
        projection.MeanKmPerElapsedDay.ShouldBe(10);
        projection.EstimatedThresholdUtc.ShouldBe(Now.AddDays(5));
        FleetMaintenanceOutlook.Evaluate(input with { Maintenance = [], AsOfUtc = Now.AddDays(1) })
            .OdometerProjection.ShouldBe(projection);
    }

    [Fact]
    public void Changed_or_revoked_evidence_fails_exact_revalidation()
    {
        var input = Example();
        FleetMaintenanceOutlook.SameSources(input, input with { Trips = input.Trips.ToArray() }).ShouldBeTrue();
        FleetMaintenanceOutlook.SameSources(input, input with { Maintenance = [] }).ShouldBeFalse();
        FleetMaintenanceOutlook.SameSources(input, input with { Rule = input.Rule with { RuleRevision = 3 } }).ShouldBeFalse();
        FleetMaintenanceOutlook.SameSources(input, input with { Rule = input.Rule with { VehicleRevision = 9 } }).ShouldBeFalse();
        FleetMaintenanceOutlook.SameSources(input, input with
        {
            Trips = [input.Trips[0] with { Revision = 9 }, input.Trips[1], input.Trips[2]]
        }).ShouldBeFalse();
        FleetMaintenanceOutlook.SameSources(input, input with
        {
            Maintenance = [input.Maintenance[0] with { CompletedKm = 149 }]
        }).ShouldBeFalse();
    }

    [Fact]
    public void Recorded_threshold_and_inactive_states_do_not_emit_a_crossing()
    {
        var input = Example();
        Abstains(input with { Rule = input.Rule with { Enabled = false } }, "inactive");
        Abstains(input with { Rule = input.Rule with { Retired = true } }, "inactive");
        Abstains(input with { Rule = input.Rule with { NextDueOdometerKm = null } }, "no-distance-threshold");
        Abstains(input with { Rule = input.Rule with { NextDueOdometerKm = 200 } }, "threshold-reached");
        Abstains(input with { Rule = input.Rule with { NextDueOdometerKm = 301 } }, "beyond-observed-horizon");
    }

    [Fact]
    public void Rejects_partial_stale_or_excessive_coverage()
    {
        var input = Example();
        Abstains(input with { Trips = [] }, "too-few-trips");
        Abstains(input with { Trips = Enumerable.Repeat(input.Trips[0], 257).ToArray() }, "coverage-limit");
        Abstains(input with { AsOfUtc = Now.AddDays(8) }, "stale-history");
        Abstains(input with { AsOfUtc = Now.AddDays(5) }, "needs-new-reading");
        Abstains(input with { AsOfUtc = Now.AddMinutes(-1) }, "conflicting-readings");
        Abstains(input with { Rule = input.Rule with { OdometerKm = 201 } }, "current-reading-mismatch");
        Abstains(input with
        {
            Trips = [input.Trips[0] with { StartedOnUtc = Now.AddDays(-7), CompletedOnUtc = Now.AddDays(-6) },
                input.Trips[1] with { StartedOnUtc = Now.AddDays(-5.5) },
                input.Trips[2] with { CompletedOnUtc = Now.AddHours(-1) }]
        }, "short-history");
    }

    [Fact]
    public void Rejects_missing_duplicate_discontinuous_or_conflicting_measurements()
    {
        var input = Example();
        FleetOutlookEvidenceDto Middle(FleetOutlookTripDto change) =>
            input with { Trips = [input.Trips[0], change, input.Trips[2]] };
        var trip = input.Trips[1];
        Abstains(Middle(trip with { Id = input.Trips[0].Id }), "invalid-source");
        Abstains(Middle(trip with { EndKm = null }), "missing-reading");
        Abstains(Middle(trip with { EndKm = 90 }), "conflicting-readings");
        Abstains(Middle(trip with { StartKm = 121 }), "discontinuous-trips");
        Abstains(Middle(trip with { StartedOnUtc = Now.AddDays(-9.5) }), "discontinuous-trips");
        Abstains(input with { Maintenance = [input.Maintenance[0] with { CompletedKm = null }] }, "missing-reading");
        Abstains(input with { Maintenance = [input.Maintenance[0] with { CompletedKm = 149 }] }, "conflicting-readings");
        Abstains(input with
        {
            Maintenance = [input.Maintenance[0] with { ClosedOnUtc = trip.CompletedOnUtc, CompletedKm = 149 }]
        }, "conflicting-readings");
    }
}
