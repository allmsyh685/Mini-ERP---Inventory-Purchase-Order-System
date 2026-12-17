using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using MiniErp.Application.Features.Auth;
using Testcontainers.PostgreSql;

namespace MiniErp.IntegrationTests.Infrastructure;

public sealed class PostgresWebApplicationFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string TestAdminPassword = "TestAdminPassword123!";
    public const string TestPurchaserPassword = "TestPurchaserPassword123!";
    public const string TestApproverPassword = "TestApproverPassword123!";
    public const string TestWarehousePassword = "TestWarehousePassword123!";

    private const string TestJwtSecretKey = "INTEGRATION_TEST_ONLY_SUPER_SECRET_JWT_SIGNING_KEY_32_CHARS_MIN";

    private readonly PostgreSqlContainer _postgresContainer = new PostgreSqlBuilder("postgres:16-alpine")
        .WithDatabase("minierp_test")
        .WithUsername("minierp_test")
        .WithPassword("minierp_test_password")
        .Build();

    public string ConnectionString => _postgresContainer.GetConnectionString();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:DefaultConnection", _postgresContainer.GetConnectionString());
        builder.UseSetting("Swagger:Enabled", "true");
        builder.UseSetting("Database:AutoMigrate", "true");
        builder.UseSetting("Jwt:Issuer", "MiniErp");
        builder.UseSetting("Jwt:Audience", "MiniErp.Clients");
        builder.UseSetting("Jwt:SecretKey", TestJwtSecretKey);
        builder.UseSetting("Jwt:ExpirationMinutes", "60");
        builder.UseSetting("Seed:AdminPassword", TestAdminPassword);
        builder.UseSetting("Seed:PurchaserPassword", TestPurchaserPassword);
        builder.UseSetting("Seed:ApproverPassword", TestApproverPassword);
        builder.UseSetting("Seed:WarehousePassword", TestWarehousePassword);
    }

    public async Task<HttpClient> CreateAuthenticatedClientAsync(string username, string password)
    {
        var client = CreateClient();
        var response = await client.PostAsJsonAsync("/auth/login", new LoginRequest(username, password));
        response.EnsureSuccessStatusCode();

        var login = await response.Content.ReadFromJsonAsync<LoginResponse>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login!.AccessToken);
        return client;
    }

    public async Task InitializeAsync()
    {
        await _postgresContainer.StartAsync();
    }

    public new async Task DisposeAsync()
    {
        await base.DisposeAsync();
        await _postgresContainer.DisposeAsync();
    }
}
