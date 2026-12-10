using System.Text.Json;
using System.Text.Json.Serialization;

namespace GhaylFleet.Modules.Fleet.Contracts;

// A missing cost must remain distinguishable from an explicitly free session.
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record CreateFleetChargingRequest(Guid VehicleId, Guid TransactionId,
    [property: JsonConverter(typeof(ChargingTimeConverter))] DateTimeOffset StartedOnUtc,
    [property: JsonConverter(typeof(ChargingTimeConverter))] DateTimeOffset EndedOnUtc,
    decimal EnergyKwh, decimal? TotalCost, string Currency, string? Location = null);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ImportFleetChargingRequest(IReadOnlyList<CreateFleetChargingRequest?> Rows);

public sealed record FleetChargingImportResult(int Rows, int NewCount, int ExistingCount);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record CorrectFleetChargingRequest(int ExpectedRevision, string Reason,
    [property: JsonConverter(typeof(ChargingTimeConverter))] DateTimeOffset StartedOnUtc,
    [property: JsonConverter(typeof(ChargingTimeConverter))] DateTimeOffset EndedOnUtc,
    decimal EnergyKwh, decimal? TotalCost, string Currency, string? Location = null);

public sealed record FleetChargingEventDto(Guid Id, Guid VehicleId, Guid? UnitId, Guid TransactionId,
    DateTimeOffset StartedOnUtc, DateTimeOffset EndedOnUtc, int StartOffsetMinutes, int EndOffsetMinutes,
    decimal EnergyKwh, decimal TotalCost, string Currency, string? Location, string Source, int Revision);

public sealed record FleetChargingRevisionDto(Guid EventId, int Revision, DateTimeOffset StartedOnUtc,
    DateTimeOffset EndedOnUtc, int StartOffsetMinutes, int EndOffsetMinutes, decimal EnergyKwh,
    decimal TotalCost, string Currency, string? Location, string? Reason, string? RecordedBy,
    DateTimeOffset RecordedOnUtc);

// Without an offset System.Text.Json interprets a timestamp in the API host's local zone.
public sealed class ChargingTimeConverter : JsonConverter<DateTimeOffset>
{
    public override DateTimeOffset Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.String || !reader.TryGetDateTimeOffset(out var value))
            throw new JsonException();
        string text = reader.GetString()!;
        if (text[^1] != 'Z' && !(text.Length >= 6 && text[^6] is '+' or '-' && text[^3] == ':'))
            throw new JsonException();
        return value;
    }

    public override void Write(Utf8JsonWriter writer, DateTimeOffset value, JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(writer);
        writer.WriteStringValue(value);
    }
}
