using System.Security.Cryptography;
using GhaylFleet.Framework.Core.Exceptions;
using GhaylFleet.Modules.Fleet.Domain;
using GhaylFleet.Modules.Fleet.Localization;
using Microsoft.AspNetCore.Http;
using Microsoft.Net.Http.Headers;

namespace GhaylFleet.Modules.Fleet.Services;

// Internal HTTP transport boundary. Do not map a route until upstream body
// capture, authorization, request limits and real HTTP acceptance are verified.
internal static class FleetFuelCardRequest
{
    internal static async Task<IReadOnlyList<FuelCardImportRow?>> ReadAsync(HttpRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        ct.ThrowIfCancellationRequested();

        // Reject encoded requests entirely, rather than relying on a compressed
        // Content-Length or accepting a decompression bomb. A future deployment
        // must also ensure no proxy/middleware decodes the body before this check.
        if (request.Headers.ContainsKey(HeaderNames.ContentEncoding) ||
            request.ContentLength is <= 0 or > FleetFuelCardJson.MaximumBytes ||
            !MediaTypeHeaderValue.TryParse(request.ContentType, out var contentType) ||
            !string.Equals(contentType.MediaType.Value, "application/json", StringComparison.OrdinalIgnoreCase) ||
            (contentType.Charset.HasValue &&
                !string.Equals(contentType.Charset.Value, "utf-8", StringComparison.OrdinalIgnoreCase)))
            throw InvalidPayload();

        // One bounded allocation, no seeking, no unbounded CopyToAsync or
        // EnableBuffering (which can spill raw sensitive bytes to disk).
        // Read one additional byte to detect overflow even without Content-Length.
        byte[] buffer = new byte[FleetFuelCardJson.MaximumBytes + 1];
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
            if (length == 0 || length > FleetFuelCardJson.MaximumBytes ||
                (request.ContentLength is long declared && declared != length))
                throw InvalidPayload();

            return FleetFuelCardJson.Read(buffer.AsMemory(0, length));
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
