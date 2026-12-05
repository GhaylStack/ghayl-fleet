using System.Net;
using GhaylFleet.Framework.Core.Exceptions;
using GhaylFleet.Modules.Fleet.Contracts;
using GhaylFleet.Modules.Fleet.Localization;

namespace GhaylFleet.Modules.Fleet.Domain;

public static class FleetRules
{
    public static CustomException Invalid(string message) =>
        new CustomException(message, (IEnumerable<string>?)null, HttpStatusCode.BadRequest).Localized<FleetResources>(FleetMessages.Key(message));
    public static CustomException Conflict(string message) =>
        new CustomException(message, (IEnumerable<string>?)null, HttpStatusCode.Conflict).Localized<FleetResources>(FleetMessages.Key(message));
    public static CustomException Missing() =>
        new CustomException("Fleet record is unavailable.", (IEnumerable<string>?)null, HttpStatusCode.NotFound).Localized<FleetResources>("Fleet.RecordMissing");

    public static string Required(string? value, string field, int maximum = 200)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Trim().Length > maximum)
            throw Invalid($"{field} is required and must be at most {maximum} characters.")
                .Localized<FleetResources>("Fleet.Required", FleetMessages.Field(field), maximum);
        return value.Trim();
    }

    public static string? Optional(string? value, int maximum = 2000)
    {
        if (value?.Length > maximum) throw Invalid($"Text must be at most {maximum} characters.").Localized<FleetResources>("Fleet.TextTooLong", maximum);
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    public static string Choice(string? value, string field, params string[] choices)
    {
        string cleaned = Required(value, field, 50).ToLowerInvariant();
        if (!choices.Contains(cleaned, StringComparer.Ordinal)) throw Invalid($"Invalid {field}.").Localized<FleetResources>("Fleet.ChoiceInvalid", FleetMessages.Field(field));
        return cleaned;
    }

    public static void NonNegative(decimal value, string field, decimal maximum = 1000000000)
    {
        if (value < 0 || value > maximum) throw Invalid($"{field} is outside the allowed range.").Localized<FleetResources>("Fleet.NumberRange", FleetMessages.Field(field));
        if (decimal.Round(value, 3) != value) throw Invalid($"{field} supports at most three decimal places.").Localized<FleetResources>("Fleet.NumberPrecision", FleetMessages.Field(field));
    }

    public static void Positive(decimal value, string field, decimal maximum = 1000000000)
    {
        if (value <= 0 || value > maximum) throw Invalid($"{field} must be positive and within the allowed range.").Localized<FleetResources>("Fleet.NumberPositive", FleetMessages.Field(field));
        NonNegative(value, field, maximum);
    }

    public static void Period(DateTimeOffset start, DateTimeOffset end)
    {
        if (end <= start || end - start > TimeSpan.FromDays(366))
            throw Invalid("The end must be after the start and the period cannot exceed 366 days.");
    }

    public static bool Overlaps(DateTimeOffset firstStart, DateTimeOffset firstEnd, DateTimeOffset secondStart, DateTimeOffset secondEnd) =>
        firstStart < secondEnd && secondStart < firstEnd;

    public static void Revision(int current, int? expected)
    {
        if (expected is null || current != expected.Value)
            throw Conflict("This record changed. Refresh it before trying again.");
    }

    public static void Odometer(decimal current, decimal next)
    {
        NonNegative(next, "Odometer", 100000000);
        if (next < current) throw Conflict("The odometer reading cannot decrease.");
    }

    public static void State(string current, params string[] allowed)
    {
        if (!allowed.Contains(current, StringComparer.Ordinal))
            throw Conflict("This action is not available in the record's current state.");
    }

    public static void VehicleForTrip(string technicalStatus, DateOnly? registrationExpiry, DateOnly? insuranceExpiry, DateOnly tripEnd)
    {
        if (technicalStatus != "ready") throw Conflict("The vehicle must be technically ready before dispatch.");
        if (registrationExpiry < tripEnd || insuranceExpiry < tripEnd)
            throw Conflict("Vehicle documents must remain valid for the entire trip.");
    }

    public static void DriverForTrip(bool active, DateOnly licenseExpiry, DateOnly tripEnd)
    {
        if (!active || licenseExpiry < tripEnd) throw Conflict("The driver must be active with a licence valid for the entire trip.");
    }

    public static decimal StockBalance(decimal current, string movementType, decimal quantity)
    {
        movementType = Choice(movementType, "stock movement", "receipt", "issue", "return", "adjustment");
        if (movementType == "adjustment")
        {
            if (quantity == 0 || quantity is < -1000000000 or > 1000000000) throw Invalid("A stock adjustment must have a non-zero quantity.");
            NonNegative(Math.Abs(quantity), "Quantity");
        }
        else Positive(quantity, "Quantity");
        decimal next = movementType == "issue" ? current - quantity : current + quantity;
        if (next < 0) throw Conflict("There is not enough stock for this movement.");
        NonNegative(next, "Stock balance");
        return next;
    }

    public static void VehicleInput(SaveFleetVehicleRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        _ = Required(request.Code, "Vehicle code", 50);
        _ = Required(request.Registration, "Registration", 50);
        _ = Required(request.Make, "Make", 100);
        _ = Required(request.Model, "Model", 100);
        if (request.Year is < 1900 or > 2200) throw Invalid("Vehicle year is outside the allowed range.");
        _ = Choice(request.Kind, "vehicle kind", "car", "van", "truck", "bus", "motorcycle", "equipment", "other");
        _ = Choice(request.FuelType, "fuel type", "petrol", "diesel", "electric", "hybrid", "other");
        _ = Choice(request.Ownership, "ownership", "owned", "leased", "rented");
        _ = Choice(request.TechnicalStatus, "technical status", "ready", "out-of-service", "maintenance", "retired");
        NonNegative(request.OdometerKm, "Odometer", 100000000);
        NonNegative(request.EngineHours, "Engine hours", 10000000);
        if (request.Seats is < 0 or > 1000) throw Invalid("Seats are outside the allowed range.");
        _ = Optional(request.Notes);
    }

    public static bool InspectionFailed(IReadOnlyList<FleetInspectionItem>? items)
    {
        if (items is null || items.Count is < 1 or > 100) throw Invalid("An inspection requires between 1 and 100 checklist items.");
        foreach (var item in items)
        {
            if (item is null) throw Invalid("Inspection items cannot be empty.");
            _ = Required(item.Label, "Checklist label", 200);
            string result = Choice(item.Result, "inspection result", "pass", "fail", "not-applicable");
            _ = Optional(item.Notes);
            if (result == "fail" && string.IsNullOrWhiteSpace(item.Notes))
                throw Invalid("Explain each failed inspection item.");
        }
        if (items.All(x => x.Result.Trim().Equals("not-applicable", StringComparison.OrdinalIgnoreCase))) throw Invalid("At least one inspection item must be checked.");
        return items.Any(x => x.Result.Trim().Equals("fail", StringComparison.OrdinalIgnoreCase));
    }

    public static string CsvCell(string? value)
    {
        string safe = value ?? string.Empty;
        if (safe.TrimStart().StartsWith('=') || safe.TrimStart().StartsWith('+') || safe.TrimStart().StartsWith('-') ||
            safe.TrimStart().StartsWith('@') || safe.StartsWith('\t') || safe.StartsWith('\r')) safe = "'" + safe;
        return "\"" + safe.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
    }
}
