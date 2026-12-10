using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text.RegularExpressions;
using GhaylFleet.Framework.Core.Exceptions;
using GhaylFleet.Modules.Fleet.Localization;

namespace GhaylFleet.Modules.Fleet.Domain;

// Internal canonical boundary, not an HTTP contract. No raw file, card field,
// free-form note or caller-supplied tenant/unit is accepted here.
internal sealed record FuelCardImportRow(string? Provider, string? TransactionId, string? VehicleCode,
    string? OccurredAt, string? Amount, string? Currency, string? Litres, string? OdometerKm)
{
    public override string ToString() => nameof(FuelCardImportRow);
}

internal sealed record ValidatedFuelCardRow(string Provider, string TransactionId, string VehicleCode,
    DateTimeOffset OccurredOnUtc, decimal Amount, string Currency, decimal Litres, decimal? OdometerKm)
{
    public override string ToString() => nameof(ValidatedFuelCardRow);
}

internal static partial class FleetFuelCardValidation
{
    private static readonly string[] TimestampFormats =
    [
        "yyyy-MM-dd'T'HH:mm:sszzz",
        "yyyy-MM-dd'T'HH:mm:ss.fzzz",
        "yyyy-MM-dd'T'HH:mm:ss.ffzzz",
        "yyyy-MM-dd'T'HH:mm:ss.fffzzz"
    ];

    // Deliberately independent of the browser parser. Call only with the
    // authenticated workspace currency and server clock, never client settings.
    [SuppressMessage("Globalization", "CA1308:Normalize strings to uppercase",
        Justification = "The validated provider identifier is ASCII and its lowercase form is the existing storage and preview contract.")]
    internal static IReadOnlyList<ValidatedFuelCardRow> Validate(
        IReadOnlyList<FuelCardImportRow?>? rows, string workspaceCurrency, DateTimeOffset now)
    {
        if (rows is null || rows.Count is < 1 or > 500)
            throw FleetRules.Invalid("Invalid fuel-card batch size.")
                .Localized<FleetResources>("Fleet.FuelCardBatchSize");
        var validated = new List<ValidatedFuelCardRow>(rows.Count);
        var seen = new HashSet<(string Provider, string Reference)>();
        for (int index = 0; index < rows.Count; index++)
        {
            int number = index + 1;
            var row = rows[index] ?? throw FleetRules.Invalid("Missing fuel-card row.")
                .Localized<FleetResources>("Fleet.FuelCardRowMissing", number);
            string provider = Identifier(row.Provider, 50, ProviderPattern(), number, FleetField.FuelCardProvider).ToLowerInvariant();
            string reference = Identifier(row.TransactionId, 100, ReferencePattern(), number, FleetField.FuelCardReference);
            string vehicle = Identifier(row.VehicleCode, 50, VehiclePattern(), number, FleetField.VehicleCode);
            DateTimeOffset occurred = Timestamp(row.OccurredAt, now, number);
            if (row.Currency is not { Length: 3 } currency || !CurrencyPattern().IsMatch(currency) ||
                !string.Equals(currency, workspaceCurrency, StringComparison.Ordinal))
                throw InvalidField(number, FleetField.Currency);
            decimal amount = Number(row.Amount, 1_000_000_000m, false, number, FleetField.TotalCost);
            decimal litres = Number(row.Litres, 100_000m, true, number, FleetField.FuelLitres);
            decimal? odometer = row.OdometerKm is null ? null :
                Number(row.OdometerKm, 100_000_000m, false, number, FleetField.Odometer);
            if (!seen.Add((provider, reference)))
                throw FleetRules.Invalid("Duplicate fuel-card reference in this batch.")
                    .Localized<FleetResources>("Fleet.FuelCardBatchDuplicate", number);
            validated.Add(new(provider, reference, vehicle, occurred, amount, currency, litres, odometer));
        }

        // Nothing has been persisted or matched. The caller must authorize
        // owned vehicles and deduplicate transactionally before writing.
        return validated;
    }

    private static string Identifier(string? value, int maximum, Regex pattern, int row, FleetField field)
    {
        // No whitespace or invisible characters, and reject even fragmented
        // card-like identifiers conservatively (12 decimal digits in total).
        // This is defense in depth, not general PAN detection.
        if (value is null || value.Length == 0 || value.Length > maximum ||
            !pattern.IsMatch(value) || value.Count(char.IsDigit) >= 12)
            throw InvalidField(row, field);
        return value;
    }

    private static DateTimeOffset Timestamp(string? value, DateTimeOffset now, int row)
    {
        if (value is null || value.Length is < 20 or > 29 || !TimestampPattern().IsMatch(value) ||
            value.EndsWith("-00:00", StringComparison.Ordinal))
            throw InvalidField(row, FleetField.FuelCardOccurredAt);
        string offsetValue = value.EndsWith('Z', StringComparison.Ordinal) ? value[..^1] + "+00:00" : value;
        if (!DateTimeOffset.TryParseExact(offsetValue, TimestampFormats, CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var timestamp) ||
            timestamp.Year < 1900 || timestamp.UtcDateTime.Year < 1900 ||
            timestamp - now > TimeSpan.FromMinutes(5))
            throw InvalidField(row, FleetField.FuelCardOccurredAt);
        return timestamp.ToUniversalTime();
    }

    private static decimal Number(string? value, decimal maximum, bool positive, int row, FleetField field)
    {
        // Check lexical scale before parsing: 1.0000 is not accepted even if
        // it has the same numeric value as 1.000. No floating point or rounding.
        if (value is null || value.Length is < 1 or > 14 || !DecimalPattern().IsMatch(value) ||
            !decimal.TryParse(value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal result) ||
            result > maximum || (positive && result == 0))
            throw InvalidField(row, field);
        return result;
    }

    private static CustomException InvalidField(int row, FleetField field) =>
        FleetRules.Invalid("Invalid fuel-card field.")
            .Localized<FleetResources>("Fleet.FuelCardFieldInvalid", row, field);

    [GeneratedRegex(@"\A[A-Za-z0-9][A-Za-z0-9-]{0,49}\z", RegexOptions.CultureInvariant)]
    private static partial Regex ProviderPattern();

    [GeneratedRegex(@"\A[A-Za-z0-9][A-Za-z0-9._-]{0,99}\z", RegexOptions.CultureInvariant)]
    private static partial Regex ReferencePattern();

    // Existing vehicle codes are bounded in UTF-16 by FleetRules.Required.
    [GeneratedRegex(@"\A[\p{L}\p{N}][\p{L}\p{N}._-]{0,49}\z", RegexOptions.CultureInvariant)]
    private static partial Regex VehiclePattern();

    [GeneratedRegex(@"\A[A-Z]{3}\z", RegexOptions.CultureInvariant)]
    private static partial Regex CurrencyPattern();

    [GeneratedRegex(@"\A[0-9]{4}-[0-9]{2}-[0-9]{2}T(?:[01][0-9]|2[0-3]):[0-5][0-9]:[0-5][0-9](?:\.[0-9]{1,3})?(?:Z|[+-][0-9]{2}:[0-9]{2})\z", RegexOptions.CultureInvariant)]
    private static partial Regex TimestampPattern();

    [GeneratedRegex(@"\A(?:0|[1-9][0-9]{0,9})(?:\.[0-9]{1,3})?\z", RegexOptions.CultureInvariant)]
    private static partial Regex DecimalPattern();
}
