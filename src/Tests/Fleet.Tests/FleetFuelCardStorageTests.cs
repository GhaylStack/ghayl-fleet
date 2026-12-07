using GhaylFleet.Framework.Core.Exceptions;
using GhaylFleet.Modules.Fleet.Contracts;
using GhaylFleet.Modules.Fleet.Domain;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Shouldly;
using Xunit;

namespace Fleet.Tests;

[Collection("fleet-postgres")]
public sealed class FleetFuelCardStorageTests(FleetDatabaseFixture database)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private static string Tenant() => "fuel-card-" + Guid.NewGuid().ToString("N");
    private static SaveFleetVehicleRequest Vehicle() => new("CARD-1", "REG-CARD-1", "Toyota", "Hilux", 2025);

    private FleetFuelCardTransaction Transaction(string tenant, Guid vehicle, string reference = "Ref-001",
        string provider = "demo") => new()
    {
        TenantId = tenant, VehicleId = vehicle, Provider = provider, TransactionId = reference,
        OccurredOnUtc = database.Clock.GetUtcNow(), Amount = 3.250m, Currency = "OMR",
        Litres = 12.345m, OdometerKm = null, Revision = 1, CreatedOnUtc = database.Clock.GetUtcNow()
    };

    private async Task InsertAsync(string tenant, FleetFuelCardTransaction transaction)
    {
        await using var session = database.Open(tenant);
        session.Db.FuelCardTransactions.Add(transaction);
        await session.Db.SaveChangesAsync(Ct);
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Unique_provider_reference_is_tenant_scoped_and_ordinal()
    {
        string first = Tenant(), second = Tenant();
        var a = await database.RunAsync(first, service => service.CreateVehicleAsync(Vehicle(), Ct));
        var b = await database.RunAsync(second, service => service.CreateVehicleAsync(Vehicle(), Ct));
        await InsertAsync(first, Transaction(first, a.Id));
        var duplicate = await Should.ThrowAsync<DbUpdateException>(() => InsertAsync(first, Transaction(first, a.Id)));
        duplicate.InnerException.ShouldBeOfType<PostgresException>().SqlState.ShouldBe(PostgresErrorCodes.UniqueViolation);
        await InsertAsync(first, Transaction(first, a.Id, "ref-001"));
        await InsertAsync(first, Transaction(first, a.Id, provider: "other"));
        await InsertAsync(second, Transaction(second, b.Id));
        await using var session = database.Open(second);
        var persisted = await session.Db.FuelCardTransactions.SingleAsync(Ct);
        persisted.VehicleId.ShouldBe(b.Id);
        persisted.Amount.ShouldBe(3.250m);
        persisted.Litres.ShouldBe(12.345m);
        persisted.OdometerKm.ShouldBeNull();
        (await session.Db.FuelEntries.CountAsync(Ct)).ShouldBe(0);
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Composite_foreign_key_rejects_another_tenants_vehicle()
    {
        string first = Tenant(), second = Tenant();
        var vehicle = await database.RunAsync(first, service => service.CreateVehicleAsync(Vehicle(), Ct));
        var failure = await Should.ThrowAsync<DbUpdateException>(() => InsertAsync(second, Transaction(second, vehicle.Id)));
        failure.InnerException.ShouldBeOfType<PostgresException>().SqlState.ShouldBe(PostgresErrorCodes.ForeignKeyViolation);
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Database_rejects_unvalidated_identifiers_and_numeric_bounds()
    {
        string tenant = Tenant();
        var vehicle = await database.RunAsync(tenant, service => service.CreateVehicleAsync(Vehicle(), Ct));
        var invalid = new FleetFuelCardTransaction[]
        {
            Transaction(tenant, vehicle.Id, provider: "DEMO"),
            Transaction(tenant, vehicle.Id, "1234-5678-9012"),
            Transaction(tenant, vehicle.Id, "=formula"),
            Transaction(tenant, vehicle.Id),
            Transaction(tenant, vehicle.Id),
            Transaction(tenant, vehicle.Id),
            Transaction(tenant, vehicle.Id)
        };
        invalid[3].Amount = -1;
        invalid[4].Litres = 0;
        invalid[5].Currency = "omr";
        invalid[6].OdometerKm = -1;
        foreach (var transaction in invalid)
        {
            var failure = await Should.ThrowAsync<DbUpdateException>(() => InsertAsync(tenant, transaction));
            failure.InnerException.ShouldBeOfType<PostgresException>().SqlState.ShouldBe(PostgresErrorCodes.CheckViolation);
        }
        await using var session = database.Open(tenant);
        (await session.Db.FuelCardTransactions.CountAsync(Ct)).ShouldBe(0);
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Imported_evidence_locks_currency_but_does_not_add_to_fuel_cost()
    {
        string tenant = Tenant();
        var settings = await database.RunAsync(tenant, service => service.SaveSettingsAsync(
            new("personal", "OMR", "Asia/Muscat", "km", "litre", false, false, 30, "Fuel card", 0), Ct));
        var vehicle = await database.RunAsync(tenant, service => service.CreateVehicleAsync(Vehicle(), Ct));
        await InsertAsync(tenant, Transaction(tenant, vehicle.Id));
        var failure = await Should.ThrowAsync<CustomException>(() => database.RunAsync(tenant, service => service.SaveSettingsAsync(
            new("personal", "USD", "Asia/Muscat", "km", "litre", false, false, 30, "Fuel card", settings.Revision), Ct)));
        failure.MessageKey.ShouldBe("Fleet.CurrencyLocked");
        var costs = await database.RunAsync(tenant, service => service.GetCostSummaryAsync(new(), Ct));
        costs.FuelCost.ShouldBe(0);
        costs.TotalCost.ShouldBe(0);
    }
}
