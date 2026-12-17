using System.Net;
using System.Text.Json;
using FluentAssertions;
using MiniErp.IntegrationTests.Infrastructure;

namespace MiniErp.IntegrationTests;

public sealed class HealthEndpointTests : IClassFixture<PostgresWebApplicationFactory>
{
    private readonly HttpClient _client;

    public HealthEndpointTests(PostgresWebApplicationFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task GetHealth_WhenPostgresIsRunning_Returns200AndHealthyStatus()
    {
        var response = await _client.GetAsync("/health");

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadAsStringAsync();
        using var document = JsonDocument.Parse(body);

        document.RootElement.GetProperty("status").GetString().Should().Be("Healthy");

        var checks = document.RootElement.GetProperty("checks").EnumerateArray().ToList();
        checks.Should().ContainSingle(check =>
            check.GetProperty("name").GetString() == "postgresql" &&
            check.GetProperty("status").GetString() == "Healthy");
    }

    [Fact]
    public async Task GetSwaggerJson_WhenEnabled_Returns200WithApiTitle()
    {
        var response = await _client.GetAsync("/swagger/v1/swagger.json");

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("Mini ERP - Inventory & Purchase Order API");
    }
}

