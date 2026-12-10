using System.Net;
using Microsoft.AspNetCore.Http;
using GhaylFleet.Framework.Core.Exceptions;
using GhaylFleet.Modules.Fleet.Contracts;
using GhaylFleet.Modules.Fleet.Domain;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using Xunit;

namespace Fleet.Tests;

[Collection("fleet-postgres")]
public sealed class FleetFuelCardImportTests(FleetDatabaseFixture database)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private static string Tenant() => "fuel-import-" + Guid.NewGuid().ToString("N");
    private static SaveFleetVehicleRequest Vehicle(string code = "CARD-1", Guid? unit = null) =>
        new(code, "REG-" + code, "Toyota", "Hilux", 2025, OdometerKm: 100, UnitId: unit);
    private static FuelCardImportRow Row(string code = "card-1", string reference = "Ref-001") =>
        new("DEMO", reference, code, "2026-12-05T08:00:00Z", "3.250", "OMR", "12.345", "120.001");

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Preview_is_read_only_and_confirmation_creates_only_evidence_and_audit()
    {
        string tenant = Tenant();
        var unit = Guid.NewGuid();
        var vehicle = await database.RunAsync(tenant, service => service.CreateVehicleAsync(Vehicle(unit: unit), Ct));
        (await database.RunAsync(tenant, service => service.ImportFuelCardEvidenceAsync([Row()], true, Ct),
            [unit], [FleetPermissions.Manage])).ShouldBe(1);
        await using (var preview = database.Open(tenant))
        {
            (await preview.Db.FuelCardTransactions.CountAsync(Ct)).ShouldBe(0);
            (await preview.Db.Activity.CountAsync(x => x.EntityType == "fuel-card-transaction", Ct)).ShouldBe(0);
        }
        (await database.RunAsync(tenant, service => service.ImportFuelCardEvidenceAsync([Row()], false, Ct),
            [unit], [FleetPermissions.Manage])).ShouldBe(1);
        await using var session = database.Open(tenant);
        var evidence = await session.Db.FuelCardTransactions.SingleAsync(Ct);
        evidence.VehicleId.ShouldBe(vehicle.Id);
        evidence.UnitId.ShouldBe(unit);
        evidence.Provider.ShouldBe("demo");
        evidence.TransactionId.ShouldBe("Ref-001");
        evidence.Amount.ShouldBe(3.250m);
        evidence.Litres.ShouldBe(12.345m);
        evidence.OdometerKm.ShouldBe(120.001m);
        evidence.CreatedBy.ShouldNotBeNullOrWhiteSpace();
        var audit = await session.Db.Activity.SingleAsync(x => x.EntityType == "fuel-card-transaction", Ct);
        audit.EntityId.ShouldBe(evidence.Id);
        audit.UnitId.ShouldBe(unit);
        audit.CreatedBy.ShouldBe(evidence.CreatedBy);
        audit.Summary.ShouldBe(string.Empty);
        (await session.Db.FuelEntries.CountAsync(Ct)).ShouldBe(0);
        (await session.Db.Vehicles.SingleAsync(Ct)).OdometerKm.ShouldBe(100m);
        (await database.RunAsync(tenant, service => service.GetCostSummaryAsync(new(), Ct))).TotalCost.ShouldBe(0);
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Shared_import_preview_and_exact_retry_reject_revoked_workspace_scope_or_manage()
    {
        string tenant = Tenant();
        var actor = Guid.NewGuid();
        await using var authorized = database.Open(tenant, permissions: [FleetPermissions.Manage], actor: actor);
        await authorized.Service.CreateVehicleAsync(Vehicle(), Ct);
        await authorized.Service.ImportFuelCardEvidenceAsync([Row()], false, Ct);
        var evidence = await authorized.Db.FuelCardTransactions.SingleAsync(Ct);
        var preview = await authorized.Service.GetFuelCardReviewAsync(evidence.Id, Ct);
        var reject = new ReviewFleetFuelCardRequest(evidence.Id, preview.EvidenceRevision, preview.VehicleRevision,
            0, null, Guid.NewGuid(), "reject", "disputed");
        var receipt = await authorized.Service.ReviewFuelCardAsync(reject, Ct);
        foreach (bool revokedManage in new[] { false, true })
        {
            // The same actor still has cached Manage and AccessAll in both sessions.
            await using var stale = database.Open(tenant, permissions: [FleetPermissions.Manage], actor: actor,
                freshPermissions: revokedManage ? [] : [FleetPermissions.Manage]);
            var denied = revokedManage ? HttpStatusCode.Forbidden : HttpStatusCode.NotFound;
            foreach (bool validateOnly in new[] { true, false })
                (await Should.ThrowAsync<CustomException>(() => stale.Service.ImportFuelCardEvidenceAsync(
                    [Row("CARD-1", "Second")], validateOnly, Ct))).StatusCode.ShouldBe(denied);
            (await Should.ThrowAsync<CustomException>(() => stale.Service.GetFuelCardReviewAsync(evidence.Id, Ct)))
                .StatusCode.ShouldBe(denied);
            (await Should.ThrowAsync<CustomException>(() => stale.Service.ReviewFuelCardAsync(reject, Ct)))
                .StatusCode.ShouldBe(denied);
        }
        (await authorized.Service.ReviewFuelCardAsync(reject, Ct)).ShouldBe(receipt);
        (await authorized.Db.FuelCardDecisions.CountAsync(Ct)).ShouldBe(1);
        (await authorized.Db.FuelCardTransactions.CountAsync(Ct)).ShouldBe(1);
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Import_requires_manage_and_authenticated_matching_tenant()
    {
        string tenant = Tenant();
        await database.RunAsync(tenant, service => service.CreateVehicleAsync(Vehicle(), Ct));
        await Should.ThrowAsync<ForbiddenException>(() => database.RunAsync(tenant,
            service => service.ImportFuelCardEvidenceAsync([Row()], false, Ct), [], [FleetPermissions.View, FleetPermissions.Dispatch]));
        await using var mismatch = database.Open(tenant, callerTenant: Tenant());
        await Should.ThrowAsync<ForbiddenException>(() => mismatch.Service.ImportFuelCardEvidenceAsync([Row()], true, Ct));
        (await mismatch.Db.FuelCardTransactions.CountAsync(Ct)).ShouldBe(0);
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Request_adapter_denies_unprivileged_caller_before_reading_or_validating_body()
    {
        var request = new DefaultHttpContext().Request;
        request.ContentType = "application/json";
        // Deliberately invalid; a transport validation error instead of a
        // permission denial would demonstrate the wrong operation order.
        request.ContentLength = 0;
        await Should.ThrowAsync<ForbiddenException>(() => database.RunAsync(Tenant(),
            service => service.ImportFuelCardRequestAsync(request, true, Ct), [], [FleetPermissions.View]));
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Temporary_assignment_does_not_grant_financial_import_authority()
    {
        string tenant = Tenant();
        var owner = Guid.NewGuid();
        var beneficiary = Guid.NewGuid();
        var vehicle = await database.RunAsync(tenant, service => service.CreateVehicleAsync(Vehicle(unit: owner), Ct));
        var now = database.Clock.GetUtcNow();
        await database.RunAsync(tenant, service => service.CreateAssignmentAsync(
            new(vehicle.Id, beneficiary, now.AddDays(-1), now.AddDays(1)), Ct));
        var failure = await Should.ThrowAsync<CustomException>(() => database.RunAsync(tenant,
            service => service.ImportFuelCardEvidenceAsync([Row()], false, Ct), [beneficiary], [FleetPermissions.Manage]));
        failure.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        await using var session = database.Open(tenant);
        (await session.Db.FuelCardTransactions.CountAsync(Ct)).ShouldBe(0);
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Mixed_batch_with_missing_foreign_or_ineligible_vehicle_writes_nothing()
    {
        string tenant = Tenant();
        await database.RunAsync(tenant, service => service.CreateVehicleAsync(Vehicle(), Ct));
        await database.RunAsync(Tenant(), service => service.CreateVehicleAsync(Vehicle("OTHER"), Ct));
        await database.RunAsync(tenant, service => service.CreateVehicleAsync(Vehicle("EV") with { FuelType = "electric" }, Ct));
        await database.RunAsync(tenant, service => service.CreateVehicleAsync(Vehicle("OLD") with { TechnicalStatus = "retired" }, Ct));
        foreach (string code in new[] { "MISSING", "OTHER", "EV", "OLD" })
            (await Should.ThrowAsync<CustomException>(() => database.RunAsync(tenant,
                service => service.ImportFuelCardEvidenceAsync([Row(), Row(code, "Ref-002")], false, Ct),
                permissions: [FleetPermissions.Manage]))).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        await using var session = database.Open(tenant);
        (await session.Db.FuelCardTransactions.CountAsync(Ct)).ShouldBe(0);
        (await session.Db.Activity.CountAsync(x => x.EntityType == "fuel-card-transaction", Ct)).ShouldBe(0);
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Existing_reference_in_another_unit_rejects_entire_batch_without_row_disclosure()
    {
        string tenant = Tenant();
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        await database.RunAsync(tenant, service => service.CreateVehicleAsync(Vehicle(unit: first), Ct));
        await database.RunAsync(tenant, service => service.CreateVehicleAsync(Vehicle("CARD-2", second), Ct));
        await database.RunAsync(tenant, service => service.ImportFuelCardEvidenceAsync([Row()], false, Ct),
            permissions: [FleetPermissions.Manage]);
        var failure = await Should.ThrowAsync<CustomException>(() => database.RunAsync(tenant,
            service => service.ImportFuelCardEvidenceAsync([Row("CARD-2", "New-001"), Row("CARD-2")], false, Ct),
            [second], [FleetPermissions.Manage]));
        failure.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        failure.MessageKey.ShouldBe("Fleet.FuelCardExistingConflict");
        await using var session = database.Open(tenant);
        (await session.Db.FuelCardTransactions.CountAsync(Ct)).ShouldBe(1);
        (await session.Db.Activity.CountAsync(x => x.EntityType == "fuel-card-transaction", Ct)).ShouldBe(1);
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Concurrent_confirmations_insert_once_and_another_tenant_can_use_same_reference()
    {
        string tenant = Tenant();
        await database.RunAsync(tenant, service => service.CreateVehicleAsync(Vehicle(), Ct));
        async Task<bool> ConfirmAsync()
        {
            try
            {
                return await database.RunAsync(tenant, service => service.ImportFuelCardEvidenceAsync([Row()], false, Ct),
                    permissions: [FleetPermissions.Manage]) == 1;
            }
            catch (CustomException failure) when (failure.MessageKey == "Fleet.FuelCardExistingConflict")
            {
                return false;
            }
        }
        var results = await Task.WhenAll(ConfirmAsync(), ConfirmAsync());
        results.Count(x => x).ShouldBe(1);
        string other = Tenant();
        await database.RunAsync(other, service => service.CreateVehicleAsync(Vehicle(), Ct));
        (await database.RunAsync(other, service => service.ImportFuelCardEvidenceAsync([Row()], false, Ct),
            permissions: [FleetPermissions.Manage])).ShouldBe(1);
        await using var session = database.Open(tenant);
        (await session.Db.FuelCardTransactions.CountAsync(Ct)).ShouldBe(1);
        (await session.Db.Activity.CountAsync(x => x.EntityType == "fuel-card-transaction", Ct)).ShouldBe(1);
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Confirmation_rechecks_current_currency_and_owner_after_preview()
    {
        string tenant = Tenant();
        var owner = Guid.NewGuid();
        var next = Guid.NewGuid();
        var vehicle = await database.RunAsync(tenant, service => service.CreateVehicleAsync(Vehicle(unit: owner), Ct));
        await database.RunAsync(tenant, service => service.ImportFuelCardEvidenceAsync([Row()], true, Ct),
            [owner], [FleetPermissions.Manage]);
        await database.RunAsync(tenant, service => service.UpdateVehicleAsync(vehicle.Id,
            Vehicle(unit: next) with { Revision = vehicle.Revision }, Ct));
        await Should.ThrowAsync<CustomException>(() => database.RunAsync(tenant,
            service => service.ImportFuelCardEvidenceAsync([Row()], false, Ct), [owner], [FleetPermissions.Manage]));
        await database.RunAsync(tenant, service => service.SaveSettingsAsync(
            new("personal", "USD", "Asia/Muscat", "km", "litre", false, false, 30, "Fuel card", 0), Ct));
        await Should.ThrowAsync<CustomException>(() => database.RunAsync(tenant,
            service => service.ImportFuelCardEvidenceAsync([Row()], false, Ct), [next], [FleetPermissions.Manage]));
        await using var session = database.Open(tenant);
        (await session.Db.FuelCardTransactions.CountAsync(Ct)).ShouldBe(0);
    }
}
