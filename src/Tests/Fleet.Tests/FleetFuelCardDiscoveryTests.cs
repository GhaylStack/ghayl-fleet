using System.Net;
using System.Text.Json;
using GhaylFleet.Framework.Core.Context;
using GhaylFleet.Framework.Core.Exceptions;
using GhaylFleet.Modules.Fleet.Contracts;
using GhaylFleet.Modules.Fleet.Data;
using GhaylFleet.Modules.Fleet.Services;
using GhaylFleet.Modules.Identity.Contracts.Services;
using GhaylFleet.Modules.Organizations.Contracts;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using Shouldly;
using Xunit;

namespace Fleet.Tests;

public sealed class FleetFuelCardDiscoveryTests
{
    [Fact]
    public async Task Revoked_manage_denies_discovery_before_any_vehicle_read()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var db = new FleetDbContextFactory().CreateDbContext([]);
        var caller = Substitute.For<ICurrentUser>();
        caller.IsAuthenticated().Returns(true);
        caller.GetTenant().Returns("design");
        caller.GetUserId().Returns(Guid.NewGuid());
        var permissions = Substitute.For<IUserPermissionService>();
        permissions.HasPermissionAsync(Arg.Any<string>(), Arg.Any<string>(), ct).Returns(true);
        permissions.GetActivePermissionsAsync(Arg.Any<string>(), ct).Returns(new[] { FleetPermissions.View });
        var access = new FleetAccess(db, caller, permissions, Substitute.For<IOrganizationParticipants>(), TimeProvider.System);
        var service = new FleetService(db, access, new FleetWriter(db, access, TimeProvider.System), TimeProvider.System);
        await Should.ThrowAsync<ForbiddenException>(() => service.GetPendingFuelCardsAsync(Guid.NewGuid(), 10, null, ct));
        await permissions.Received(1).GetActivePermissionsAsync(Arg.Any<string>(), ct);
        await permissions.DidNotReceiveWithAnyArgs().HasPermissionAsync(default!, default!, ct);
    }

    [Fact]
    public void Pending_query_translates_bounded_tied_continuation_without_private_columns()
    {
        using var db = new FleetDbContextFactory().CreateDbContext([]);
        var vehicle = Guid.NewGuid();
        var cursor = new FuelCardPendingCursor(vehicle, 1, DateTimeOffset.UnixEpoch, Guid.NewGuid());
        string sql = FleetService.PendingFuelCards(db, vehicle, Guid.NewGuid(), 50, cursor).ToQueryString();
        sql.ShouldContain("ORDER BY");
        sql.ShouldContain("LIMIT");
        sql.ShouldContain("EXISTS");
        sql.ShouldContain("unmatched");
        sql.ShouldNotContain("\"Provider\"");
        sql.ShouldNotContain("\"TransactionId\"");
        sql.ShouldNotContain("\"ReviewerId\"");
        sql.ShouldNotContain("\"OdometerKm\"");
        cursor.ToString().ShouldBe(nameof(FuelCardPendingCursor));
        new FuelCardPendingItem(Guid.NewGuid(), DateTimeOffset.UnixEpoch, 5, 2, "OMR")
            .ToString().ShouldBe(nameof(FuelCardPendingItem));
    }

    [Fact]
    public void Reviewed_query_projects_only_current_scoped_summaries_and_bounds_the_page()
    {
        using var db = new FleetDbContextFactory().CreateDbContext([]);
        var vehicle = Guid.NewGuid();
        var cursor = new FuelCardPendingCursor(vehicle, 1, DateTimeOffset.UnixEpoch, Guid.NewGuid());
        string sql = FleetService.ReviewedFuelCards(db, vehicle, Guid.NewGuid(), 1, cursor).ToQueryString();
        sql.ShouldContain("ORDER BY");
        sql.ShouldContain("LIMIT");
        sql.ShouldContain("EXISTS");
        sql.ShouldContain("Sequence");
        foreach (string field in new[] { "Provider", "TransactionId", "ReviewerId", "OdometerKm", "Reason", "RequestId" })
            sql.ShouldNotContain(field);
        Should.Throw<CustomException>(() => FleetService.ReviewedFuelCards(db, vehicle, null, 51, null));
    }

    [Fact]
    public void Page_bounds_reject_empty_and_excessive_requests()
    {
        using var db = new FleetDbContextFactory().CreateDbContext([]);
        foreach (int limit in new[] { 0, -1, 51, int.MaxValue })
            Should.Throw<CustomException>(() => FleetService.PendingFuelCards(db, Guid.NewGuid(), null, limit, null));
    }
}

[Collection("fleet-postgres")]
public sealed class FleetFuelCardDiscoveryPersistenceTests(FleetDatabaseFixture database)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Owner_pages_ties_and_sees_only_new_or_reopened_evidence()
    {
        string tenant = "queue-" + Guid.NewGuid().ToString("N");
        var owner = Guid.NewGuid();
        await using var seed = database.Open(tenant, permissions: [FleetPermissions.Manage]);
        var vehicle = await seed.Service.CreateVehicleAsync(new("CARD", "REG-CARD", "Make", "Model", 2025, UnitId: owner), Ct);
        var other = await seed.Service.CreateVehicleAsync(new("ELSE", "REG-ELSE", "Make", "Model", 2025, UnitId: owner), Ct);
        await seed.Service.ImportFuelCardEvidenceAsync([
            new("demo", "private-one", "CARD", "2026-12-05T08:00:00Z", "3", "OMR", "12", null),
            new("demo", "private-two", "CARD", "2026-12-05T08:00:00Z", "3", "OMR", "12", null),
            new("demo", "private-old", "CARD", "2026-12-04T08:00:00Z", "1", "OMR", "4", null),
            new("demo", "private-other", "ELSE", "2026-12-05T08:00:00Z", "4", "OMR", "14", null)
        ], false, Ct);

        await using var reader = database.Open(tenant, units: [owner], permissions: [FleetPermissions.Manage]);
        var service = reader.Service;
        var all = await service.GetPendingFuelCardsAsync(vehicle.Id, 3, null, Ct);
        all.Next.ShouldBeNull();
        all.Items.Select(x => x.Amount).ShouldBe(new decimal[] { 3, 3, 1 });
        all.Items[0].Currency.ShouldBe("OMR");
        all.Items[0].Litres.ShouldBe(12);
        JsonSerializer.Serialize(all).ShouldNotContain("private-");
        var first = await service.GetPendingFuelCardsAsync(vehicle.Id, 1, null, Ct);
        first.Items.Single().ShouldBe(all.Items[0]);
        var next = first.Next.ShouldNotBeNull();
        var rest = await service.GetPendingFuelCardsAsync(vehicle.Id, 2, next, Ct);
        rest.Items.ShouldBe(all.Items.Skip(1).ToArray());
        rest.Next.ShouldBeNull();
        await Should.ThrowAsync<CustomException>(() => service.GetPendingFuelCardsAsync(other.Id, 1, next, Ct));
        await Should.ThrowAsync<CustomException>(() => service.GetPendingFuelCardsAsync(vehicle.Id, 1,
            next with { VehicleRevision = next.VehicleRevision + 1 }, Ct));

        var review = await service.GetFuelCardReviewAsync(first.Items.Single().EvidenceId, Ct);
        var reject = new ReviewFleetFuelCardRequest(review.EvidenceId, review.EvidenceRevision, review.VehicleRevision,
            0, null, Guid.NewGuid(), "reject", "disputed");
        var decision = await service.ReviewFuelCardAsync(reject, Ct);
        (await service.GetPendingFuelCardsAsync(vehicle.Id, 3, null, Ct)).Items.ShouldBe(rest.Items);
        await service.ReviewFuelCardAsync(reject with
        {
            RequestId = Guid.NewGuid(), PreviousDecisionId = decision.Id, ExpectedSequence = decision.Sequence,
            Action = "correct", Reason = "reopen"
        }, Ct);
        (await service.GetPendingFuelCardsAsync(vehicle.Id, 3, null, Ct)).Items.ShouldBe(all.Items);

        var nextReview = await service.GetFuelCardReviewAsync(rest.Items[0].EvidenceId, Ct);
        await service.ReviewFuelCardAsync(reject with
        {
            EvidenceId = nextReview.EvidenceId, EvidenceRevision = nextReview.EvidenceRevision, RequestId = Guid.NewGuid()
        }, Ct);
        var reviewed = await service.GetReviewedFuelCardsAsync(vehicle.Id, 1, null, Ct);
        var reopened = reviewed.Items.Single();
        reopened.EvidenceId.ShouldBe(review.EvidenceId);
        reopened.State.ShouldBe("unmatched");
        reopened.Sequence.ShouldBe(2);
        var cursor = reviewed.Next.ShouldNotBeNull();
        var final = await service.GetReviewedFuelCardsAsync(vehicle.Id, 1, cursor, Ct);
        final.Items.Single().State.ShouldBe("rejected");
        final.Items.Single().EvidenceId.ShouldBe(nextReview.EvidenceId);
        final.Next.ShouldBeNull();
        (await service.GetReviewedFuelCardsAsync(other.Id, 1, null, Ct)).Items.ShouldBeEmpty();
        await Should.ThrowAsync<CustomException>(() => service.GetReviewedFuelCardsAsync(other.Id, 1, cursor, Ct));
        await Should.ThrowAsync<CustomException>(() => service.GetReviewedFuelCardsAsync(vehicle.Id, 1,
            cursor with { VehicleRevision = cursor.VehicleRevision + 1 }, Ct));
        string json = JsonSerializer.Serialize(reviewed);
        json.ShouldNotContain("private-");
        json.ShouldNotContain("ReviewerId");
        json.ShouldNotContain("FuelEntryId");
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Unauthorized_owners_cannot_even_discover_an_empty_queue()
    {
        string tenant = "queue-" + Guid.NewGuid().ToString("N");
        await using var seed = database.Open(tenant, permissions: [FleetPermissions.Manage]);
        var vehicle = await seed.Service.CreateVehicleAsync(new("OWN", "REG-OWN", "Make", "Model", 2025, UnitId: Guid.NewGuid()), Ct);
        var shared = await seed.Service.CreateVehicleAsync(new("SHARED", "REG-SHARED", "Make", "Model", 2025), Ct);
        await using var wrong = database.Open(tenant, units: [Guid.NewGuid()], permissions: [FleetPermissions.Manage]);
        await using var revoked = database.Open(tenant, permissions: [FleetPermissions.Manage], freshPermissions: []);
        await using var foreign = database.Open("other-" + Guid.NewGuid().ToString("N"), permissions: [FleetPermissions.Manage]);
        foreach (var id in new[] { vehicle.Id, shared.Id })
        {
            (await Should.ThrowAsync<CustomException>(() => wrong.Service.GetPendingFuelCardsAsync(id, 10, null, Ct)))
                .StatusCode.ShouldBe(HttpStatusCode.NotFound);
            await Should.ThrowAsync<ForbiddenException>(() => revoked.Service.GetPendingFuelCardsAsync(id, 10, null, Ct));
            await Should.ThrowAsync<ForbiddenException>(() => revoked.Service.GetReviewedFuelCardsAsync(id, 10, null, Ct));
            (await Should.ThrowAsync<CustomException>(() => wrong.Service.GetReviewedFuelCardsAsync(id, 10, null, Ct)))
                .StatusCode.ShouldBe(HttpStatusCode.NotFound);
            (await Should.ThrowAsync<CustomException>(() => foreign.Service.GetReviewedFuelCardsAsync(id, 10, null, Ct)))
                .StatusCode.ShouldBe(HttpStatusCode.NotFound);
            (await Should.ThrowAsync<CustomException>(() => foreign.Service.GetPendingFuelCardsAsync(id, 10, null, Ct)))
                .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        }
        (await seed.Service.GetPendingFuelCardsAsync(shared.Id, 10, null, Ct)).Items.ShouldBeEmpty();
    }
}
