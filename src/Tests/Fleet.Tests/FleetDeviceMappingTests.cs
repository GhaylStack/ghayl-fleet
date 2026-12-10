using System.Net;
using GhaylFleet.Framework.Core.Exceptions;
using GhaylFleet.Modules.Auditing.Contracts;
using GhaylFleet.Modules.Fleet.Contracts;
using GhaylFleet.Modules.Fleet.Data;
using GhaylFleet.Modules.Fleet.Domain;
using GhaylFleet.Modules.Fleet.Services;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using Xunit;

namespace Fleet.Tests;

public sealed class FleetDeviceMappingModelTests
{
    [Fact]
    public void Windows_are_bounded_and_approval_references_are_required()
    {
        var now = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var input = new FleetDeviceDecision(1, null, now.AddDays(366), Guid.NewGuid(), null, Guid.NewGuid());
        FleetService.MappingWindow(input, now).ShouldBe((now, now.AddDays(366)));
        var diagnostics = input with { PositionApprovalId = null, DiagnosticsApprovalId = Guid.NewGuid(),
            FromUtc = now.ToOffset(TimeSpan.FromHours(4)) };
        FleetService.MappingWindow(diagnostics, now).Start.Offset.ShouldBe(TimeSpan.Zero);
        foreach (var invalid in new[]
        {
            input with { DeviceId = 0 }, input with { PositionApprovalId = null },
            input with { DiagnosticsApprovalId = Guid.Empty }, input with { RetentionPolicyId = Guid.Empty },
            input with { FromUtc = now.AddSeconds(-1) }, input with { UntilUtc = now },
            input with { UntilUtc = now.AddDays(367) }, input with { UntilUtc = now.AddTicks(1) }
        })
            Should.Throw<CustomException>(() => FleetService.MappingWindow(invalid, now)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        input.ToString().ShouldBe(nameof(FleetDeviceDecision));
    }

    [Fact]
    public void Decisions_have_tenant_keys_restricted_history_and_no_generic_change_payload()
    {
        using var db = new FleetDbContextFactory().CreateDbContext([]);
        var entity = db.Model.FindEntityType(typeof(FleetDeviceMapping)).ShouldNotBeNull();
        typeof(IAuditExempt).IsAssignableFrom(entity.ClrType).ShouldBeTrue();
        entity.FindProperty(nameof(FleetDeviceMapping.Revision))!.IsConcurrencyToken.ShouldBeTrue();
        entity.GetForeignKeys().Count().ShouldBe(2);
        foreach (var key in entity.GetForeignKeys())
        {
            key.Properties[0].Name.ShouldBe(nameof(FleetRecord.TenantId));
            key.DeleteBehavior.ShouldBe(DeleteBehavior.Restrict);
        }
    }
}

[Collection("fleet-postgres")]
public sealed class FleetDeviceMappingTests(FleetDatabaseFixture database)
{
    private static ApprovedFleetInstallation Installation() => new("mapping-" + Guid.NewGuid().ToString("N"), Guid.NewGuid());
    private FleetDeviceDecision Decision() => new(47, null, database.Clock.GetUtcNow().AddDays(1),
        Guid.NewGuid(), null, Guid.NewGuid());

    private FleetTestSession Open(ApprovedFleetInstallation installation) =>
        database.Open(installation.TenantId, permissions: [FleetPermissions.Manage]);

    private static SaveFleetVehicleRequest Vehicle(string code, Guid? owner = null) =>
        new(code, "TEST-" + code, "Sample", "Van", 2026, UnitId: owner);

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Capabilities_replacement_revocation_and_adjacent_windows_are_distinct()
    {
        var ct = TestContext.Current.CancellationToken;
        var installation = Installation();
        await using var session = Open(installation);
        var service = session.Service;
        var vehicle = await service.CreateVehicleAsync(Vehicle("ONE"), ct);
        var now = database.Clock.GetUtcNow();
        var decision = Decision();
        var first = await service.AddDeviceMappingAsync(installation, vehicle.Id, decision, ct);
        Task<FleetDeviceAuthorization> Resolve(FleetDeviceCapability capability) =>
            service.ResolveDeviceMappingAsync(installation, vehicle.Id, capability, now, now, ct);
        var position = await Resolve(FleetDeviceCapability.Position);
        position.ApprovalId.ShouldBe(decision.PositionApprovalId!.Value);
        await Should.ThrowAsync<CustomException>(() => Resolve(FleetDeviceCapability.Diagnostics));
        await Should.ThrowAsync<CustomException>(() => service.ResolveDeviceMappingAsync(installation, vehicle.Id,
            FleetDeviceCapability.Position, now.AddSeconds(-1), now, ct));
        await Should.ThrowAsync<CustomException>(() => service.ResolveDeviceMappingAsync(installation with { TenantId = "other" },
            vehicle.Id, FleetDeviceCapability.Position, now, now, ct));
        await Should.ThrowAsync<CustomException>(() => service.ResolveDeviceMappingAsync(installation with { InstallationId = Guid.NewGuid() },
            vehicle.Id, FleetDeviceCapability.Position, now, now, ct));
        await service.AddDeviceMappingAsync(installation, vehicle.Id,
            decision with { FromUtc = decision.UntilUtc, UntilUtc = decision.UntilUtc.AddHours(1) }, ct);
        await Should.ThrowAsync<CustomException>(() => service.ReplaceDeviceMappingAsync(installation, vehicle.Id,
            first.Id, first.Revision, decision with { UntilUtc = decision.UntilUtc.AddMinutes(1) }, ct));
        (await Resolve(FleetDeviceCapability.Position)).ShouldBe(position);
        var updated = await service.ReplaceDeviceMappingAsync(installation, vehicle.Id, first.Id, first.Revision,
            decision with { PositionApprovalId = null, DiagnosticsApprovalId = Guid.NewGuid() }, ct);
        updated.ReplacesId.ShouldBe(first.Id);
        updated.Id.ShouldNotBe(first.Id);
        await Should.ThrowAsync<CustomException>(() => Resolve(FleetDeviceCapability.Position));
        var current = await Resolve(FleetDeviceCapability.Diagnostics);
        current.MappingId.ShouldBe(updated.Id);
        current.RetentionPolicyId.ShouldBe(decision.RetentionPolicyId);
        await Should.ThrowAsync<CustomException>(() => service.RevokeDeviceMappingAsync(installation, vehicle.Id,
            updated.Id, updated.Revision + 1, ct));
        var closed = await service.RevokeDeviceMappingAsync(installation, vehicle.Id, updated.Id, updated.Revision, ct);
        closed.Revision.ShouldBe(updated.Revision + 1);
        closed.RevokedOnUtc.ShouldBe(now);
        await Should.ThrowAsync<CustomException>(() => Resolve(FleetDeviceCapability.Diagnostics));
        var history = await service.ListDeviceMappingsAsync(installation, vehicle.Id, 1, 2, ct);
        history.TotalCount.ShouldBe(3);
        history.Items.Count.ShouldBe(2);
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Returning_to_a_previous_owner_or_reactivating_a_vehicle_never_restores_consent()
    {
        var ct = TestContext.Current.CancellationToken;
        var installation = Installation();
        await using var session = Open(installation);
        var service = session.Service;
        var owner = Guid.NewGuid();
        var request = Vehicle("OWN", owner);
        var vehicle = await service.CreateVehicleAsync(request, ct);
        var mapping = await service.AddDeviceMappingAsync(installation, vehicle.Id, Decision(), ct);
        await using var outside = database.Open(installation.TenantId, [Guid.NewGuid()], [FleetPermissions.Manage]);
        await Should.ThrowAsync<CustomException>(() => outside.Service.ListDeviceMappingsAsync(installation, vehicle.Id, 1, 10, ct));
        await using var revoked = database.Open(installation.TenantId, permissions: [FleetPermissions.Manage], freshPermissions: []);
        await Should.ThrowAsync<ForbiddenException>(() => revoked.Service.RevokeDeviceMappingAsync(installation, vehicle.Id, mapping.Id, mapping.Revision, ct));
        await Should.ThrowAsync<ForbiddenException>(() => revoked.Service.UpdateVehicleAsync(vehicle.Id,
            request with { TechnicalStatus = "retired", Revision = vehicle.Revision }, ct));
        await using var scopedOwner = database.Open(installation.TenantId, [owner], [FleetPermissions.Manage]);
        await Should.ThrowAsync<CustomException>(() => scopedOwner.Service.UpdateVehicleAsync(vehicle.Id,
            request with { UnitId = null, Revision = vehicle.Revision }, ct));
        (await session.Db.DeviceMappings.AsNoTracking().SingleAsync(ct)).RevokedOnUtc.ShouldBeNull();
        vehicle = await service.UpdateVehicleAsync(vehicle.Id, request with { UnitId = Guid.NewGuid(), Revision = vehicle.Revision }, ct);
        vehicle = await service.UpdateVehicleAsync(vehicle.Id, request with { Revision = vehicle.Revision }, ct);
        var future = Decision() with { FromUtc = database.Clock.GetUtcNow().AddHours(1) };
        await service.AddDeviceMappingAsync(installation, vehicle.Id, future, ct);
        vehicle = await service.UpdateVehicleAsync(vehicle.Id, request with { TechnicalStatus = "retired", Revision = vehicle.Revision }, ct);
        await service.UpdateVehicleAsync(vehicle.Id, request with { Revision = vehicle.Revision }, ct);
        var history = await service.ListDeviceMappingsAsync(installation, vehicle.Id, 1, 10, ct);
        history.Items.Select(x => x.Closure).ShouldContain("owner-changed");
        history.Items.Select(x => x.Closure).ShouldContain("retired");
        history.Items.All(x => x.RevokedOnUtc.HasValue).ShouldBeTrue();
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Identical_installation_and_device_numbers_remain_tenant_bound_and_shared_requires_broad_access()
    {
        var ct = TestContext.Current.CancellationToken;
        var first = Installation();
        var second = first with { TenantId = Installation().TenantId };
        await using var a = Open(first);
        await using var b = Open(second);
        var one = await a.Service.CreateVehicleAsync(Vehicle("ONE"), ct);
        var two = await b.Service.CreateVehicleAsync(Vehicle("TWO"), ct);
        var mapping = await a.Service.AddDeviceMappingAsync(first, one.Id, Decision(), ct);
        await b.Service.AddDeviceMappingAsync(second, two.Id, Decision(), ct);
        (await b.Db.DeviceMappings.CountAsync(ct)).ShouldBe(1);
        await Should.ThrowAsync<CustomException>(() => b.Service.RevokeDeviceMappingAsync(second, two.Id, mapping.Id, mapping.Revision, ct));
        await using var limited = database.Open(first.TenantId, permissions: [FleetPermissions.Manage],
            freshPermissions: [FleetPermissions.Manage]);
        await Should.ThrowAsync<CustomException>(() => limited.Service.ListDeviceMappingsAsync(first, one.Id, 1, 10, ct));
        (await a.Db.DeviceMappings.AsNoTracking().SingleAsync(ct)).RevokedOnUtc.ShouldBeNull();
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Concurrent_claims_for_one_device_serialize_and_separate_installations_are_independent()
    {
        var ct = TestContext.Current.CancellationToken;
        var installation = Installation();
        await using var setup = Open(installation);
        var one = await setup.Service.CreateVehicleAsync(Vehicle("A1"), ct);
        var two = await setup.Service.CreateVehicleAsync(Vehicle("B2"), ct);
        async Task<bool> ClaimAsync(Guid vehicle)
        {
            await using var contender = Open(installation);
            try
            {
                await contender.Service.AddDeviceMappingAsync(installation, vehicle, Decision(), ct);
                return true;
            }
            catch (CustomException ex) when (ex.StatusCode == HttpStatusCode.Conflict) { return false; }
        }
        var results = await Task.WhenAll(ClaimAsync(one.Id), ClaimAsync(two.Id));
        results.Count(x => x).ShouldBe(1);
        await setup.Service.AddDeviceMappingAsync(installation with { InstallationId = Guid.NewGuid() }, one.Id, Decision(), ct);
        (await setup.Db.DeviceMappings.CountAsync(ct)).ShouldBe(2);
    }
}
