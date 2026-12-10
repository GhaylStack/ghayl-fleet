using System.Net;
using System.Text;
using GhaylFleet.Modules.Fleet.Contracts;
using GhaylFleet.Modules.Fleet.Services;
using Shouldly;
using Xunit;

namespace Fleet.Tests;

public sealed class FleetTraccarTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private static readonly Guid Vehicle = Guid.NewGuid();
    private static readonly Guid Installation = Guid.NewGuid();
    private static readonly DateTimeOffset End = new(2026, 12, 5, 10, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Start = End.AddHours(-1);
    private static FleetTraccarOptions Approved => new(true, "tenant-a", Installation, "https://10.0.0.8:8443");
    private static readonly FleetLiveDeviceApproval Approval = new(
        new("tenant-a", Guid.NewGuid(), Installation, Vehicle, Guid.NewGuid(), 41, Guid.NewGuid(), 3,
            FleetDeviceCapability.Position, Guid.NewGuid(), Guid.NewGuid()), 1, Start, End.AddHours(1));
    private static FleetPositionGrant Grant => new("tenant-a", Installation, Vehicle, 41, 3)
        { MappingId = Approval.Mapping.MappingId, Authority = Approval };
    private const string FixtureBearer = "fixture-only";
    private const string Point = """
        {"id":7,"deviceId":41,"valid":true,"latitude":12.125,"longitude":-30.25,
         "fixTime":"2026-12-05T13:15:00+04:00","serverTime":"2026-12-05T09:16:00Z",
         "attributes":{"unneeded":"discard"}}
        """;

    private sealed class Clock : TimeProvider
    {
        internal DateTimeOffset Now { get; set; } = End.AddMinutes(5);
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class Access : IFleetPositionAccess
    {
        internal FleetPositionGrant? Current { get; set; } = Grant;
        internal int Calls { get; private set; }

        public Task<FleetPositionGrant?> ResolveAsync(Guid vehicleId, DateTimeOffset fromUtc, DateTimeOffset toUtc, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            vehicleId.ShouldBe(Vehicle);
            fromUtc.ShouldBe(Start);
            toUtc.ShouldBe(End);
            fromUtc.Offset.ShouldBe(TimeSpan.Zero);
            toUtc.Offset.ShouldBe(TimeSpan.Zero);
            Calls++;
            return Task.FromResult(Current);
        }
    }

    private sealed class Transport(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> respond) : HttpMessageHandler
    {
        internal int Calls { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            return respond(request, cancellationToken);
        }
    }

    private static Task<HttpResponseMessage> Reply(string json, HttpStatusCode status = HttpStatusCode.OK, string media = "application/json") =>
        Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(json, Encoding.UTF8, media) });

    private static void Unavailable(FleetPositionBatch batch)
    {
        batch.Status.ShouldBe("unavailable");
        batch.Positions.ShouldBeEmpty();
    }

    private static async Task DeniedAsync(FleetTraccarOptions options, string? credential, Access? access)
    {
        using var transport = new Transport((_, _) => Reply("[]"));
        using var reader = new FleetTraccarPositionReader(options, credential, access, new Clock(), transport);
        Unavailable(await reader.ReadAsync(Vehicle, Start, End, Ct));
        transport.Calls.ShouldBe(0);
    }

    private static async Task<FleetPositionBatch> ReadAsync(string body, HttpStatusCode status = HttpStatusCode.OK, string media = "application/json")
    {
        using var transport = new Transport((_, _) => Reply(body, status, media));
        using var reader = new FleetTraccarPositionReader(Approved, FixtureBearer, new Access(), new Clock(), transport);
        var result = await reader.ReadAsync(Vehicle, Start, End, Ct);
        transport.Calls.ShouldBe(1);
        return result;
    }

    [Fact]
    public void Production_transport_disables_redirects_proxy_cookies_and_trace_propagation()
    {
        using var handler = FleetTraccarPositionReader.CreateHandler();
        handler.AllowAutoRedirect.ShouldBeFalse();
        handler.UseProxy.ShouldBeFalse();
        handler.UseCookies.ShouldBeFalse();
        handler.ActivityHeadersPropagator.ShouldBeNull();
        handler.Credentials.ShouldBeNull();
        handler.SslOptions.RemoteCertificateValidationCallback.ShouldBeNull();
    }

    [Fact]
    public async Task Missing_configuration_credentials_or_nonlocal_origins_never_send()
    {
        await DeniedAsync(new(), null, null);
        await DeniedAsync(Approved with { Enabled = false }, FixtureBearer, new Access());
        await DeniedAsync(Approved with { InstallationId = Guid.Empty }, FixtureBearer, new Access());
        await DeniedAsync(Approved with { TenantId = null }, FixtureBearer, new Access());
        foreach (string? value in new string?[] { null, "", " ", "invalid\r\nheader", "a b", "===" })
            await DeniedAsync(Approved, value, new Access());
        foreach (string? origin in new string?[]
        {
            null, "https://example.invalid", "http://10.0.0.1", "https://8.8.8.8", "https://169.254.169.254",
            "https://user@127.0.0.1", "http://127.0.0.1:0", "http://127.0.0.1/api", "http://127.0.0.1/?token=x",
            "http://127.0.0.1/#fragment", "file:///tmp/example"
        })
            await DeniedAsync(Approved with { Origin = origin }, FixtureBearer, new Access());
    }

    [Fact]
    public async Task Missing_or_mismatched_authenticated_mapping_never_sends()
    {
        await DeniedAsync(Approved, FixtureBearer, null);
        FleetPositionGrant?[] rejected =
        [
            Grant with { MappingId = Guid.Empty }, Grant with { MappingId = Guid.NewGuid() }, Grant with { Authority = null },
            Grant with { Authority = Approval with { PolicyRevision = 0 } },
            Grant with { Authority = Approval with { FromInclusiveUtc = Start.AddSeconds(1) } },
            Grant with { Authority = Approval with { UntilExclusiveUtc = End.AddMinutes(5) } },
            Grant with { Authority = Approval with { Mapping = Approval.Mapping with { Capability = FleetDeviceCapability.Diagnostics } } },
            null, Grant with { TenantId = "tenant-b" }, Grant with { InstallationId = Guid.NewGuid() },
            Grant with { VehicleId = Guid.NewGuid() }, Grant with { DeviceId = 0 }, Grant with { MappingRevision = 0 }
        ];
        foreach (var grant in rejected)
            await DeniedAsync(Approved, FixtureBearer, new Access { Current = grant });
    }

    [Fact]
    public async Task Rejects_invalid_windows_before_access_or_transport()
    {
        var access = new Access();
        using var transport = new Transport((_, _) => Reply("[]"));
        using var reader = new FleetTraccarPositionReader(Approved, FixtureBearer, access, new Clock(), transport);
        (DateTimeOffset From, DateTimeOffset To)[] invalid =
        [
            (default, End), (End, End), (End, Start), (End.AddDays(-1).AddMilliseconds(-1), End),
            (Start, End.AddHours(1)), (Start.AddTicks(1), End), (Start, End.AddTicks(-1))
        ];
        foreach (var (from, to) in invalid)
        {
            var result = await reader.ReadAsync(Vehicle, from, to, Ct);
            result.Status.ShouldBe("invalid-window");
            result.Positions.ShouldBeEmpty();
        }
        Unavailable(await reader.ReadAsync(Guid.Empty, Start, End, Ct));
        access.Calls.ShouldBe(0);
        transport.Calls.ShouldBe(0);
    }

    [Fact]
    public async Task Reads_only_one_mapped_device_and_keeps_fix_receipt_and_observation_separate()
    {
        var access = new Access();
        using var transport = new Transport((request, token) =>
        {
            token.CanBeCanceled.ShouldBeTrue();
            request.Method.ShouldBe(HttpMethod.Get);
            request.RequestUri!.AbsoluteUri.ShouldBe("https://10.0.0.8:8443/api/positions?deviceId=41" +
                "&from=2026-12-05T09%3A00%3A00.000Z&to=2026-12-05T10%3A00%3A00.000Z&limit=251");
            request.Content.ShouldBeNull();
            request.Headers.Authorization!.Scheme.ShouldBe("Bearer");
            string.Equals(request.Headers.Authorization.Parameter, FixtureBearer, StringComparison.Ordinal).ShouldBeTrue();
            request.Headers.CacheControl!.NoStore.ShouldBeTrue();
            return Reply("[" + Point + "]");
        });
        using var reader = new FleetTraccarPositionReader(Approved, FixtureBearer, access, new Clock(), transport);
        var batch = await reader.ReadAsync(Vehicle, Start.ToOffset(TimeSpan.FromHours(4)), End, Ct);
        batch.Status.ShouldBe("ok");
        var point = batch.Positions.Single();
        point.InstallationId.ShouldBe(Installation);
        point.VehicleId.ShouldBe(Vehicle);
        point.MappingRevision.ShouldBe(3);
        point.MappingId.ShouldBe(Approval.Mapping.MappingId);
        point.DeviceId.ShouldBe(41);
        point.PositionId.ShouldBe(7);
        point.EventTimeUtc.ShouldBe(Start.AddMinutes(15));
        point.EventTimeUtc.Offset.ShouldBe(TimeSpan.Zero);
        point.ProviderReceivedUtc.ShouldBe(Start.AddMinutes(16));
        point.ObservedOnUtc.ShouldBe(End.AddMinutes(5));
        point.Latitude.ShouldBe(12.125m);
        point.Longitude.ShouldBe(-30.25m);
        point.ToString().ShouldBe(nameof(FleetPosition));
        access.Calls.ShouldBe(2);
        transport.Calls.ShouldBe(1);
    }

    private static async Task RevokedAsync(FleetPositionGrant? replacement)
    {
        var access = new Access();
        using var transport = new Transport((_, _) =>
        {
            access.Current = replacement;
            return Reply("[" + Point + "]");
        });
        using var reader = new FleetTraccarPositionReader(Approved, FixtureBearer, access, new Clock(), transport);
        Unavailable(await reader.ReadAsync(Vehicle, Start, End, Ct));
        access.Calls.ShouldBe(2);
    }

    [Fact]
    public async Task Revocation_or_remapping_during_fetch_discards_the_entire_response()
    {
        await RevokedAsync(null);
        await RevokedAsync(Grant with { MappingRevision = 4 });
        await RevokedAsync(Grant with { TenantId = "tenant-b" });
        await RevokedAsync(Grant with { DeviceId = 42 });
        await RevokedAsync(Grant with { VehicleId = Guid.NewGuid() });
        await RevokedAsync(Grant with { InstallationId = Guid.NewGuid() });
        var replacement = Approval.Mapping with { MappingId = Guid.NewGuid() };
        await RevokedAsync(Grant with { MappingId = replacement.MappingId, Authority = Approval with { Mapping = replacement } });
        await RevokedAsync(Grant with { Authority = Approval with { PolicyRevision = 2 } });
        await RevokedAsync(Grant with { Authority = Approval with { Mapping = Approval.Mapping with { ActorId = Guid.NewGuid() } } });
    }

    [Fact]
    public async Task Expiry_during_position_read_discards_even_an_unchanged_grant()
    {
        var clock = new Clock();
        var access = new Access();
        using var transport = new Transport((_, _) =>
        {
            clock.Now = Approval.UntilExclusiveUtc;
            return Reply("[" + Point + "]");
        });
        using var reader = new FleetTraccarPositionReader(Approved, FixtureBearer, access, clock, transport);
        Unavailable(await reader.ReadAsync(Vehicle, Start, End, Ct));
        access.Calls.ShouldBe(2);
    }

    [Fact]
    public async Task Empty_history_is_explicit_and_identical_duplicates_collapse_in_event_order()
    {
        var empty = await ReadAsync("[]");
        empty.Status.ShouldBe("empty");
        empty.Positions.ShouldBeEmpty();
        string earlier = Point.Replace("\"id\":7", "\"id\":8", StringComparison.Ordinal)
            .Replace("13:15:00", "13:00:00", StringComparison.Ordinal);
        var ordered = await ReadAsync("[" + Point + "," + earlier + "," + Point + "]");
        ordered.Status.ShouldBe("ok");
        ordered.Positions.Select(x => x.PositionId).ToArray().ShouldBe(new long[] { 8, 7 });
        string last = Point.Replace("13:15:00", "14:00:00", StringComparison.Ordinal)
            .Replace("12.125", "0", StringComparison.Ordinal).Replace("-30.25", "0", StringComparison.Ordinal);
        var explicitZero = (await ReadAsync("[" + last + "]")).Positions.Single();
        explicitZero.EventTimeUtc.ShouldBe(End);
        explicitZero.Latitude.ShouldBe(0m);
        explicitZero.Longitude.ShouldBe(0m);
        string conflicting = Point.Replace("12.125", "0", StringComparison.Ordinal);
        Unavailable(await ReadAsync("[" + Point + "," + conflicting + "]"));
    }

    [Fact]
    public async Task Malformed_cross_device_invalid_or_out_of_window_rows_never_leak_a_partial_batch()
    {
        (string Before, string After)[] replacements =
        [
            ("\"deviceId\":41", "\"deviceId\":42"), ("\"deviceId\":41", "\"deviceId\":null"),
            ("\"id\":7", "\"id\":0"), ("\"id\":7", "\"id\":7,\"id\":8"),
            ("\"valid\":true", "\"valid\":false"), ("latitude", "unrelated"),
            ("12.125", "null"), ("12.125", "91"), ("-30.25", "-181"), ("12.125", "\"NaN\""),
            ("12.125", "1e200"), ("13:15:00", "12:59:59"), ("13:15:00", "14:00:01"),
            ("+04:00", ""), ("serverTime", "unrelated"), ("09:16:00Z", "09:16:00")
        ];
        string distinct = Point.Replace("\"id\":7", "\"id\":9", StringComparison.Ordinal);
        foreach (var (before, after) in replacements)
            Unavailable(await ReadAsync("[" + distinct + "," + Point.Replace(before, after, StringComparison.Ordinal) + "]"));
        foreach (string bad in new[] { "[", "null", "{}", "[null]", "[{}]" })
            Unavailable(await ReadAsync(bad));
    }

    [Fact]
    public async Task Rejects_redirects_auth_errors_oversized_and_excess_results_without_truncation()
    {
        foreach (var status in new[] { HttpStatusCode.Redirect, HttpStatusCode.Unauthorized, HttpStatusCode.Forbidden, HttpStatusCode.ServiceUnavailable })
            Unavailable(await ReadAsync("[]", status));
        Unavailable(await ReadAsync("[]", media: "text/plain"));
        Unavailable(await ReadAsync("[]".PadRight(262145)));
        Unavailable(await ReadAsync("[" + string.Join(',', Enumerable.Repeat(Point, 251)) + "]"));
    }

    [Fact]
    public async Task Timeout_or_transport_failure_is_unavailable_and_caller_cancellation_propagates()
    {
        using var failed = new Transport((_, _) => throw new HttpRequestException("provider failure"));
        using var unavailable = new FleetTraccarPositionReader(Approved, FixtureBearer, new Access(), new Clock(), failed);
        Unavailable(await unavailable.ReadAsync(Vehicle, Start, End, Ct));
        using var timedOut = new Transport((_, _) => throw new TaskCanceledException());
        using var timeout = new FleetTraccarPositionReader(Approved, FixtureBearer, new Access(), new Clock(), timedOut);
        Unavailable(await timeout.ReadAsync(Vehicle, Start, End, Ct));
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        using var cancelled = new Transport(async (_, token) =>
        {
            await cancellation.CancelAsync();
            token.ThrowIfCancellationRequested();
            return await Reply("[]");
        });
        using var reader = new FleetTraccarPositionReader(Approved, FixtureBearer, new Access(), new Clock(), cancelled);
        await Should.ThrowAsync<OperationCanceledException>(() => reader.ReadAsync(Vehicle, Start, End, cancellation.Token));
    }
}
