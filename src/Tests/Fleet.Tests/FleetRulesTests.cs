using System.Globalization;
using System.Net;
using System.Resources;
using GhaylFleet.Framework.Core.Exceptions;
using GhaylFleet.Modules.Fleet.Contracts;
using GhaylFleet.Modules.Fleet.Domain;
using GhaylFleet.Modules.Fleet.Localization;
using Shouldly;
using Xunit;

namespace Fleet.Tests;

public sealed class FleetRulesTests
{
    [Fact]
    public void Adjacent_bookings_do_not_overlap_but_intersecting_bookings_do()
    {
        var start = new DateTimeOffset(2026, 12, 5, 8, 0, 0, TimeSpan.Zero);
        FleetRules.Overlaps(start, start.AddHours(1), start.AddHours(1), start.AddHours(2)).ShouldBeFalse();
        FleetRules.Overlaps(start, start.AddHours(1), start.AddMinutes(59), start.AddHours(2)).ShouldBeTrue();
        FleetRules.Overlaps(start, start.AddHours(3), start.AddHours(1), start.AddHours(2)).ShouldBeTrue();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(367)]
    public void Invalid_periods_are_rejected(int days)
    {
        var start = DateTimeOffset.UtcNow;
        Should.Throw<CustomException>(() => FleetRules.Period(start, start.AddDays(days))).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Theory]
    [InlineData("receipt", 2, 7)]
    [InlineData("issue", 2, 3)]
    [InlineData("return", 2, 7)]
    [InlineData("adjustment", -3, 2)]
    [InlineData("ISSUE", 2, 3)]
    public void Stock_movements_preserve_a_nonnegative_balance(string type, int quantity, int expected) =>
        FleetRules.StockBalance(5, type, quantity).ShouldBe(expected);

    [Theory]
    [InlineData("issue", 6)]
    [InlineData("issue", -1)]
    [InlineData("adjustment", -6)]
    [InlineData("adjustment", 0)]
    [InlineData("receipt", 0)]
    public void Invalid_or_overdrawing_stock_movements_are_rejected(string type, int quantity) =>
        Should.Throw<CustomException>(() => FleetRules.StockBalance(5, type, quantity));

    [Fact]
    public void Decimal_precision_cannot_silently_round_stock_or_meter_values()
    {
        Should.Throw<CustomException>(() => FleetRules.Positive(0.0001m, "Quantity")).MessageKey.ShouldBe("Fleet.NumberPrecision");
        Should.Throw<CustomException>(() => FleetRules.Odometer(100, 99.999m)).MessageKey.ShouldBe("Fleet.OdometerDecrease");
        FleetRules.Odometer(100, 100.001m);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(1)]
    [InlineData(3)]
    public void Revision_requires_an_exact_expected_value(int? expected) =>
        Should.Throw<CustomException>(() => FleetRules.Revision(2, expected)).MessageKey.ShouldBe("Fleet.StaleRevision");

    [Fact]
    public void Dispatch_rechecks_technical_condition_documents_and_driver_licence()
    {
        var end = new DateOnly(2026, 12, 6);
        Should.Throw<CustomException>(() => FleetRules.VehicleForTrip("maintenance", null, null, end)).MessageKey.ShouldBe("Fleet.VehicleNotReady");
        Should.Throw<CustomException>(() => FleetRules.VehicleForTrip("ready", end.AddDays(-1), null, end)).MessageKey.ShouldBe("Fleet.DocumentsExpired");
        Should.Throw<CustomException>(() => FleetRules.DriverForTrip(true, end.AddDays(-1), end)).MessageKey.ShouldBe("Fleet.DriverUnavailable");
        Should.Throw<CustomException>(() => FleetRules.DriverForTrip(false, end, end)).MessageKey.ShouldBe("Fleet.DriverUnavailable");
        FleetRules.VehicleForTrip("ready", end, end, end);
        FleetRules.DriverForTrip(true, end, end);
    }

    [Fact]
    public void Inspection_failure_requires_notes_and_cannot_be_hidden_by_case()
    {
        FleetRules.InspectionFailed([new("Brakes", "FAIL", "Brake fluid leak")]).ShouldBeTrue();
        Should.Throw<CustomException>(() => FleetRules.InspectionFailed([new("Brakes", "FAIL")])).MessageKey.ShouldBe("Fleet.InspectionDefectNotesRequired");
        Should.Throw<CustomException>(() => FleetRules.InspectionFailed([new("Brakes", "not-applicable")])).MessageKey.ShouldBe("Fleet.InspectionUnchecked");
        Should.Throw<CustomException>(() => FleetRules.InspectionFailed([]));
        FleetRules.InspectionFailed([new("Brakes", "pass")]).ShouldBeFalse();
    }

    [Theory]
    [InlineData("=HYPERLINK(1)")]
    [InlineData("+1+1")]
    [InlineData("-1+1")]
    [InlineData("@SUM(A1)")]
    [InlineData("  =1+1")]
    [InlineData("\t=1+1")]
    public void Csv_escapes_spreadsheet_formulas(string value) => FleetRules.CsvCell(value).ShouldStartWith("\"'");

    [Fact]
    public void Error_keys_have_Arabic_and_English_resources_and_localized_fields()
    {
        var resources = new ResourceManager(typeof(FleetResources));
        string[] keys = ["Fleet.StaleRevision", "Fleet.ScheduleConflict", "Fleet.VehicleNotReady", "Fleet.DriverUnavailable", "Fleet.InsufficientStock", "Fleet.Required"];
        foreach (string key in keys)
        {
            string english = resources.GetString(key, CultureInfo.GetCultureInfo("en"))!;
            string arabic = resources.GetString(key, CultureInfo.GetCultureInfo("ar"))!;
            english.ShouldNotBeNullOrWhiteSpace(); arabic.ShouldNotBeNullOrWhiteSpace();
            english.ShouldNotBe(arabic);
        }
        FleetMessages.Field("Engine-hour threshold").ShouldBe(FleetField.EngineHourThreshold);
        FleetMessages.Field("Vehicle code").ShouldBe(FleetField.VehicleCode);
    }
}
