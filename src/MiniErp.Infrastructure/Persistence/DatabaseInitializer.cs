using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using MiniErp.Application.Common.Interfaces;
using MiniErp.Domain.Entities;
using MiniErp.Domain.Enums;

namespace MiniErp.Infrastructure.Persistence;

public static class DatabaseInitializer
{
    private static readonly (string Username, UserRole Role, string PasswordConfigKey)[] SeedUserDefinitions =
    [
        ("admin", UserRole.Admin, "Seed:AdminPassword"),
        ("purchaser", UserRole.Purchaser, "Seed:PurchaserPassword"),
        ("approver", UserRole.Approver, "Seed:ApproverPassword"),
        ("warehouse", UserRole.Warehouse, "Seed:WarehousePassword")
    ];

    public static async Task InitializeAsync(
        IServiceProvider serviceProvider,
        bool runSeed,
        CancellationToken cancellationToken = default)
    {
        await using var scope = serviceProvider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("DatabaseInitializer");

        logger.LogInformation("Applying pending EF Core database migrations...");
        await dbContext.Database.MigrateAsync(cancellationToken);

        if (!runSeed)
        {
            logger.LogInformation("Database seeding skipped for current environment.");
            return;
        }

        var configuration = scope.ServiceProvider.GetRequiredService<IConfiguration>();
        var passwordHasher = scope.ServiceProvider.GetRequiredService<IPasswordHasherService>();

        var existingUsernames = await dbContext.Users
            .AsNoTracking()
            .Select(x => x.Username)
            .ToListAsync(cancellationToken);

        var existingSet = existingUsernames.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var addedCount = 0;

        foreach (var (username, role, passwordConfigKey) in SeedUserDefinitions)
        {
            if (existingSet.Contains(username))
            {
                continue;
            }

            var password = configuration[passwordConfigKey];
            if (string.IsNullOrWhiteSpace(password))
            {
                logger.LogWarning(
                    "Skipping seed user '{Username}' because configuration key '{ConfigKey}' is not set.",
                    username,
                    passwordConfigKey);
                continue;
            }

            var user = new User(username, "placeholder", role);
            var hashedPassword = passwordHasher.HashPassword(user, password);
            user.UpdatePasswordHash(hashedPassword);

            await dbContext.Users.AddAsync(user, cancellationToken);
            addedCount++;
        }

        if (addedCount > 0)
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            logger.LogInformation("Seeded {Count} initial user accounts.", addedCount);
        }
        else
        {
            logger.LogInformation("All configured seed user accounts already exist.");
        }
    }
}

