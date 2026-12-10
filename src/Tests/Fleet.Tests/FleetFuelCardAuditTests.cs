using GhaylFleet.Modules.Auditing.Contracts;
using GhaylFleet.Modules.Auditing.Persistence;
using GhaylFleet.Modules.Fleet.Contracts;
using GhaylFleet.Modules.Fleet.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Shouldly;
using Xunit;

namespace Fleet.Tests;

[Collection("fleet-postgres")]
public sealed class FleetFuelCardAuditTests(FleetDatabaseFixture database)
{
    [Fact]
    public async Task Fleet_context_disables_sensitive_diagnostics_even_if_explicitly_enabled_by_caller()
    {
        await using var session = database.Open("fleet-audit-options", enableSensitiveDiagnostics: true);
        var options = session.Db.GetService<IDbContextOptions>().FindExtension<CoreOptionsExtension>();
        options.ShouldNotBeNull();
        options.IsSensitiveDataLoggingEnabled.ShouldBeFalse();
        options.DetailedErrorsEnabled.ShouldBeFalse();
        // No database connection is required to verify the final EF options.
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Actual_fuel_card_import_keeps_source_values_out_of_entity_diffs_but_retains_scoped_activity()
    {
        var ct = TestContext.Current.CancellationToken;
        string tenant = "fuel-audit-" + Guid.NewGuid().ToString("N");
        var unit = Guid.NewGuid();
        var publisher = new CapturingPublisher();
        var interceptor = new AuditingSaveChangesInterceptor(publisher, database.Clock);
        await using var session = database.Open(tenant, permissions: [FleetPermissions.Manage], interceptor: interceptor);
        await session.Service.CreateVehicleAsync(new("CARD-1", "REG-CARD-1", "Toyota", "Hilux", 2025, UnitId: unit), ct);
        // Positive control: a normal entity is still audited by the same interceptor.
        publisher.Events.Select(x => x.Payload).OfType<EntityChangeEventPayload>()
            .ShouldContain(x => x.EntityName == nameof(FleetVehicle));
        publisher.Events.Clear();

        const string reference = "Synthetic-Fuel-Ref";
        (await session.Service.ImportFuelCardEvidenceAsync([
            new("demo", reference, "CARD-1", "2026-12-05T08:00:00Z", "3.250", "OMR", "12.345", "120.001")
        ], false, ct)).ShouldBe(1);

        var evidence = await session.Db.FuelCardTransactions.SingleAsync(ct);
        evidence.TransactionId.ShouldBe(reference);
        var activity = await session.Db.Activity.SingleAsync(x => x.EntityType == "fuel-card-transaction", ct);
        activity.EntityId.ShouldBe(evidence.Id);
        activity.UnitId.ShouldBe(unit);
        activity.CreatedBy.ShouldBe(evidence.CreatedBy);
        activity.Action.ShouldBe("imported");
        activity.Summary.ShouldBe(string.Empty);

        var diffs = publisher.Events.Select(x => x.Payload).OfType<EntityChangeEventPayload>().ToArray();
        diffs.ShouldNotContain(x => x.EntityName == nameof(FleetFuelCardTransaction));
        diffs.ShouldContain(x => x.EntityName == nameof(FleetActivity));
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
