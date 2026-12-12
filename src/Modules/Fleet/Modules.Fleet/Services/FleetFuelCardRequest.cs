using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using GhaylFleet.Framework.Core.Exceptions;
using GhaylFleet.Modules.Fleet.Contracts;
using GhaylFleet.Modules.Fleet.Domain;
using GhaylFleet.Modules.Fleet.Localization;
using Microsoft.AspNetCore.Http;
using Microsoft.Net.Http.Headers;

namespace GhaylFleet.Modules.Fleet.Services;

// Sensitive HTTP transport boundary. Avoid automatic body binding or buffering.
internal static class FleetFuelCardRequest
{
    private const int ReviewLimit = 4096;
    private static readonly JsonSerializerOptions ReviewOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        AllowDuplicateProperties = false,
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        MaxDepth = 2
    };

    private readonly record struct Preview(Guid EvidenceId);
    internal sealed record History(Guid EvidenceId, int? BeforeSequence)
    {
        public override string ToString() => nameof(History);
    }

    internal sealed record Pending(Guid VehicleId, int Limit, FuelCardPendingCursor? After)
    {
        public override string ToString() => nameof(Pending);
    }

    internal static Task<IReadOnlyList<FuelCardImportRow?>> ReadAsync(HttpRequest request, CancellationToken ct) =>
        ReadBoundedAsync(request, FleetFuelCardJson.MaximumBytes, FleetFuelCardJson.Read, ct);

    internal static Task<Guid> ReadPreviewAsync(HttpRequest request, CancellationToken ct) =>
        ReadBoundedAsync(request, ReviewLimit, static body =>
        {
            var preview = Parse<Preview>(body);
            return preview.EvidenceId != Guid.Empty ? preview.EvidenceId : throw InvalidPayload();
        }, ct);

    internal static Task<History> ReadHistoryAsync(HttpRequest request, CancellationToken ct) =>
        ReadBoundedAsync(request, ReviewLimit, static body =>
        {
            var page = Parse<History>(body);
            if (page.EvidenceId == Guid.Empty || page.BeforeSequence is <= 1) throw InvalidPayload();
            return page;
        }, ct);

    internal static Task<Pending> ReadPendingAsync(HttpRequest request, CancellationToken ct) =>
        ReadBoundedAsync(request, ReviewLimit, static body =>
        {
            var pending = Parse<Pending>(body);
            if (pending.VehicleId == Guid.Empty || pending.Limit is < 1 or > 50 ||
                (pending.After is { } cursor && (cursor.VehicleId != pending.VehicleId ||
                    cursor.VehicleRevision <= 0 || cursor.EvidenceId == Guid.Empty)))
                throw InvalidPayload();
            return pending;
        }, ct);

    internal static Task<ReviewFleetFuelCardRequest> ReadDecisionAsync(HttpRequest request, CancellationToken ct) =>
        ReadBoundedAsync(request, ReviewLimit, static body =>
        {
            var command = Parse<ReviewFleetFuelCardRequest>(body);
            if (command.EvidenceId == Guid.Empty || command.RequestId == Guid.Empty ||
                command.EvidenceRevision <= 0 || command.VehicleRevision <= 0 || command.ExpectedSequence < 0 ||
                command.PreviousDecisionId == Guid.Empty || (command.ExpectedSequence == 0) != (command.PreviousDecisionId is null) ||
                command.FuelEntryId == Guid.Empty || command.FuelEntryId.HasValue != command.FuelRevision.HasValue ||
                command.FuelRevision is <= 0 || command.Action is not ("match" or "reject" or "unmatch" or "correct") ||
                command.Reason is not ("verified" or "duplicate" or "unrelated" or "disputed" or "wrong-link" or "reopen"))
                throw InvalidPayload();
            return command;
        }, ct);

    private static T Parse<T>(ReadOnlyMemory<byte> body)
    {
        try
        {
            return JsonSerializer.Deserialize<T>(body.Span, ReviewOptions) ?? throw InvalidPayload();
        }
        catch (JsonException)
        {
            // Parser exceptions can contain private property names and source text.
            throw InvalidPayload();
        }
    }

    private static async Task<T> ReadBoundedAsync<T>(HttpRequest request, int maximumBytes,
        Func<ReadOnlyMemory<byte>, T> parse, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        ct.ThrowIfCancellationRequested();

        // Reject encoded requests entirely, rather than relying on a compressed
        // Content-Length or accepting a decompression bomb. A future deployment
        // must also ensure no proxy/middleware decodes the body before this check.
        if (request.Headers.ContainsKey(HeaderNames.ContentEncoding) ||
            request.ContentLength is <= 0 || request.ContentLength > maximumBytes ||
            !MediaTypeHeaderValue.TryParse(request.ContentType, out var contentType) ||
            !string.Equals(contentType.MediaType.Value, "application/json", StringComparison.OrdinalIgnoreCase) ||
            (contentType.Charset.HasValue &&
                !string.Equals(contentType.Charset.Value, "utf-8", StringComparison.OrdinalIgnoreCase)))
            throw InvalidPayload();

        // One bounded allocation, no seeking, no unbounded CopyToAsync or
        // EnableBuffering (which can spill raw sensitive bytes to disk).
        // Read one additional byte to detect overflow even without Content-Length.
        byte[] buffer = new byte[maximumBytes + 1];
        try
        {
            int length = 0;
            while (length < buffer.Length)
            {
                int read = await request.Body.ReadAsync(buffer.AsMemory(length), ct).ConfigureAwait(false);
                if (read == 0) break;
                length += read;
            }

            ct.ThrowIfCancellationRequested();
            if (length == 0 || length > maximumBytes ||
                (request.ContentLength is long declared && declared != length))
                throw InvalidPayload();

            return parse(buffer.AsMemory(0, length));
        }
        catch (IOException)
        {
            // An arbitrary stream exception can include source data. Preserve
            // cancellation semantics, but do not attach raw transport exceptions.
            ct.ThrowIfCancellationRequested();
            throw InvalidPayload();
        }
        finally
        {
            // Clear the transient byte buffer even on rejection or cancellation.
            // Parsed managed strings are not guaranteed to be securely erased.
            CryptographicOperations.ZeroMemory(buffer);
        }
    }

    private static CustomException InvalidPayload() =>
        FleetRules.Invalid("Invalid fuel-card JSON payload.")
            .Localized<FleetResources>("Fleet.FuelCardPayloadInvalid");
}
