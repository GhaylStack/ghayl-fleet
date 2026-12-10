using GhaylFleet.Framework.Core.Exceptions;
using GhaylFleet.Modules.Auditing.Contracts;
using GhaylFleet.Modules.Fleet.Contracts;
using GhaylFleet.Modules.Fleet.Data;
using GhaylFleet.Modules.Fleet.Domain;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using Xunit;

namespace Fleet.Tests;

public sealed class FleetFuelCardReviewTests
{
    private static ReviewFleetFuelCardRequest Match() =>
        new(Guid.NewGuid(), 1, 2, 0, null, Guid.NewGuid(), "match", "verified", Guid.NewGuid(), 1);

    [Fact]
    public void Only_explicit_transitions_with_exact_predecessors_are_accepted()
    {
        var match = Match();
        FleetFuelCardReview.NextState(match, null).ShouldBe("matched");
        var prior = new FleetFuelCardDecision { Sequence = 1, State = "matched", FuelEntryId = match.FuelEntryId };
        var next = match with { ExpectedSequence = 1, PreviousDecisionId = prior.Id, Action = "correct", Reason = "wrong-link" };
        Should.Throw<CustomException>(() => FleetFuelCardReview.NextState(match, prior));
        Should.Throw<CustomException>(() => FleetFuelCardReview.NextState(next, prior));
        Should.Throw<CustomException>(() => FleetFuelCardReview.NextState(next with { PreviousDecisionId = null }, prior));
        FleetFuelCardReview.NextState(next with { FuelEntryId = Guid.NewGuid() }, prior).ShouldBe("matched");
        var unmatch = next with { Action = "unmatch", FuelEntryId = null, FuelRevision = null };
        FleetFuelCardReview.NextState(unmatch, prior).ShouldBe("unmatched");
        var reject = match with { Action = "reject", Reason = "duplicate", FuelEntryId = null, FuelRevision = null };
        FleetFuelCardReview.NextState(reject, null).ShouldBe("rejected");
        var rejected = new FleetFuelCardDecision { Sequence = 1, State = "rejected" };
        FleetFuelCardReview.NextState(unmatch with
        {
            Action = "correct", Reason = "reopen", PreviousDecisionId = rejected.Id
        }, rejected).ShouldBe("unmatched");
    }

    [Fact]
    public void Malformed_or_free_text_decisions_do_not_echo_the_input()
    {
        var request = Match();
        const string marker = "Synthetic-Private-Marker";
        (request with { Reason = marker }).ToString().ShouldNotContain(marker);
        var error = Should.Throw<CustomException>(() => FleetFuelCardReview.NextState(request with { Reason = marker }, null));
        error.ToString().ShouldNotContain(marker);
        Should.Throw<CustomException>(() => FleetFuelCardReview.NextState(request with { RequestId = Guid.Empty }, null));
        Should.Throw<CustomException>(() => FleetFuelCardReview.NextState(request with { FuelRevision = null }, null));
        Should.Throw<CustomException>(() => FleetFuelCardReview.NextState(request with { Action = "reject" }, null));
    }

    [Fact]
    public void Retry_identity_includes_actor_request_shape_and_all_expected_revisions()
    {
        var request = Match();
        var actor = Guid.NewGuid();
        var row = new FleetFuelCardDecision
        {
            EvidenceId = request.EvidenceId, EvidenceRevision = 1, VehicleRevision = 2, Sequence = 1,
            RequestId = request.RequestId, ReviewerId = actor, Action = "match", Reason = "verified",
            FuelEntryId = request.FuelEntryId, FuelRevision = 1
        };
        row.Replays(request, actor).ShouldBeTrue();
        row.Replays(request, Guid.NewGuid()).ShouldBeFalse();
        row.Replays(request with { FuelRevision = 2 }, actor).ShouldBeFalse();
        row.Replays(request with { VehicleRevision = 3 }, actor).ShouldBeFalse();
        row.Replays(request with { EvidenceRevision = 2 }, actor).ShouldBeFalse();
        row.Replays(request with { Reason = "duplicate" }, actor).ShouldBeFalse();
    }

    [Fact]
    public void Match_requires_exact_liquid_fuel_facts_and_an_optional_consistent_odometer()
    {
        var evidence = new FleetFuelCardTransaction
        {
            VehicleId = Guid.NewGuid(), UnitId = Guid.NewGuid(), Currency = "OMR", Amount = 3.25m,
            Litres = 12.345m, OccurredOnUtc = DateTimeOffset.UnixEpoch
        };
        var fuel = new FleetFuelEntry
        {
            VehicleId = evidence.VehicleId, UnitId = evidence.UnitId, TotalCost = evidence.Amount,
            Litres = evidence.Litres, FilledOnUtc = evidence.OccurredOnUtc, OdometerKm = 120
        };
        FleetFuelCardReview.Consistent(evidence, fuel, "OMR").ShouldBeTrue();
        FleetFuelCardReview.Consistent(evidence, fuel, "USD").ShouldBeFalse();
        evidence.OdometerKm = 119;
        FleetFuelCardReview.Consistent(evidence, fuel, "OMR").ShouldBeFalse();
        evidence.OdometerKm = 120;
        fuel.FilledOnUtc = fuel.FilledOnUtc.AddSeconds(1);
        FleetFuelCardReview.Consistent(evidence, fuel, "OMR").ShouldBeFalse();
        fuel.FilledOnUtc = evidence.OccurredOnUtc;
        fuel.Litres += 0.001m;
        FleetFuelCardReview.Consistent(evidence, fuel, "OMR").ShouldBeFalse();
    }

    [Fact]
    public void Model_scopes_links_enforces_uniqueness_and_blocks_tracked_history_mutations()
    {
        using var db = new FleetDbContextFactory().CreateDbContext([]);
        var decision = db.Model.FindEntityType(typeof(FleetFuelCardDecision)).ShouldNotBeNull();
        var head = db.Model.FindEntityType(typeof(FleetFuelCardReviewHead)).ShouldNotBeNull();
        foreach (var entity in new[] { decision, head })
        {
            typeof(IAuditExempt).IsAssignableFrom(entity.ClrType).ShouldBeTrue();
            entity.FindAnnotation("Finbuckle:MultiTenant").ShouldNotBeNull();
            entity.GetForeignKeys().All(fk => fk.DeleteBehavior == DeleteBehavior.Restrict &&
                fk.Properties.Any(p => p.Name == "TenantId")).ShouldBeTrue();
        }

        decision.GetIndexes().ShouldContain(i => i.IsUnique && i.Properties.Select(p => p.Name)
            .SequenceEqual(new[] { "TenantId", "EvidenceId", "Sequence" }));
        decision.GetIndexes().ShouldContain(i => i.IsUnique && i.Properties.Select(p => p.Name)
            .SequenceEqual(new[] { "TenantId", "RequestId" }));
        head.GetIndexes().ShouldContain(i => i.IsUnique && i.Properties.Select(p => p.Name)
            .SequenceEqual(new[] { "TenantId", "FuelEntryId" }));
        var row = new FleetFuelCardDecision { TenantId = "design", EvidenceId = Guid.NewGuid() };
        db.Attach(row);
        db.Entry(row).Property(x => x.Reason).CurrentValue = "rewrite";
        Should.Throw<InvalidOperationException>(() => db.SaveChanges()).Message.ShouldContain("must be preserved");
        db.Remove(row);
        Should.Throw<InvalidOperationException>(() => db.SaveChanges()).Message.ShouldContain("must be preserved");
    }
}
