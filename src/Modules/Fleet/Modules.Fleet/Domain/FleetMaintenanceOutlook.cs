using GhaylFleet.Modules.Fleet.Contracts;

namespace GhaylFleet.Modules.Fleet.Domain;

internal static class FleetMaintenanceOutlook
{
    internal const int WindowDays = 90;
    internal const int LimitPerSource = 256;

    // Conservative eligibility policy, without calibrated accuracy. Only the odometer
    // threshold is projected. Existing calendar/hour rules and work orders stay independent.
    internal static FleetMaintenanceOutlookDto Evaluate(FleetOutlookEvidenceDto evidence)
    {
        FleetMaintenanceOutlookDto Result(string status, FleetOdometerProjectionDto? projection = null) =>
            new("elapsed-distance-v1", status, evidence, projection, "unavailable");

        var rule = evidence.Rule;
        if (!rule.Enabled || rule.Retired) return Result("inactive");
        if (rule.NextDueOdometerKm is not { } target) return Result("no-distance-threshold");
        if (rule.OdometerKm >= target) return Result("threshold-reached");
        if (evidence.Trips.Count > LimitPerSource || evidence.Maintenance.Count > LimitPerSource)
            return Result("coverage-limit");
        if (evidence.Trips.Count < 3) return Result("too-few-trips");

        string? problem = ValidateReadings(evidence);
        if (problem is not null) return Result(problem);

        var first = evidence.Trips[0];
        var last = evidence.Trips[^1];
        var start = first.StartedOnUtc!.Value;
        var end = last.CompletedOnUtc!.Value;
        var span = end - start;
        if (span < TimeSpan.FromDays(7)) return Result("short-history");
        if (evidence.AsOfUtc - end > TimeSpan.FromDays(7)) return Result("stale-history");

        decimal distance = last.EndKm!.Value - first.StartKm!.Value;
        if (distance == 0) return Result("no-distance");
        decimal remaining = target - rule.OdometerKm;
        if (remaining > distance) return Result("beyond-observed-horizon");

        // Include idle time between actual trips. Anchor at the last measurement.
        long ticks = decimal.ToInt64(decimal.Ceiling(remaining / distance * span.Ticks));
        var crossing = end.AddTicks(ticks);
        if (crossing <= evidence.AsOfUtc) return Result("needs-new-reading");
        decimal rate = distance / (span.Ticks / (decimal)TimeSpan.TicksPerDay);
        return Result("estimated", new(start, end, distance, rate, crossing));
    }

    internal static bool SameSources(FleetOutlookEvidenceDto first, FleetOutlookEvidenceDto second) =>
        first.AsOfUtc == second.AsOfUtc && first.WindowStartUtc == second.WindowStartUtc &&
        first.Rule == second.Rule && first.Trips.SequenceEqual(second.Trips) &&
        first.Maintenance.SequenceEqual(second.Maintenance);

    private static string? ValidateReadings(FleetOutlookEvidenceDto evidence)
    {
        var points = new List<(DateTimeOffset Time, decimal Km)>();
        var ids = new HashSet<Guid>();
        foreach (var trip in evidence.Trips)
        {
            if (trip.Id == Guid.Empty || trip.Revision < 1 || !ids.Add(trip.Id)) return "invalid-source";
            if (trip.StartedOnUtc is not { } start || trip.CompletedOnUtc is not { } end ||
                trip.StartKm is not { } from || trip.EndKm is not { } to) return "missing-reading";
            if (start < evidence.WindowStartUtc || end > evidence.AsOfUtc || start >= end ||
                from < 0 || to < from) return "conflicting-readings";
            if (points.Count > 0 && (start < points[^1].Time || from != points[^1].Km))
                return "discontinuous-trips";
            points.Add((start, from));
            points.Add((end, to));
        }

        if (points[^1].Km != evidence.Rule.OdometerKm) return "current-reading-mismatch";
        ids.Clear();
        foreach (var occurrence in evidence.Maintenance)
        {
            if (occurrence.Id == Guid.Empty || occurrence.Revision < 1 || !ids.Add(occurrence.Id))
                return "invalid-source";
            if (occurrence.ClosedOnUtc is not { } time || occurrence.CompletedKm is not { } km)
                return "missing-reading";
            if (time < evidence.WindowStartUtc || time > evidence.AsOfUtc || km < 0 ||
                km > evidence.Rule.OdometerKm) return "conflicting-readings";
            points.Add((time, km));
        }

        // Maintenance readings corroborate the sequence and never add distance.
        points.Sort(static (left, right) => left.Time.CompareTo(right.Time));
        for (int i = 1; i < points.Count; i++)
        {
            var previous = points[i - 1];
            var current = points[i];
            if (current.Km < previous.Km || (current.Time == previous.Time && current.Km != previous.Km))
                return "conflicting-readings";
        }

        return null;
    }
}
