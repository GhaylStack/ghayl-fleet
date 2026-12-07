using System.Globalization;
using System.Net;
using System.Resources;
using GhaylFleet.Framework.Core.Exceptions;
using GhaylFleet.Modules.Fleet.Domain;
using GhaylFleet.Modules.Fleet.Localization;
using Shouldly;
using Xunit;

namespace Fleet.Tests;

public sealed class FleetFuelCardValidationTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 7, 3, 0, 0, TimeSpan.Zero);
    private static FuelCardImportRow Sample() =>
        new("DEMO", "TX-001", "مركبة-01", "2026-12-05T14:30:00+04:00", "3.250", "OMR", "12.345", "10000.001");

    [Fact]
    public void Server_normalizes_provider_and_time_and_preserves_exact_decimal_values()
    {
        var value = FleetFuelCardValidation.Validate([Sample()], "OMR", Now).Single();
        value.Provider.ShouldBe("demo");
        value.TransactionId.ShouldBe("TX-001");
        value.VehicleCode.ShouldBe("مركبة-01");
        value.OccurredOnUtc.ShouldBe(new DateTimeOffset(2026, 12, 5, 10, 30, 0, TimeSpan.Zero));
        value.OccurredOnUtc.Offset.ShouldBe(TimeSpan.Zero);
        value.Amount.ShouldBe(3.250m);
        value.Litres.ShouldBe(12.345m);
        value.OdometerKm.ShouldBe(10000.001m);
        value.Currency.ShouldBe("OMR");
    }

    [Fact]
    public void Missing_odometer_is_null_and_zero_cost_is_not_rejected()
    {
        var value = FleetFuelCardValidation.Validate([Sample() with { Amount = "0", OdometerKm = null }], "OMR", Now).Single();
        value.Amount.ShouldBe(0m);
        value.OdometerKm.ShouldBeNull();
    }

    [Theory]
    [InlineData("0.0000")]
    [InlineData("0.0001")]
    [InlineData("1e2")]
    [InlineData("-1")]
    [InlineData("+1")]
    [InlineData("01")]
    [InlineData("1,25")]
    [InlineData(" 1")]
    [InlineData("1\n")]
    [InlineData("١.٢")]
    [InlineData("1000000001")]
    [InlineData(null)]
    public void Decimal_text_is_validated_without_rounding(string? value) =>
        Reject(Sample() with { Amount = value }, FleetField.TotalCost);

    [Theory]
    [InlineData("0")]
    [InlineData("100001")]
    [InlineData("1.2345")]
    [InlineData(null)]
    public void Litres_must_be_positive_and_bounded(string? value) =>
        Reject(Sample() with { Litres = value }, FleetField.FuelLitres);

    [Theory]
    [InlineData("")]
    [InlineData("-1")]
    [InlineData("100000001")]
    public void Optional_odometer_must_be_null_or_valid(string value) =>
        Reject(Sample() with { OdometerKm = value }, FleetField.Odometer);

    [Theory]
    [InlineData("2026-02-30T12:00:00Z")]
    [InlineData("2026-12-05T24:00:00Z")]
    [InlineData("2026-12-05T12:00:00")]
    [InlineData("2026-12-05T12:00:00+14:30")]
    [InlineData("2026-12-05T12:00:00+04:60")]
    [InlineData("2026-12-05T12:00:00-00:00")]
    [InlineData("2026-12-05T12:00:00.0001Z")]
    [InlineData("1899-12-31T23:00:00Z")]
    [InlineData("1900-01-01T00:00:00+04:00")]
    [InlineData("2026-12-07T03:05:00.001Z")]
    [InlineData(null)]
    public void Dates_require_an_explicit_valid_offset_and_server_time_bound(string? value) =>
        Reject(Sample() with { OccurredAt = value }, FleetField.FuelCardOccurredAt);

    [Theory]
    [InlineData("2026-12-07T03:05:00Z")]
    [InlineData("2026-12-07T07:05:00.0+04:00")]
    [InlineData("2026-12-07T03:05:00.00Z")]
    [InlineData("2026-12-07T03:05:00.000Z")]
    public void Five_minute_boundary_and_millisecond_precision_are_supported(string value) =>
        FleetFuelCardValidation.Validate([Sample() with { OccurredAt = value }], "OMR", Now)
            .Single().OccurredOnUtc.ShouldBe(Now.AddMinutes(5));

    [Theory]
    [InlineData("USD")]
    [InlineData("omr")]
    [InlineData("OMR ")]
    [InlineData(null)]
    public void Currency_must_equal_the_authenticated_workspace_currency(string? value) =>
        Reject(Sample() with { Currency = value }, FleetField.Currency);

    [Fact]
    public void Reject_card_like_references_formulas_and_invisible_characters_without_echo()
    {
        Reject(Sample() with { TransactionId = "1111--1111--1111--1111" }, FleetField.FuelCardReference);
        Reject(Sample() with { TransactionId = "=SUM(1)" }, FleetField.FuelCardReference);
        Reject(Sample() with { Provider = "https://example.test" }, FleetField.FuelCardProvider);
        Reject(Sample() with { VehicleCode = "١١١١-١١١١-١١١١" }, FleetField.VehicleCode);
        Reject(Sample() with { VehicleCode = "CAR\u200B1" }, FleetField.VehicleCode);
        Reject(Sample() with { VehicleCode = new string('A', 51) }, FleetField.VehicleCode);
        const string marker = "SYNTHETIC-1111--1111--1111--1111";
        var raw = Sample() with { TransactionId = marker };
        var error = Should.Throw<CustomException>(() => FleetFuelCardValidation.Validate([raw], "OMR", Now));
        error.ToString().ShouldNotContain(marker);
        raw.ToString().ShouldNotContain(marker);
        error.MessageArgs.ShouldBe(new object[] { 1, FleetField.FuelCardReference });
        FleetFuelCardValidation.Validate([Sample()], "OMR", Now).Single().ToString().ShouldNotContain("TX-001");
    }

    [Fact]
    public void Batch_keys_normalize_provider_but_preserve_case_sensitive_opaque_reference()
    {
        var row = Sample();
        var duplicate = Should.Throw<CustomException>(() =>
            FleetFuelCardValidation.Validate([row, row with { Provider = "demo" }], "OMR", Now));
        duplicate.MessageKey.ShouldBe("Fleet.FuelCardBatchDuplicate");
        duplicate.MessageArgs.ShouldBe(new object[] { 2 });
        FleetFuelCardValidation.Validate([row, row with { TransactionId = "tx-001" },
            row with { Provider = "other" }], "OMR", Now).Count.ShouldBe(3);
    }

    [Fact]
    public void Missing_rows_and_out_of_range_batches_fail_before_any_persistence()
    {
        Should.Throw<CustomException>(() => FleetFuelCardValidation.Validate(null, "OMR", Now))
            .MessageKey.ShouldBe("Fleet.FuelCardBatchSize");
        Should.Throw<CustomException>(() => FleetFuelCardValidation.Validate([], "OMR", Now))
            .MessageKey.ShouldBe("Fleet.FuelCardBatchSize");
        Should.Throw<CustomException>(() => FleetFuelCardValidation.Validate(new FuelCardImportRow?[501], "OMR", Now))
            .MessageKey.ShouldBe("Fleet.FuelCardBatchSize");
        var missing = Should.Throw<CustomException>(() => FleetFuelCardValidation.Validate([Sample(), null], "OMR", Now));
        missing.MessageKey.ShouldBe("Fleet.FuelCardRowMissing");
        missing.MessageArgs.ShouldBe(new object[] { 2 });
    }

    [Fact]
    public void Server_diagnostics_have_distinct_Arabic_and_English_translations()
    {
        var resources = new ResourceManager(typeof(FleetResources));
        string[] keys = ["Fleet.FuelCardBatchSize", "Fleet.FuelCardRowMissing", "Fleet.FuelCardBatchDuplicate",
            "Fleet.FuelCardFieldInvalid", "FleetField.FuelCardProvider", "FleetField.FuelCardReference",
            "FleetField.FuelCardOccurredAt"];
        foreach (string key in keys)
        {
            string? english = resources.GetString(key, CultureInfo.GetCultureInfo("en"));
            string? arabic = resources.GetString(key, CultureInfo.GetCultureInfo("ar"));
            english.ShouldNotBeNullOrWhiteSpace();
            arabic.ShouldNotBeNullOrWhiteSpace();
            english.ShouldNotBe(arabic);
        }
    }

    private static void Reject(FuelCardImportRow row, FleetField field)
    {
        var error = Should.Throw<CustomException>(() => FleetFuelCardValidation.Validate([row], "OMR", Now));
        error.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        error.MessageKey.ShouldBe("Fleet.FuelCardFieldInvalid");
        error.MessageArgs.ShouldBe(new object[] { 1, field });
    }
}
