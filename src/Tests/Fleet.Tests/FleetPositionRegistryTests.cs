using System.Net;
using System.Text;
using GhaylFleet.Modules.Fleet.Contracts;
using GhaylFleet.Modules.Fleet.Services;
using Shouldly;
using Xunit;

namespace Fleet.Tests;

// Test-only policy fixture for either capability. A test must explicitly supply the
// approved snapshot. No credentials, inferred grants or provider calls live here.
internal sealed class SyntheticDeviceApprovalRegistry : IFleetDeviceApprovalRegistry
{
    internal FleetLiveDeviceApproval? Current { get; set; }
    internal int Calls { get; private set; }

    public FleetLiveDeviceApproval? Resolve(FleetDeviceAuthorization mapping)
    {
        Calls++;
        return Current is { } approval && approval.Mapping == mapping ? approval : null;
    }
}

public sealed class FleetPositionRegistryTests
{
    private static FleetDeviceAuthorization Mapping() =>
        new("synthetic", Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 17, Guid.NewGuid(), 2,
            FleetDeviceCapability.Position, Guid.NewGuid(), Guid.NewGuid());

    [Fact]
    public void Position_grant_intersects_both_windows_and_changes_on_reapproval()
    {
        var now = DateTimeOffset.UnixEpoch.AddDays(1);
        var mapping = Mapping();
        var from = now.AddMinutes(-10);
        var until = now.AddMinutes(5);
        var approval = new FleetLiveDeviceApproval(mapping, 3, from.AddHours(-1), until.AddHours(1));
        FleetPositionGrant? Resolve(FleetLiveDeviceApproval? current) =>
            FleetService.BindPositionGrant(mapping, from, until, current, from, now, now);

        var first = Resolve(approval).ShouldNotBeNull();
        first.MappingId.ShouldBe(mapping.MappingId);
        first.Authority.ShouldBe(approval with { FromInclusiveUtc = from, UntilExclusiveUtc = until });
        Resolve(approval with { PolicyRevision = 4 }).ShouldNotBe(first);
        Resolve(null).ShouldBeNull();
        Resolve(approval with { PolicyRevision = 0 }).ShouldBeNull();
        Resolve(approval with { FromInclusiveUtc = from.AddTicks(1) }).ShouldBeNull();
        Resolve(approval with { UntilExclusiveUtc = now }).ShouldBeNull();
        FleetService.BindPositionGrant(mapping, from, now, approval, from, now, now).ShouldBeNull();
        FleetService.BindPositionGrant(mapping, from.AddTicks(1), until, approval, from, now, now).ShouldBeNull();
    }

    [Fact]
    public void Exact_registry_identity_includes_actor_scope_capability_and_retention()
    {
        var now = DateTimeOffset.UnixEpoch;
        var original = Mapping();
        var approval = new FleetLiveDeviceApproval(original, 1, now.AddHours(-1), now.AddHours(1));
        var registry = new SyntheticDeviceApprovalRegistry { Current = approval };
        registry.Resolve(original).ShouldBe(approval);
        foreach (var changed in new[]
        {
            original with { TenantId = "other" }, original with { ActorId = Guid.NewGuid() },
            original with { InstallationId = Guid.NewGuid() }, original with { VehicleId = Guid.NewGuid() },
            original with { UnitId = null }, original with { DeviceId = 18 },
            original with { MappingId = Guid.NewGuid() }, original with { Revision = 3 },
            original with { Capability = FleetDeviceCapability.Diagnostics },
            original with { ApprovalId = Guid.NewGuid() }, original with { RetentionPolicyId = Guid.NewGuid() }
        })
        {
            registry.Resolve(changed).ShouldBeNull();
            FleetService.BindPositionGrant(changed, now.AddHours(-1), now.AddHours(1), approval,
                now.AddMinutes(-1), now, now).ShouldBeNull();
        }

        var diagnostics = original with { Capability = FleetDeviceCapability.Diagnostics };
        registry.Current = approval with { Mapping = diagnostics };
        registry.Resolve(diagnostics).ShouldNotBeNull();
        FleetService.BindPositionGrant(diagnostics, now.AddHours(-1), now.AddHours(1), registry.Current,
            now.AddMinutes(-1), now, now).ShouldBeNull();
    }
}

[Collection("fleet-postgres")]
public sealed class FleetPositionRegistryPersistenceTests(FleetDatabaseFixture database)
{
    private sealed class Clock(DateTimeOffset initial) : TimeProvider
    {
        internal DateTimeOffset Now { get; set; } = initial;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class SyntheticTransport : HttpMessageHandler
    {
        internal int Calls { get; private set; }
        internal Func<Task> DuringRead { get; set; } = () => Task.CompletedTask;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Calls++;
            await DuringRead();
            const string point = """
                [{"id":1,"deviceId":17,"valid":true,"latitude":0.125,"longitude":-0.375,
                  "fixTime":"2026-12-05T09:00:00Z","serverTime":"2026-12-05T09:00:01Z"}]
                """;
            return new(HttpStatusCode.OK) { Content = new StringContent(point, Encoding.UTF8, "application/json") };
        }
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Fresh_mapping_and_registry_gate_both_sides_of_a_synthetic_position_read()
    {
        var ct = TestContext.Current.CancellationToken;
        var start = database.Clock.GetUtcNow();
        var end = start.AddMinutes(1);
        var clock = new Clock(start);
        var installation = new ApprovedFleetInstallation("position-" + Guid.NewGuid().ToString("N"), Guid.NewGuid());
        await using var owner = database.Open(installation.TenantId, permissions: [FleetPermissions.Manage], clock: clock);
        var service = owner.Service;
        var vehicle = await service.CreateVehicleAsync(new("SYNTH", "SYNTHETIC", "Demo", "Sample", 2026), ct);
        var row = await service.AddDeviceMappingAsync(installation, vehicle.Id,
            new(17, null, start.AddDays(1), Guid.NewGuid(), null, Guid.NewGuid()), ct);
        clock.Now = end;
        var mapping = await service.ResolveDeviceMappingAsync(installation, vehicle.Id, FleetDeviceCapability.Position, start, end, ct);
        var approval = new FleetLiveDeviceApproval(mapping, 1, start, end.AddMinutes(1));
        var registry = new SyntheticDeviceApprovalRegistry();
        var access = service.PositionAccess(installation, registry);
        (await service.PositionAccess(installation, null).ResolveAsync(vehicle.Id, start, end, ct)).ShouldBeNull();
        using var transport = new SyntheticTransport();
        using var reader = new FleetTraccarPositionReader(
            new(true, installation.TenantId, installation.InstallationId, "http://127.0.0.1:8082"),
            "synthetic-only", access, clock, transport);
        async Task Denied()
        {
            var result = await reader.ReadAsync(vehicle.Id, start, end, ct);
            result.Status.ShouldBe("unavailable");
            result.Positions.ShouldBeEmpty();
        }

        await Denied();
        transport.Calls.ShouldBe(0);
        registry.Current = approval;
        var allowed = await reader.ReadAsync(vehicle.Id, start, end, ct);
        allowed.Status.ShouldBe("ok");
        allowed.Positions.Single().MappingId.ShouldBe(row.Id);
        transport.Calls.ShouldBe(1);
        registry.Calls.ShouldBe(3);

        await using var denied = database.Open(installation.TenantId, permissions: [FleetPermissions.Manage],
            freshPermissions: [], clock: clock);
        (await denied.Service.PositionAccess(installation, registry).ResolveAsync(vehicle.Id, start, end, ct)).ShouldBeNull();
        registry.Calls.ShouldBe(3);

        transport.DuringRead = () => { registry.Current = null; return Task.CompletedTask; };
        await Denied();
        registry.Current = approval with { PolicyRevision = 2 };
        transport.DuringRead = () => { registry.Current = approval with { PolicyRevision = 3 }; return Task.CompletedTask; };
        await Denied();
        transport.DuringRead = () => { clock.Now = approval.UntilExclusiveUtc; return Task.CompletedTask; };
        await Denied();
        registry.Current = approval with { PolicyRevision = 4, UntilExclusiveUtc = end.AddHours(1) };
        transport.DuringRead = async () =>
        {
            await service.RevokeDeviceMappingAsync(installation, vehicle.Id, row.Id, row.Revision, ct);
        };
        await Denied();
        transport.Calls.ShouldBe(5);
        await Denied();
        transport.Calls.ShouldBe(5);
    }
}
