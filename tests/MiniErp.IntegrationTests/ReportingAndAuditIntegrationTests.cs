using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using MiniErp.Application.Common.Models;
using MiniErp.Application.Features.AuditLogs;
using MiniErp.Application.Features.GoodsReceipts;
using MiniErp.Application.Features.Materials;
using MiniErp.Application.Features.PurchaseOrders;
using MiniErp.Application.Features.Reports;
using MiniErp.Application.Features.Stock;
using MiniErp.Application.Features.Vendors;
using MiniErp.Application.Features.Warehouses;
using MiniErp.IntegrationTests.Infrastructure;

namespace MiniErp.IntegrationTests;

public sealed class ReportingAndAuditIntegrationTests : IClassFixture<PostgresWebApplicationFactory>
{
    private readonly PostgresWebApplicationFactory _factory;

    public ReportingAndAuditIntegrationTests(PostgresWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task StockBalancesAndMovements_MatchManualCalculations_AndFilterAndSortDescending()
    {
        var admin = await _factory.CreateAuthenticatedClientAsync("admin", PostgresWebApplicationFactory.TestAdminPassword);
        var purchaser = await _factory.CreateAuthenticatedClientAsync("purchaser", PostgresWebApplicationFactory.TestPurchaserPassword);
        var approver = await _factory.CreateAuthenticatedClientAsync("approver", PostgresWebApplicationFactory.TestApproverPassword);
        var warehouse = await _factory.CreateAuthenticatedClientAsync("warehouse", PostgresWebApplicationFactory.TestWarehousePassword);

        var vendor = (await (await admin.PostAsJsonAsync("/api/v1/vendors", new CreateVendorRequest("VND-CP41", "Vendor CP41", null, null, null))).Content.ReadFromJsonAsync<VendorDto>())!;
        var mat1 = (await (await admin.PostAsJsonAsync("/api/v1/materials", new CreateMaterialRequest("MAT1-CP41", "Steel Sheet", "KG", 1000m))).Content.ReadFromJsonAsync<MaterialDto>())!;
        var mat2 = (await (await admin.PostAsJsonAsync("/api/v1/materials", new CreateMaterialRequest("MAT2-CP41", "Copper Wire", "M", 500m))).Content.ReadFromJsonAsync<MaterialDto>())!;
        var wh1 = (await (await admin.PostAsJsonAsync("/api/v1/warehouses", new CreateWarehouseRequest("WH1-CP41", "Warehouse A"))).Content.ReadFromJsonAsync<WarehouseDto>())!;
        var wh2 = (await (await admin.PostAsJsonAsync("/api/v1/warehouses", new CreateWarehouseRequest("WH2-CP41", "Warehouse B"))).Content.ReadFromJsonAsync<WarehouseDto>())!;

        var po = (await (await purchaser.PostAsJsonAsync(
            "/api/v1/purchase-orders",
            new CreatePurchaseOrderRequest(
                vendor.Id,
                new DateOnly(2026, 12, 17),
                "Stock report PO",
                [
                    new PurchaseOrderItemRequest(mat1.Id, 30m, 1000m, wh1.Id),
                    new PurchaseOrderItemRequest(mat2.Id, 15m, 500m, wh1.Id),
                    new PurchaseOrderItemRequest(mat1.Id, 40m, 1000m, wh2.Id)
                ]))).Content.ReadFromJsonAsync<PurchaseOrderDetailDto>())!;

        (await purchaser.PostAsync($"/api/v1/purchase-orders/{po.Id}/submit", null)).EnsureSuccessStatusCode();
        (await approver.PostAsync($"/api/v1/purchase-orders/{po.Id}/approve", null)).EnsureSuccessStatusCode();

        // Movement #1 (GR): M1@W1 +30, M2@W1 +15, M1@W2 +40
        (await warehouse.PostAsJsonAsync(
            "/api/v1/goods-receipts",
            new PostGoodsReceiptRequest(
                po.Id,
                new DateOnly(2026, 12, 17),
                "DN-CP41",
                po.Items.Select(i => new PostGoodsReceiptItemRequest(i.Id, i.OrderedQty)).ToList())))
            .EnsureSuccessStatusCode();

        await Task.Delay(30);
        var afterGrTimestamp = DateTimeOffset.UtcNow;
        await Task.Delay(30);

        // Movement #2 (GI): M1@W1 -12 -> 18
        (await warehouse.PostAsJsonAsync("/api/v1/stock/goods-issue", new GoodsIssueRequest(mat1.Id, wh1.Id, 12m, "Issue 1"))).EnsureSuccessStatusCode();
        await Task.Delay(30);

        // Movement #3 (GI): M2@W1 -5 -> 10
        (await warehouse.PostAsJsonAsync("/api/v1/stock/goods-issue", new GoodsIssueRequest(mat2.Id, wh1.Id, 5m, "Issue 2"))).EnsureSuccessStatusCode();
        await Task.Delay(30);

        // Movement #4 (GI): M1@W1 -3 -> 15
        (await warehouse.PostAsJsonAsync("/api/v1/stock/goods-issue", new GoodsIssueRequest(mat1.Id, wh1.Id, 3m, "Issue 3"))).EnsureSuccessStatusCode();
        var endTimestamp = DateTimeOffset.UtcNow.AddSeconds(1);

        // CP-4.1: Verify /stock/balances matches manual calculations (M1@W1=15, M2@W1=10, M1@W2=40)
        var balM1Resp = await purchaser.GetAsync($"/api/v1/stock/balances?materialId={mat1.Id}");
        balM1Resp.StatusCode.Should().Be(HttpStatusCode.OK);
        var balM1 = (await balM1Resp.Content.ReadFromJsonAsync<PagedResponse<StockBalanceDto>>())!;
        balM1.TotalCount.Should().Be(2);
        balM1.Items.Single(x => x.WarehouseId == wh1.Id).Quantity.Should().Be(15m);
        balM1.Items.Single(x => x.WarehouseId == wh2.Id).Quantity.Should().Be(40m);

        var balM2Resp = await warehouse.GetAsync($"/api/v1/stock/balances?materialId={mat2.Id}&warehouseId={wh1.Id}");
        var balM2 = (await balM2Resp.Content.ReadFromJsonAsync<PagedResponse<StockBalanceDto>>())!;
        balM2.Items.Should().ContainSingle();
        balM2.Items.Single().Quantity.Should().Be(10m);

        // CP-4.2: Verify /stock/movements filtered by material + date range and sorted posted_at DESC
        var allMat1Movements = (await (await warehouse.GetAsync(
            $"/api/v1/stock/movements?materialId={mat1.Id}&warehouseId={wh1.Id}"))
            .Content.ReadFromJsonAsync<PagedResponse<StockMovementDto>>())!;

        allMat1Movements.Items.Should().HaveCount(3);
        allMat1Movements.Items.Select(m => m.Quantity).Should().ContainInOrder(-3m, -12m, 30m);
        allMat1Movements.Items[0].PostedAt.Should().BeOnOrAfter(allMat1Movements.Items[1].PostedAt);
        allMat1Movements.Items[1].PostedAt.Should().BeOnOrAfter(allMat1Movements.Items[2].PostedAt);

        var fromEncoded = Uri.EscapeDataString(afterGrTimestamp.ToString("O"));
        var toEncoded = Uri.EscapeDataString(endTimestamp.ToString("O"));
        var filteredMat1Movements = (await (await warehouse.GetAsync(
            $"/api/v1/stock/movements?materialId={mat1.Id}&fromDate={fromEncoded}&toDate={toEncoded}"))
            .Content.ReadFromJsonAsync<PagedResponse<StockMovementDto>>())!;

        filteredMat1Movements.Items.Should().HaveCount(2);
        filteredMat1Movements.Items.Should().OnlyContain(m => m.MaterialId == mat1.Id && m.MovementType == 261);
        filteredMat1Movements.Items.Select(m => m.Quantity).Should().ContainInOrder(-3m, -12m);
    }

    [Fact]
    public async Task OpenPurchaseOrdersReport_ReturnsOnlyApprovedAndPartiallyReceived_WithAccurateRemainingQty()
    {
        var admin = await _factory.CreateAuthenticatedClientAsync("admin", PostgresWebApplicationFactory.TestAdminPassword);
        var purchaser = await _factory.CreateAuthenticatedClientAsync("purchaser", PostgresWebApplicationFactory.TestPurchaserPassword);
        var approver = await _factory.CreateAuthenticatedClientAsync("approver", PostgresWebApplicationFactory.TestApproverPassword);
        var warehouse = await _factory.CreateAuthenticatedClientAsync("warehouse", PostgresWebApplicationFactory.TestWarehousePassword);

        var vendor = (await (await admin.PostAsJsonAsync("/api/v1/vendors", new CreateVendorRequest("VND-CP43", "Open PO Vendor", null, null, null))).Content.ReadFromJsonAsync<VendorDto>())!;
        var mat1 = (await (await admin.PostAsJsonAsync("/api/v1/materials", new CreateMaterialRequest("MAT1-CP43", "Bolt", "EA", 100m))).Content.ReadFromJsonAsync<MaterialDto>())!;
        var mat2 = (await (await admin.PostAsJsonAsync("/api/v1/materials", new CreateMaterialRequest("MAT2-CP43", "Nut", "EA", 50m))).Content.ReadFromJsonAsync<MaterialDto>())!;
        var wh = (await (await admin.PostAsJsonAsync("/api/v1/warehouses", new CreateWarehouseRequest("WH-CP43", "Main WH"))).Content.ReadFromJsonAsync<WarehouseDto>())!;

        async Task<PurchaseOrderDetailDto> CreatePoAsync(string note, decimal q1, decimal q2)
        {
            var resp = await purchaser.PostAsJsonAsync(
                "/api/v1/purchase-orders",
                new CreatePurchaseOrderRequest(
                    vendor.Id,
                    new DateOnly(2026, 12, 17),
                    note,
                    [
                        new PurchaseOrderItemRequest(mat1.Id, q1, 100m, wh.Id),
                        new PurchaseOrderItemRequest(mat2.Id, q2, 50m, wh.Id)
                    ]));
            resp.EnsureSuccessStatusCode();
            return (await resp.Content.ReadFromJsonAsync<PurchaseOrderDetailDto>())!;
        }

        // 1. Draft (excluded)
        _ = await CreatePoAsync("Draft PO", 5m, 5m);

        // 2. Submitted (excluded)
        var submittedPo = await CreatePoAsync("Submitted PO", 5m, 5m);
        (await purchaser.PostAsync($"/api/v1/purchase-orders/{submittedPo.Id}/submit", null)).EnsureSuccessStatusCode();

        // 3. Approved (included: ordered=30, received=0, remaining=30)
        var approvedPo = await CreatePoAsync("Approved PO", 20m, 10m);
        (await purchaser.PostAsync($"/api/v1/purchase-orders/{approvedPo.Id}/submit", null)).EnsureSuccessStatusCode();
        (await approver.PostAsync($"/api/v1/purchase-orders/{approvedPo.Id}/approve", null)).EnsureSuccessStatusCode();

        // 4. PartiallyReceived (included: line1 10-4=6, line2 15-15=0 -> total remaining=6)
        var partialPo = await CreatePoAsync("Partial PO", 10m, 15m);
        (await purchaser.PostAsync($"/api/v1/purchase-orders/{partialPo.Id}/submit", null)).EnsureSuccessStatusCode();
        (await approver.PostAsync($"/api/v1/purchase-orders/{partialPo.Id}/approve", null)).EnsureSuccessStatusCode();
        (await warehouse.PostAsJsonAsync(
            "/api/v1/goods-receipts",
            new PostGoodsReceiptRequest(
                partialPo.Id,
                new DateOnly(2026, 12, 17),
                "DN-PART",
                [
                    new PostGoodsReceiptItemRequest(partialPo.Items[0].Id, 4m),
                    new PostGoodsReceiptItemRequest(partialPo.Items[1].Id, 15m)
                ]))).EnsureSuccessStatusCode();

        // 5. Received (excluded)
        var receivedPo = await CreatePoAsync("Received PO", 8m, 2m);
        (await purchaser.PostAsync($"/api/v1/purchase-orders/{receivedPo.Id}/submit", null)).EnsureSuccessStatusCode();
        (await approver.PostAsync($"/api/v1/purchase-orders/{receivedPo.Id}/approve", null)).EnsureSuccessStatusCode();
        (await warehouse.PostAsJsonAsync(
            "/api/v1/goods-receipts",
            new PostGoodsReceiptRequest(
                receivedPo.Id,
                new DateOnly(2026, 12, 17),
                "DN-FULL",
                [
                    new PostGoodsReceiptItemRequest(receivedPo.Items[0].Id, 8m),
                    new PostGoodsReceiptItemRequest(receivedPo.Items[1].Id, 2m)
                ]))).EnsureSuccessStatusCode();

        // 6. Cancelled (excluded)
        var cancelledPo = await CreatePoAsync("Cancelled PO", 6m, 4m);
        (await purchaser.PostAsync($"/api/v1/purchase-orders/{cancelledPo.Id}/cancel", null)).EnsureSuccessStatusCode();

        // CP-4.3: Verify /reports/open-purchase-orders
        var reportResp = await purchaser.GetAsync($"/api/v1/reports/open-purchase-orders?vendorId={vendor.Id}");
        reportResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var report = (await reportResp.Content.ReadFromJsonAsync<PagedResponse<OpenPurchaseOrderDto>>())!;

        report.TotalCount.Should().Be(2);
        report.Items.Select(x => x.PoId).Should().BeEquivalentTo([approvedPo.Id, partialPo.Id]);

        var approvedRow = report.Items.Single(x => x.PoId == approvedPo.Id);
        approvedRow.Status.Should().Be("Approved");
        approvedRow.TotalOrderedQty.Should().Be(30m);
        approvedRow.TotalReceivedQty.Should().Be(0m);
        approvedRow.TotalRemainingQty.Should().Be(30m);

        var partialRow = report.Items.Single(x => x.PoId == partialPo.Id);
        partialRow.Status.Should().Be("PartiallyReceived");
        partialRow.TotalOrderedQty.Should().Be(25m);
        partialRow.TotalReceivedQty.Should().Be(19m);
        partialRow.TotalRemainingQty.Should().Be(6m);
        partialRow.Items.Single(i => i.LineNo == 1).RemainingQty.Should().Be(6m);
        partialRow.Items.Single(i => i.LineNo == 2).RemainingQty.Should().Be(0m);
    }

    [Fact]
    public async Task AuditLogsEndpoint_Returns403ForNonAdmin_And200WithFilteredJsonForAdmin()
    {
        var admin = await _factory.CreateAuthenticatedClientAsync("admin", PostgresWebApplicationFactory.TestAdminPassword);
        var purchaser = await _factory.CreateAuthenticatedClientAsync("purchaser", PostgresWebApplicationFactory.TestPurchaserPassword);
        var approver = await _factory.CreateAuthenticatedClientAsync("approver", PostgresWebApplicationFactory.TestApproverPassword);
        var warehouse = await _factory.CreateAuthenticatedClientAsync("warehouse", PostgresWebApplicationFactory.TestWarehousePassword);

        // CP-4.4: Non-Admin roles receive 403 Forbidden
        (await purchaser.GetAsync("/api/v1/audit-logs")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await approver.GetAsync("/api/v1/audit-logs")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await warehouse.GetAsync("/api/v1/audit-logs")).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // Create and update a vendor so audit logs exist for it
        var vendor = (await (await admin.PostAsJsonAsync(
            "/api/v1/vendors",
            new CreateVendorRequest("VND-CP44", "Audit Target", "old@audit.test", null, null)))
            .Content.ReadFromJsonAsync<VendorDto>())!;

        (await admin.PutAsJsonAsync(
            $"/api/v1/vendors/{vendor.Id}",
            new UpdateVendorRequest("Audit Target Updated", "new@audit.test", null, null)))
            .EnsureSuccessStatusCode();

        // Admin can query and filter audit logs with structured JSON values
        var resp = await admin.GetAsync($"/api/v1/audit-logs?entityName=Vendor&entityId={vendor.Id}");
        resp.StatusCode.Should().Be(HttpStatusCode.OK);
        var paged = (await resp.Content.ReadFromJsonAsync<PagedResponse<AuditLogDto>>())!;

        paged.TotalCount.Should().Be(2);
        paged.Items[0].Action.Should().Be("Updated");
        paged.Items[0].OldValues.Should().NotBeNull();
        paged.Items[0].NewValues.Should().NotBeNull();
        paged.Items[0].OldValues!.Value.GetProperty("name").GetString().Should().Be("Audit Target");
        paged.Items[0].NewValues!.Value.GetProperty("name").GetString().Should().Be("Audit Target Updated");
        paged.Items[1].Action.Should().Be("Created");
    }
}

