using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using GhaylFleet.Modules.Fleet.Contracts;

namespace GhaylFleet.Modules.Fleet.Services;

/// <summary>Operator configuration only. The scoped credential is supplied separately from a server secret store.</summary>
public sealed record FleetTraccarOptions(bool Enabled = false, string? TenantId = null, Guid InstallationId = default,
    string? Origin = null);

/// <summary>Server-side authorization result. Never bind a grant from an HTTP request.</summary>
public sealed record FleetPositionGrant(string TenantId, Guid InstallationId, Guid VehicleId, long DeviceId, long MappingRevision)
{
    public Guid MappingId { get; init; }
    internal FleetLiveDeviceApproval? Authority { get; init; }
    public override string ToString() => nameof(FleetPositionGrant);
}

/// <summary>
/// Resolve from the authenticated tenant and current owner permission on each call.
/// Return null unless exactly one active, approved device mapping covers the entire requested window.
/// Revocation, reassignment or permission changes must invalidate the grant.
/// </summary>
public interface IFleetPositionAccess
{
    Task<FleetPositionGrant?> ResolveAsync(Guid vehicleId, DateTimeOffset fromUtc, DateTimeOffset toUtc, CancellationToken ct);
}

/// <summary>
/// Dedicated per-installation reader. No discovery, commands, fallback endpoint, storage or automatic retries.
/// Before enabling, verify redaction in runtime diagnostics and operator-controlled proxy and provider logs.
/// </summary>
public sealed class FleetTraccarPositionReader : IFleetPositionReader, IDisposable
{
    private const int MaxPositions = 250;
    private const int MaxBytes = 262144;
    private static readonly FleetPositionBatch Unavailable = new("unavailable", []);
    private readonly FleetTraccarOptions options;
    private readonly IFleetPositionAccess? access;
    private readonly TimeProvider clock;
    private readonly Uri? origin;
    private readonly AuthenticationHeaderValue? credential;
    private readonly HttpMessageHandler transport;
    private readonly HttpClient client;

    public FleetTraccarPositionReader(FleetTraccarOptions options, string? bearerToken, IFleetPositionAccess? access, TimeProvider clock)
        : this(options, bearerToken, access, clock, null) { }

    internal FleetTraccarPositionReader(FleetTraccarOptions options, string? bearerToken, IFleetPositionAccess? access,
        TimeProvider clock, HttpMessageHandler? handler)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(clock);
        this.options = options;
        this.access = access;
        this.clock = clock;
        transport = handler ?? CreateHandler();
        client = new HttpClient(transport, disposeHandler: false) { Timeout = Timeout.InfiniteTimeSpan };
        if (!options.Enabled || string.IsNullOrWhiteSpace(options.TenantId) || options.InstallationId == Guid.Empty ||
            !ValidToken(bearerToken)) return;
        origin = LocalOrigin(options.Origin);
        if (origin is not null) credential = new AuthenticationHeaderValue("Bearer", bearerToken);
    }

    internal static SocketsHttpHandler CreateHandler() => new()
    {
        AllowAutoRedirect = false,
        UseCookies = false,
        UseProxy = false,
        ActivityHeadersPropagator = null,
        ConnectTimeout = TimeSpan.FromSeconds(2),
        PooledConnectionLifetime = TimeSpan.FromMinutes(5),
        MaxConnectionsPerServer = 2,
        MaxResponseHeadersLength = 16,
        MaxResponseDrainSize = 0
    };

    private static bool ValidToken(string? token)
    {
        if (string.IsNullOrEmpty(token) || token.Length > 4096) return false;
        string body = token.TrimEnd('=');
        return body.Length > 0 && body.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '.' or '_' or '~' or '+' or '/');
    }

    private static Uri? LocalOrigin(string? value)
    {
        // Only canonical literal addresses. No DNS re-resolution, remote plaintext,
        // link-local metadata endpoint, path, query, credentials or redirect target.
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

    public async Task<FleetPositionBatch> ReadAsync(Guid vehicleId, DateTimeOffset fromTime, DateTimeOffset toTime, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (origin is null || credential is null || access is null || vehicleId == Guid.Empty) return Unavailable;
        var start = fromTime.ToUniversalTime();
        var end = toTime.ToUniversalTime();
        // Reject sub-millisecond boundaries instead of expanding the authorized interval.
        if (start == default || end <= start || end - start > TimeSpan.FromDays(1) || end > clock.GetUtcNow() ||
            start.Ticks % TimeSpan.TicksPerMillisecond != 0 || end.Ticks % TimeSpan.TicksPerMillisecond != 0)
            return new("invalid-window", []);

        var grant = await access.ResolveAsync(vehicleId, start, end, ct).ConfigureAwait(false);
        ct.ThrowIfCancellationRequested();
        if (grant is null || grant.TenantId != options.TenantId || grant.InstallationId != options.InstallationId ||
            grant.VehicleId != vehicleId || grant.DeviceId <= 0 || grant.Authority is not { } approval ||
            !approval.Matches(grant.TenantId, grant.InstallationId, vehicleId, grant.DeviceId, grant.MappingId, grant.MappingRevision) ||
            !approval.Covers(FleetDeviceCapability.Position, start, end, clock.GetUtcNow())) return Unavailable;

        // Ask for one extra row so a full page cannot be mistaken for a complete window.
        string path = "api/positions?deviceId=" + grant.DeviceId.ToString(CultureInfo.InvariantCulture) +
            "&from=" + Timestamp(start) + "&to=" + Timestamp(end) +
            "&limit=" + (MaxPositions + 1).ToString(CultureInfo.InvariantCulture);
        using var message = new HttpRequestMessage(HttpMethod.Get, new Uri(origin, path));
        message.Headers.Authorization = credential;
        message.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        message.Headers.CacheControl = new CacheControlHeaderValue { NoStore = true };
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
        deadline.CancelAfter(TimeSpan.FromSeconds(5));
        FleetPositionBatch result;
        try
        {
            using var response = await client.SendAsync(message, HttpCompletionOption.ResponseHeadersRead, deadline.Token).ConfigureAwait(false);
            deadline.Token.ThrowIfCancellationRequested();
            if (response.StatusCode != HttpStatusCode.OK || response.Content.Headers.ContentLength > MaxBytes ||
                !string.Equals(response.Content.Headers.ContentType?.MediaType, "application/json", StringComparison.OrdinalIgnoreCase))
                return Unavailable;
            await response.Content.LoadIntoBufferAsync(MaxBytes, deadline.Token).ConfigureAwait(false);
            byte[] bytes = await response.Content.ReadAsByteArrayAsync(deadline.Token).ConfigureAwait(false);
            deadline.Token.ThrowIfCancellationRequested();
            result = Parse(bytes, grant, start, end, clock.GetUtcNow());
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { return Unavailable; }
        catch (HttpRequestException) { ct.ThrowIfCancellationRequested(); return Unavailable; }
        catch (IOException) { ct.ThrowIfCancellationRequested(); return Unavailable; }
        catch (JsonException) { ct.ThrowIfCancellationRequested(); return Unavailable; }

        // A grant can expire during I/O. Do not release even an empty successful
        // response if the authenticated mapping or its revision has changed.
        if (result == Unavailable) return Unavailable;
        var current = await access.ResolveAsync(vehicleId, start, end, ct).ConfigureAwait(false);
        ct.ThrowIfCancellationRequested();
        return current == grant && approval.Covers(FleetDeviceCapability.Position, start, end, clock.GetUtcNow())
            ? result : Unavailable;
    }

    private static string Timestamp(DateTimeOffset value) =>
        Uri.EscapeDataString(value.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture));

    private static FleetPositionBatch Parse(byte[] bytes, FleetPositionGrant grant, DateTimeOffset start,
        DateTimeOffset end, DateTimeOffset observed)
    {
        using var document = JsonDocument.Parse(bytes, new JsonDocumentOptions { MaxDepth = 16, AllowDuplicateProperties = false });
        var rows = document.RootElement;
        if (rows.ValueKind != JsonValueKind.Array || rows.GetArrayLength() > MaxPositions) return Unavailable;
        var unique = new Dictionary<long, FleetPosition>();
        foreach (var row in rows.EnumerateArray())
        {
            if (row.ValueKind != JsonValueKind.Object || !PositiveId(row, "deviceId", out long device) || device != grant.DeviceId ||
                !PositiveId(row, "id", out long id) || !row.TryGetProperty("valid", out var valid) || valid.ValueKind != JsonValueKind.True ||
                !Instant(row, "fixTime", out var fix) || fix < start || fix > end ||
                !Instant(row, "serverTime", out var received) ||
                !Coordinate(row, "latitude", 90, out decimal lat) || !Coordinate(row, "longitude", 180, out decimal lon))
                return Unavailable;

            var position = new FleetPosition(grant.InstallationId, grant.VehicleId, grant.MappingId, grant.MappingRevision, device, id,
                fix, received, observed, lat, lon);
            if (!unique.TryAdd(id, position) && unique[id] != position) return Unavailable;
        }
        if (unique.Count == 0) return new("empty", []);
        return new("ok", unique.Values.OrderBy(x => x.EventTimeUtc).ThenBy(x => x.PositionId).ToArray());
    }

    private static bool PositiveId(JsonElement row, string name, out long value)
    {
        value = 0;
        return row.TryGetProperty(name, out var item) && item.ValueKind == JsonValueKind.Number &&
            item.TryGetInt64(out value) && value > 0;
    }

    private static bool Coordinate(JsonElement row, string name, decimal limit, out decimal value)
    {
        value = 0;
        return row.TryGetProperty(name, out var item) && item.ValueKind == JsonValueKind.Number &&
            item.TryGetDecimal(out value) && value >= -limit && value <= limit;
    }

    private static bool Instant(JsonElement row, string name, out DateTimeOffset value)
    {
        value = default;
        if (!row.TryGetProperty(name, out var item) || item.ValueKind != JsonValueKind.String ||
            !item.TryGetDateTimeOffset(out var instant)) return false;
        string text = item.GetString()!;
        if (text[^1] != 'Z' && !(text.Length >= 6 && text[^6] is '+' or '-' && text[^3] == ':')) return false;
        value = instant.ToUniversalTime();
        return value != default;
    }

    public void Dispose()
    {
        client.Dispose();
        transport.Dispose();
    }
}
