using GhaylFleet.Modules.Fleet.Contracts;

namespace GhaylFleet.Modules.Fleet.Services;

// Counts refer only to observed live samples. Zero is a valid speed. With no
// reported samples both metrics stay null. Never infer duration, fault or a score.
internal sealed record FleetDriverSpeedView(string Origin, DateTimeOffset FromInclusiveUtc,
    DateTimeOffset UntilExclusiveUtc, decimal ThresholdKmh, int ReportedCount, int MissingCount,
    int UnsupportedCount, int InvalidCount, decimal? HighestObservedKmh, int? AboveThresholdCount)
{
    internal static FleetDriverSpeedView Project(string origin, FleetDriverSpeedSummary summary) =>
        new(origin, summary.FromInclusiveUtc, summary.UntilExclusiveUtc, summary.ThresholdKmh,
            summary.ReportedCount, summary.MissingCount, summary.UnsupportedCount, summary.InvalidCount,
            summary.HighestObservedKmh, summary.AboveThresholdCount);

    public override string ToString() => nameof(FleetDriverSpeedView);
}

internal sealed record FleetDriverSpeedViewResult(string Status, FleetDriverSpeedView? Summary = null)
{
    public override string ToString() => nameof(FleetDriverSpeedViewResult);
}
