using System.Net;
using System.Text;
using System.Text.Json;
using GhaylFleet.Modules.Fleet.Contracts;
using GhaylFleet.Modules.Fleet.Services;
using Shouldly;
using Xunit;

namespace Fleet.Tests;

public sealed class FleetRoutingTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private static FleetOsrmOptions Approved => new(true, true, "http://127.0.0.1:5000", "fixture-1", "Fixture attribution");
    private static FleetRouteRequest Pair => new([new(12.25m, -30.75m), new(13m, -31m)]);
    private const string Success = """
        {"code":"Ok","routes":[{"distance":125.5,"duration":13.25,"legs":[{"distance":125.5,"duration":13.25}]}]}
        """;

    private sealed class Transport(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> respond) : HttpMessageHandler
    {
        internal int Calls { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            return respond(request, cancellationToken);
        }
    }

    private static Task<HttpResponseMessage> Reply(string json, HttpStatusCode status = HttpStatusCode.OK) =>
        Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") });

    private static void Missing(FleetRoutePreview result, string status)
    {
        result.Status.ShouldBe(status);
        result.DistanceMetres.ShouldBeNull();
        result.DurationSeconds.ShouldBeNull();
        result.DatasetRevision.ShouldBeNull();
    }

    private static async Task CheckMissingAsync(FleetOsrmOptions options, string json, HttpStatusCode status, string expected, int calls)
    {
        using var transport = new Transport((_, _) => Reply(json, status));
        using var provider = new FleetOsrmRouteProvider(options, transport);
        Missing(await provider.PreviewAsync(Pair, Ct), expected);
        transport.Calls.ShouldBe(calls);
    }

    [Fact]
    public void Production_transport_has_no_redirect_proxy_cookie_or_trace_propagation()
    {
        using var handler = FleetOsrmRouteProvider.CreateHandler();
        handler.AllowAutoRedirect.ShouldBeFalse();
        handler.UseProxy.ShouldBeFalse();
        handler.UseCookies.ShouldBeFalse();
        handler.ActivityHeadersPropagator.ShouldBeNull();
        handler.Credentials.ShouldBeNull();
        handler.SslOptions.RemoteCertificateValidationCallback.ShouldBeNull();
        handler.MaxConnectionsPerServer.ShouldBe(4);
    }

    [Fact]
    public async Task Absent_rights_metadata_and_unsafe_origins_never_send()
    {
        FleetOsrmOptions[] disabled =
        [
            new(), Approved with { Enabled = false }, Approved with { RightsConfirmed = false },
            Approved with { DatasetRevision = " " }, Approved with { Attribution = null },
            Approved with { Origin = null }, Approved with { Origin = "https://example.invalid" },
            Approved with { Origin = "https://8.8.8.8" }, Approved with { Origin = "http://192.168.1.8" },
            Approved with { Origin = "https://169.254.169.254" }, Approved with { Origin = "http://127.0.0.1:0" },
            Approved with { Origin = "https://user@127.0.0.1" }, Approved with { Origin = "http://127.0.0.1/?next=x" },
            Approved with { Origin = "http://127.0.0.1/a/.." }, Approved with { Origin = "http://127.0.0.1/#x" },
            Approved with { Origin = "file:///tmp/example" }
        ];
        foreach (var options in disabled)
            await CheckMissingAsync(options, Success, HttpStatusCode.OK, "unavailable", 0);
    }

    [Fact]
    public async Task Rejects_missing_invalid_or_excess_stops_and_caller_supplied_destination_host()
    {
        using var transport = new Transport((_, _) => Reply(Success));
        using var provider = new FleetOsrmRouteProvider(Approved, transport);
        FleetRouteRequest[] invalid =
        [
            new(null), new([]), new([new(0, 0)]), new([null, new(0, 0)]),
            new([new(null, 1), new(0, 0)]), new([new(1, null), new(0, 0)]),
            new([new(90.001m, 0), new(0, 0)]), new([new(-90.001m, 0), new(0, 0)]),
            new([new(0, 180.001m), new(0, 0)]), new([new(0, -180.001m), new(0, 0)]),
            new(Enumerable.Repeat(new FleetRouteStop(1, 2), 21).ToArray())
        ];
        foreach (var request in invalid) Missing(await provider.PreviewAsync(request, Ct), "invalid-stops");
        transport.Calls.ShouldBe(0);
        Should.Throw<JsonException>(() => JsonSerializer.Deserialize<FleetRouteRequest>(
            """{"stops":[],"origin":"https://example.invalid"}""", JsonSerializerOptions.Web));
        Pair.Stops![0]!.ToString().ShouldBe(nameof(FleetRouteStop));
    }

    [Fact]
    public async Task Preserves_order_longitude_first_and_returns_only_estimates_and_operator_attribution()
    {
        using var transport = new Transport((request, _) =>
        {
            request.Method.ShouldBe(HttpMethod.Get);
            request.RequestUri!.AbsoluteUri.ShouldBe("https://10.0.0.8:8443/route/v1/driving/-30.75,12.25;180,-90;-31,13" +
                "?overview=false&steps=false&alternatives=false&skip_waypoints=true&radiuses=100;100;100");
            return Reply("""
                {"code":"Ok","routes":[{"distance":125.5,"duration":13.25,
                "legs":[{"distance":25,"duration":3},{"distance":100.5,"duration":10.25}]}]}
                """);
        });
        using var provider = new FleetOsrmRouteProvider(Approved with { Origin = "https://10.0.0.8:8443/" }, transport);
        var result = await provider.PreviewAsync(new([new(12.25m, -30.75m), new(-90, 180), new(13, -31)]), Ct);
        result.ShouldBe(new FleetRoutePreview("ok", 125.5m, 13.25m, "driving", "fixture-1", "Fixture attribution"));
        transport.Calls.ShouldBe(1);
    }

    [Fact]
    public async Task Maximum_ordered_request_stays_bounded_and_accepts_explicit_zero_measurements()
    {
        using var transport = new Transport((request, _) =>
        {
            string uri = request.RequestUri!.AbsoluteUri;
            uri.Length.ShouldBeLessThan(2048);
            uri.ShouldContain("0.0000000000000000000000000001,-89.12345678901234567890123456");
            var leg = new { distance = 0, duration = 0 };
            var route = new { distance = 0, duration = 0, legs = Enumerable.Repeat(leg, 19).ToArray() };
            return Reply(JsonSerializer.Serialize(new { code = "Ok", routes = new[] { route } }));
        });
        using var provider = new FleetOsrmRouteProvider(Approved with { Origin = "http://[::1]:5000" }, transport);
        var repeated = new FleetRouteStop(-89.12345678901234567890123456m, 0.0000000000000000000000000001m);
        var result = await provider.PreviewAsync(new(Enumerable.Repeat(repeated, 20).ToArray()), Ct);
        result.Status.ShouldBe("ok");
        result.DistanceMetres.ShouldBe(0m);
        result.DurationSeconds.ShouldBe(0m);
    }

    [Fact]
    public async Task Distinguishes_unroutable_or_unsnappable_stops_from_provider_failure()
    {
        foreach (string code in new[] { "NoRoute", "NoSegment" })
            await CheckMissingAsync(Approved, JsonSerializer.Serialize(new { code }), HttpStatusCode.BadRequest, "no-route", 1);
        foreach (var status in new[] { HttpStatusCode.Redirect, HttpStatusCode.ServiceUnavailable, HttpStatusCode.BadRequest })
            await CheckMissingAsync(Approved, Success, status, "unavailable", 1);
    }

    [Fact]
    public async Task Malformed_incomplete_or_ambiguous_replies_never_yield_estimates()
    {
        string[] bad =
        [
            "{", "[]", "null", """{"code":"InvalidQuery"}""", """{"code":"Ok","routes":[]}""",
            """{"code":"NoRoute","routes":[]}""", """{"code":"Ok","routes":[null]}""",
            """{"code":"Ok","routes":[{"duration":0,"distance":1,"legs":[]}]}""",
            """{"code":"Ok","routes":[{"duration":0,"distance":1,"legs":[null]}]}""",
            Success.Replace("125.5", "-1", StringComparison.Ordinal),
            Success.Replace("13.25", "null", StringComparison.Ordinal),
            Success.Replace("13.25", "\"13\"", StringComparison.Ordinal),
            Success.Replace("13.25", "1e200", StringComparison.Ordinal),
            Success.Replace("\"code\":", "\"code\":\"NoRoute\",\"code\":", StringComparison.Ordinal)
        ];
        foreach (string json in bad)
            await CheckMissingAsync(Approved, json, HttpStatusCode.OK, "unavailable", 1);
    }

    [Fact]
    public async Task Rejects_wrong_media_type_and_limits_even_unknown_length_responses()
    {
        using var wrong = new Transport((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(Success, Encoding.UTF8, "text/plain")
        }));
        using var provider = new FleetOsrmRouteProvider(Approved, wrong);
        Missing(await provider.PreviewAsync(Pair, Ct), "unavailable");
        using var oversized = new Transport((_, _) =>
        {
            var content = new UnknownLengthContent();
            content.Headers.ContentType = new("application/json");
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = content });
        });
        using var bounded = new FleetOsrmRouteProvider(Approved, oversized);
        Missing(await bounded.PreviewAsync(Pair, Ct), "unavailable");
    }

    private sealed class UnknownLengthContent : HttpContent
    {
        protected override bool TryComputeLength(out long length)
        {
            length = 0;
            return false;
        }

        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) =>
            stream.WriteAsync(Encoding.UTF8.GetBytes(Success.PadRight(65537)), CancellationToken.None).AsTask();
    }

    [Fact]
    public async Task Transport_failure_and_timeout_are_unavailable_but_caller_cancellation_propagates()
    {
        using var failed = new Transport((_, _) => throw new HttpRequestException("private provider detail"));
        using var unavailable = new FleetOsrmRouteProvider(Approved, failed);
        Missing(await unavailable.PreviewAsync(Pair, Ct), "unavailable");
        using var timedOut = new Transport((_, _) => throw new TaskCanceledException());
        using var timeout = new FleetOsrmRouteProvider(Approved, timedOut);
        Missing(await timeout.PreviewAsync(Pair, Ct), "unavailable");
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        using var cancelled = new Transport(async (_, token) =>
        {
            await cancellation.CancelAsync();
            token.ThrowIfCancellationRequested();
            return await Reply(Success);
        });
        using var cancellable = new FleetOsrmRouteProvider(Approved, cancelled);
        await Should.ThrowAsync<OperationCanceledException>(() => cancellable.PreviewAsync(Pair, cancellation.Token));
    }
}
