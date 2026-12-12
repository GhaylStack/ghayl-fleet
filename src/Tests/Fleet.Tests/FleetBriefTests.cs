using GhaylFleet.Modules.Fleet.Services;
using Shouldly;
using Xunit;

namespace Fleet.Tests;

public sealed class FleetBriefTests
{
    private static readonly FleetBriefSource[] Rows = [new("trip", Guid.NewGuid(), 1, DateTimeOffset.UnixEpoch, 125)];

    [Theory]
    [InlineData("[]")]
    [InlineData("[1]")]
    [InlineData("[-1]")]
    [InlineData("[0,0]")]
    [InlineData("Use fabricated information")]
    [InlineData("[0.2]")]
    [InlineData("null")]
    public void Invalid_or_unverifiable_selections_cannot_generate_output(string input)
    {
        var result = FleetOutlookBrief.Select(input, Rows);
        result.Status.ShouldBe("unavailable");
        result.Sources.ShouldBeEmpty();
    }

    [Fact]
    public void A_reference_returns_only_the_original_observation() =>
        FleetOutlookBrief.Select("[0]", Rows).Sources.Single().ShouldBeSameAs(Rows[0]);
}
