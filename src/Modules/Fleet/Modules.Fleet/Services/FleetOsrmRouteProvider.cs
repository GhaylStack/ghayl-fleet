using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using GhaylFleet.Modules.Fleet.Contracts;

namespace GhaylFleet.Modules.Fleet.Services;

/// <summary>Private operator configuration. Never bind this type from a route request.</summary>
public sealed record FleetOsrmOptions(bool Enabled = false, bool RightsConfirmed = false, string? Origin = null,
    string? DatasetRevision = null, string? Attribution = null);

/// <summary>
/// One long-lived instance per approved deployment. The caller must authorize every stop.
/// Keep HTTP tracing and upstream access logs free of request paths before enabling this adapter.
/// </summary>
public sealed class FleetOsrmRouteProvider : IFleetRouteProvider, IDisposable
{
    private const int MaxStops = 20;
    private const int MaxResponseBytes = 65536;
    private static readonly FleetRoutePreview Unavailable = new("unavailable");
    private static readonly FleetRoutePreview NoRoute = new("no-route");
    private readonly HttpMessageHandler transport;
    private readonly HttpClient client;
    private readonly Uri? origin;
    private readonly string? dataset;
    private readonly string? attribution;

    public FleetOsrmRouteProvider(FleetOsrmOptions options)
        : this(options, null) { }

    // Only deterministic tests substitute transport. Production callers cannot supply
    // a client with redirects, URL logging, a proxy, credentials or custom TLS policy.
    internal FleetOsrmRouteProvider(FleetOsrmOptions options, HttpMessageHandler? handler)
    {
        ArgumentNullException.ThrowIfNull(options);
        transport = handler ?? CreateHandler();
        client = new HttpClient(transport, disposeHandler: false) { Timeout = Timeout.InfiniteTimeSpan };
        if (!options.Enabled || !options.RightsConfirmed || !ValidLabel(options.DatasetRevision, 128) ||
            !ValidLabel(options.Attribution, 512)) return;
        origin = LocalOrigin(options.Origin);
        dataset = options.DatasetRevision!.Trim();
        attribution = options.Attribution!.Trim();
    }

    internal static SocketsHttpHandler CreateHandler() => new()
    {
        AllowAutoRedirect = false,
        UseProxy = false,
        UseCookies = false,
        ActivityHeadersPropagator = null,
        ConnectTimeout = TimeSpan.FromSeconds(2),
        PooledConnectionLifetime = TimeSpan.FromMinutes(5),
        MaxConnectionsPerServer = 4,
        MaxResponseHeadersLength = 16,
        MaxResponseDrainSize = 0
    };

    private static bool ValidLabel(string? value, int limit) =>
        !string.IsNullOrWhiteSpace(value) && value.Length <= limit && !value.Any(char.IsControl);

    private static Uri? LocalOrigin(string? value)
    {
        // Literal addresses avoid DNS rebinding. Plain HTTP is confined to loopback.
        if (string.IsNullOrWhiteSpace(value) || value.Length > 256 ||
            !Uri.TryCreate(value, UriKind.Absolute, out var uri) ||
            uri.Scheme is not ("http" or "https") || uri.Port is < 1 or > 65535 ||
            !IPAddress.TryParse(uri.IdnHost, out var address)) return null;

        string authority = uri.Scheme + "://" + uri.Host;
        string withPort = authority + ":" + uri.Port.ToString(CultureInfo.InvariantCulture);
        string supplied = value[^1] == '/' ? value[..^1] : value;
        if (!supplied.Equals(withPort, StringComparison.OrdinalIgnoreCase) &&
            !(uri.IsDefaultPort && supplied.Equals(authority, StringComparison.OrdinalIgnoreCase))) return null;
        if (IPAddress.IsLoopback(address)) return uri;
        if (uri.Scheme != Uri.UriSchemeHttps) return null;
        byte[] bytes = address.GetAddressBytes();
        bool local = bytes.Length == 4
            ? bytes[0] == 10 || (bytes[0] == 172 && bytes[1] is >= 16 and <= 31) || (bytes[0] == 192 && bytes[1] == 168)
            : (bytes[0] & 0xfe) == 0xfc;
        return local ? uri : null;
    }

    public async Task<FleetRoutePreview> PreviewAsync(FleetRouteRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        ct.ThrowIfCancellationRequested();
        if (origin is null) return Unavailable;
        var stops = request.Stops;
        if (stops is null || stops.Count is < 2 or > MaxStops) return new("invalid-stops");
        string[] coordinates = new string[stops.Count];
        for (int i = 0; i < coordinates.Length; i++)
        {
            if (stops[i] is not { Latitude: decimal lat, Longitude: decimal lon } ||
                lat is < -90 or > 90 || lon is < -180 or > 180) return new("invalid-stops");
            // Decimal bounds and a fixed point format bound each coordinate without
            // silently rounding a supplied stop or using the host's decimal separator.
            coordinates[i] = Coordinate(lon) + "," + Coordinate(lat);
        }

        // Limit snapping to 100 metres per stop. An out-of-area point must not be
        // silently mapped to a distant road. Never reorder stops or infer a return leg.
        string path = "route/v1/driving/" + string.Join(';', coordinates) +
            "?overview=false&steps=false&alternatives=false&skip_waypoints=true&radiuses=" +
            string.Join(';', Enumerable.Repeat("100", coordinates.Length));
        using var message = new HttpRequestMessage(HttpMethod.Get, new Uri(origin, path));
        message.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
        deadline.CancelAfter(TimeSpan.FromSeconds(5));
        try
        {
            using var response = await client.SendAsync(message, HttpCompletionOption.ResponseHeadersRead, deadline.Token).ConfigureAwait(false);
            deadline.Token.ThrowIfCancellationRequested();
            if (response.StatusCode is not (HttpStatusCode.OK or HttpStatusCode.BadRequest) ||
                !string.Equals(response.Content.Headers.ContentType?.MediaType, "application/json", StringComparison.OrdinalIgnoreCase) ||
                response.Content.Headers.ContentLength > MaxResponseBytes) return Unavailable;
            await response.Content.LoadIntoBufferAsync(MaxResponseBytes, deadline.Token).ConfigureAwait(false);
            byte[] bytes = await response.Content.ReadAsByteArrayAsync(deadline.Token).ConfigureAwait(false);
            deadline.Token.ThrowIfCancellationRequested();
            return Parse(bytes, response.StatusCode, coordinates.Length - 1);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { return Unavailable; }
        catch (HttpRequestException) { ct.ThrowIfCancellationRequested(); return Unavailable; }
        catch (IOException) { ct.ThrowIfCancellationRequested(); return Unavailable; }
        catch (JsonException) { ct.ThrowIfCancellationRequested(); return Unavailable; }
    }

    private static string Coordinate(decimal value) => value.ToString("0.############################", CultureInfo.InvariantCulture);

    private FleetRoutePreview Parse(byte[] bytes, HttpStatusCode status, int legCount)
    {
        using var document = JsonDocument.Parse(bytes, new JsonDocumentOptions { MaxDepth = 16, AllowDuplicateProperties = false });
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("code", out var code) ||
            code.ValueKind != JsonValueKind.String) return Unavailable;
        if (code.GetString() is "NoRoute" or "NoSegment")
            return root.TryGetProperty("routes", out _) ? Unavailable : NoRoute;
        if (status != HttpStatusCode.OK || code.GetString() != "Ok" || !root.TryGetProperty("routes", out var routes) ||
            routes.ValueKind != JsonValueKind.Array || routes.GetArrayLength() != 1) return Unavailable;
        var route = routes[0];
        if (!Measurement(route, "distance", out decimal distance) || !Measurement(route, "duration", out decimal duration) ||
            !route.TryGetProperty("legs", out var legs) || legs.ValueKind != JsonValueKind.Array || legs.GetArrayLength() != legCount)
            return Unavailable;
        foreach (var leg in legs.EnumerateArray())
            if (!Measurement(leg, "distance", out _) || !Measurement(leg, "duration", out _)) return Unavailable;
        return new("ok", distance, duration, "driving", dataset, attribution);
    }

    private static bool Measurement(JsonElement item, string name, out decimal value)
    {
        value = 0;
        return item.ValueKind == JsonValueKind.Object && item.TryGetProperty(name, out var number) &&
            number.ValueKind == JsonValueKind.Number && number.TryGetDecimal(out value) && value >= 0;
    }

    public void Dispose()
    {
        client.Dispose();
        transport.Dispose();
    }
}
