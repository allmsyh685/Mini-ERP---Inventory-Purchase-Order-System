using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using MiniErp.Application.Common.Interfaces;
using MiniErp.Application.Common.Interfaces.Repositories;
using MiniErp.Application.Common.Models;
using MiniErp.Application.Features.Auth;
using MiniErp.Domain.Entities;
using MiniErp.Domain.Enums;
using MiniErp.Infrastructure.Persistence;
using MiniErp.IntegrationTests.Infrastructure;

namespace MiniErp.IntegrationTests;

public sealed class ProductionWebApplicationFactory : PostgresWebApplicationFactory
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);

        builder.UseEnvironment("Production");
        builder.UseSetting("Swagger:Enabled", "false");

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IVendorRepository>();
            services.AddScoped<IVendorRepository, FaultInjectingVendorRepository>();
        });
    }

    private sealed class FaultInjectingVendorRepository : IVendorRepository
    {
        public Task<Vendor?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
            => throw new InvalidOperationException("SENSITIVE_INTERNAL_DETAIL_DO_NOT_LEAK");

        public Task<bool> ExistsByCodeAsync(string normalizedCode, CancellationToken cancellationToken = default)
            => Task.FromResult(false);

        public Task<(IReadOnlyList<Vendor> Items, int TotalCount)> GetPagedAsync(
            MasterDataQuery query,
            CancellationToken cancellationToken = default)
        {
            throw new InvalidOperationException(
                "SENSITIVE_SQL_CONNECTION_OR_SECRET_DETAIL",
                new Exception("INTERNAL_INNER_STACK_MARKER"));
        }

        public Task AddAsync(Vendor vendor, CancellationToken cancellationToken = default)
            => Task.CompletedTask;
    }
}

public sealed class ProductionHardeningIntegrationTests : IClassFixture<ProductionWebApplicationFactory>
{
    private readonly ProductionWebApplicationFactory _factory;

    public ProductionHardeningIntegrationTests(ProductionWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task ProductionMode_DisablesSwaggerAndDemoSeeding_AndMasksUnhandled500WithoutStackTrace()
    {
        var client = _factory.CreateClient();

        // 1. Swagger disabled by default in Production
        var swaggerResp = await client.GetAsync("/swagger/v1/swagger.json");
        swaggerResp.StatusCode.Should().Be(HttpStatusCode.NotFound);

        // 2. Demo seeding skipped in Production
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            (await db.Users.AnyAsync(u => u.Username == "admin")).Should().BeFalse();

            // Insert a dedicated user for Production auth test
            var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasherService>();
            var user = new User("prodtester", "placeholder", UserRole.Admin);
            user.UpdatePasswordHash(hasher.HashPassword(user, "ProdTestPass123!"));
            await db.Users.AddAsync(user);
            await db.SaveChangesAsync();
        }

        // 3. Login & invoke endpoint that throws an unhandled exception in Production (CP-5.2)
        var loginResp = await client.PostAsJsonAsync("/auth/login", new LoginRequest("prodtester", "ProdTestPass123!"));
        loginResp.EnsureSuccessStatusCode();
        var login = (await loginResp.Content.ReadFromJsonAsync<LoginResponse>())!;

        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/vendors");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", login.AccessToken);
        request.Headers.Add("X-Correlation-Id", "prod-corr-502");

        var errorResp = await client.SendAsync(request);
        errorResp.StatusCode.Should().Be(HttpStatusCode.InternalServerError);
        errorResp.Content.Headers.ContentType?.MediaType.Should().Be("application/problem+json");
        errorResp.Headers.TryGetValues("X-Correlation-Id", out var corrHeaders).Should().BeTrue();
        corrHeaders!.Single().Should().Be("prod-corr-502");

        var rawBody = await errorResp.Content.ReadAsStringAsync();
        rawBody.Should().NotContain("SENSITIVE_SQL_CONNECTION_OR_SECRET_DETAIL");
        rawBody.Should().NotContain("INTERNAL_INNER_STACK_MARKER");
        rawBody.Should().NotContain("InvalidOperationException");
        rawBody.Should().NotContain("StackTrace");
        rawBody.Should().NotContain("   at ");

        using var doc = JsonDocument.Parse(rawBody);
        doc.RootElement.GetProperty("status").GetInt32().Should().Be(500);
        doc.RootElement.GetProperty("title").GetString().Should().Be("Internal Server Error");
        doc.RootElement.GetProperty("detail").GetString().Should().Be("An unexpected error occurred.");
        doc.RootElement.GetProperty("correlationId").GetString().Should().Be("prod-corr-502");
    }

    [Fact]
    public async Task HealthEndpoint_WhenCorrelationIdOmitted_GeneratesCorrelationIdHeader()
    {
        var client = _factory.CreateClient();

        var response = await client.GetAsync("/health");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Headers.TryGetValues("X-Correlation-Id", out var values).Should().BeTrue();
        values!.Single().Should().NotBeNullOrWhiteSpace();
    }
}

