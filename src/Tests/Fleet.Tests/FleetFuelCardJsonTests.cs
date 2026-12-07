using System.Globalization;
using System.Net;
using System.Resources;
using System.Text;
using GhaylFleet.Framework.Core.Exceptions;
using GhaylFleet.Modules.Fleet.Domain;
using GhaylFleet.Modules.Fleet.Localization;
using Shouldly;
using Xunit;

namespace Fleet.Tests;

public sealed class FleetFuelCardJsonTests
{
    private const string Row = """{"provider":"DEMO","transactionId":"Ref-001","vehicleCode":"مركبة-01","occurredAt":"2026-12-05T14:30:00+04:00","amount":"3.250","currency":"OMR","litres":"12.345","odometerKm":null}""";
    private static IReadOnlyList<FuelCardImportRow?> Read(string json) =>
        FleetFuelCardJson.Read(Encoding.UTF8.GetBytes(json));
    private static string Batch(string row) => "[" + row + "]";

    [Fact]
    public void Canonical_payload_preserves_strings_and_null_and_then_uses_server_validation()
    {
        var rows = Read(Batch(Row));
        var row = rows.Single()!;
        row.VehicleCode.ShouldBe("مركبة-01");
        row.Amount.ShouldBe("3.250");
        row.OdometerKm.ShouldBeNull();
        var valid = FleetFuelCardValidation.Validate(rows, "OMR",
            new DateTimeOffset(2026, 12, 7, 3, 0, 0, TimeSpan.Zero)).Single();
        valid.Amount.ShouldBe(3.250m);
        valid.OccurredOnUtc.Offset.ShouldBe(TimeSpan.Zero);
    }

    [Theory]
    [InlineData("""{"rows":[]}""")]
    [InlineData("[null]")]
    [InlineData("[[]]")]
    [InlineData("[1]")]
    [InlineData("null")]
    [InlineData("[")]
    [InlineData("[] []")]
    [InlineData("[/*comment*/{}]")]
    public void Invalid_shapes_and_syntax_do_not_echo_input(string json) => Reject(json);

    [Theory]
    [InlineData(",\"cardNumber\":\"SYNTHETIC-SECRET\"")]
    [InlineData(",\"unitId\":null")]
    [InlineData(",\"tenantId\":\"OTHER\"")]
    [InlineData(",\"validateOnly\":false")]
    [InlineData(",\"provider\":\"other\"")]
    [InlineData(",\"\\u0070rovider\":\"other\"")]
    [InlineData(",\"Provider\":\"other\"")]
    [InlineData(",")]
    public void Unknown_duplicate_or_extra_properties_are_rejected(string suffix) =>
        Reject(Batch(Row[..^1] + suffix + "}"));

    [Theory]
    [InlineData("\"odometerKm\":null", "\"ignored\":null")]
    [InlineData(",\"odometerKm\":null", "")]
    [InlineData("\"3.250\"", "3.250")]
    [InlineData("\"3.250\"", "null")]
    [InlineData("\"3.250\"", "true")]
    [InlineData("\"3.250\"", "{}")]
    [InlineData("\"3.250\"", "[]")]
    [InlineData("\"DEMO\"", "\"\\uD800\"")]
    public void Required_fields_and_json_types_are_strict(string original, string replacement) =>
        Reject(Batch(Row.Replace(original, replacement, StringComparison.Ordinal)));

    [Fact]
    public void Field_lengths_are_bounded_after_escape_decoding()
    {
        Reject(Batch(Row.Replace("Ref-001", new string('x', 101), StringComparison.Ordinal)));
        Reject(Batch(Row.Replace("3.250", new string('1', 15), StringComparison.Ordinal)));
        Reject(Batch(Row.Replace("DEMO", string.Concat(Enumerable.Repeat("\\u0041", 51)), StringComparison.Ordinal)));
    }

    [Fact]
    public void Byte_and_row_limits_apply_before_canonical_validation()
    {
        RejectPayload(new byte[FleetFuelCardJson.MaximumBytes + 1]);
        RejectPayload([]);
        Should.Throw<CustomException>(() => Read("[]")).MessageKey.ShouldBe("Fleet.FuelCardBatchSize");
        Read("[" + string.Join(",", Enumerable.Repeat(Row, 500)) + "]").Count.ShouldBe(500);
        Should.Throw<CustomException>(() => Read("[" + string.Join(",", Enumerable.Repeat(Row, 501)) + "]"))
            .MessageKey.ShouldBe("Fleet.FuelCardBatchSize");
    }

    [Fact]
    public void Invalid_utf8_and_sensitive_parser_paths_are_not_retained_in_diagnostics()
    {
        var bytes = Encoding.UTF8.GetBytes(Batch(Row));
        bytes[0] = 0xff;
        RejectPayload(bytes);
        Reject(Batch(Row[..^1] + ",\"SYNTHETIC-SECRET\":]}"));
    }

    [Fact]
    public void Payload_error_has_bilingual_resources()
    {
        var resources = new ResourceManager(typeof(FleetResources));
        const string key = "Fleet.FuelCardPayloadInvalid";
        var english = resources.GetString(key, CultureInfo.GetCultureInfo("en"));
        var arabic = resources.GetString(key, CultureInfo.GetCultureInfo("ar"));
        english.ShouldNotBeNullOrWhiteSpace();
        arabic.ShouldNotBeNullOrWhiteSpace();
        arabic.ShouldNotBe(english);
    }

    private static void Reject(string json) => RejectPayload(Encoding.UTF8.GetBytes(json));

    private static void RejectPayload(byte[] bytes)
    {
        var error = Should.Throw<CustomException>(() => FleetFuelCardJson.Read(bytes));
        error.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        error.MessageKey.ShouldBe("Fleet.FuelCardPayloadInvalid");
        error.ToString().ShouldNotContain("SYNTHETIC-SECRET");
        error.InnerException.ShouldBeNull();
    }
}
