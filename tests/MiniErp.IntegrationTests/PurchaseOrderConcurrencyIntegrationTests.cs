using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MiniErp.Application.Features.Materials;
using MiniErp.Application.Features.PurchaseOrders;
using MiniErp.Application.Features.Vendors;
using MiniErp.Application.Features.Warehouses;
using MiniErp.Infrastructure.Persistence;
using MiniErp.IntegrationTests.Infrastructure;

namespace MiniErp.IntegrationTests;

public sealed class PurchaseOrderConcurrencyIntegrationTests : IClassFixture<PostgresWebApplicationFactory>
{
    private readonly PostgresWebApplicationFactory _factory;

    public PurchaseOrderConcurrencyIntegrationTests(PostgresWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Create50PurchaseOrdersInParallel_Generates50UniqueSequentialPoNumbers()
    {
        var admin = await _factory.CreateAuthenticatedClientAsync("admin", PostgresWebApplicationFactory.TestAdminPassword);
        var purchaser = await _factory.CreateAuthenticatedClientAsync("purchaser", PostgresWebApplicationFactory.TestPurchaserPassword);

        var vendor = (await (await admin.PostAsJsonAsync(
            "/api/v1/vendors",
            new CreateVendorRequest("VND-PAR-50", "Parallel Test Vendor", null, null, null)))
            .Content.ReadFromJsonAsync<VendorDto>())!;

        var material = (await (await admin.PostAsJsonAsync(
            "/api/v1/materials",
            new CreateMaterialRequest("MAT-PAR-50", "Parallel Material", "EA", 1000m)))
            .Content.ReadFromJsonAsync<MaterialDto>())!;

        var warehouse = (await (await admin.PostAsJsonAsync(
            "/api/v1/warehouses",
            new CreateWarehouseRequest("WH-PAR-50", "Parallel Warehouse")))
            .Content.ReadFromJsonAsync<WarehouseDto>())!;

        var startGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var tasks = Enumerable.Range(0, 50).Select(async index =>
        {
            await startGate.Task;
            var response = await purchaser.PostAsJsonAsync(
                "/api/v1/purchase-orders",
                new CreatePurchaseOrderRequest(
                    vendor.Id,
                    new DateOnly(2026, 12, 17),
                    $"Parallel PO #{index}",
                    [new PurchaseOrderItemRequest(material.Id, 1m, 1000m, warehouse.Id)]));

            response.StatusCode.Should().Be(HttpStatusCode.Created);
            var dto = await response.Content.ReadFromJsonAsync<PurchaseOrderDetailDto>();
            return dto!.PoNumber;
        }).ToArray();

        startGate.SetResult();
        var poNumbers = await Task.WhenAll(tasks);

        poNumbers.Should().HaveCount(50);
        poNumbers.Distinct().Should().HaveCount(50, "PostgreSQL sequence must never generate duplicate PO numbers");
        poNumbers.Should().AllSatisfy(n => n.Should().MatchRegex(@"^PO-\d{4}-\d{6}$"));

        var sequenceNumbers = poNumbers
            .Select(n => long.Parse(n.Split('-')[2]))
            .OrderBy(n => n)
            .ToArray();

        sequenceNumbers.Distinct().Should().HaveCount(50);
        for (var i = 1; i < sequenceNumbers.Length; i++)
        {
            sequenceNumbers[i].Should().BeGreaterThan(sequenceNumbers[i - 1]);
        }
    }

    [Fact]
    public async Task ConcurrentDualApprove_OnSamePurchaseOrder_AllowsExactlyOneAndReturns409ForOther()
    {
        var admin = await _factory.CreateAuthenticatedClientAsync("admin", PostgresWebApplicationFactory.TestAdminPassword);
        var purchaser = await _factory.CreateAuthenticatedClientAsync("purchaser", PostgresWebApplicationFactory.TestPurchaserPassword);
        var approver1 = await _factory.CreateAuthenticatedClientAsync("approver", PostgresWebApplicationFactory.TestApproverPassword);
        var approver2 = await _factory.CreateAuthenticatedClientAsync("approver", PostgresWebApplicationFactory.TestApproverPassword);

        var vendor = (await (await admin.PostAsJsonAsync(
            "/api/v1/vendors",
            new CreateVendorRequest("VND-CONC-27", "Concurrency Vendor", null, null, null)))
            .Content.ReadFromJsonAsync<VendorDto>())!;

        var material = (await (await admin.PostAsJsonAsync(
            "/api/v1/materials",
            new CreateMaterialRequest("MAT-CONC-27", "Concurrency Material", "EA", 2000m)))
            .Content.ReadFromJsonAsync<MaterialDto>())!;

        var warehouse = (await (await admin.PostAsJsonAsync(
            "/api/v1/warehouses",
            new CreateWarehouseRequest("WH-CONC-27", "Concurrency Warehouse")))
            .Content.ReadFromJsonAsync<WarehouseDto>())!;

        // Run 5 concurrent dual-approve races to ensure consistent 1x200 + 1x409 behavior
        for (var trial = 0; trial < 5; trial++)
        {
            var po = (await (await purchaser.PostAsJsonAsync(
                "/api/v1/purchase-orders",
                new CreatePurchaseOrderRequest(
                    vendor.Id,
                    new DateOnly(2026, 12, 17),
                    $"Race trial #{trial}",
                    [new PurchaseOrderItemRequest(material.Id, 10m, 2000m, warehouse.Id)])))
                .Content.ReadFromJsonAsync<PurchaseOrderDetailDto>())!;

            (await purchaser.PostAsync($"/api/v1/purchase-orders/{po.Id}/submit", null)).EnsureSuccessStatusCode();

            var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

            var task1 = Task.Run(async () =>
            {
                await gate.Task;
                return await approver1.PostAsync($"/api/v1/purchase-orders/{po.Id}/approve", null);
            });

            var task2 = Task.Run(async () =>
            {
                await gate.Task;
                return await approver2.PostAsync($"/api/v1/purchase-orders/{po.Id}/approve", null);
            });

            gate.SetResult();
            var responses = await Task.WhenAll(task1, task2);
            var codes = responses.Select(r => r.StatusCode).ToArray();

            codes.Count(c => c == HttpStatusCode.OK).Should().Be(1);
            codes.Count(c => c == HttpStatusCode.Conflict).Should().Be(1);
        }
    }

    [Fact]
    public async Task OptimisticConcurrency_StaleXminOnPurchaseOrder_ThrowsDbUpdateConcurrencyException()
    {
        var admin = await _factory.CreateAuthenticatedClientAsync("admin", PostgresWebApplicationFactory.TestAdminPassword);
        var purchaser = await _factory.CreateAuthenticatedClientAsync("purchaser", PostgresWebApplicationFactory.TestPurchaserPassword);

        var vendor = (await (await admin.PostAsJsonAsync(
            "/api/v1/vendors",
            new CreateVendorRequest("VND-XMIN-27", "Xmin Vendor", null, null, null)))
            .Content.ReadFromJsonAsync<VendorDto>())!;

        var material = (await (await admin.PostAsJsonAsync(
            "/api/v1/materials",
            new CreateMaterialRequest("MAT-XMIN-27", "Xmin Material", "EA", 500m)))
            .Content.ReadFromJsonAsync<MaterialDto>())!;

        var warehouse = (await (await admin.PostAsJsonAsync(
            "/api/v1/warehouses",
            new CreateWarehouseRequest("WH-XMIN-27", "Xmin Warehouse")))
            .Content.ReadFromJsonAsync<WarehouseDto>())!;

        var po = (await (await purchaser.PostAsJsonAsync(
            "/api/v1/purchase-orders",
            new CreatePurchaseOrderRequest(
                vendor.Id,
                new DateOnly(2026, 12, 17),
                null,
                [new PurchaseOrderItemRequest(material.Id, 4m, 500m, warehouse.Id)])))
            .Content.ReadFromJsonAsync<PurchaseOrderDetailDto>())!;

        (await purchaser.PostAsync($"/api/v1/purchase-orders/{po.Id}/submit", null)).EnsureSuccessStatusCode();

        await using var scope1 = _factory.Services.CreateAsyncScope();
        await using var scope2 = _factory.Services.CreateAsyncScope();
        var ctx1 = scope1.ServiceProvider.GetRequiredService<AppDbContext>();
        var ctx2 = scope2.ServiceProvider.GetRequiredService<AppDbContext>();

        // Both contexts load the exact same Submitted PO with the same PostgreSQL xmin token
        var po1 = await ctx1.PurchaseOrders.Include(x => x.Items).SingleAsync(x => x.Id == po.Id);
        var po2 = await ctx2.PurchaseOrders.Include(x => x.Items).SingleAsync(x => x.Id == po.Id);

        po1.Version.Should().Be(po2.Version);

        po1.Approve(Guid.NewGuid(), DateTimeOffset.UtcNow);
        await ctx1.SaveChangesAsync();

        po2.Approve(Guid.NewGuid(), DateTimeOffset.UtcNow);
        var staleSaveAction = () => ctx2.SaveChangesAsync();

        await staleSaveAction.Should().ThrowAsync<DbUpdateConcurrencyException>();
    }
}

