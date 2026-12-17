using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using MiniErp.Application.Features.Auth;
using MiniErp.Application.Features.Vendors;
using MiniErp.IntegrationTests.Infrastructure;

namespace MiniErp.IntegrationTests;

public sealed class AuthIntegrationTests : IClassFixture<PostgresWebApplicationFactory>
{
    private readonly PostgresWebApplicationFactory _factory;

    public AuthIntegrationTests(PostgresWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Theory]
    [InlineData("admin", PostgresWebApplicationFactory.TestAdminPassword, "Admin")]
    [InlineData("purchaser", PostgresWebApplicationFactory.TestPurchaserPassword, "Purchaser")]
    [InlineData("approver", PostgresWebApplicationFactory.TestApproverPassword, "Approver")]
    [InlineData("warehouse", PostgresWebApplicationFactory.TestWarehousePassword, "Warehouse")]
    public async Task Login_WithValidSeededCredentials_Returns200AndJwtToken(
        string username,
        string password,
        string expectedRole)
    {
        var client = _factory.CreateClient();

        var response = await client.PostAsJsonAsync("/auth/login", new LoginRequest(username, password));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var payload = await response.Content.ReadFromJsonAsync<LoginResponse>();
        payload.Should().NotBeNull();
        payload!.AccessToken.Should().NotBeNullOrWhiteSpace();
        payload.TokenType.Should().Be("Bearer");
        payload.Username.Should().Be(username);
        payload.Role.Should().Be(expectedRole);
        payload.ExpiresAtUtc.Should().BeAfter(DateTimeOffset.UtcNow);
    }

    [Theory]
    [InlineData("admin", "WrongPassword!")]
    [InlineData("nonexistent_user", "AnyPassword123!")]
    public async Task Login_WithInvalidCredentials_Returns401ProblemDetails(string username, string password)
    {
        var client = _factory.CreateClient();

        var response = await client.PostAsJsonAsync("/auth/login", new LoginRequest(username, password));

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        response.Content.Headers.ContentType?.MediaType.Should().Be("application/problem+json");

        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        problem.Should().NotBeNull();
        problem!.Status.Should().Be(401);
    }

    [Fact]
    public async Task ProtectedEndpoint_WithoutToken_Returns401ProblemDetails()
    {
        var client = _factory.CreateClient();

        var response = await client.GetAsync("/api/v1/vendors");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        response.Content.Headers.ContentType?.MediaType.Should().Be("application/problem+json");
    }

    [Theory]
    [InlineData("purchaser", PostgresWebApplicationFactory.TestPurchaserPassword)]
    [InlineData("approver", PostgresWebApplicationFactory.TestApproverPassword)]
    [InlineData("warehouse", PostgresWebApplicationFactory.TestWarehousePassword)]
    public async Task MasterDataWrite_WithNonAdminRole_Returns403_WhileReadReturns200(
        string username,
        string password)
    {
        var client = await _factory.CreateAuthenticatedClientAsync(username, password);

        var readResponse = await client.GetAsync("/api/v1/vendors");
        readResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        var writeResponse = await client.PostAsJsonAsync(
            "/api/v1/vendors",
            new CreateVendorRequest($"VND-FORB-{username}", "Unauthorized Vendor", null, null, null));

        writeResponse.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        writeResponse.Content.Headers.ContentType?.MediaType.Should().Be("application/problem+json");
    }
}

