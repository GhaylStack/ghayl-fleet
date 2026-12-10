using System.Text.Json;
using GhaylFleet.Modules.Fleet.Contracts;
using GhaylFleet.Modules.Fleet.Services;
using Shouldly;
using Xunit;

namespace Fleet.Tests;

public sealed class FleetDriverOperatorTests
{
    [Fact]
    public void Aggregate_projection_omits_private_references_and_sample_times()
    {
        var start = DateTimeOffset.UnixEpoch;
        var summary = new FleetDriverSpeedSummary(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 41,
            Guid.NewGuid(), 1, Guid.NewGuid(), 1, start, start.AddMinutes(1), 30, 1, 0, 0, 0, 40, 1,
            [new("private", start, start, start, "reported", 40, true, 40, "km/h")]);
        var result = new FleetDriverSpeedViewResult("ok", FleetDriverSpeedView.Project("synthetic", summary));
        var json = JsonSerializer.SerializeToElement(result);
        json.EnumerateObject().Select(x => x.Name).ShouldBe(new[] { "Status", "Summary" });
        json.GetProperty("Summary").EnumerateObject().Select(x => x.Name).ShouldBe(new[]
        {
            "Origin", "FromInclusiveUtc", "UntilExclusiveUtc", "ThresholdKmh", "ReportedCount", "MissingCount",
            "UnsupportedCount", "InvalidCount", "HighestObservedKmh", "AboveThresholdCount"
        });
        result.ToString().ShouldBe(nameof(FleetDriverSpeedViewResult));
        result.Summary.ShouldNotBeNull().ToString().ShouldBe(nameof(FleetDriverSpeedView));
    }
}

[Collection("fleet-postgres")]
public sealed class FleetDriverOperatorPersistenceTests(FleetDatabaseFixture database)
{
    private sealed class Clock(DateTimeOffset initial) : TimeProvider
    {
        internal DateTimeOffset Now { get; set; } = initial;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    // Independent synthetic attribution manifest. Never discover coverage from local rows.
    private sealed class Coverage : IFleetDriverCoveragePolicy
    {
        internal FleetDriverCoverage? Current { get; set; }
        internal bool WithdrawAfterRead { get; set; }

        public FleetDriverCoverage? Resolve(FleetDeviceAuthorization mapping, Guid driverId, int driverRevision,
            DateTimeOffset fromInclusiveUtc, DateTimeOffset untilExclusiveUtc)
        {
            var current = Current;
            if (WithdrawAfterRead) Current = null;
            return current;
        }
    }

    private sealed class Samples : IFleetDiagnosticStoragePolicy, IFleetDiagnosticSource
    {
        internal int Reads { get; private set; }
        internal string Origin { get; set; } = "synthetic";

        public ApprovedDiagnosticSource Resolve(FleetDeviceAuthorization mapping) =>
            new(mapping, new(false, false, true), false, new(false, false, true), TimeSpan.FromHours(1), this)
            { Origin = Origin };

        public Task<FleetDiagnosticCapture?> ReadAsync(FleetDiagnosticGrant grant, DateTimeOffset fromUtc,
            DateTimeOffset toUtc, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            var (id, speed) = ++Reads switch
            {
                1 => ("missing", (decimal?)null),
                2 => ("zero", 0m),
                3 => ("moving", 25m),
                _ => throw new InvalidOperationException("Unexpected source read.")
            };
            return Task.FromResult<FleetDiagnosticCapture?>(new(grant.TenantId, grant.InstallationId, grant.VehicleId,
                grant.DeviceId, grant.MappingRevision, id, fromUtc, toUtc, [new("0D", speed, "mph")], null,
                [new(1, "P0301", fromUtc, [new("0D", 100, "km/h")])]) { MappingId = grant.MappingId });
        }
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Classified_receipts_and_independent_attribution_gate_the_driver_view()
    {
        var ct = TestContext.Current.CancellationToken;
        var start = database.Clock.GetUtcNow();
        var middle = start.AddMinutes(1);
        var last = middle.AddMinutes(1);
        var end = last.AddMinutes(1);
        var clock = new Clock(start);
        var install = new ApprovedFleetInstallation("speed-" + Guid.NewGuid().ToString("N"), Guid.NewGuid());
        await using var owner = database.Open(install.TenantId, permissions: [FleetPermissions.Manage], clock: clock);
        var service = owner.Service;
        var vehicle = await service.CreateVehicleAsync(new("SYNTH", "SYNTHETIC", "Demo", "Sample", 2026), ct);
        var driver = await service.CreateDriverAsync(new("Synthetic", "DEMO", "B", new DateOnly(2028, 1, 1)), ct);
        await service.AddDeviceMappingAsync(install, vehicle.Id,
            new(41, null, start.AddDays(1), null, Guid.NewGuid(), Guid.NewGuid()), ct);
        clock.Now = end;
        var mapping = await service.ResolveDeviceMappingAsync(install, vehicle.Id, FleetDeviceCapability.Diagnostics, start, end, ct);
        var registry = new SyntheticDeviceApprovalRegistry { Current = new(mapping, 1, start, end.AddHours(2)) };
        var samples = new Samples();
        var access = service.Diagnostics(install, registry, samples);
        async Task<FleetStoredCaptureReference> Import(DateTimeOffset time) =>
            (await access.ImportEvidenceAsync(vehicle.Id, time, time.AddSeconds(1), ct)).Reference.ShouldNotBeNull();
        var missing = await Import(start);
        var zero = await Import(middle);
        var moving = await Import(last);

        var grant = new FleetDriverEvidenceGrant(install.TenantId, driver.Id, vehicle.Id, install.InstallationId,
            mapping.DeviceId, mapping.Revision, 1, mapping.MappingId, Guid.NewGuid(), start, end);
        var proof = new Coverage();
        Task<FleetDriverSpeedViewResult> Read(DateTimeOffset from, DateTimeOffset until) =>
            access.DriverSpeedAsync(driver.Id, vehicle.Id, from, until, 30, proof, ct);
        (await Read(start, end)).Status.ShouldBe("unavailable");

        var gap = start.AddSeconds(2);
        proof.Current = new(mapping, driver.Revision, grant, gap, middle, true, []) { Origin = "synthetic" };
        var noSamples = await Read(gap, middle);
        noSamples.Status.ShouldBe("insufficient-data");
        noSamples.Summary.ShouldNotBeNull().HighestObservedKmh.ShouldBeNull();

        proof.Current = new(mapping, driver.Revision, grant, start, middle, true, [missing]) { Origin = "synthetic" };
        var absent = await Read(start, middle);
        absent.Status.ShouldBe("insufficient-data");
        var empty = absent.Summary.ShouldNotBeNull();
        empty.Origin.ShouldBe("synthetic");
        empty.MissingCount.ShouldBe(1);
        empty.ReportedCount.ShouldBe(0);
        empty.HighestObservedKmh.ShouldBeNull();
        empty.AboveThresholdCount.ShouldBeNull();

        proof.Current = new(mapping, driver.Revision, grant, middle, last, true, [zero]) { Origin = "synthetic" };
        var stopped = (await Read(middle, last)).Summary.ShouldNotBeNull();
        stopped.ReportedCount.ShouldBe(1);
        stopped.HighestObservedKmh.ShouldBe(0m);
        stopped.AboveThresholdCount.ShouldBe(0);

        var full = new FleetDriverCoverage(mapping, driver.Revision, grant, start, end, true, [moving, missing, zero])
            { Origin = "synthetic" };
        proof.Current = full;
        var allowed = await Read(start, end);
        allowed.Status.ShouldBe("ok");
        var view = allowed.Summary.ShouldNotBeNull();
        view.Origin.ShouldBe("synthetic");
        view.ReportedCount.ShouldBe(2);
        view.MissingCount.ShouldBe(1);
        view.HighestObservedKmh.ShouldBe(40.2336m);
        view.AboveThresholdCount.ShouldBe(1);

        foreach (var invalid in new[]
        {
            full with { Complete = false }, full with { Sources = [moving, zero] },
            full with { Origin = null }, full with { Origin = "device" },
            full with { Grant = grant with { DriverId = Guid.NewGuid() } },
            full with { Sources = [moving, zero, missing with { SourceDigest = new string('A', 64) }] }
        })
        {
            proof.Current = invalid;
            (await Read(start, end)).Summary.ShouldBeNull();
        }

        proof.Current = full;
        proof.WithdrawAfterRead = true;
        (await Read(start, end)).Status.ShouldBe("unavailable");
        proof.WithdrawAfterRead = false;
        proof.Current = full;
        await using var denied = database.Open(install.TenantId, permissions: [FleetPermissions.Manage], freshPermissions: [], clock: clock);
        (await denied.Service.Diagnostics(install, registry, samples)
            .DriverSpeedAsync(driver.Id, vehicle.Id, start, end, 30, proof, ct)).Status.ShouldBe("unavailable");
        samples.Origin = "device";
        (await Read(start, end)).Status.ShouldBe("unavailable");
        samples.Origin = "synthetic";
        registry.Current = null;
        (await Read(start, end)).Status.ShouldBe("unavailable");
        samples.Reads.ShouldBe(3);
    }
}
