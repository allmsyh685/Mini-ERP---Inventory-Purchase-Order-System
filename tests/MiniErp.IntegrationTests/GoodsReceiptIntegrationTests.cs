using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MiniErp.Application.Common.Models;
using MiniErp.Application.Features.GoodsReceipts;
using MiniErp.Application.Features.Materials;
using MiniErp.Application.Features.PurchaseOrders;
using MiniErp.Application.Features.Vendors;
using MiniErp.Application.Features.Warehouses;
using MiniErp.Domain.Enums;
using MiniErp.Infrastructure.Persistence;
using MiniErp.IntegrationTests.Infrastructure;

namespace MiniErp.IntegrationTests;

public sealed class GoodsReceiptIntegrationTests : IClassFixture<PostgresWebApplicationFactory>
{
    private readonly PostgresWebApplicationFactory _factory;

    public GoodsReceiptIntegrationTests(PostgresWebApplicationFactory factory)
    {
        _factory = factory;
    }

    private async Task<(VendorDto Vendor, MaterialDto Mat1, MaterialDto Mat2, WarehouseDto Warehouse, PurchaseOrderDetailDto Po)>
        CreateApprovedTwoLinePoAsync(string suffix, decimal qty1 = 10m, decimal qty2 = 20m)
    {
        var admin = await _factory.CreateAuthenticatedClientAsync("admin", PostgresWebApplicationFactory.TestAdminPassword);
        var purchaser = await _factory.CreateAuthenticatedClientAsync("purchaser", PostgresWebApplicationFactory.TestPurchaserPassword);
        var approver = await _factory.CreateAuthenticatedClientAsync("approver", PostgresWebApplicationFactory.TestApproverPassword);

        var vendor = (await (await admin.PostAsJsonAsync(
            "/api/v1/vendors",
            new CreateVendorRequest($"VND-{suffix}", $"Vendor {suffix}", null, null, null)))
            .Content.ReadFromJsonAsync<VendorDto>())!;

        var mat1 = (await (await admin.PostAsJsonAsync(
            "/api/v1/materials",
            new CreateMaterialRequest($"MAT1-{suffix}", $"Material 1 {suffix}", "EA", 1000m)))
            .Content.ReadFromJsonAsync<MaterialDto>())!;

        var mat2 = (await (await admin.PostAsJsonAsync(
            "/api/v1/materials",
            new CreateMaterialRequest($"MAT2-{suffix}", $"Material 2 {suffix}", "KG", 2000m)))
            .Content.ReadFromJsonAsync<MaterialDto>())!;

        var warehouse = (await (await admin.PostAsJsonAsync(
            "/api/v1/warehouses",
            new CreateWarehouseRequest($"WH-{suffix}", $"Warehouse {suffix}")))
            .Content.ReadFromJsonAsync<WarehouseDto>())!;

        var createdPo = (await (await purchaser.PostAsJsonAsync(
            "/api/v1/purchase-orders",
            new CreatePurchaseOrderRequest(
                vendor.Id,
                new DateOnly(2026, 12, 17),
                $"PO {suffix}",
                [
                    new PurchaseOrderItemRequest(mat1.Id, qty1, 1000m, warehouse.Id),
                    new PurchaseOrderItemRequest(mat2.Id, qty2, 2000m, warehouse.Id)
                ])))
            .Content.ReadFromJsonAsync<PurchaseOrderDetailDto>())!;

        (await purchaser.PostAsync($"/api/v1/purchase-orders/{createdPo.Id}/submit", null)).EnsureSuccessStatusCode();
        var approveResp = await approver.PostAsync($"/api/v1/purchase-orders/{createdPo.Id}/approve", null);
        approveResp.EnsureSuccessStatusCode();
        var approvedPo = (await approveResp.Content.ReadFromJsonAsync<PurchaseOrderDetailDto>())!;

        return (vendor, mat1, mat2, warehouse, approvedPo);
    }

    [Fact]
    public async Task PartialAndFinalGoodsReceipts_UpdatePoStatusStockBalancesAndMovements101_AndBlockPoCancel()
    {
        var warehouseClient = await _factory.CreateAuthenticatedClientAsync("warehouse", PostgresWebApplicationFactory.TestWarehousePassword);
        var purchaserClient = await _factory.CreateAuthenticatedClientAsync("purchaser", PostgresWebApplicationFactory.TestPurchaserPassword);

        var (_, mat1, mat2, wh, po) = await CreateApprovedTwoLinePoAsync("CP31", qty1: 10m, qty2: 20m);
        var line1 = po.Items.Single(i => i.LineNo == 1);
        var line2 = po.Items.Single(i => i.LineNo == 2);

        // Role check: Purchaser cannot post GR -> 403
        var forbiddenGr = await purchaserClient.PostAsJsonAsync(
            "/api/v1/goods-receipts",
            new PostGoodsReceiptRequest(po.Id, null, "DN-FORB", [new PostGoodsReceiptItemRequest(line1.Id, 1m)]));
        forbiddenGr.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // CP-3.1: Partial GR (4 of 10 on line 1, 8 of 20 on line 2)
        var gr1Resp = await warehouseClient.PostAsJsonAsync(
            "/api/v1/goods-receipts",
            new PostGoodsReceiptRequest(
                po.Id,
                new DateOnly(2026, 12, 17),
                "DN-PARTIAL-01",
                [
                    new PostGoodsReceiptItemRequest(line1.Id, 4m),
                    new PostGoodsReceiptItemRequest(line2.Id, 8m)
                ]));

        gr1Resp.StatusCode.Should().Be(HttpStatusCode.Created);
        var gr1 = (await gr1Resp.Content.ReadFromJsonAsync<GoodsReceiptDetailDto>())!;
        gr1.GrNumber.Should().MatchRegex(@"^GR-\d{4}-\d{6}$");
        gr1.PoStatus.Should().Be("PartiallyReceived");
        gr1.Items.Should().HaveCount(2);

        // Verify GET list & detail
        var getList = await warehouseClient.GetAsync($"/api/v1/goods-receipts?poId={po.Id}");
        getList.StatusCode.Should().Be(HttpStatusCode.OK);
        var pagedGr = (await getList.Content.ReadFromJsonAsync<PagedResponse<GoodsReceiptSummaryDto>>())!;
        pagedGr.Items.Should().ContainSingle(x => x.Id == gr1.Id);

        // Verify BR-14: PO with GR cannot be cancelled -> 409
        var cancelAfterGr = await purchaserClient.PostAsync($"/api/v1/purchase-orders/{po.Id}/cancel", null);
        cancelAfterGr.StatusCode.Should().Be(HttpStatusCode.Conflict);

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var bal1 = await db.StockBalances.AsNoTracking().SingleAsync(b => b.MaterialId == mat1.Id && b.WarehouseId == wh.Id);
            var bal2 = await db.StockBalances.AsNoTracking().SingleAsync(b => b.MaterialId == mat2.Id && b.WarehouseId == wh.Id);
            bal1.Quantity.Should().Be(4m);
            bal2.Quantity.Should().Be(8m);

            var gr1Movements = await db.StockMovements.AsNoTracking()
                .Where(m => m.ReferenceId == gr1.Id)
                .ToListAsync();
            gr1Movements.Should().HaveCount(2);
            gr1Movements.Should().OnlyContain(m => m.MovementType == MovementType.GoodsReceipt && m.ReferenceType == "GoodsReceipt");
            gr1Movements.Single(m => m.MaterialId == mat1.Id).Quantity.Should().Be(4m);
            gr1Movements.Single(m => m.MaterialId == mat2.Id).Quantity.Should().Be(8m);
        }

        // CP-3.2: Second GR completes remaining qty (6 on line 1, 12 on line 2)
        var gr2Resp = await warehouseClient.PostAsJsonAsync(
            "/api/v1/goods-receipts",
            new PostGoodsReceiptRequest(
                po.Id,
                new DateOnly(2026, 12, 18),
                "DN-FINAL-02",
                [
                    new PostGoodsReceiptItemRequest(line1.Id, 6m),
                    new PostGoodsReceiptItemRequest(line2.Id, 12m)
                ]));

        gr2Resp.StatusCode.Should().Be(HttpStatusCode.Created);
        var gr2 = (await gr2Resp.Content.ReadFromJsonAsync<GoodsReceiptDetailDto>())!;
        gr2.PoStatus.Should().Be("Received");
        gr2.GrNumber.Should().NotBe(gr1.GrNumber);

        var poAfterResp = await warehouseClient.GetAsync($"/api/v1/purchase-orders/{po.Id}");
        var poAfter = (await poAfterResp.Content.ReadFromJsonAsync<PurchaseOrderDetailDto>())!;
        poAfter.Status.Should().Be("Received");
        poAfter.Items.Single(i => i.LineNo == 1).ReceivedQty.Should().Be(10m);
        poAfter.Items.Single(i => i.LineNo == 2).ReceivedQty.Should().Be(20m);

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            (await db.StockBalances.AsNoTracking().SingleAsync(b => b.MaterialId == mat1.Id && b.WarehouseId == wh.Id)).Quantity.Should().Be(10m);
            (await db.StockBalances.AsNoTracking().SingleAsync(b => b.MaterialId == mat2.Id && b.WarehouseId == wh.Id)).Quantity.Should().Be(20m);
        }
    }

    [Fact]
    public async Task GoodsReceipt_ExceedingRemainingQty_Returns409_AndLeavesDbUnchanged()
    {
        var warehouseClient = await _factory.CreateAuthenticatedClientAsync("warehouse", PostgresWebApplicationFactory.TestWarehousePassword);
        var (_, mat1, _, wh, po) = await CreateApprovedTwoLinePoAsync("CP33", qty1: 10m, qty2: 5m);
        var line1 = po.Items.Single(i => i.LineNo == 1);

        var overResp = await warehouseClient.PostAsJsonAsync(
            "/api/v1/goods-receipts",
            new PostGoodsReceiptRequest(po.Id, null, "DN-OVER", [new PostGoodsReceiptItemRequest(line1.Id, 11m)]));

        overResp.StatusCode.Should().Be(HttpStatusCode.Conflict);
        overResp.Content.Headers.ContentType?.MediaType.Should().Be("application/problem+json");

        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        (await db.GoodsReceipts.CountAsync(g => g.PurchaseOrderId == po.Id)).Should().Be(0);
        (await db.StockBalances.AnyAsync(b => b.MaterialId == mat1.Id && b.WarehouseId == wh.Id)).Should().BeFalse();
        (await db.StockMovements.AnyAsync(m => m.MaterialId == mat1.Id && m.WarehouseId == wh.Id)).Should().BeFalse();
        var poInDb = await db.PurchaseOrders.Include(p => p.Items).SingleAsync(p => p.Id == po.Id);
        poInDb.Status.Should().Be(PurchaseOrderStatus.Approved);
        poInDb.Items.Should().OnlyContain(i => i.ReceivedQty == 0m);
    }

    [Fact]
    public async Task GoodsReceipt_ForDraftSubmittedOrRejectedPo_Returns409()
    {
        var admin = await _factory.CreateAuthenticatedClientAsync("admin", PostgresWebApplicationFactory.TestAdminPassword);
        var purchaser = await _factory.CreateAuthenticatedClientAsync("purchaser", PostgresWebApplicationFactory.TestPurchaserPassword);
        var approver = await _factory.CreateAuthenticatedClientAsync("approver", PostgresWebApplicationFactory.TestApproverPassword);
        var warehouseClient = await _factory.CreateAuthenticatedClientAsync("warehouse", PostgresWebApplicationFactory.TestWarehousePassword);

        var vendor = (await (await admin.PostAsJsonAsync("/api/v1/vendors", new CreateVendorRequest("VND-CP34", "Vendor CP34", null, null, null))).Content.ReadFromJsonAsync<VendorDto>())!;
        var mat = (await (await admin.PostAsJsonAsync("/api/v1/materials", new CreateMaterialRequest("MAT-CP34", "Material CP34", "EA", 100m))).Content.ReadFromJsonAsync<MaterialDto>())!;
        var wh = (await (await admin.PostAsJsonAsync("/api/v1/warehouses", new CreateWarehouseRequest("WH-CP34", "Warehouse CP34"))).Content.ReadFromJsonAsync<WarehouseDto>())!;

        var po = (await (await purchaser.PostAsJsonAsync(
            "/api/v1/purchase-orders",
            new CreatePurchaseOrderRequest(vendor.Id, new DateOnly(2026, 12, 17), null, [new PurchaseOrderItemRequest(mat.Id, 5m, 100m, wh.Id)])))
            .Content.ReadFromJsonAsync<PurchaseOrderDetailDto>())!;
        var itemId = po.Items.Single().Id;

        // Draft -> 409
        var draftGr = await warehouseClient.PostAsJsonAsync("/api/v1/goods-receipts", new PostGoodsReceiptRequest(po.Id, null, null, [new PostGoodsReceiptItemRequest(itemId, 1m)]));
        draftGr.StatusCode.Should().Be(HttpStatusCode.Conflict);

        // Submitted -> 409
        (await purchaser.PostAsync($"/api/v1/purchase-orders/{po.Id}/submit", null)).EnsureSuccessStatusCode();
        var submittedGr = await warehouseClient.PostAsJsonAsync("/api/v1/goods-receipts", new PostGoodsReceiptRequest(po.Id, null, null, [new PostGoodsReceiptItemRequest(itemId, 1m)]));
        submittedGr.StatusCode.Should().Be(HttpStatusCode.Conflict);

        // Rejected -> 409
        (await approver.PostAsJsonAsync($"/api/v1/purchase-orders/{po.Id}/reject", new RejectPurchaseOrderRequest("Rejected for test"))).EnsureSuccessStatusCode();
        var rejectedGr = await warehouseClient.PostAsJsonAsync("/api/v1/goods-receipts", new PostGoodsReceiptRequest(po.Id, null, null, [new PostGoodsReceiptItemRequest(itemId, 1m)]));
        rejectedGr.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task GoodsReceipt_AtomicRollback_WhenSecondItemFails_RollsBackEverything()
    {
        // CP-3.5: Item 1 is completely valid (5 of 10), Item 2 fails (99 of 5) -> ZERO DB side effects
        var warehouseClient = await _factory.CreateAuthenticatedClientAsync("warehouse", PostgresWebApplicationFactory.TestWarehousePassword);
        var (_, mat1, mat2, wh, po) = await CreateApprovedTwoLinePoAsync("CP35", qty1: 10m, qty2: 5m);
        var line1 = po.Items.Single(i => i.LineNo == 1);
        var line2 = po.Items.Single(i => i.LineNo == 2);

        var resp = await warehouseClient.PostAsJsonAsync(
            "/api/v1/goods-receipts",
            new PostGoodsReceiptRequest(
                po.Id,
                new DateOnly(2026, 12, 17),
                "DN-ROLLBACK",
                [
                    new PostGoodsReceiptItemRequest(line1.Id, 5m),  // valid
                    new PostGoodsReceiptItemRequest(line2.Id, 99m)  // invalid -> forces rollback
                ]));

        resp.StatusCode.Should().Be(HttpStatusCode.Conflict);

        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        (await db.GoodsReceipts.CountAsync(g => g.PurchaseOrderId == po.Id)).Should().Be(0);
        (await db.GoodsReceiptItems.CountAsync(i => i.PurchaseOrderItemId == line1.Id || i.PurchaseOrderItemId == line2.Id)).Should().Be(0);
        (await db.StockBalances.AnyAsync(b => (b.MaterialId == mat1.Id || b.MaterialId == mat2.Id) && b.WarehouseId == wh.Id)).Should().BeFalse();
        (await db.StockMovements.AnyAsync(m => (m.MaterialId == mat1.Id || m.MaterialId == mat2.Id) && m.WarehouseId == wh.Id)).Should().BeFalse();

        var poInDb = await db.PurchaseOrders.Include(p => p.Items).AsNoTracking().SingleAsync(p => p.Id == po.Id);
        poInDb.Status.Should().Be(PurchaseOrderStatus.Approved);
        poInDb.Items.Single(i => i.Id == line1.Id).ReceivedQty.Should().Be(0m);
        poInDb.Items.Single(i => i.Id == line2.Id).ReceivedQty.Should().Be(0m);
    }
}

