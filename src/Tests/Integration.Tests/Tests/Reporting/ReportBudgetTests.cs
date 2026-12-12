using GhaylFleet.Modules.Reporting;
using GhaylFleet.Modules.Reporting.Contracts;
using Integration.Tests.Infrastructure;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Integration.Tests.Tests.Reporting;

[Collection(GhaylCollectionDefinition.Name)]
public sealed class ReportBudgetTests(GhaylWebApplicationFactory factory)
{
    private sealed class ChangedScopeProvider : IReportDataProvider
    {
        public string Id => "fleet-summary";
        public IReadOnlyList<string> Permissions => [];
        public Task<ReportResult> ReadAsync(ReportParameters parameters, ReportWindow window, CancellationToken cancellationToken = default)
        {
            // Identical displayed values but a different authorized vehicle on each read.
            object?[] row = ["A", "REG", 0m, 0m, 0m, 0m, "OMR", "2026-01-01", "2026-01-01"];
            return Task.FromResult(new ReportResult([row], 1, []) { RecheckRowIds = [Guid.NewGuid()] });
        }
    }

    [Fact]
    public async Task Changed_vehicle_scope_during_render_discards_file_and_prevents_caching()
    {
        using var host = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IReportDataProvider>();
            services.AddSingleton<IReportDataProvider>(new ChangedScopeProvider());
        }));
        using var client = host.CreateClient();
        var token = await new AuthHelper(factory).GetRootAdminTokenAsync();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.AccessToken);
        client.DefaultRequestHeaders.Add("tenant", "root");
        using var result = await client.PostAsJsonAsync("/api/v1/reports/fleet-summary/export/csv", new { });
        result.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        result.Headers.CacheControl!.NoStore.ShouldBeTrue();
        result.Content.Headers.ContentDisposition.ShouldBeNull();
    }

    private sealed class SlowProvider : IReportDataProvider
    {
        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public string Id => "tickets";
        public IReadOnlyList<string> Permissions => [];
        public async Task<ReportResult> ReadAsync(ReportParameters parameters,ReportWindow window,CancellationToken cancellationToken = default)
        {
            Started.TrySetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan,cancellationToken);
            throw new InvalidOperationException();
        }
    }

    [Fact]
    public async Task Occupied_slot_rejects_concurrent_request_and_releases_after_timeout()
    {
        var provider = new SlowProvider();
        using var host = factory.WithWebHostBuilder(builder=>builder.ConfigureTestServices(services=>{
            services.RemoveAll<IReportDataProvider>();
            services.AddSingleton<IReportDataProvider>(provider);
            services.PostConfigure<ReportingOptions>(o=>{o.TimeoutSeconds=3;o.MaxConcurrent=1;});
        }));
        using var client = host.CreateClient();
        var token = await new AuthHelper(factory).GetRootAdminTokenAsync();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",token.AccessToken);
        client.DefaultRequestHeaders.Add("tenant","root");
        await AssertCapacityAsync(client,provider);
    }

    private static async Task AssertCapacityAsync(HttpClient client,SlowProvider provider)
    {
        const string url = "/api/v1/reports/tickets/preview";
        var first = client.PostAsJsonAsync(url,new {});
        await provider.Started.Task.WaitAsync(TimeSpan.FromSeconds(30));
        using var busy = await client.PostAsJsonAsync(url,new {});
        busy.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        using var expired = await first;
        expired.StatusCode.ShouldBe(HttpStatusCode.RequestTimeout);
        using var again = await client.PostAsJsonAsync(url,new {});
        again.StatusCode.ShouldBe(HttpStatusCode.RequestTimeout);
    }

    [Fact]
    public async Task Export_over_row_budget_returns_an_error_without_a_partial_file()
    {
        using var host = factory.WithWebHostBuilder(builder=>builder.ConfigureTestServices(services=>
            services.PostConfigure<ReportingOptions>(o=>o.MaxExportRows=1)));
        using var client = host.CreateClient();
        var auth = new AuthHelper(factory);
        using var admin = await auth.CreateRootAdminClientAsync();
        await new OrganizationScenario(factory).CreateUserAsync(admin);
        client.DefaultRequestHeaders.Authorization = admin.DefaultRequestHeaders.Authorization;
        client.DefaultRequestHeaders.Add("tenant","root");
        using var result = await client.PostAsJsonAsync("/api/v1/reports/directory/export/csv",new {});
        result.StatusCode.ShouldBe(HttpStatusCode.RequestEntityTooLarge);
        result.Content.Headers.ContentDisposition.ShouldBeNull();
    }
}
