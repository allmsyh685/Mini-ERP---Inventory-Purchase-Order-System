using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using MiniErp.Application.Features.GoodsReceipts;
using MiniErp.Application.Features.Materials;
using MiniErp.Application.Features.PurchaseOrders;
using MiniErp.Application.Features.Vendors;
using MiniErp.Application.Features.Warehouses;
using MiniErp.IntegrationTests.Infrastructure;
using Npgsql;
using Xunit.Abstractions;

namespace MiniErp.IntegrationTests;

public sealed class QueryEfficiencyIntegrationTests : IClassFixture<QueryCountingWebApplicationFactory>
{
    private readonly QueryCountingWebApplicationFactory _factory;
    private readonly ITestOutputHelper _output;

    public QueryEfficiencyIntegrationTests(
        QueryCountingWebApplicationFactory factory,
        ITestOutputHelper output)
    {
        _factory = factory;
        _output = output;
    }

    [Fact]
    public async Task ListAndReportEndpoints_MaintainConstantSqlQueryCount_WithoutNPlusOne()
    {
        // CP-4.5: Verify SQL query counts remain constant (<= 2) when row count scales from 5 to 25
        var admin = await _factory.CreateAuthenticatedClientAsync("admin", PostgresWebApplicationFactory.TestAdminPassword);
        var purchaser = await _factory.CreateAuthenticatedClientAsync("purchaser", PostgresWebApplicationFactory.TestPurchaserPassword);
        var approver = await _factory.CreateAuthenticatedClientAsync("approver", PostgresWebApplicationFactory.TestApproverPassword);
        var warehouse = await _factory.CreateAuthenticatedClientAsync("warehouse", PostgresWebApplicationFactory.TestWarehousePassword);

        var vendor = (await (await admin.PostAsJsonAsync("/api/v1/vendors", new CreateVendorRequest("VND-NP1", "No N+1 Vendor", null, null, null))).Content.ReadFromJsonAsync<VendorDto>())!;
        var wh = (await (await admin.PostAsJsonAsync("/api/v1/warehouses", new CreateWarehouseRequest("WH-NP1", "No N+1 WH"))).Content.ReadFromJsonAsync<WarehouseDto>())!;

        async Task SeedBatchAsync(int startIndex, int count)
        {
            for (var i = startIndex; i < startIndex + count; i++)
            {
                var mat = (await (await admin.PostAsJsonAsync(
                    "/api/v1/materials",
                    new CreateMaterialRequest($"MAT-NP1-{i:D3}", $"Material {i}", "EA", 100m)))
                    .Content.ReadFromJsonAsync<MaterialDto>())!;

                var po = (await (await purchaser.PostAsJsonAsync(
                    "/api/v1/purchase-orders",
                    new CreatePurchaseOrderRequest(
                        vendor.Id,
                        new DateOnly(2026, 12, 17),
                        $"PO {i}",
                        [new PurchaseOrderItemRequest(mat.Id, 10m, 100m, wh.Id)])))
                    .Content.ReadFromJsonAsync<PurchaseOrderDetailDto>())!;

                (await purchaser.PostAsync($"/api/v1/purchase-orders/{po.Id}/submit", null)).EnsureSuccessStatusCode();
                (await approver.PostAsync($"/api/v1/purchase-orders/{po.Id}/approve", null)).EnsureSuccessStatusCode();

                // Partial GR of 4 -> creates GR, StockBalance, StockMovement, and keeps PO in PartiallyReceived (open)
                (await warehouse.PostAsJsonAsync(
                    "/api/v1/goods-receipts",
                    new PostGoodsReceiptRequest(
                        po.Id,
                        new DateOnly(2026, 12, 17),
                        $"DN-{i:D3}",
                        [new PostGoodsReceiptItemRequest(po.Items.Single().Id, 4m)])))
                    .EnsureSuccessStatusCode();
            }
        }

        async Task<int> MeasureQueryCountAsync(HttpClient client, string url)
        {
            _factory.SqlCounter.StartTracking();
            var response = await client.GetAsync(url);
            var commands = _factory.SqlCounter.StopTracking();
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            return commands.Count;
        }

        string[] endpoints =
        [
            "/api/v1/purchase-orders?page=1&pageSize=50",
            "/api/v1/goods-receipts?page=1&pageSize=50",
            "/api/v1/stock/balances?page=1&pageSize=50",
            "/api/v1/stock/movements?page=1&pageSize=50",
            "/api/v1/reports/open-purchase-orders?page=1&pageSize=50",
            "/api/v1/audit-logs?page=1&pageSize=50"
        ];

        // Phase A: 5 rows
        await SeedBatchAsync(1, 5);
        var countsAt5 = new Dictionary<string, int>();
        foreach (var endpoint in endpoints)
        {
            countsAt5[endpoint] = await MeasureQueryCountAsync(admin, endpoint);
            countsAt5[endpoint].Should().BeLessThanOrEqualTo(2, $"endpoint '{endpoint}' must not perform N+1 queries");
        }

        // Phase B: 20 more rows (25 total = 5x increase)
        await SeedBatchAsync(6, 20);
        foreach (var endpoint in endpoints)
        {
            var countAt25 = await MeasureQueryCountAsync(admin, endpoint);
            countAt25.Should().Be(countsAt5[endpoint], $"SQL query count for '{endpoint}' must not grow with row count");
            countAt25.Should().BeLessThanOrEqualTo(2);
        }
    }

    [Fact]
    public async Task ExplainStockMovementsQuery_With10000Rows_UsesCompositeIndexInsteadOfSeqScan_AndJsonbAuditQueryWorks()
    {
        // CP-4.6: Bulk seed 10,000 stock_movements rows and verify EXPLAIN uses composite index (not Seq Scan)
        var admin = await _factory.CreateAuthenticatedClientAsync("admin", PostgresWebApplicationFactory.TestAdminPassword);

        var materials = new List<Guid>();
        for (var i = 1; i <= 10; i++)
        {
            var mat = (await (await admin.PostAsJsonAsync(
                "/api/v1/materials",
                new CreateMaterialRequest($"MAT-EX-{i:D2}", $"Explain Material {i}", "EA", 100m)))
                .Content.ReadFromJsonAsync<MaterialDto>())!;
            materials.Add(mat.Id);
        }

        var warehouses = new List<Guid>();
        for (var i = 1; i <= 2; i++)
        {
            var wh = (await (await admin.PostAsJsonAsync(
                "/api/v1/warehouses",
                new CreateWarehouseRequest($"WH-EX-{i:D2}", $"Explain Warehouse {i}")))
                .Content.ReadFromJsonAsync<WarehouseDto>())!;
            warehouses.Add(wh.Id);
        }

        await using var conn = new NpgsqlConnection(_factory.ConnectionString);
        await conn.OpenAsync();

        var materialArray = materials.ToArray();
        var warehouseArray = warehouses.ToArray();
        var posterId = Guid.NewGuid();

        // Bulk insert 10,000 synthetic movements across 10 materials x 2 warehouses x 60 days
        await using (var seedCmd = new NpgsqlCommand("""
            INSERT INTO stock_movements (
                id, material_id, warehouse_id, movement_type, quantity,
                reference_type, reference_id, posted_at, posted_by,
                created_at, created_by, updated_at, updated_by
            )
            SELECT
                md5(gs::text || clock_timestamp()::text || random()::text)::uuid,
                (@materials)[((gs - 1) % array_length(@materials, 1)) + 1],
                (@warehouses)[(((gs - 1) / array_length(@materials, 1)) % array_length(@warehouses, 1)) + 1],
                CASE WHEN gs % 3 = 0 THEN 261 ELSE 101 END,
                CASE WHEN gs % 3 = 0 THEN -2.0000 ELSE 5.0000 END,
                CASE WHEN gs % 3 = 0 THEN 'GoodsIssue' ELSE 'GoodsReceipt' END,
                md5('ref-' || gs::text)::uuid,
                NOW() - ((gs % 86400) * INTERVAL '1 minute'),
                @posterId,
                NOW(), 'seed', NOW(), 'seed'
            FROM generate_series(1, 10000) AS gs;
            ANALYZE stock_movements;
            """, conn))
        {
            seedCmd.Parameters.AddWithValue("materials", materialArray);
            seedCmd.Parameters.AddWithValue("warehouses", warehouseArray);
            seedCmd.Parameters.AddWithValue("posterId", posterId);
            await seedCmd.ExecuteNonQueryAsync();
        }

        var targetMaterial = materialArray[0];
        var targetWarehouse = warehouseArray[0];
        var fromDate = DateTimeOffset.UtcNow.AddDays(-7);
        var toDate = DateTimeOffset.UtcNow;

        string explainJson;
        await using (var explainCmd = new NpgsqlCommand("""
            EXPLAIN (ANALYZE, BUFFERS, FORMAT JSON)
            SELECT id, material_id, warehouse_id, movement_type, quantity,
                   reference_type, reference_id, posted_at, posted_by
            FROM stock_movements
            WHERE material_id = @materialId
              AND warehouse_id = @warehouseId
              AND posted_at >= @fromDate
              AND posted_at <= @toDate
            ORDER BY posted_at DESC
            LIMIT 20 OFFSET 0;
            """, conn))
        {
            explainCmd.Parameters.AddWithValue("materialId", targetMaterial);
            explainCmd.Parameters.AddWithValue("warehouseId", targetWarehouse);
            explainCmd.Parameters.AddWithValue("fromDate", fromDate);
            explainCmd.Parameters.AddWithValue("toDate", toDate);
            explainJson = (string)(await explainCmd.ExecuteScalarAsync())!;
        }

        explainJson.Should().Contain("ix_stock_movements_material_id_warehouse_id_posted_at");
        explainJson.Should().NotContain("\"Node Type\": \"Seq Scan\"");

        var explainLines = new List<string>();
        await using (var textExplainCmd = new NpgsqlCommand("""
            EXPLAIN (ANALYZE, BUFFERS)
            SELECT id, material_id, warehouse_id, movement_type, quantity,
                   reference_type, reference_id, posted_at, posted_by
            FROM stock_movements
            WHERE material_id = @materialId
              AND warehouse_id = @warehouseId
              AND posted_at >= @fromDate
              AND posted_at <= @toDate
            ORDER BY posted_at DESC
            LIMIT 20 OFFSET 0;
            """, conn))
        {
            textExplainCmd.Parameters.AddWithValue("materialId", targetMaterial);
            textExplainCmd.Parameters.AddWithValue("warehouseId", targetWarehouse);
            textExplainCmd.Parameters.AddWithValue("fromDate", fromDate);
            textExplainCmd.Parameters.AddWithValue("toDate", toDate);
            await using var reader = await textExplainCmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                explainLines.Add(reader.GetString(0));
            }
        }

        _output.WriteLine("=== EXPLAIN (ANALYZE, BUFFERS) ON 10,000 STOCK_MOVEMENTS ===");
        foreach (var line in explainLines)
        {
            _output.WriteLine(line);
        }

        // Verify jsonb query example on audit_logs works cleanly in PostgreSQL 16
        await using var jsonbCmd = new NpgsqlCommand("""
            SELECT COUNT(*)
            FROM audit_logs
            WHERE entity_name = 'Material'
              AND action = 'Created'
              AND new_values ->> 'code' LIKE 'MAT-EX-%';
            """, conn);
        var jsonbMatchCount = (long)(await jsonbCmd.ExecuteScalarAsync())!;
        jsonbMatchCount.Should().Be(10);
    }
}

