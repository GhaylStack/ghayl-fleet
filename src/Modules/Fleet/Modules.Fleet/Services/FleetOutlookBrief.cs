using System.Net.Http.Json;
using System.Text.Json;
using GhaylFleet.Modules.Fleet.Contracts;
using GhaylFleet.Modules.Fleet.Domain;
using Microsoft.Extensions.Configuration;

namespace GhaylFleet.Modules.Fleet.Services;

// The optional adapter selects observations only. Text, record references, units and
// numbers in the result come from Fleet, never from untrusted generated prose.
internal sealed record FleetBriefSource(string Kind, Guid Id, int Revision, DateTimeOffset? At, decimal? OdometerKm);
internal sealed record FleetBrief(string Status, IReadOnlyList<FleetBriefSource> Sources);

internal static class FleetOutlookBrief
{
    private static readonly HttpClient Local = new(new SocketsHttpHandler
    {
        AllowAutoRedirect = false, UseCookies = false, UseProxy = false, ActivityHeadersPropagator = null,
        ConnectTimeout = TimeSpan.FromSeconds(2), MaxConnectionsPerServer = 4, MaxResponseHeadersLength = 16
    }) { Timeout = TimeSpan.FromSeconds(8), MaxResponseContentBufferSize = 16384 };

    internal static IReadOnlyList<FleetBriefSource> Candidates(FleetOutlookEvidenceDto evidence) =>
        evidence.Trips.Select(t => new FleetBriefSource("trip", t.Id, t.Revision, t.CompletedOnUtc, t.EndKm))
            .Concat(evidence.Maintenance.Select(m => new FleetBriefSource("service", m.Id, m.Revision, m.ClosedOnUtc, m.CompletedKm)))
            .Where(x => x.At.HasValue && x.OdometerKm.HasValue)
            .OrderByDescending(x => x.At).ThenBy(x => x.Id).Take(20).ToArray();

    internal static FleetBrief Select(string? content, IReadOnlyList<FleetBriefSource> candidates)
    {
        var unavailable = new FleetBrief("unavailable", []);
        if (string.IsNullOrWhiteSpace(content) || content.Length > 100) return unavailable;
        try
        {
            var indexes = JsonSerializer.Deserialize<int[]>(content);
            if (indexes is not { Length: > 0 and <= 3 } || indexes.Distinct().Count() != indexes.Length ||
                indexes.Any(i => i < 0 || i >= candidates.Count)) return unavailable;
            return new("ok", indexes.Select(i => candidates[i]).ToArray());
        }
        catch (JsonException) { return unavailable; }
    }

    internal static async Task<FleetBrief> RankAsync(IConfiguration config, string tenant, FleetOutlookEvidenceDto evidence,
        CancellationToken ct)
    {
        var model = config["FleetAI:Model"];
        if (string.IsNullOrWhiteSpace(model) || model.Length > 100 ||
            config["FleetAI:Tenants"]?.Split(',', StringSplitOptions.TrimEntries).Contains(tenant, StringComparer.Ordinal) != true ||
            !int.TryParse(config["FleetAI:LoopbackPort"], System.Globalization.NumberStyles.None,
                System.Globalization.CultureInfo.InvariantCulture, out int port) || port is < 1024 or > 65535)
            return new("disabled", []);
        var rows = Candidates(evidence);
        if (rows.Count == 0 || evidence.Trips.Count > FleetMaintenanceOutlook.LimitPerSource ||
            evidence.Maintenance.Count > FleetMaintenanceOutlook.LimitPerSource) return new("insufficient", []);
        var features = rows.Select((row, index) => new { index, row.Kind, row.At, row.OdometerKm });
        var request = new
        {
            model,
            messages = new[]
            {
                new { role = "system", content = "Select up to three observations useful to summarize maintenance and usage changes. Return only a JSON array of distinct integer indexes from the provided rows." },
                new { role = "user", content = JsonSerializer.Serialize(features) }
            }
        };
        try
        {
            using var response = await Local.PostAsJsonAsync(new Uri($"http://127.0.0.1:{port}/v1/chat/completions"),
                request, ct).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode) return new("unavailable", []);
            using var result = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(ct).ConfigureAwait(false));
            if (result.RootElement.TryGetProperty("choices", out var choices) &&
                choices.ValueKind == JsonValueKind.Array && choices.GetArrayLength() == 1 &&
                choices[0].TryGetProperty("message", out var message) && message.TryGetProperty("content", out var text))
                return Select(text.GetString(), rows);
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or HttpRequestException ||
            (ex is OperationCanceledException && !ct.IsCancellationRequested))
        {
            return new("unavailable", []);
        }
        return new("unavailable", []);
    }
}

public sealed partial class FleetService
{
    internal async Task<FleetBrief> BriefAsync(Guid ruleId, IConfiguration config, CancellationToken ct)
    {
        var asOf = Now;
        var evidence = await OutlookEvidenceAsync(ruleId, asOf, ct).ConfigureAwait(false);
        var result = await FleetOutlookBrief.RankAsync(config, access.Tenant, evidence, ct).ConfigureAwait(false);
        var current = await OutlookEvidenceAsync(ruleId, asOf, ct).ConfigureAwait(false);
        if (!FleetMaintenanceOutlook.SameSources(evidence, current)) throw FleetRules.Missing();
        return result;
    }
}
