using Npgsql;
using System.Net;
using System.Text.Json;
using GhaylFleet.Framework.Core.Exceptions;
using GhaylFleet.Modules.Auditing.Contracts;
using GhaylFleet.Modules.Auditing.Persistence;
using GhaylFleet.Modules.Fleet.Contracts;
using GhaylFleet.Modules.Fleet.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Shouldly;
using Xunit;

namespace Fleet.Tests;

[Collection("fleet-postgres")]
public sealed class FleetFuelCardReviewPersistenceTests(FleetDatabaseFixture database)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private static string Tenant() => "review-" + Guid.NewGuid().ToString("N");

    private async Task<(string Tenant, Guid Owner, Guid Vehicle, ReviewFleetFuelCardRequest Match)> SeedAsync()
    {
        string tenant = Tenant();
        var owner = Guid.NewGuid();
        await using var seed = database.Open(tenant, permissions: [FleetPermissions.Manage, FleetPermissions.Dispatch]);
        var vehicle = await seed.Service.CreateVehicleAsync(
            new("CARD", "REG-CARD", "Make", "Model", 2025, UnitId: owner), Ct);
        await seed.Service.CreateFuelEntryAsync(new(vehicle.Id, database.Clock.GetUtcNow().AddHours(-1), 120, 12, 3), Ct);
        await seed.Service.ImportFuelCardEvidenceAsync(
            [new("demo", "Synthetic-Private-Marker", "CARD", "2026-12-05T08:00:00Z", "3", "OMR", "12", "120")], false, Ct);
        var evidence = await seed.Db.FuelCardTransactions.SingleAsync(Ct);
        var preview = await seed.Service.GetFuelCardReviewAsync(evidence.Id, Ct);
        preview.Latest.ShouldBeNull();
        preview.CandidateStatus.ShouldBe("single");
        var candidate = preview.Candidates.Single();
        return (tenant, owner, vehicle.Id, new(evidence.Id, preview.EvidenceRevision, preview.VehicleRevision,
            0, null, Guid.NewGuid(), "match", "verified", candidate.FuelEntryId, candidate.Revision));
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Compensation_retry_rejection_reopen_and_rematch_preserve_one_cost_and_value_free_audit()
    {
        var (tenant, owner, _, match) = await SeedAsync();
        await using var session = database.Open(tenant, units: [owner], permissions: [FleetPermissions.Manage]);
        var first = await session.Service.ReviewFuelCardAsync(match, Ct);
        var unmatch = match with
        {
            RequestId = Guid.NewGuid(), ExpectedSequence = 1, PreviousDecisionId = first.Id, Action = "unmatch",
            Reason = "wrong-link", FuelEntryId = null, FuelRevision = null
        };
        var second = await session.Service.ReviewFuelCardAsync(unmatch, Ct);
        second.State.ShouldBe("unmatched");
        (await session.Service.ReviewFuelCardAsync(match, Ct)).ShouldBe(first);
        await Should.ThrowAsync<CustomException>(() => session.Service.ReviewFuelCardAsync(
            match with { RequestId = Guid.NewGuid() }, Ct));
        await Should.ThrowAsync<CustomException>(() => session.Service.ReviewFuelCardAsync(match with { Reason = "duplicate" }, Ct));
        var reject = unmatch with
        {
            RequestId = Guid.NewGuid(), ExpectedSequence = 2, PreviousDecisionId = second.Id,
            Action = "reject", Reason = "disputed"
        };
        var third = await session.Service.ReviewFuelCardAsync(reject, Ct);
        var fourth = await session.Service.ReviewFuelCardAsync(reject with
        {
            RequestId = Guid.NewGuid(), ExpectedSequence = 3, PreviousDecisionId = third.Id,
            Action = "correct", Reason = "reopen"
        }, Ct);
        var fifth = await session.Service.ReviewFuelCardAsync(match with
        {
            RequestId = Guid.NewGuid(), ExpectedSequence = 4, PreviousDecisionId = fourth.Id
        }, Ct);
        (await session.Service.GetFuelCardReviewAsync(match.EvidenceId, Ct)).Latest.ShouldBe(fifth);
        var page = await session.Service.GetFuelCardHistoryAsync(match.EvidenceId, null, Ct);
        page.Items.Select(x => x.Sequence).ShouldBe(new[] { 5, 4, 3, 2, 1 });
        page.Items.Select(x => x.Reason).ShouldBe(new[] { "verified", "reopen", "disputed", "wrong-link", "verified" });
        page.BeforeSequence.ShouldBeNull();
        var older = await session.Service.GetFuelCardHistoryAsync(match.EvidenceId, 3, Ct);
        older.Items.Select(x => x.Sequence).ShouldBe(new[] { 2, 1 });

        await using var read = database.Open(tenant);
        var history = await read.Db.FuelCardDecisions.OrderBy(x => x.Sequence).ToArrayAsync(Ct);
        history.Select(x => x.State).ShouldBe(new[] { "matched", "unmatched", "rejected", "unmatched", "matched" });
        history[0].FuelEntryId.ShouldBe(match.FuelEntryId);
        history.Skip(1).Select(x => x.PreviousDecisionId).ShouldBe(history.Take(4).Select(x => (Guid?)x.Id));
        var activity = await read.Db.Activity.Where(x => x.EntityType == "fuel-card-decision").ToArrayAsync(Ct);
        activity.Length.ShouldBe(5);
        activity.All(x => x.Summary.Length == 0 && x.UnitId == owner &&
            history.Any(d => d.Id == x.EntityId && d.Action == x.Action && d.CreatedBy == x.CreatedBy)).ShouldBeTrue();
        (await read.Db.FuelEntries.CountAsync(Ct)).ShouldBe(1);
        (await read.Service.GetCostSummaryAsync(new(), Ct)).TotalCost.ShouldBe(3);
        var decisionUpdate = await Should.ThrowAsync<PostgresException>(() => read.Db.FuelCardDecisions
            .Where(x => x.Id == first.Id).ExecuteUpdateAsync(change => change.SetProperty(x => x.Revision, 2), Ct));
        decisionUpdate.SqlState.ShouldBe("55000");
        var evidenceDelete = await Should.ThrowAsync<PostgresException>(() => read.Db.FuelCardTransactions
            .Where(x => x.Id == match.EvidenceId).ExecuteDeleteAsync(Ct));
        evidenceDelete.SqlState.ShouldBe("55000");
        read.Db.Remove(history[0]);
        await Should.ThrowAsync<InvalidOperationException>(() => read.Db.SaveChangesAsync(Ct));
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Revocation_transfer_retirement_and_temporary_use_never_authorize_replay()
    {
        var (tenant, owner, vehicle, match) = await SeedAsync();
        await using var original = database.Open(tenant, units: [owner], permissions: [FleetPermissions.Manage]);
        await original.Service.ReviewFuelCardAsync(match, Ct);
        var linked = (await original.Service.GetReviewedFuelCardsAsync(vehicle, 1, null, Ct)).Items.Single();
        linked.State.ShouldBe("matched");
        linked.Sequence.ShouldBe(1);
        linked.EvidenceId.ShouldBe(match.EvidenceId);
        await using var anotherTenant = database.Open(Guid.NewGuid().ToString("N"), permissions: [FleetPermissions.Manage]);
        await Should.ThrowAsync<CustomException>(() => anotherTenant.Service.GetFuelCardHistoryAsync(match.EvidenceId, null, Ct));
        await using var staleAll = database.Open(tenant, permissions: [FleetPermissions.Manage],
            freshPermissions: [FleetPermissions.Manage]);
        (await Should.ThrowAsync<CustomException>(() => staleAll.Service.GetFuelCardReviewAsync(match.EvidenceId, Ct)))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        await Should.ThrowAsync<ForbiddenException>(() => database.RunAsync(tenant,
            s => s.ReviewFuelCardAsync(match, Ct), [owner], [FleetPermissions.View]));
        var crossTenant = await Should.ThrowAsync<CustomException>(() => database.RunAsync(Tenant(),
            s => s.GetFuelCardReviewAsync(match.EvidenceId, Ct), permissions: [FleetPermissions.Manage]));
        crossTenant.StatusCode.ShouldBe(HttpStatusCode.NotFound);

        var borrower = Guid.NewGuid();
        var now = database.Clock.GetUtcNow();
        await database.RunAsync(tenant, s => s.CreateAssignmentAsync(new(vehicle, borrower, now.AddHours(-1), now.AddHours(1)), Ct));
        var temporary = await Should.ThrowAsync<CustomException>(() => database.RunAsync(tenant,
            s => s.GetFuelCardReviewAsync(match.EvidenceId, Ct), [borrower], [FleetPermissions.Manage]));
        temporary.StatusCode.ShouldBe(HttpStatusCode.NotFound);

        // Simulate current owner/status changes independently of assignment scheduling.
        await using var changes = database.Open(tenant, permissions: [FleetPermissions.Manage]);
        var row = await changes.Db.Vehicles.SingleAsync(Ct);
        row.TechnicalStatus = "retired";
        row.Revision++;
        await changes.Db.SaveChangesAsync(Ct);
        (await Should.ThrowAsync<CustomException>(() => original.Service.ReviewFuelCardAsync(match, Ct)))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        row.TechnicalStatus = "ready";
        row.UnitId = Guid.NewGuid();
        row.Revision++;
        await changes.Db.SaveChangesAsync(Ct);
        (await Should.ThrowAsync<CustomException>(() => original.Service.ReviewFuelCardAsync(match, Ct)))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        await Should.ThrowAsync<CustomException>(() => changes.Service.GetFuelCardReviewAsync(match.EvidenceId, Ct));
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Concurrent_reviews_cannot_claim_the_same_entry_twice()
    {
        var (tenant, _, _, match) = await SeedAsync();
        await using var session = database.Open(tenant, permissions: [FleetPermissions.Manage]);
        await session.Service.ImportFuelCardEvidenceAsync(
            [new("demo", "Second-Ref", "CARD", "2026-12-05T08:00:00Z", "3", "OMR", "12", "120")], false, Ct);
        var other = await session.Db.FuelCardTransactions.SingleAsync(x => x.Id != match.EvidenceId, Ct);

        async Task<bool> TryAsync(ReviewFleetFuelCardRequest request)
        {
            try
            {
                await database.RunAsync(tenant, s => s.ReviewFuelCardAsync(request, Ct), permissions: [FleetPermissions.Manage]);
                return true;
            }
            catch (CustomException ex) when (ex.StatusCode == HttpStatusCode.Conflict)
            {
                return false;
            }
        }

        var results = await Task.WhenAll(TryAsync(match), TryAsync(match with { RequestId = Guid.NewGuid() }),
            TryAsync(match with { EvidenceId = other.Id, RequestId = Guid.NewGuid() }));
        results.Count(x => x).ShouldBe(1);
        var winner = await session.Db.FuelCardDecisions.SingleAsync(Ct);
        (await session.Db.FuelCardReviewHeads.SingleAsync(Ct)).DecisionId.ShouldBe(winner.Id);
        var loser = winner.EvidenceId == other.Id ? match.EvidenceId : other.Id;
        (await session.Service.GetFuelCardReviewAsync(loser, Ct)).CandidateStatus.ShouldBe("conflict");
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Historical_ambiguity_requires_a_reviewed_selection_and_correction_preserves_both_links()
    {
        var (tenant, owner, vehicle, match) = await SeedAsync();
        // Ordinary Fleet entry creation blocks exact duplicates. Simulate ambiguous
        // imported history directly so this test never weakens normal entry validation.
        var other = new FleetFuelEntry
        {
            TenantId = tenant, UnitId = owner, VehicleId = vehicle, Revision = 1,
            FilledOnUtc = database.Clock.GetUtcNow().AddHours(-1), CreatedOnUtc = database.Clock.GetUtcNow(),
            OdometerKm = 120, Litres = 12, TotalCost = 3
        };
        await using (var seed = database.Open(tenant))
        {
            seed.Db.FuelEntries.Add(other);
            await seed.Db.SaveChangesAsync(Ct);
        }

        var publisher = new CapturingPublisher();
        await using var session = database.Open(tenant, permissions: [FleetPermissions.Manage],
            interceptor: new AuditingSaveChangesInterceptor(publisher, database.Clock));
        var preview = await session.Service.GetFuelCardReviewAsync(match.EvidenceId, Ct);
        preview.CandidateStatus.ShouldBe("ambiguous");
        preview.Candidates.Count.ShouldBe(2);
        preview.Latest.ShouldBeNull();
        await Should.ThrowAsync<CustomException>(() => session.Service.ReviewFuelCardAsync(match with { FuelRevision = 2 }, Ct));
        var original = await session.Service.ReviewFuelCardAsync(match, Ct);
        var corrected = await session.Service.ReviewFuelCardAsync(match with
        {
            RequestId = Guid.NewGuid(), ExpectedSequence = 1, PreviousDecisionId = original.Id,
            Action = "correct", Reason = "wrong-link", FuelEntryId = other.Id
        }, Ct);
        corrected.FuelEntryId.ShouldBe(other.Id);
        (await session.Service.ReviewFuelCardAsync(match, Ct)).ShouldBe(original);
        (await session.Db.FuelCardReviewHeads.SingleAsync(Ct)).FuelEntryId.ShouldBe(other.Id);
        (await session.Db.FuelCardDecisions.SingleAsync(x => x.Id == original.Id, Ct)).FuelEntryId.ShouldBe(match.FuelEntryId);
        var diffs = publisher.Events.Select(x => x.Payload).OfType<EntityChangeEventPayload>().ToArray();
        diffs.ShouldContain(x => x.EntityName == nameof(FleetActivity));
        diffs.ShouldNotContain(x => x.EntityName == nameof(FleetFuelCardDecision) || x.EntityName == nameof(FleetFuelCardReviewHead));
        JsonSerializer.Serialize(diffs).ShouldNotContain("Synthetic-Private-Marker");
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Failed_commit_rolls_back_history_head_and_activity_together()
    {
        var (tenant, _, _, match) = await SeedAsync();
        await using var failing = database.Open(tenant, permissions: [FleetPermissions.Manage], interceptor: new FailAfterSave());
        await Should.ThrowAsync<InvalidOperationException>(() => failing.Service.ReviewFuelCardAsync(match, Ct));
        await using var read = database.Open(tenant);
        (await read.Db.FuelCardDecisions.AnyAsync(Ct)).ShouldBeFalse();
        (await read.Db.FuelCardReviewHeads.AnyAsync(Ct)).ShouldBeFalse();
        (await read.Db.Activity.AnyAsync(x => x.EntityType == "fuel-card-decision", Ct)).ShouldBeFalse();
        (await read.Service.ReviewFuelCardAsync(match, Ct)).Sequence.ShouldBe(1);
    }

    private sealed class FailAfterSave : SaveChangesInterceptor
    {
        public override ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData eventData, int result,
            CancellationToken cancellationToken = default) => throw new InvalidOperationException("Simulated failure before commit.");
    }

    private sealed class CapturingPublisher : IAuditPublisher
    {
        public List<IAuditEvent> Events { get; } = [];
        public IAuditScope CurrentScope => throw new NotSupportedException();

        public ValueTask PublishAsync(IAuditEvent auditEvent, CancellationToken ct = default)
        {
            Events.Add(auditEvent);
            return ValueTask.CompletedTask;
        }
    }
}
