using Microsoft.Extensions.DependencyInjection;

namespace MiniErp.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        // Application services and validators will be registered here starting in Phase 1.
        return services;
    }
}

