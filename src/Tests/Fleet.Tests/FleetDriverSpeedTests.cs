using GhaylFleet.Modules.Fleet.Contracts;
using GhaylFleet.Modules.Fleet.Services;
using Shouldly;
using Xunit;

namespace Fleet.Tests;

public sealed class FleetDriverSpeedTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private static readonly Guid Driver = Guid.NewGuid();
    private static readonly Guid Vehicle = Guid.NewGuid();
    private static readonly Guid Installation = Guid.NewGuid();
    private static readonly DateTimeOffset End = new(2026, 12, 5, 10, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Start = End.AddHours(-1);
    private static readonly Guid Mapping = Guid.NewGuid();
    private static readonly Guid Attribution = Guid.NewGuid();
    private static FleetDriverEvidenceGrant Grant => new("tenant", Driver, Vehicle, Installation, 41, 3, 9,
        Mapping, Attribution, Start, End);

    private sealed class Clock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => End.AddMinutes(5);
    }

    private sealed class History : IFleetDriverEvidenceAccess, IFleetDiagnosticHistory
    {
        internal FleetDriverEvidenceGrant? Current { get; set; } = Grant;
        internal IReadOnlyList<FleetDiagnosticSnapshot>? Captures { get; init; } = [];
        internal Action<History>? DuringRead { get; init; }
        internal Func<FleetDriverEvidenceWindow, FleetDriverEvidenceWindow>? ChangeWindow { get; init; }
        internal int Reads { get; private set; }

        public Task<FleetDriverEvidenceGrant?> ResolveAsync(Guid driverId, Guid vehicleId, DateTimeOffset fromInclusiveUtc,
            DateTimeOffset untilExclusiveUtc, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            driverId.ShouldBe(Driver);
            vehicleId.ShouldBe(Vehicle);
            fromInclusiveUtc.ShouldBe(Start);
            untilExclusiveUtc.ShouldBe(End);
            return Task.FromResult(Current);
        }

        public Task<FleetDriverEvidenceWindow?> ReadAsync(FleetDriverEvidenceGrant grant,
            DateTimeOffset fromInclusiveUtc, DateTimeOffset untilExclusiveUtc, int limit, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            grant.ShouldBe(Current);
            limit.ShouldBe(1001);
            Reads++;
            DuringRead?.Invoke(this);
            if (Captures is null) return Task.FromResult<FleetDriverEvidenceWindow?>(null);
            var window = new FleetDriverEvidenceWindow(grant, fromInclusiveUtc, untilExclusiveUtc, true, Captures);
            return Task.FromResult<FleetDriverEvidenceWindow?>(ChangeWindow?.Invoke(window) ?? window);
        }

        internal Task<FleetDriverSpeedResult> FetchAsync(decimal? threshold = 50m) =>
            new FleetDriverSpeedReader(this, this, new Clock()).ReadAsync(Driver, Vehicle, Start, End, threshold, Ct);
    }

    // Feed the actual F08 normalization boundary. These are isolated fixtures,
    // never production observations or evidence of physical driver identity.
    private sealed class CaptureSource : IFleetDiagnosticAccess, IFleetDiagnosticSource
    {
        private readonly FleetLiveDeviceApproval approval = new(
            new("tenant", Guid.NewGuid(), Installation, Vehicle, Guid.NewGuid(), 41, Mapping, 3,
                FleetDeviceCapability.Diagnostics, Guid.NewGuid(), Guid.NewGuid()), 1, Start, End.AddHours(1));

        public Task<FleetDiagnosticGrant?> ResolveAsync(Guid vehicleId, DateTimeOffset fromUtc, DateTimeOffset toUtc, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            return Task.FromResult<FleetDiagnosticGrant?>(new("tenant", Installation, vehicleId, 41, 3,
                new(false, false, true), false, new(false, false, true)) { MappingId = Mapping, Authority = approval });
        }

        public Task<FleetDiagnosticCapture?> ReadAsync(FleetDiagnosticGrant grant, DateTimeOffset fromUtc,
            DateTimeOffset toUtc, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            return Task.FromResult<FleetDiagnosticCapture?>(new("tenant", Installation, Vehicle, 41, 3, "mph",
                Start.AddMinutes(30), End, [new("0D", 40m, "mph")], null,
                [new(0, "P0123", Start, [new("0D", 150m, "km/h")])]) { MappingId = Mapping });
        }
    }

    private static FleetDiagnosticSnapshot Sample(string id, FleetPidReading reading) =>
        new("tenant", Installation, Vehicle, 41, 3, id, Start, Start.AddMinutes(1), End, [reading], "missing", [], "missing", [])
        { MappingId = Mapping };

    [Fact]
    public async Task Actual_normalizer_output_drives_ordered_threshold_counts_without_freeze_or_duplicate_inflation()
    {
        var source = new CaptureSource();
        var result = await new FleetDiagnosticReader("tenant", Installation, source, source, new Clock()).ReadAsync(Vehicle, Start, End, Ct);
        var converted = result.Snapshot.ShouldNotBeNull();
        var equal = Sample("equal", new("0D", "reported", 50m, "km/h", 50m, "km/h"));
        var zero = Sample("zero", new("0D", "reported", 0m, "km/h", 0m, "km/h"));
        var history = new History
        {
            Captures =
            [
                converted, zero, equal with { ObservedOnUtc = End.AddMinutes(2) }, equal,
                Sample("missing", new("0D", "missing")), Sample("unsupported", new("0D", "unsupported")),
                Sample("invalid", new("0D", "invalid"))
            ]
        };
        var response = await history.FetchAsync();
        response.Status.ShouldBe("ok");
        var summary = response.Summary.ShouldNotBeNull();
        summary.DriverId.ShouldBe(Driver);
        summary.MappingId.ShouldBe(Mapping);
        summary.AttributionId.ShouldBe(Attribution);
        summary.AttributionRevision.ShouldBe(9);
        summary.MappingRevision.ShouldBe(3);
        summary.FromInclusiveUtc.ShouldBe(Start);
        summary.UntilExclusiveUtc.ShouldBe(End);
        summary.ThresholdKmh.ShouldBe(50m);
        summary.ReportedCount.ShouldBe(3);
        summary.MissingCount.ShouldBe(1);
        summary.UnsupportedCount.ShouldBe(1);
        summary.InvalidCount.ShouldBe(1);
        summary.HighestObservedKmh.ShouldBe(64.37376m);
        summary.AboveThresholdCount.ShouldBe(1);
        summary.Observations.Count.ShouldBe(6);
        summary.Observations[0].CaptureId.ShouldBe("equal");
        summary.Observations[0].ObservedOnUtc.ShouldBe(End);
        summary.Observations[0].AboveThreshold.ShouldBe(false);
        summary.Observations[^1].CaptureId.ShouldBe("mph");
        summary.Observations[^1].AboveThreshold.ShouldBe(true);
        summary.Observations[^1].SourceValue.ShouldBe(40m);
        summary.Observations[^1].SourceUnit.ShouldBe("mph");
        summary.Observations.Single(x => x.Status == "missing").AboveThreshold.ShouldBeNull();
    }

    [Fact]
    public async Task Empty_and_unmeasured_history_have_no_fabricated_zero_peak_or_above_threshold_count()
    {
        var empty = await new History().FetchAsync();
        empty.Status.ShouldBe("insufficient-data");
        empty.Summary.ShouldNotBeNull().HighestObservedKmh.ShouldBeNull();
        var absent = Sample("unknown", new("0C", "reported", 900, "rpm"));
        var missing = await new History { Captures = [absent] }.FetchAsync();
        missing.Status.ShouldBe("insufficient-data");
        var summary = missing.Summary.ShouldNotBeNull();
        summary.AboveThresholdCount.ShouldBeNull();
        summary.HighestObservedKmh.ShouldBeNull();
        summary.MissingCount.ShouldBe(1);
        var stopped = Sample("zero", new("0D", "reported", 0, "km/h", 0, "km/h"));
        var actual = await new History { Captures = [stopped] }.FetchAsync(0);
        actual.Status.ShouldBe("ok");
        actual.Summary.ShouldNotBeNull().AboveThresholdCount.ShouldBe(0);
    }

    [Fact]
    public async Task Requires_explicit_threshold_window_and_verified_driver_before_reading()
    {
        var history = new History();
        foreach (decimal? threshold in new decimal?[] { null, -1, 256 })
            (await history.FetchAsync(threshold)).Status.ShouldBe("invalid-threshold");
        var reader = new FleetDriverSpeedReader(history, history, new Clock());
        (await reader.ReadAsync(Driver, Vehicle, End, End, 50, Ct)).Status.ShouldBe("invalid-window");
        (await reader.ReadAsync(Driver, Vehicle, Start.AddDays(-1), End, 50, Ct)).Status.ShouldBe("invalid-window");
        FleetDriverEvidenceGrant?[] denied =
        [
            null, Grant with { DriverId = Guid.NewGuid() }, Grant with { VehicleId = Guid.NewGuid() },
            Grant with { AttributionRevision = 0 }, Grant with { MappingRevision = 0 }, Grant with { TenantId = "" },
            Grant with { MappingId = Guid.Empty }, Grant with { AttributionId = Guid.Empty },
            Grant with { VerifiedFromInclusiveUtc = Start.AddTicks(1) }, Grant with { VerifiedUntilExclusiveUtc = End.AddTicks(-1) }
        ];
        foreach (var grant in denied)
        {
            history.Current = grant;
            (await history.FetchAsync()).Status.ShouldBe("unavailable");
        }
        history.Reads.ShouldBe(0);
    }

    [Fact]
    public async Task Revocation_mapping_or_driver_attribution_change_discards_all_results()
    {
        FleetDriverEvidenceGrant?[] changes =
        [
            null, Grant with { DriverId = Guid.NewGuid() }, Grant with { AttributionRevision = 10 },
            Grant with { MappingRevision = 4 }, Grant with { TenantId = "other" },
            Grant with { MappingId = Guid.NewGuid() }, Grant with { AttributionId = Guid.NewGuid() }
        ];
        foreach (var replacement in changes)
        {
            var history = new History
            {
                Captures = [Sample("one", new("0D", "reported", 90, "km/h", 90, "km/h"))],
                DuringRead = h => h.Current = replacement
            };
            var result = await history.FetchAsync();
            result.Status.ShouldBe("unavailable");
            result.Summary.ShouldBeNull();
            history.Reads.ShouldBe(1);
        }
    }

    [Fact]
    public async Task Mixed_scope_conflicting_replays_incomplete_and_out_of_window_evidence_fail_closed()
    {
        var sample = Sample("one", new("0D", "reported", 75, "km/h", 75, "km/h"));
        FleetDiagnosticSnapshot[] invalid =
        [
            sample with { TenantId = "other" }, sample with { VehicleId = Guid.NewGuid() },
            sample with { DeviceId = 42 }, sample with { InstallationId = Guid.NewGuid() },
            sample with { MappingId = null }, sample with { MappingId = Guid.NewGuid() },
            sample with { MappingRevision = 4 }, sample with { EventTimeUtc = Start.AddTicks(-1) },
            sample with { EventTimeUtc = End, ProviderReceivedUtc = End }, sample with { CaptureId = "" },

            sample with { Readings = [new("0D", "reported", 20, "mph")] },
            sample with { Readings = [new("0D", "reported", 75, "km/h")] },
            sample with { Readings = [new("0D", "reported", 75, "km/h", 40, "mph")] },
            sample with { Readings = [new("0D", "reported", null, "km/h")] },
            sample with { Readings = [new("0D", "missing", 0)] },
            sample with { Readings = [new("0D", "missing"), new("0D", "invalid")] }
        ];
        foreach (var bad in invalid)
        {
            var result = await new History { Captures = [sample with { CaptureId = "other" }, bad] }.FetchAsync();
            result.Status.ShouldBe("unavailable");
            result.Summary.ShouldBeNull();
        }
        var conflict = sample with { Readings = [new("0D", "reported", 76, "km/h", 76, "km/h")] };
        (await new History { Captures = [sample, conflict] }.FetchAsync()).Status.ShouldBe("unavailable");
        (await new History { Captures = null }.FetchAsync()).Status.ShouldBe("unavailable");
        (await new History { Captures = Enumerable.Repeat(sample, 1001).ToArray() }.FetchAsync()).Status.ShouldBe("unavailable");
    }

    [Fact]
    public async Task Require_explicit_complete_coverage_bound_to_the_exact_driver_approval_and_window()
    {
        var offline = new FleetDriverSpeedReader(null, null, new Clock());
        (await offline.ReadAsync(Driver, Vehicle, Start, End, 50, Ct)).ShouldBe(new FleetDriverSpeedResult("unavailable"));
        Func<FleetDriverEvidenceWindow, FleetDriverEvidenceWindow>[] changes =
        [
            w => w with { Complete = false },
            w => w with { FromInclusiveUtc = Start.AddTicks(1) },
            w => w with { UntilExclusiveUtc = End.AddTicks(-1) },
            w => w with { Grant = Grant with { DriverId = Guid.NewGuid() } },
            w => w with { Grant = Grant with { AttributionId = Guid.NewGuid() } },
            w => w with { Grant = Grant with { MappingId = Guid.NewGuid() } }
        ];
        foreach (var change in changes)
        {
            var result = await new History { ChangeWindow = change }.FetchAsync();
            result.ShouldBe(new FleetDriverSpeedResult("unavailable"));
        }
    }
}
