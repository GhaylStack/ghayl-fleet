using System.Text;
using System.Text.Json;
using GhaylFleet.Framework.Core.Exceptions;
using GhaylFleet.Modules.Fleet.Localization;

namespace GhaylFleet.Modules.Fleet.Domain;

// The future HTTP adapter must enforce this byte limit while reading the
// decoded request stream, before buffering, and must disable body logging.
// This internal parser is not a substitute for those transport protections.
internal static class FleetFuelCardJson
{
    internal const int MaximumBytes = 1024 * 1024;
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);

    internal static IReadOnlyList<FuelCardImportRow?> Read(ReadOnlyMemory<byte> body)
    {
        if (body.Length is 0 or > MaximumBytes) throw InvalidPayload();

        try
        {
            // Validate even bytes in fields that would otherwise be ignored.
            _ = StrictUtf8.GetCharCount(body.Span);
            using var document = JsonDocument.Parse(body, new JsonDocumentOptions { MaxDepth = 3 });
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Array) throw InvalidPayload();
            int count = root.GetArrayLength();
            if (count is < 1 or > 500)
                throw FleetRules.Invalid("Invalid fuel-card batch size.")
                    .Localized<FleetResources>("Fleet.FuelCardBatchSize");

            var rows = new List<FuelCardImportRow?>(count);
            foreach (var element in root.EnumerateArray())
                rows.Add(ReadRow(element));
            return rows;
        }
        catch (JsonException)
        {
            // Do not retain parser exceptions: paths can contain source data.
            throw InvalidPayload();
        }
        catch (DecoderFallbackException)
        {
            throw InvalidPayload();
        }
        catch (InvalidOperationException)
        {
            // JsonElement string decoding may reject invalid escaped surrogates.
            throw InvalidPayload();
        }
    }

    private static FuelCardImportRow ReadRow(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Object) throw InvalidPayload();

        var fields = new Dictionary<string, string?>(8, StringComparer.Ordinal);
        foreach (var property in element.EnumerateObject())
        {
            string name = property.Name;
            // Exact property allowlist, matching the canonical server validator.
            // In particular, never bind a caller's unit, tenant or mode.
            int maxLength = name switch
            {
                "provider" or "vehicleCode" => 50,
                "transactionId" => 100,
                "occurredAt" => 29,
                "amount" or "litres" or "odometerKm" => 14,
                "currency" => 3,
                _ => throw InvalidPayload()
            };

            string? value;
            if (name == "odometerKm" && property.Value.ValueKind == JsonValueKind.Null)
                value = null;
            else if (property.Value.ValueKind == JsonValueKind.String)
                value = property.Value.GetString();
            else
                throw InvalidPayload();

            // Duplicate names, including escaped equivalents, must not use
            // last-value-wins semantics. Empty/invalid text is rechecked by
            // the canonical server validator using the workspace and clock.
            if (value?.Length > maxLength || !fields.TryAdd(name, value))
                throw InvalidPayload();
        }

        if (fields.Count != 8) throw InvalidPayload();
        return new(fields["provider"], fields["transactionId"], fields["vehicleCode"],
            fields["occurredAt"], fields["amount"], fields["currency"], fields["litres"], fields["odometerKm"]);
    }

    private static CustomException InvalidPayload() =>
        FleetRules.Invalid("Invalid fuel-card JSON payload.")
            .Localized<FleetResources>("Fleet.FuelCardPayloadInvalid");
}
