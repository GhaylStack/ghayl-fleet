using GhaylFleet.Modules.Fleet.Contracts;
using GhaylFleet.Modules.Fleet.Services;
using Shouldly;
using Xunit;

namespace Fleet.Tests;

public sealed class FleetDiagnosticTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private static readonly Guid Vehicle = Guid.NewGuid();
    private static readonly Guid Installation = Guid.NewGuid();
    private static readonly DateTimeOffset End = new(2026, 12, 5, 10, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Start = End.AddHours(-1);
    private static readonly FleetPidSupport All = new(true, true, true);
    private static readonly FleetLiveDeviceApproval Approval = new(
        new("tenant", Guid.NewGuid(), Installation, Vehicle, Guid.NewGuid(), 41, Guid.NewGuid(), 3,
            FleetDeviceCapability.Diagnostics, Guid.NewGuid(), Guid.NewGuid()), 1, Start, End.AddHours(1));
    private static FleetDiagnosticGrant Grant => new("tenant", Installation, Vehicle, 41, 3, All, true, All)
        { MappingId = Approval.Mapping.MappingId, Authority = Approval };
    private static FleetDiagnosticCapture Capture => new("tenant", Installation, Vehicle, 41, 3, "sample-7",
        End.AddMinutes(-3).ToOffset(TimeSpan.FromHours(4)), End.AddMinutes(-2), null, null, null)
        { MappingId = Approval.Mapping.MappingId };

    private sealed class Clock : TimeProvider
    {
        internal DateTimeOffset Now { get; set; } = End;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class Boundary : IFleetDiagnosticAccess, IFleetDiagnosticSource
    {
        internal FleetDiagnosticGrant? Current { get; set; } = Grant;
        internal FleetDiagnosticCapture? Sample { get; init; } = Capture;
        internal Action<Boundary>? DuringRead { get; init; }
        internal int Reads { get; private set; }

        public Task<FleetDiagnosticGrant?> ResolveAsync(Guid vehicleId, DateTimeOffset fromUtc, DateTimeOffset toUtc, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            vehicleId.ShouldBe(Vehicle);
            fromUtc.ShouldBe(Start);
            toUtc.ShouldBe(End);
            return Task.FromResult(Current);
        }

        public Task<FleetDiagnosticCapture?> ReadAsync(FleetDiagnosticGrant grant, DateTimeOffset fromUtc,
            DateTimeOffset toUtc, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            grant.Authority.ShouldBeNull();
            grant.ShouldBe(Current.ShouldNotBeNull() with { Authority = null });
            fromUtc.ShouldBe(Start);
            toUtc.ShouldBe(End);
            Reads++;
            DuringRead?.Invoke(this);
            return Task.FromResult(Sample);
        }

        internal Task<FleetDiagnosticResult> FetchAsync() =>
            new FleetDiagnosticReader("tenant", Installation, this, this, new Clock()).ReadAsync(Vehicle, Start, End, Ct);
    }

    private static async Task<FleetDiagnosticSnapshot> SnapshotAsync(FleetDiagnosticCapture capture, FleetDiagnosticGrant? grant = null)
    {
        var result = await new Boundary { Current = grant ?? Grant, Sample = capture }.FetchAsync();
        result.Status.ShouldBe("ok");
        var snapshot = result.Snapshot.ShouldNotBeNull();
        snapshot.MappingId.ShouldBe(Approval.Mapping.MappingId);
        return snapshot;
    }

    private static async Task InvalidAsync(FleetDiagnosticCapture capture)
    {
        var result = await new Boundary { Sample = capture }.FetchAsync();
        result.Status.ShouldBe("invalid-capture");
        result.Snapshot.ShouldBeNull();
    }

    [Fact]
    public async Task Maps_only_supported_decoded_units_and_preserves_original_values_and_attribution()
    {
        var snapshot = await SnapshotAsync(Capture with
        {
            Readings = [new("05", 212, "degF"), new("0c", 812.25m, "rpm"), new("0D", 30m, "mph"), new("FF", 2, "other")]
        });
        snapshot.TenantId.ShouldBe("tenant");
        snapshot.InstallationId.ShouldBe(Installation);
        snapshot.VehicleId.ShouldBe(Vehicle);
        snapshot.DeviceId.ShouldBe(41);
        snapshot.MappingRevision.ShouldBe(3);
        snapshot.CaptureId.ShouldBe("sample-7");
        snapshot.EventTimeUtc.ShouldBe(End.AddMinutes(-3));
        snapshot.EventTimeUtc.Offset.ShouldBe(TimeSpan.Zero);
        snapshot.ProviderReceivedUtc.ShouldBe(End.AddMinutes(-2));
        snapshot.ObservedOnUtc.ShouldBe(End);
        snapshot.Readings[0].ShouldBe(new FleetPidReading("05", "reported", 100m, "degC", 212m, "degF"));
        snapshot.Readings[1].ShouldBe(new FleetPidReading("0C", "reported", 812.25m, "rpm", 812.25m, "rpm"));
        snapshot.Readings[2].ShouldBe(new FleetPidReading("0D", "reported", 48.280320m, "km/h", 30m, "mph"));
        snapshot.Readings[3].ShouldBe(new FleetPidReading("FF", "unsupported"));
        snapshot.ToString().ShouldBe(nameof(FleetDiagnosticSnapshot));
    }

    [Fact]
    public async Task Missing_unsupported_invalid_and_reported_zero_remain_distinct()
    {
        var snapshot = await SnapshotAsync(Capture with
        {
            Readings = [new("05", null, "degC"), new("0C", 1200m, "rpm"), new("0D", 0m, "km/h")],
            TroubleCodes = [new("P0123", "confirmed")], FreezeFrames = []
        }, Grant with { Live = new(true, false, true), TroubleCodes = false, FreezeFrame = null });
        snapshot.Readings[0].ShouldBe(new FleetPidReading("05", "missing"));
        snapshot.Readings[1].ShouldBe(new FleetPidReading("0C", "unsupported"));
        snapshot.Readings[2].Value.ShouldBe(0m);
        snapshot.TroubleCodeStatus.ShouldBe("unsupported");
        snapshot.TroubleCodes.ShouldBeEmpty();
        snapshot.FreezeFrameStatus.ShouldBe("unsupported");

        var invalid = await SnapshotAsync(Capture with
        {
            Readings = [new("05", -41, "degC"), new("0C", 1, "km/h"), new("0D", decimal.MaxValue, "mph")]
        });
        invalid.Readings.All(x => x.Status == "invalid" && x.Value is null).ShouldBeTrue();
        invalid.TroubleCodeStatus.ShouldBe("missing");
        invalid.FreezeFrameStatus.ShouldBe("missing");
        var empty = await SnapshotAsync(Capture with { TroubleCodes = [], FreezeFrames = [] });
        empty.TroubleCodeStatus.ShouldBe("empty");
        empty.FreezeFrameStatus.ShouldBe("empty");
    }

    [Fact]
    public async Task Trouble_code_states_and_historical_freeze_values_stay_separate_from_live_measurements()
    {
        var snapshot = await SnapshotAsync(Capture with
        {
            Readings = [new("0D", 2, "km/h")],
            TroubleCodes = [new("p012a", "pending"), new("P012A", "pending"), new("P012A", "confirmed")],
            FreezeFrames = [new(0, "u0100", Start, [new("0D", 73, "km/h"), new("05", 88, "degC")])]
        }, Grant with { FreezeFrame = new(false, false, true) });
        snapshot.TroubleCodeStatus.ShouldBe("reported");
        snapshot.TroubleCodes.Count.ShouldBe(2);
        snapshot.TroubleCodes[0].ShouldBe(new FleetTroubleCode("P012A", "pending"));
        snapshot.TroubleCodes[1].ReportedState.ShouldBe("confirmed");
        snapshot.FreezeFrameStatus.ShouldBe("reported");
        var frame = snapshot.FreezeFrames.Single();
        frame.TriggerCode.ShouldBe("U0100");
        frame.EventTimeUtc.ShouldBe(Start);
        frame.Readings[0].Status.ShouldBe("unsupported");
        frame.Readings[2].Value.ShouldBe(73m);
        snapshot.Readings[2].Value.ShouldBe(2m);
    }

    [Fact]
    public async Task Rejects_ambiguous_codes_frames_timestamps_and_oversized_captures()
    {
        FleetDiagnosticCapture[] invalid =
        [
            Capture with { CaptureId = "unsafe/value" }, Capture with { EventTime = Start.AddTicks(-1) },
            Capture with { ProviderReceived = Start }, Capture with { ProviderReceived = End.AddSeconds(1) },
            Capture with { Readings = [null] }, Capture with { Readings = [new("XX", 1, "rpm")] },
            Capture with { Readings = [new("0C", 1, "rpm"), new("0c", 2, "rpm")] },
            Capture with { TroubleCodes = [new("P0000", "confirmed")] },
            Capture with { TroubleCodes = [new("P1234", "cleared")] },
            Capture with { TroubleCodes = Enumerable.Repeat(new FleetTroubleCode("P1234", "pending"), 65).ToArray() },
            Capture with { FreezeFrames = [new(1, "U0100", End, [])] },
            Capture with { FreezeFrames = [new(1, "U0100", Start.AddSeconds(-1), [])] },
            Capture with { FreezeFrames = [new(1, "P4ABC", Start, [])] },
            Capture with { FreezeFrames = [new(1, "U0100", Start, []), new(1, "P0123", Start, [])] }
        ];
        foreach (var capture in invalid) await InvalidAsync(capture);
    }

    [Fact]
    public async Task Rechecks_mapping_scope_and_capabilities_before_releasing_any_capture()
    {
        FleetDiagnosticGrant?[] denied =
        [
            Grant with { MappingId = null }, Grant with { MappingId = Guid.Empty }, Grant with { Authority = null },
            Grant with { Authority = Approval with { Mapping = Approval.Mapping with { ApprovalId = Guid.Empty } } },
            Grant with { Authority = Approval with { Mapping = Approval.Mapping with { RetentionPolicyId = Guid.Empty } } },
            Grant with { Authority = Approval with { Mapping = Approval.Mapping with { ActorId = Guid.Empty } } },
            Grant with { Authority = Approval with { UntilExclusiveUtc = End } },
            null, Grant with { TenantId = "other" }, Grant with { InstallationId = Guid.NewGuid() },
            Grant with { VehicleId = Guid.NewGuid() }, Grant with { DeviceId = 0 }, Grant with { MappingRevision = 0 }
        ];
        foreach (var grant in denied)
        {
            var boundary = new Boundary { Current = grant };
            (await boundary.FetchAsync()).Status.ShouldBe("unavailable");
            boundary.Reads.ShouldBe(0);
        }
        var replacement = Approval.Mapping with { MappingId = Guid.NewGuid() };
        FleetDiagnosticGrant?[] revoked =
        [
            Grant with { MappingId = replacement.MappingId, Authority = Approval with { Mapping = replacement } },
            Grant with { Authority = Approval with { PolicyRevision = 2 } },
            Grant with { Authority = Approval with { Mapping = Approval.Mapping with { UnitId = Guid.NewGuid() } } },
            Grant with { Authority = Approval with { Mapping = Approval.Mapping with { ApprovalId = Guid.NewGuid() } } },
            null, Grant with { MappingRevision = 4 }, Grant with { TenantId = "other" },
            Grant with { Live = new(false, false, false) }, Grant with { DeviceId = 42 }
        ];
        foreach (var grant in revoked)
        {
            var boundary = new Boundary { DuringRead = b => b.Current = grant };
            var result = await boundary.FetchAsync();
            result.Status.ShouldBe("unavailable");
            result.Snapshot.ShouldBeNull();
            boundary.Reads.ShouldBe(1);
        }
    }

    [Fact]
    public async Task Capture_identity_and_live_expiry_must_both_hold_at_release()
    {
        foreach (Guid? id in new Guid?[] { null, Guid.Empty, Guid.NewGuid() })
        {
            var mismatch = new Boundary { Sample = Capture with { MappingId = id } };
            (await mismatch.FetchAsync()).Status.ShouldBe("unavailable");
        }
        var clock = new Clock();
        var boundary = new Boundary { DuringRead = _ => clock.Now = Approval.UntilExclusiveUtc };
        var reader = new FleetDiagnosticReader("tenant", Installation, boundary, boundary, clock);
        (await reader.ReadAsync(Vehicle, Start, End, Ct)).Status.ShouldBe("unavailable");
        boundary.Reads.ShouldBe(1);
    }

    [Fact]
    public async Task Missing_source_wrong_identity_and_invalid_intervals_cannot_produce_observations()
    {
        FleetDiagnosticCapture?[] rejected =
        [
            null, Capture with { TenantId = "other" }, Capture with { DeviceId = 42 }, Capture with { MappingRevision = 4 },
            Capture with { VehicleId = Guid.NewGuid() }, Capture with { InstallationId = Guid.NewGuid() }
        ];
        foreach (var sample in rejected)
        {
            var result = await new Boundary { Sample = sample }.FetchAsync();
            result.Status.ShouldBe("unavailable");
            result.Snapshot.ShouldBeNull();
        }
        var boundary = new Boundary();
        var disabled = new FleetDiagnosticReader("tenant", Installation, boundary, null, new Clock());
        (await disabled.ReadAsync(Vehicle, Start, End, Ct)).Status.ShouldBe("unavailable");
        var reader = new FleetDiagnosticReader("tenant", Installation, boundary, boundary, new Clock());
        (await reader.ReadAsync(Vehicle, End, Start, Ct)).Status.ShouldBe("invalid-window");
        (await reader.ReadAsync(Vehicle, End.AddDays(-2), End, Ct)).Status.ShouldBe("invalid-window");
        boundary.Reads.ShouldBe(0);
    }
}
