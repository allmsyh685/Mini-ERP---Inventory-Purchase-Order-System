using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace MiniErp.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection");

        var healthChecksBuilder = services.AddHealthChecks();

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            healthChecksBuilder.AddCheck(
                name: "postgresql",
                check: () => HealthCheckResult.Unhealthy("ConnectionStrings:DefaultConnection is not configured."),
                tags: ["db", "ready"]);
        }
        else
        {
            healthChecksBuilder.AddNpgSql(
                connectionString: connectionString,
                name: "postgresql",
                tags: ["db", "ready"]);
        }

        return services;
    }
}
