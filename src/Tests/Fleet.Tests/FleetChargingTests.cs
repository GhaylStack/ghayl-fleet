using System.Net;
using System.Text.Json;
using GhaylFleet.Framework.Core.Exceptions;
using GhaylFleet.Modules.Fleet.Contracts;
using GhaylFleet.Modules.Fleet.Data;
using GhaylFleet.Modules.Fleet.Domain;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Shouldly;
using Xunit;

namespace Fleet.Tests;

public sealed class FleetChargingContractTests
{
    [Fact]
    public void Charging_input_requires_an_explicit_zone_and_rejects_unrelated_units()
    {
        const string json = """
            {"startedOnUtc":"2026-12-05T08:00:00+04:00","endedOnUtc":"2026-12-05T05:00:00Z","energyKwh":1,
             "vehicleId":"11111111-1111-1111-1111-111111111111","transactionId":"22222222-2222-2222-2222-222222222222",
             "currency":"OMR","totalCost":0}
            """;
        var parsed = JsonSerializer.Deserialize<CreateFleetChargingRequest>(json, JsonSerializerOptions.Web).ShouldNotBeNull();
        parsed.StartedOnUtc.Offset.ShouldBe(TimeSpan.FromHours(4));
        parsed.TotalCost.ShouldBe(0m);
        Should.Throw<JsonException>(() => JsonSerializer.Deserialize<CreateFleetChargingRequest>(
            json.Replace("+04:00", string.Empty, StringComparison.Ordinal), JsonSerializerOptions.Web));
        Should.Throw<JsonException>(() => JsonSerializer.Deserialize<CreateFleetChargingRequest>(
            json.Replace("energyKwh", "litres", StringComparison.Ordinal), JsonSerializerOptions.Web));
    }

    [Fact]
    public void Charging_keys_include_the_tenant_and_revisions_are_distinct_from_current_costs()
    {
        using var db = new FleetDbContextFactory().CreateDbContext([]);
        var current = db.Model.FindEntityType(typeof(FleetChargingEvent)).ShouldNotBeNull();
        var history = db.Model.FindEntityType(typeof(FleetChargingRevision)).ShouldNotBeNull();
        current.GetIndexes().Any(i => i.IsUnique && i.Properties.Select(p => p.Name)
            .SequenceEqual(new[] { "TenantId", "TransactionId" })).ShouldBeTrue();
        history.GetIndexes().Any(i => i.IsUnique && i.Properties.Select(p => p.Name)
            .SequenceEqual(new[] { "TenantId", "EventId", "EventRevision" })).ShouldBeTrue();
        foreach (var entity in new[] { current, history })
        {
            entity.GetForeignKeys().Single().Properties[0].Name.ShouldBe("TenantId");
            entity.FindProperty("EnergyKwh").ShouldNotBeNull().GetScale().ShouldBe(3);
            entity.FindProperty("TotalCost").ShouldNotBeNull().GetScale().ShouldBe(3);
            entity.FindProperty("Litres").ShouldBeNull();
        }
    }
}

[Collection("fleet-postgres")]
public sealed class FleetChargingTests(FleetDatabaseFixture database)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private DateTimeOffset Now => database.Clock.GetUtcNow();
    private static string Tenant() => "charge-" + Guid.NewGuid().ToString("N");

    private Task<FleetVehicleDto> VehicleAsync(string tenant, string fuel = "electric", Guid? unit = null,
        string code = "EV1", string status = "ready") => database.RunAsync(tenant, s => s.CreateVehicleAsync(
            new(code, "REG-" + code, "Fleet", "Car", 2025, FuelType: fuel, UnitId: unit, TechnicalStatus: status), Ct));

    private CreateFleetChargingRequest Entry(Guid vehicle) => new(vehicle, Guid.NewGuid(),
        Now.AddHours(-2).ToOffset(TimeSpan.FromHours(4)).AddTicks(7), Now.AddHours(-1), 12.345m, 2.125m, " omr ", " Depot 50% ");

    private static CorrectFleetChargingRequest Correction(FleetChargingEventDto entry) =>
        new(entry.Revision, " Meter receipt ", entry.StartedOnUtc.ToOffset(TimeSpan.FromMinutes(entry.StartOffsetMinutes)),
            entry.EndedOnUtc.ToOffset(TimeSpan.FromMinutes(entry.EndOffsetMinutes)), entry.EnergyKwh, entry.TotalCost, entry.Currency, entry.Location);

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Charging_batch_preview_is_read_only_atomic_and_idempotent_after_correction()
    {
        string tenant = Tenant();
        var unit = Guid.NewGuid();
        var electric = await VehicleAsync(tenant, unit: unit);
        var hybrid = await VehicleAsync(tenant, "hybrid", unit, "HYBRID");
        var first = Entry(electric.Id);
        var second = Entry(hybrid.Id) with { TotalCost = 0 };
        var batch = new ImportFleetChargingRequest([first, second]);
        await using var owner = database.Open(tenant, units: [unit], permissions: [FleetPermissions.Manage]);
        await using var observer = database.Open(tenant);
        await using var unrelated = database.Open(tenant, units: [Guid.NewGuid()], permissions: [FleetPermissions.Manage]);
        var missing = await Should.ThrowAsync<CustomException>(() => unrelated.Service.ImportChargingEventsAsync(batch, true, Ct));
        missing.StatusCode.ShouldBe(HttpStatusCode.NotFound);

        (await owner.Service.ImportChargingEventsAsync(batch, true, Ct)).ShouldBe(new FleetChargingImportResult(2, 2, 0));
        await Should.ThrowAsync<CustomException>(() => owner.Service.ImportChargingEventsAsync(
            new([first, second with { TotalCost = null }]), false, Ct));
        await Should.ThrowAsync<CustomException>(() => owner.Service.ImportChargingEventsAsync(
            new([first, second with { Location = "Depot\0north" }]), true, Ct));
        await Should.ThrowAsync<CustomException>(() => owner.Service.ImportChargingEventsAsync(new([first, first]), false, Ct));
        (await observer.Db.ChargingEvents.CountAsync(Ct)).ShouldBe(0);
        (await observer.Db.ChargingRevisions.CountAsync(Ct)).ShouldBe(0);

        (await owner.Service.ImportChargingEventsAsync(batch, false, Ct)).ShouldBe(new FleetChargingImportResult(2, 2, 0));
        var saved = (await observer.Service.ListChargingEventsAsync(new(VehicleId: electric.Id), Ct)).Items.Single();
        saved.Source.ShouldBe("csv");
        var corrected = await owner.Service.CorrectChargingEventAsync(saved.Id, Correction(saved) with { EnergyKwh = 13 }, Ct);
        (await owner.Service.ImportChargingEventsAsync(batch, false, Ct)).ShouldBe(new FleetChargingImportResult(2, 0, 2));
        (await observer.Service.GetChargingEventAsync(saved.Id, Ct)).ShouldBe(corrected);
        (await observer.Db.ChargingEvents.CountAsync(Ct)).ShouldBe(2);
        (await observer.Db.ChargingRevisions.CountAsync(Ct)).ShouldBe(3);
        (await observer.Db.FuelEntries.CountAsync(Ct)).ShouldBe(0);
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Shared_csv_evidence_requires_active_workspace_scope_while_manual_sessions_remain_shared()
    {
        string tenant = Tenant();
        var vehicle = await VehicleAsync(tenant);
        var manual = await database.RunAsync(tenant, service => service.CreateChargingEventAsync(Entry(vehicle.Id), Ct));
        await database.RunAsync(tenant, service => service.ImportChargingEventsAsync(new([Entry(vehicle.Id)]), false, Ct));
        await using var owner = database.Open(tenant);
        var imported = (await owner.Service.ListChargingEventsAsync(new(), Ct)).Items.Single(entry => entry.Source == "csv");
        await using var revokedScope = database.Open(tenant, freshPermissions: [FleetPermissions.View, FleetPermissions.Manage]);
        var visible = await revokedScope.Service.ListChargingEventsAsync(new(), Ct);
        visible.Items.Select(entry => entry.Id).ShouldBe(new[] { manual.Id });
        (await Should.ThrowAsync<CustomException>(() => revokedScope.Service.GetChargingEventAsync(imported.Id, Ct)))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await Should.ThrowAsync<CustomException>(() => revokedScope.Service.ListChargingRevisionsAsync(imported.Id, new(), Ct)))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await Should.ThrowAsync<CustomException>(() => revokedScope.Service.CorrectChargingEventAsync(imported.Id, Correction(imported), Ct)))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Concurrent_retries_and_corrections_preserve_one_current_cost_and_original_evidence()
    {
        string tenant = Tenant();
        var vehicle = await VehicleAsync(tenant);
        var request = Entry(vehicle.Id);
        var pair = await Task.WhenAll(database.RunAsync(tenant, s => s.CreateChargingEventAsync(request, Ct)),
            database.RunAsync(tenant, s => s.CreateChargingEventAsync(request, Ct)));
        var original = pair[0];
        pair[1].ShouldBe(original);
        original.Revision.ShouldBe(1);
        original.StartedOnUtc.ShouldBe(Now.AddHours(-2));
        original.StartedOnUtc.Offset.ShouldBe(TimeSpan.Zero);
        original.StartOffsetMinutes.ShouldBe(240);
        original.Currency.ShouldBe("OMR");
        original.Location.ShouldBe("Depot 50%");
        original.Source.ShouldBe("manual");

        var unchanged = await database.RunAsync(tenant, s => s.CorrectChargingEventAsync(original.Id, Correction(original), Ct));
        unchanged.ShouldBe(original);
        var edit = Correction(original) with { EnergyKwh = 10.001m, TotalCost = 0m, Location = null };
        var updated = await database.RunAsync(tenant, s => s.CorrectChargingEventAsync(original.Id, edit, Ct));
        updated.Revision.ShouldBe(2);
        updated.TotalCost.ShouldBe(0m);
        (await database.RunAsync(tenant, s => s.CreateChargingEventAsync(request, Ct))).ShouldBe(updated);
        var stale = await Should.ThrowAsync<CustomException>(() => database.RunAsync(tenant, s => s.CorrectChargingEventAsync(original.Id, edit, Ct)));
        stale.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var conflict = await Should.ThrowAsync<CustomException>(() => database.RunAsync(tenant,
            s => s.CreateChargingEventAsync(request with { TotalCost = 3m }, Ct)));
        conflict.StatusCode.ShouldBe(HttpStatusCode.Conflict);

        var page = await database.RunAsync(tenant, s => s.ListChargingRevisionsAsync(original.Id, new(PageSize: 1), Ct));
        page.TotalCount.ShouldBe(2);
        var latest = page.Items.Single();
        latest.Revision.ShouldBe(2);
        latest.Reason.ShouldBe("Meter receipt");
        latest.RecordedBy.ShouldNotBeNullOrWhiteSpace();
        latest.EnergyKwh.ShouldBe(10.001m);
        var first = (await database.RunAsync(tenant, s => s.ListChargingRevisionsAsync(original.Id, new(Page: 2, PageSize: 1), Ct))).Items.Single();
        first.Revision.ShouldBe(1);
        first.Reason.ShouldBeNull();
        first.RecordedBy.ShouldNotBeNullOrWhiteSpace();
        first.TotalCost.ShouldBe(2.125m);
        first.Location.ShouldBe("Depot 50%");
        await using var session = database.Open(tenant);
        (await session.Db.ChargingEvents.CountAsync(Ct)).ShouldBe(1);
        (await session.Db.FuelEntries.CountAsync(Ct)).ShouldBe(0);
        (await session.Db.Expenses.CountAsync(Ct)).ShouldBe(0);
        var activities = await session.Db.Activity.Where(x => x.EntityId == original.Id).ToListAsync(Ct);
        activities.Count.ShouldBe(2);
        activities.All(x => x.Summary.Length == 0).ShouldBeTrue();
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Invalid_measurements_dates_currency_and_vehicle_types_leave_no_records()
    {
        string tenant = Tenant();
        var vehicle = await VehicleAsync(tenant);
        var petrol = await VehicleAsync(tenant, "petrol", code: "ICE");
        var retired = await VehicleAsync(tenant, code: "OLD", status: "retired");
        var valid = Entry(vehicle.Id);
        CreateFleetChargingRequest[] invalid =
        [
            valid with { TransactionId = Guid.Empty }, valid with { VehicleId = petrol.Id },
            valid with { EnergyKwh = 0 }, valid with { EnergyKwh = -1 }, valid with { EnergyKwh = 0.0001m },
            valid with { TotalCost = null }, valid with { TotalCost = -1 }, valid with { TotalCost = 0.0001m },
            valid with { Currency = "USD" }, valid with { Currency = "123" }, valid with { Location = new string('x', 201) },
            valid with { StartedOnUtc = default }, valid with { EndedOnUtc = Now.AddSeconds(1) },
            valid with { StartedOnUtc = valid.EndedOnUtc }, valid with { StartedOnUtc = valid.EndedOnUtc.AddTicks(-2), EndedOnUtc = valid.EndedOnUtc.AddTicks(-1) },
            valid with { StartedOnUtc = Now.AddDays(-400) }
        ];
        foreach (var bad in invalid)
        {
            var failure = await Should.ThrowAsync<CustomException>(() => database.RunAsync(tenant, s => s.CreateChargingEventAsync(bad, Ct)));
            failure.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        }
        var closed = await Should.ThrowAsync<CustomException>(() => database.RunAsync(tenant,
            s => s.CreateChargingEventAsync(valid with { VehicleId = retired.Id }, Ct)));
        closed.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        await using var session = database.Open(tenant);
        (await session.Db.ChargingEvents.CountAsync(Ct)).ShouldBe(0);
        (await session.Db.ChargingRevisions.CountAsync(Ct)).ShouldBe(0);
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Hybrid_free_charging_locks_workspace_currency_and_rejects_unexplained_changes()
    {
        string tenant = Tenant();
        var vehicle = await VehicleAsync(tenant, "hybrid");
        var saved = await database.RunAsync(tenant, s => s.CreateChargingEventAsync(Entry(vehicle.Id) with { TotalCost = 0 }, Ct));
        var invalid = await Should.ThrowAsync<CustomException>(() => database.RunAsync(tenant,
            s => s.CorrectChargingEventAsync(saved.Id, Correction(saved) with { Reason = " ", TotalCost = 5 }, Ct)));
        invalid.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var locked = await Should.ThrowAsync<CustomException>(() => database.RunAsync(tenant, s => s.SaveSettingsAsync(
            new("personal", "USD", "UTC", "km", "litre", false, false, 30, "Fleet", 0), Ct)));
        locked.MessageKey.ShouldBe("Fleet.CurrencyLocked");
        (await database.RunAsync(tenant, s => s.GetChargingEventAsync(saved.Id, Ct))).ShouldBe(saved);
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Current_owner_scope_precedes_paging_history_and_writes_even_during_assignment()
    {
        string tenant = Tenant(), other = Tenant();
        Guid owner = Guid.NewGuid(), borrower = Guid.NewGuid();
        var vehicle = await VehicleAsync(tenant, unit: owner);
        var request = Entry(vehicle.Id);
        var saved = await database.RunAsync(tenant, s => s.CreateChargingEventAsync(request, Ct), [owner], [FleetPermissions.Manage]);
        var assignment = await database.RunAsync(tenant, s => s.CreateAssignmentAsync(new(vehicle.Id, borrower, Now.AddDays(-1), Now.AddDays(1)), Ct));
        var visible = await database.RunAsync(tenant, s => s.ListChargingEventsAsync(
            new(PageSize: 1, Search: "50%", VehicleId: vehicle.Id), Ct), [owner], [FleetPermissions.View]);
        visible.Items.Single().Id.ShouldBe(saved.Id);
        (await database.RunAsync(tenant, s => s.ListChargingEventsAsync(new(), Ct), [borrower])).TotalCount.ShouldBe(0);
        await Should.ThrowAsync<ForbiddenException>(() => database.RunAsync(tenant, s => s.CreateChargingEventAsync(request, Ct), [owner], [FleetPermissions.View]));
        await Should.ThrowAsync<ForbiddenException>(() => database.RunAsync(tenant, s => s.GetChargingEventAsync(saved.Id, Ct), [owner], [FleetPermissions.Manage]));
        var hidden = await Should.ThrowAsync<CustomException>(() => database.RunAsync(tenant, s => s.GetChargingEventAsync(saved.Id, Ct), [borrower]));
        hidden.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        await Should.ThrowAsync<CustomException>(() => database.RunAsync(tenant, s => s.ListChargingRevisionsAsync(saved.Id, new(), Ct), [borrower]));
        await Should.ThrowAsync<CustomException>(() => database.RunAsync(tenant, s => s.CreateChargingEventAsync(request, Ct), [borrower]));
        await Should.ThrowAsync<CustomException>(() => database.RunAsync(tenant, s => s.CorrectChargingEventAsync(saved.Id, Correction(saved), Ct), [borrower]));
        await Should.ThrowAsync<CustomException>(() => database.RunAsync(other, s => s.ListChargingRevisionsAsync(saved.Id, new(), Ct)));
        await database.RunAsync(tenant, s => s.ReturnAssignmentAsync(assignment.Id, new(assignment.Revision), Ct));
        await database.RunAsync(tenant, s => s.UpdateVehicleAsync(vehicle.Id,
            new(vehicle.Code, vehicle.Registration, vehicle.Make, vehicle.Model, vehicle.Year, FuelType: "electric",
                UnitId: borrower, Revision: vehicle.Revision), Ct));
        await Should.ThrowAsync<CustomException>(() => database.RunAsync(tenant,
            s => s.ListChargingRevisionsAsync(saved.Id, new(), Ct), [owner]));
        (await database.RunAsync(tenant, s => s.ListChargingRevisionsAsync(saved.Id, new(), Ct), [borrower])).TotalCount.ShouldBe(1);
        var second = await VehicleAsync(other);
        var independent = await database.RunAsync(other, s => s.CreateChargingEventAsync(request with { VehicleId = second.Id }, Ct));
        independent.Id.ShouldNotBe(saved.Id);
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Racing_corrections_accept_only_one_expected_revision()
    {
        string tenant = Tenant();
        var vehicle = await VehicleAsync(tenant);
        var saved = await database.RunAsync(tenant, s => s.CreateChargingEventAsync(Entry(vehicle.Id), Ct));
        async Task<bool> TryCorrectAsync(decimal total)
        {
            try
            {
                await database.RunAsync(tenant, s => s.CorrectChargingEventAsync(saved.Id,
                    Correction(saved) with { TotalCost = total }, Ct));
                return true;
            }
            catch (CustomException ex) when (ex.StatusCode == HttpStatusCode.Conflict)
            {
                return false;
            }
        }

        var outcomes = await Task.WhenAll(TryCorrectAsync(3m), TryCorrectAsync(4m));
        outcomes.Count(x => x).ShouldBe(1);
        var current = await database.RunAsync(tenant, s => s.GetChargingEventAsync(saved.Id, Ct));
        current.Revision.ShouldBe(2);
        current.TotalCost.ShouldBe(outcomes[0] ? 3m : 4m);
        var history = await database.RunAsync(tenant, s => s.ListChargingRevisionsAsync(saved.Id, new(), Ct));
        history.TotalCount.ShouldBe(2);
        history.Items[0].TotalCost.ShouldBe(current.TotalCost);
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Storage_rejects_cross_tenant_vehicle_and_revision_links_and_invalid_energy()
    {
        string first = Tenant(), second = Tenant();
        var vehicle = await VehicleAsync(first);
        var otherVehicle = await VehicleAsync(second);
        var current = await database.RunAsync(first, s => s.CreateChargingEventAsync(Entry(vehicle.Id), Ct));
        var other = await database.RunAsync(second, s => s.CreateChargingEventAsync(Entry(otherVehicle.Id), Ct));
        await using var session = database.Open(first);
        var rows = session.Db.ChargingEvents.Where(x => x.Id == current.Id);
        var vehicleFailure = await Should.ThrowAsync<PostgresException>(() =>
            rows.ExecuteUpdateAsync(setters => setters.SetProperty(x => x.VehicleId, otherVehicle.Id), Ct));
        vehicleFailure.SqlState.ShouldBe(PostgresErrorCodes.ForeignKeyViolation);
        var revisionFailure = await Should.ThrowAsync<PostgresException>(() =>
            session.Db.ChargingRevisions.Where(x => x.EventId == current.Id)
                .ExecuteUpdateAsync(setters => setters.SetProperty(x => x.EventId, other.Id), Ct));
        revisionFailure.SqlState.ShouldBe(PostgresErrorCodes.ForeignKeyViolation);
        var energyFailure = await Should.ThrowAsync<PostgresException>(() =>
            rows.ExecuteUpdateAsync(setters => setters.SetProperty(x => x.EnergyKwh, 0m), Ct));
        energyFailure.SqlState.ShouldBe(PostgresErrorCodes.CheckViolation);
        (await session.Service.GetChargingEventAsync(current.Id, Ct)).ShouldBe(current);
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Hybrid_report_counts_only_corrected_energy_and_cost_at_workspace_completion_without_inventing_distance()
    {
        string tenant = Tenant();
        Guid owner = Guid.NewGuid(), borrower = Guid.NewGuid();
        await database.RunAsync(tenant, s => s.SaveSettingsAsync(
            new("organization", "OMR", "Asia/Muscat", "km", "litre", false, false, 30, "Fleet", 0), Ct));
        var vehicle = await VehicleAsync(tenant, "hybrid", owner);
        var fuel = await database.RunAsync(tenant, s => s.CreateFuelEntryAsync(
            new(vehicle.Id, Now.AddHours(-1), 150, 8.750m, 4.321m), Ct));
        // Local midnight belongs to 5 December, although both UTC timestamps are on the fourth.
        var midnight = new DateTimeOffset(2026, 12, 5, 0, 0, 0, TimeSpan.FromHours(4));
        var request = Entry(vehicle.Id) with { StartedOnUtc = midnight.AddMinutes(-30), EndedOnUtc = midnight };
        var entry = await database.RunAsync(tenant, s => s.CreateChargingEventAsync(request, Ct));
        await database.RunAsync(tenant, s => s.CorrectChargingEventAsync(entry.Id,
            Correction(entry) with { EnergyKwh = 11.234m, TotalCost = 2.345m }, Ct));
        await database.RunAsync(tenant, s => s.CreateChargingEventAsync(request, Ct));

        var day = new DateOnly(2026, 12, 5);
        var query = new FleetCostQuery(day, day, vehicle.Id, owner);
        var summary = await database.RunAsync(tenant, s => s.GetCostSummaryAsync(query, Ct), [owner]);
        summary.FuelCost.ShouldBe(4.321m);
        summary.ChargingCost.ShouldBe(2.345m);
        summary.ChargingEnergyKwh.ShouldBe(11.234m);
        summary.TotalCost.ShouldBe(6.666m);
        summary.CostPerKm.ShouldBeNull();
        var row = summary.Vehicles.Single();
        row.FuelCost.ShouldBe(4.321m);
        row.ChargingCost.ShouldBe(2.345m);
        row.ChargingEnergyKwh.ShouldBe(11.234m);
        row.TotalCost.ShouldBe(6.666m);
        row.CostPerKm.ShouldBeNull();
        var unchangedFuel = (await database.RunAsync(tenant, s => s.ListFuelEntriesAsync(new(VehicleId: vehicle.Id), Ct))).Items.Single();
        unchangedFuel.Id.ShouldBe(fuel.Id);
        unchangedFuel.Litres.ShouldBe(8.750m);
        unchangedFuel.TotalCost.ShouldBe(4.321m);

        var previous = await database.RunAsync(tenant, s => s.GetCostSummaryAsync(
            query with { From = day.AddDays(-1), To = day.AddDays(-1) }, Ct));
        previous.ChargingCost.ShouldBe(0m);
        previous.ChargingEnergyKwh.ShouldBe(0m);
        await database.RunAsync(tenant, s => s.CreateAssignmentAsync(new(vehicle.Id, borrower, Now.AddDays(-1), Now.AddDays(1)), Ct));
        var temporary = await database.RunAsync(tenant, s => s.GetCostSummaryAsync(query with { UnitId = null }, Ct), [borrower]);
        temporary.ChargingCost.ShouldBe(0m);
        temporary.ChargingEnergyKwh.ShouldBe(0m);
    }
}
