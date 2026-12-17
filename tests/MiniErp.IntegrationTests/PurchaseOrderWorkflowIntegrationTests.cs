using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MiniErp.Application.Common.Models;
using MiniErp.Application.Features.Materials;
using MiniErp.Application.Features.PurchaseOrders;
using MiniErp.Application.Features.Vendors;
using MiniErp.Application.Features.Warehouses;
using MiniErp.Infrastructure.Persistence;
using MiniErp.IntegrationTests.Infrastructure;

namespace MiniErp.IntegrationTests;

public sealed class PurchaseOrderWorkflowIntegrationTests : IClassFixture<PostgresWebApplicationFactory>
{
    private readonly PostgresWebApplicationFactory _factory;

    public PurchaseOrderWorkflowIntegrationTests(PostgresWebApplicationFactory factory)
    {
        _factory = factory;
    }

    private async Task<(VendorDto Vendor, MaterialDto Material1, MaterialDto Material2, WarehouseDto Warehouse)>
        SeedMasterDataAsync(HttpClient adminClient, string suffix)
    {
        var vendorResp = await adminClient.PostAsJsonAsync(
            "/api/v1/vendors",
            new CreateVendorRequest($"VND-{suffix}", $"Vendor {suffix}", $"v{suffix}@test.local", null, null));
        vendorResp.EnsureSuccessStatusCode();
        var vendor = (await vendorResp.Content.ReadFromJsonAsync<VendorDto>())!;

        var mat1Resp = await adminClient.PostAsJsonAsync(
            "/api/v1/materials",
            new CreateMaterialRequest($"MAT1-{suffix}", $"Material One {suffix}", "EA", 10000m));
        mat1Resp.EnsureSuccessStatusCode();
        var material1 = (await mat1Resp.Content.ReadFromJsonAsync<MaterialDto>())!;

        var mat2Resp = await adminClient.PostAsJsonAsync(
            "/api/v1/materials",
            new CreateMaterialRequest($"MAT2-{suffix}", $"Material Two {suffix}", "KG", 25000m));
        mat2Resp.EnsureSuccessStatusCode();
        var material2 = (await mat2Resp.Content.ReadFromJsonAsync<MaterialDto>())!;

        var whResp = await adminClient.PostAsJsonAsync(
            "/api/v1/warehouses",
            new CreateWarehouseRequest($"WH-{suffix}", $"Warehouse {suffix}"));
        whResp.EnsureSuccessStatusCode();
        var warehouse = (await whResp.Content.ReadFromJsonAsync<WarehouseDto>())!;

        return (vendor, material1, material2, warehouse);
    }

    [Fact]
    public async Task FullWorkflow_DraftUpdateSubmitApprove_SetsApprovalFields_ListsWithFilters_AndAuditsStatusChanges()
    {
        var admin = await _factory.CreateAuthenticatedClientAsync("admin", PostgresWebApplicationFactory.TestAdminPassword);
        var purchaser = await _factory.CreateAuthenticatedClientAsync("purchaser", PostgresWebApplicationFactory.TestPurchaserPassword);
        var approver = await _factory.CreateAuthenticatedClientAsync("approver", PostgresWebApplicationFactory.TestApproverPassword);

        var (vendor, mat1, mat2, wh) = await SeedMasterDataAsync(admin, "CP24");
        var orderDate = new DateOnly(2026, 12, 17);

        // 1. Create Draft PO
        var createResp = await purchaser.PostAsJsonAsync(
            "/api/v1/purchase-orders",
            new CreatePurchaseOrderRequest(
                vendor.Id,
                orderDate,
                "Initial order",
                [new PurchaseOrderItemRequest(mat1.Id, 10m, 10000m, wh.Id)]));

        createResp.StatusCode.Should().Be(HttpStatusCode.Created);
        var created = (await createResp.Content.ReadFromJsonAsync<PurchaseOrderDetailDto>())!;
        created.PoNumber.Should().MatchRegex(@"^PO-\d{4}-\d{6}$");
        created.Status.Should().Be("Draft");
        created.Items.Should().HaveCount(1);

        // Approve from Draft must return 409 (CP-2.2 API mapping)
        var invalidApproveResp = await approver.PostAsync($"/api/v1/purchase-orders/{created.Id}/approve", null);
        invalidApproveResp.StatusCode.Should().Be(HttpStatusCode.Conflict);
        invalidApproveResp.Content.Headers.ContentType?.MediaType.Should().Be("application/problem+json");

        // 2. Update Draft PO replacing items (tests safe line_no 1,2 replacement)
        var updateResp = await purchaser.PutAsJsonAsync(
            $"/api/v1/purchase-orders/{created.Id}",
            new UpdatePurchaseOrderRequest(
                vendor.Id,
                orderDate,
                "Revised two-line draft",
                [
                    new PurchaseOrderItemRequest(mat1.Id, 15m, 10000m, wh.Id),
                    new PurchaseOrderItemRequest(mat2.Id, 5m, 25000m, wh.Id)
                ]));

        updateResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var updated = (await updateResp.Content.ReadFromJsonAsync<PurchaseOrderDetailDto>())!;
        updated.Notes.Should().Be("Revised two-line draft");
        updated.Items.Should().HaveCount(2);
        updated.Items.Select(i => i.LineNo).Should().Equal(1, 2);

        // 3. Submit PO
        var submitResp = await purchaser.PostAsync($"/api/v1/purchase-orders/{created.Id}/submit", null);
        submitResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var submitted = (await submitResp.Content.ReadFromJsonAsync<PurchaseOrderDetailDto>())!;
        submitted.Status.Should().Be("Submitted");
        submitted.SubmittedBy.Should().NotBeNull();

        // Updating after Submitted must return 409 (BR-02 / CP-2.2)
        var editAfterSubmitResp = await purchaser.PutAsJsonAsync(
            $"/api/v1/purchase-orders/{created.Id}",
            new UpdatePurchaseOrderRequest(vendor.Id, orderDate, "Illegal edit", []));
        editAfterSubmitResp.StatusCode.Should().Be(HttpStatusCode.Conflict);

        // Purchaser trying to approve must be 403
        var purchaserApproveResp = await purchaser.PostAsync($"/api/v1/purchase-orders/{created.Id}/approve", null);
        purchaserApproveResp.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // 4. Approve PO (CP-2.4)
        var approveResp = await approver.PostAsync($"/api/v1/purchase-orders/{created.Id}/approve", null);
        approveResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var approved = (await approveResp.Content.ReadFromJsonAsync<PurchaseOrderDetailDto>())!;
        approved.Status.Should().Be("Approved");
        approved.ApprovedBy.Should().NotBeNull();
        approved.ApprovedBy!.Value.Should().NotBe(approved.SubmittedBy!.Value);
        approved.ApprovedAt.Should().NotBeNull();

        // 5. List endpoint with status, vendor, date filters
        var listResp = await purchaser.GetAsync(
            $"/api/v1/purchase-orders?status=Approved&vendorId={vendor.Id}&fromDate=2026-12-01&toDate=2026-12-31");
        listResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var paged = (await listResp.Content.ReadFromJsonAsync<PagedResponse<PurchaseOrderSummaryDto>>())!;
        paged.Items.Should().ContainSingle(p => p.Id == created.Id);
        paged.Items.Single().ItemCount.Should().Be(2);
        paged.Items.Single().TotalAmount.Should().Be((15m * 10000m) + (5m * 25000m));

        // 6. Verify audit_logs recorded every status transition (CP-2.9)
        await using var scope = _factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var poLogs = await dbContext.AuditLogs
            .AsNoTracking()
            .Where(a => a.EntityName == "PurchaseOrder" && a.EntityId == created.Id)
            .OrderBy(a => a.Timestamp)
            .ToListAsync();

        poLogs.Should().HaveCountGreaterThanOrEqualTo(3);

        var statusTransitions = poLogs
            .Where(a => a.Action == "Updated" && a.OldValues is not null && a.NewValues is not null)
            .Select(a =>
            {
                using var oldDoc = JsonDocument.Parse(a.OldValues!);
                using var newDoc = JsonDocument.Parse(a.NewValues!);
                var oldStatus = oldDoc.RootElement.TryGetProperty("status", out var os) ? os.GetString() : null;
                var newStatus = newDoc.RootElement.TryGetProperty("status", out var ns) ? ns.GetString() : null;
                return (oldStatus, newStatus);
            })
            .Where(x => x.oldStatus is not null && x.newStatus is not null)
            .ToList();

        statusTransitions.Should().Contain(("Draft", "Submitted"));
        statusTransitions.Should().Contain(("Submitted", "Approved"));
    }

    [Fact]
    public async Task Reject_WithoutReasonReturns400_WithReasonReturns200_AndReopenReturnsToDraft()
    {
        var admin = await _factory.CreateAuthenticatedClientAsync("admin", PostgresWebApplicationFactory.TestAdminPassword);
        var purchaser = await _factory.CreateAuthenticatedClientAsync("purchaser", PostgresWebApplicationFactory.TestPurchaserPassword);
        var approver = await _factory.CreateAuthenticatedClientAsync("approver", PostgresWebApplicationFactory.TestApproverPassword);

        var (vendor, mat1, _, wh) = await SeedMasterDataAsync(admin, "CP25");

        var createResp = await purchaser.PostAsJsonAsync(
            "/api/v1/purchase-orders",
            new CreatePurchaseOrderRequest(
                vendor.Id,
                new DateOnly(2026, 12, 17),
                null,
                [new PurchaseOrderItemRequest(mat1.Id, 5m, 10000m, wh.Id)]));
        var po = (await createResp.Content.ReadFromJsonAsync<PurchaseOrderDetailDto>())!;

        (await purchaser.PostAsync($"/api/v1/purchase-orders/{po.Id}/submit", null)).EnsureSuccessStatusCode();

        // Reject without reason -> 400 (CP-2.5)
        var emptyRejectResp = await approver.PostAsJsonAsync(
            $"/api/v1/purchase-orders/{po.Id}/reject",
            new RejectPurchaseOrderRequest("   "));
        emptyRejectResp.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        emptyRejectResp.Content.Headers.ContentType?.MediaType.Should().Be("application/problem+json");

        // Reject with reason -> 200
        var rejectResp = await approver.PostAsJsonAsync(
            $"/api/v1/purchase-orders/{po.Id}/reject",
            new RejectPurchaseOrderRequest("Unit price needs renegotiation"));
        rejectResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var rejected = (await rejectResp.Content.ReadFromJsonAsync<PurchaseOrderDetailDto>())!;
        rejected.Status.Should().Be("Rejected");
        rejected.RejectionReason.Should().Be("Unit price needs renegotiation");

        // Reopen -> Draft
        var reopenResp = await purchaser.PostAsync($"/api/v1/purchase-orders/{po.Id}/reopen", null);
        reopenResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var reopened = (await reopenResp.Content.ReadFromJsonAsync<PurchaseOrderDetailDto>())!;
        reopened.Status.Should().Be("Draft");
        reopened.RejectionReason.Should().BeNull();
        reopened.SubmittedBy.Should().BeNull();
    }

    [Fact]
    public async Task Submit_WithoutItemsOrWithInactiveVendorOrMaterial_FailsPerBR03()
    {
        var admin = await _factory.CreateAuthenticatedClientAsync("admin", PostgresWebApplicationFactory.TestAdminPassword);
        var purchaser = await _factory.CreateAuthenticatedClientAsync("purchaser", PostgresWebApplicationFactory.TestPurchaserPassword);

        var (vendor, mat1, mat2, wh) = await SeedMasterDataAsync(admin, "CP28");

        // Case 1: Empty items Draft -> submit returns 400
        var emptyCreate = await purchaser.PostAsJsonAsync(
            "/api/v1/purchase-orders",
            new CreatePurchaseOrderRequest(vendor.Id, new DateOnly(2026, 12, 17), null, []));
        emptyCreate.StatusCode.Should().Be(HttpStatusCode.Created);
        var emptyPo = (await emptyCreate.Content.ReadFromJsonAsync<PurchaseOrderDetailDto>())!;

        var submitEmpty = await purchaser.PostAsync($"/api/v1/purchase-orders/{emptyPo.Id}/submit", null);
        submitEmpty.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        // Case 2: Inactive vendor -> submit returns 409
        var inactiveVendorResp = await admin.PostAsJsonAsync(
            "/api/v1/vendors",
            new CreateVendorRequest("VND-INACT-28", "Inactive Vendor", null, null, null));
        var inactiveVendor = (await inactiveVendorResp.Content.ReadFromJsonAsync<VendorDto>())!;
        (await admin.DeleteAsync($"/api/v1/vendors/{inactiveVendor.Id}")).EnsureSuccessStatusCode();

        var poWithInactiveVendor = (await (await purchaser.PostAsJsonAsync(
            "/api/v1/purchase-orders",
            new CreatePurchaseOrderRequest(
                inactiveVendor.Id,
                new DateOnly(2026, 12, 17),
                null,
                [new PurchaseOrderItemRequest(mat1.Id, 2m, 5000m, wh.Id)])))
            .Content.ReadFromJsonAsync<PurchaseOrderDetailDto>())!;

        var submitInactiveVendor = await purchaser.PostAsync($"/api/v1/purchase-orders/{poWithInactiveVendor.Id}/submit", null);
        submitInactiveVendor.StatusCode.Should().Be(HttpStatusCode.Conflict);

        // Case 3: Inactive material -> submit returns 409
        (await admin.DeleteAsync($"/api/v1/materials/{mat2.Id}")).EnsureSuccessStatusCode();

        var poWithInactiveMat = (await (await purchaser.PostAsJsonAsync(
            "/api/v1/purchase-orders",
            new CreatePurchaseOrderRequest(
                vendor.Id,
                new DateOnly(2026, 12, 17),
                null,
                [new PurchaseOrderItemRequest(mat2.Id, 2m, 5000m, wh.Id)])))
            .Content.ReadFromJsonAsync<PurchaseOrderDetailDto>())!;

        var submitInactiveMat = await purchaser.PostAsync($"/api/v1/purchase-orders/{poWithInactiveMat.Id}/submit", null);
        submitInactiveMat.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task MasterDataDeactivationGuard_BR12_BlocksWhilePoOpen_AndAllowsAfterCancel()
    {
        var admin = await _factory.CreateAuthenticatedClientAsync("admin", PostgresWebApplicationFactory.TestAdminPassword);
        var purchaser = await _factory.CreateAuthenticatedClientAsync("purchaser", PostgresWebApplicationFactory.TestPurchaserPassword);

        var (vendor, mat1, _, wh) = await SeedMasterDataAsync(admin, "BR12");

        var createResp = await purchaser.PostAsJsonAsync(
            "/api/v1/purchase-orders",
            new CreatePurchaseOrderRequest(
                vendor.Id,
                new DateOnly(2026, 12, 17),
                null,
                [new PurchaseOrderItemRequest(mat1.Id, 3m, 10000m, wh.Id)]));
        var po = (await createResp.Content.ReadFromJsonAsync<PurchaseOrderDetailDto>())!;

        // While PO is Draft (open), deactivating vendor or material MUST return 409
        var delVendorOpen = await admin.DeleteAsync($"/api/v1/vendors/{vendor.Id}");
        delVendorOpen.StatusCode.Should().Be(HttpStatusCode.Conflict);

        var delMatOpen = await admin.DeleteAsync($"/api/v1/materials/{mat1.Id}");
        delMatOpen.StatusCode.Should().Be(HttpStatusCode.Conflict);

        // Cancel PO (BR-14)
        var cancelResp = await purchaser.PostAsync($"/api/v1/purchase-orders/{po.Id}/cancel", null);
        cancelResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var cancelled = (await cancelResp.Content.ReadFromJsonAsync<PurchaseOrderDetailDto>())!;
        cancelled.Status.Should().Be("Cancelled");

        // Now vendor and material deactivation succeed
        (await admin.DeleteAsync($"/api/v1/vendors/{vendor.Id}")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await admin.DeleteAsync($"/api/v1/materials/{mat1.Id}")).StatusCode.Should().Be(HttpStatusCode.NoContent);
    }
}
