using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MiniErp.Application.Features.GoodsReceipts;
using MiniErp.Application.Features.Materials;
using MiniErp.Application.Features.PurchaseOrders;
using MiniErp.Application.Features.Stock;
using MiniErp.Application.Features.Vendors;
using MiniErp.Application.Features.Warehouses;
using MiniErp.Domain.Enums;
using MiniErp.Infrastructure.Persistence;
using MiniErp.IntegrationTests.Infrastructure;
using Npgsql;

namespace MiniErp.IntegrationTests;

public sealed class StockConcurrencyAndInvariantIntegrationTests : IClassFixture<PostgresWebApplicationFactory>
{
    private readonly PostgresWebApplicationFactory _factory;

    public StockConcurrencyAndInvariantIntegrationTests(PostgresWebApplicationFactory factory)
    {
        _factory = factory;
    }

    private async Task<(MaterialDto Material, WarehouseDto Warehouse)> SeedStockViaGoodsReceiptAsync(
        string suffix,
        decimal initialStock)
    {
        var admin = await _factory.CreateAuthenticatedClientAsync("admin", PostgresWebApplicationFactory.TestAdminPassword);
        var purchaser = await _factory.CreateAuthenticatedClientAsync("purchaser", PostgresWebApplicationFactory.TestPurchaserPassword);
        var approver = await _factory.CreateAuthenticatedClientAsync("approver", PostgresWebApplicationFactory.TestApproverPassword);
        var warehouseClient = await _factory.CreateAuthenticatedClientAsync("warehouse", PostgresWebApplicationFactory.TestWarehousePassword);

        var vendor = (await (await admin.PostAsJsonAsync(
            "/api/v1/vendors",
            new CreateVendorRequest($"VND-{suffix}", $"Vendor {suffix}", null, null, null)))
            .Content.ReadFromJsonAsync<VendorDto>())!;

        var material = (await (await admin.PostAsJsonAsync(
            "/api/v1/materials",
            new CreateMaterialRequest($"MAT-{suffix}", $"Material {suffix}", "EA", 500m)))
            .Content.ReadFromJsonAsync<MaterialDto>())!;

        var warehouse = (await (await admin.PostAsJsonAsync(
            "/api/v1/warehouses",
            new CreateWarehouseRequest($"WH-{suffix}", $"Warehouse {suffix}")))
            .Content.ReadFromJsonAsync<WarehouseDto>())!;

        var po = (await (await purchaser.PostAsJsonAsync(
            "/api/v1/purchase-orders",
            new CreatePurchaseOrderRequest(
                vendor.Id,
                new DateOnly(2026, 12, 17),
                $"Stock seed {suffix}",
                [new PurchaseOrderItemRequest(material.Id, initialStock, 500m, warehouse.Id)])))
            .Content.ReadFromJsonAsync<PurchaseOrderDetailDto>())!;

        (await purchaser.PostAsync($"/api/v1/purchase-orders/{po.Id}/submit", null)).EnsureSuccessStatusCode();
        (await approver.PostAsync($"/api/v1/purchase-orders/{po.Id}/approve", null)).EnsureSuccessStatusCode();

        var grResp = await warehouseClient.PostAsJsonAsync(
            "/api/v1/goods-receipts",
            new PostGoodsReceiptRequest(
                po.Id,
                new DateOnly(2026, 12, 17),
                $"DN-{suffix}",
                [new PostGoodsReceiptItemRequest(po.Items.Single().Id, initialStock)]));
        grResp.EnsureSuccessStatusCode();

        return (material, warehouse);
    }

    [Fact]
    public async Task GoodsIssue_ExceedingStock_Returns409_AndValidIssueReducesStockWithMovement261()
    {
        var warehouseClient = await _factory.CreateAuthenticatedClientAsync("warehouse", PostgresWebApplicationFactory.TestWarehousePassword);
        var (material, warehouse) = await SeedStockViaGoodsReceiptAsync("CP36", initialStock: 10m);

        // CP-3.6: Exceeding stock -> 409, stock unchanged
        var excessResp = await warehouseClient.PostAsJsonAsync(
            "/api/v1/stock/goods-issue",
            new GoodsIssueRequest(material.Id, warehouse.Id, 15m, "Excess issue"));
        excessResp.StatusCode.Should().Be(HttpStatusCode.Conflict);
        excessResp.Content.Headers.ContentType?.MediaType.Should().Be("application/problem+json");

        // Valid issue of 4 -> 200, remaining balance = 6
        var validResp = await warehouseClient.PostAsJsonAsync(
            "/api/v1/stock/goods-issue",
            new GoodsIssueRequest(material.Id, warehouse.Id, 4m, "Production consumption"));
        validResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var issueDto = (await validResp.Content.ReadFromJsonAsync<GoodsIssueResponse>())!;
        issueDto.IssuedQuantity.Should().Be(4m);
        issueDto.RemainingBalance.Should().Be(6m);

        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var balance = await db.StockBalances.AsNoTracking()
            .SingleAsync(b => b.MaterialId == material.Id && b.WarehouseId == warehouse.Id);
        balance.Quantity.Should().Be(6m);

        var issueMovements = await db.StockMovements.AsNoTracking()
            .Where(m => m.MaterialId == material.Id && m.WarehouseId == warehouse.Id && m.MovementType == MovementType.GoodsIssue)
            .ToListAsync();
        issueMovements.Should().ContainSingle();
        issueMovements.Single().Quantity.Should().Be(-4m);
    }

    [Fact]
    public async Task Parallel20GoodsIssues_ExceedingAvailableStock_MaintainsNonNegativeBalanceAndLedgerInvariant()
    {
        // CP-3.7 & CP-3.8: Initial stock = 50, 20 parallel issues of 5 each (total requested = 100 > 50)
        const decimal initialStock = 50m;
        const decimal issueQty = 5m;
        const int parallelRequests = 20;

        var (material, warehouse) = await SeedStockViaGoodsReceiptAsync("CP37", initialStock);
        var warehouseClients = await Task.WhenAll(
            Enumerable.Range(0, parallelRequests)
                .Select(_ => _factory.CreateAuthenticatedClientAsync("warehouse", PostgresWebApplicationFactory.TestWarehousePassword)));

        var startGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var tasks = warehouseClients.Select((client, index) => Task.Run(async () =>
        {
            await startGate.Task;
            return await client.PostAsJsonAsync(
                "/api/v1/stock/goods-issue",
                new GoodsIssueRequest(material.Id, warehouse.Id, issueQty, $"Parallel issue #{index}"));
        })).ToArray();

        startGate.SetResult();
        var responses = await Task.WhenAll(tasks);

        // Every request must cleanly succeed (200) or fail with conflict (409) — zero 500s
        responses.Should().OnlyContain(r => r.StatusCode == HttpStatusCode.OK || r.StatusCode == HttpStatusCode.Conflict);

        var succeededCount = responses.Count(r => r.StatusCode == HttpStatusCode.OK);
        var conflictCount = responses.Count(r => r.StatusCode == HttpStatusCode.Conflict);

        succeededCount.Should().BeGreaterThanOrEqualTo(1);
        succeededCount.Should().BeLessThanOrEqualTo(10, "at most 10 issues of 5 can fit within initial stock of 50");
        conflictCount.Should().Be(parallelRequests - succeededCount);

        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var balance = await db.StockBalances.AsNoTracking()
            .SingleAsync(b => b.MaterialId == material.Id && b.WarehouseId == warehouse.Id);

        var expectedFinalStock = initialStock - (succeededCount * issueQty);
        balance.Quantity.Should().BeGreaterThanOrEqualTo(0m);
        balance.Quantity.Should().Be(expectedFinalStock);

        // CP-3.8: Global ledger invariant SUM(stock_movements.quantity) == stock_balances.quantity for EVERY (material, warehouse)
        var allBalances = await db.StockBalances.AsNoTracking().ToListAsync();
        allBalances.Should().NotBeEmpty();

        var movementSums = await db.StockMovements.AsNoTracking()
            .GroupBy(m => new { m.MaterialId, m.WarehouseId })
            .Select(g => new { g.Key.MaterialId, g.Key.WarehouseId, TotalQty = g.Sum(x => x.Quantity) })
            .ToListAsync();

        movementSums.Should().HaveCount(allBalances.Count);

        foreach (var bal in allBalances)
        {
            bal.Quantity.Should().BeGreaterThanOrEqualTo(0m);
            var sumRow = movementSums.Single(s => s.MaterialId == bal.MaterialId && s.WarehouseId == bal.WarehouseId);
            sumRow.TotalQty.Should().Be(
                bal.Quantity,
                "SUM(stock_movements.quantity) must equal stock_balances.quantity for every material+warehouse pair");
        }
    }

    [Fact]
    public async Task StockBalance_DatabaseCheckConstraint_RejectsNegativeQuantityAtPostgresLevel()
    {
        var (material, warehouse) = await SeedStockViaGoodsReceiptAsync("CHK", initialStock: 5m);

        await using var connection = new NpgsqlConnection(_factory.ConnectionString);
        await connection.OpenAsync();

        await using var cmd = new NpgsqlCommand(
            "UPDATE stock_balances SET quantity = -1 WHERE material_id = @m AND warehouse_id = @w;",
            connection);
        cmd.Parameters.AddWithValue("m", material.Id);
        cmd.Parameters.AddWithValue("w", warehouse.Id);

        var act = () => cmd.ExecuteNonQueryAsync();
        var ex = await act.Should().ThrowAsync<PostgresException>();
        ex.Which.SqlState.Should().Be(PostgresErrorCodes.CheckViolation);
        ex.Which.ConstraintName.Should().Be("ck_stock_balances_quantity_non_negative");
    }
}
