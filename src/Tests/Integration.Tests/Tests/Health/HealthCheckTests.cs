using Integration.Tests.Infrastructure;
using System.Text.Json;

namespace Integration.Tests.Tests.Health;

[Collection(GhaylCollectionDefinition.Name)]
public sealed class HealthCheckTests
{
    private readonly GhaylWebApplicationFactory _factory;

    public HealthCheckTests(GhaylWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task LivenessEndpoint_Should_Return200_When_AppIsRunning()
    {
        using var client = _factory.CreateClient();

        var response = await client.GetAsync("/health/live");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task ReadinessEndpoint_Should_Return200_When_AllDependenciesHealthy()
    {
        using var client = _factory.CreateClient();

        var response = await client.GetAsync("/health/ready");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task RootEndpoint_Should_ReturnFleetMetadata_When_AppIsRunning()
    {
        using var client = _factory.CreateClient();

        var response = await client.GetAsync("/");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Content.Headers.ContentType.ShouldNotBeNull();
        response.Content.Headers.ContentType.MediaType.ShouldBe("application/json");
        var content = await response.Content.ReadFromJsonAsync<JsonElement>();
        content.GetProperty("product").GetString().ShouldBe("Ghayl Fleet");
        content.GetProperty("status").GetString().ShouldBe("available");
        content.GetProperty("api").GetString().ShouldBe("/api/v1/fleet");
    }
}
