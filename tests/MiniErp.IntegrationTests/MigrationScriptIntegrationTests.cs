using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using MiniErp.Infrastructure.Persistence;
using MiniErp.IntegrationTests.Infrastructure;
using Npgsql;

namespace MiniErp.IntegrationTests;

public sealed class MigrationScriptIntegrationTests : IClassFixture<PostgresWebApplicationFactory>
{
    private readonly PostgresWebApplicationFactory _factory;

    public MigrationScriptIntegrationTests(PostgresWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task GeneratedIdempotentMigrationScript_AppliesCleanlyToEmptyDatabase()
    {
        // Trigger app startup so container & services are initialized
        _ = _factory.CreateClient();

        string sqlScript;
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var migrator = dbContext.GetService<IMigrator>();
            sqlScript = migrator.GenerateScript(options: MigrationsSqlGenerationOptions.Idempotent);
        }

        sqlScript.Should().NotBeNullOrWhiteSpace();

        var freshDbName = $"minierp_clean_{Guid.NewGuid():N}";
        var adminConnBuilder = new NpgsqlConnectionStringBuilder(_factory.ConnectionString);

        await using (var adminConn = new NpgsqlConnection(adminConnBuilder.ConnectionString))
        {
            await adminConn.OpenAsync();
            await using var createDbCmd = new NpgsqlCommand($"CREATE DATABASE \"{freshDbName}\";", adminConn);
            await createDbCmd.ExecuteNonQueryAsync();
        }

        var freshConnBuilder = new NpgsqlConnectionStringBuilder(_factory.ConnectionString)
        {
            Database = freshDbName
        };

        await using var freshConn = new NpgsqlConnection(freshConnBuilder.ConnectionString);
        await freshConn.OpenAsync();

        // Execute migration script twice to prove clean apply + idempotency
        await using (var applyCmd1 = new NpgsqlCommand(sqlScript, freshConn))
        {
            await applyCmd1.ExecuteNonQueryAsync();
        }

        await using (var applyCmd2 = new NpgsqlCommand(sqlScript, freshConn))
        {
            await applyCmd2.ExecuteNonQueryAsync();
        }

        var tables = new List<string>();
        await using (var listTablesCmd = new NpgsqlCommand(
            "SELECT table_name FROM information_schema.tables WHERE table_schema = 'public';",
            freshConn))
        await using (var reader = await listTablesCmd.ExecuteReaderAsync())
        {
            while (await reader.ReadAsync())
            {
                tables.Add(reader.GetString(0));
            }
        }

        tables.Should().Contain([
            "users",
            "vendors",
            "materials",
            "warehouses",
            "purchase_orders",
            "purchase_order_items",
            "goods_receipts",
            "goods_receipt_items",
            "stock_balances",
            "stock_movements",
            "audit_logs"
        ]);
    }
}

