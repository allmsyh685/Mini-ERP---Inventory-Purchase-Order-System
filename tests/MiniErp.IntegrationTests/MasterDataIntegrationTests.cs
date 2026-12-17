using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MiniErp.Application.Common.Models;
using MiniErp.Application.Features.Materials;
using MiniErp.Application.Features.Vendors;
using MiniErp.Application.Features.Warehouses;
using MiniErp.Infrastructure.Persistence;
using MiniErp.IntegrationTests.Infrastructure;

namespace MiniErp.IntegrationTests;

public sealed class MasterDataIntegrationTests : IClassFixture<PostgresWebApplicationFactory>
{
    private readonly PostgresWebApplicationFactory _factory;

    public MasterDataIntegrationTests(PostgresWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Vendor_CrudAndDeactivate_AndAuditLogs_PersistConsistentlyInDatabase()
    {
        var adminClient = await _factory.CreateAuthenticatedClientAsync(
            "admin",
            PostgresWebApplicationFactory.TestAdminPassword);

        // 1. Create
        var createResponse = await adminClient.PostAsJsonAsync(
            "/api/v1/vendors",
            new CreateVendorRequest(
                "vnd-cp13-01",
                "PT Sinar Baja",
                "sales@sinarbaja.co.id",
                "021-5550111",
                "Jl. Raya Bekasi KM 20"));

        createResponse.StatusCode.Should().Be(HttpStatusCode.Created);
        var created = await createResponse.Content.ReadFromJsonAsync<VendorDto>();
        created.Should().NotBeNull();
        created!.Code.Should().Be("VND-CP13-01");
        created.IsActive.Should().BeTrue();
        created.CreatedBy.Should().Be("admin");

        // 2. Read by Id & List
        var getResponse = await adminClient.GetAsync($"/api/v1/vendors/{created.Id}");
        getResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var fetched = await getResponse.Content.ReadFromJsonAsync<VendorDto>();
        fetched!.Name.Should().Be("PT Sinar Baja");

        var listResponse = await adminClient.GetAsync("/api/v1/vendors?search=CP13&page=1&pageSize=10");
        listResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var paged = await listResponse.Content.ReadFromJsonAsync<PagedResponse<VendorDto>>();
        paged!.Items.Should().ContainSingle(v => v.Id == created.Id);

        // 3. Update
        var updateResponse = await adminClient.PutAsJsonAsync(
            $"/api/v1/vendors/{created.Id}",
            new UpdateVendorRequest(
                "PT Sinar Baja Nusantara",
                "procurement@sinarbaja.co.id",
                "021-5550222",
                "Kawasan Industri Jababeka"));

        updateResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var updated = await updateResponse.Content.ReadFromJsonAsync<VendorDto>();
        updated!.Name.Should().Be("PT Sinar Baja Nusantara");
        updated.Email.Should().Be("procurement@sinarbaja.co.id");
        updated.UpdatedBy.Should().Be("admin");

        // 4. Soft Delete (Deactivate)
        var deleteResponse = await adminClient.DeleteAsync($"/api/v1/vendors/{created.Id}");
        deleteResponse.StatusCode.Should().Be(HttpStatusCode.NoContent);

        // Verify DB consistency & audit_logs (CP-1.3 & CP-1.6)
        await using var scope = _factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var vendorInDb = await dbContext.Vendors.AsNoTracking().SingleAsync(v => v.Id == created.Id);
        vendorInDb.IsActive.Should().BeFalse();
        vendorInDb.Name.Should().Be("PT Sinar Baja Nusantara");
        vendorInDb.CreatedBy.Should().Be("admin");
        vendorInDb.UpdatedBy.Should().Be("admin");

        var auditLogs = await dbContext.AuditLogs
            .AsNoTracking()
            .Where(a => a.EntityName == "Vendor" && a.EntityId == created.Id)
            .OrderBy(a => a.Timestamp)
            .ToListAsync();

        auditLogs.Should().HaveCount(3);
        auditLogs.Select(a => a.Action).Should().ContainInOrder("Created", "Updated", "Deactivated");

        var updateLog = auditLogs.Single(a => a.Action == "Updated");
        updateLog.UserId.Should().NotBeNull();
        updateLog.OldValues.Should().NotBeNullOrWhiteSpace();
        updateLog.NewValues.Should().NotBeNullOrWhiteSpace();

        using var oldJson = JsonDocument.Parse(updateLog.OldValues!);
        using var newJson = JsonDocument.Parse(updateLog.NewValues!);

        oldJson.RootElement.GetProperty("name").GetString().Should().Be("PT Sinar Baja");
        newJson.RootElement.GetProperty("name").GetString().Should().Be("PT Sinar Baja Nusantara");
        oldJson.RootElement.GetProperty("email").GetString().Should().Be("sales@sinarbaja.co.id");
        newJson.RootElement.GetProperty("email").GetString().Should().Be("procurement@sinarbaja.co.id");

        var deactivateLog = auditLogs.Single(a => a.Action == "Deactivated");
        using var deactivateOld = JsonDocument.Parse(deactivateLog.OldValues!);
        using var deactivateNew = JsonDocument.Parse(deactivateLog.NewValues!);
        deactivateOld.RootElement.GetProperty("is_active").GetBoolean().Should().BeTrue();
        deactivateNew.RootElement.GetProperty("is_active").GetBoolean().Should().BeFalse();
    }

    [Fact]
    public async Task CreateVendor_WithDuplicateCode_Returns409ProblemDetails_Not500()
    {
        var adminClient = await _factory.CreateAuthenticatedClientAsync(
            "admin",
            PostgresWebApplicationFactory.TestAdminPassword);

        var firstResponse = await adminClient.PostAsJsonAsync(
            "/api/v1/vendors",
            new CreateVendorRequest("VND-DUP-01", "First Vendor", null, null, null));
        firstResponse.StatusCode.Should().Be(HttpStatusCode.Created);

        var duplicateResponse = await adminClient.PostAsJsonAsync(
            "/api/v1/vendors",
            new CreateVendorRequest("vnd-dup-01", "Duplicate Vendor", null, null, null));

        duplicateResponse.StatusCode.Should().Be(HttpStatusCode.Conflict);
        duplicateResponse.Content.Headers.ContentType?.MediaType.Should().Be("application/problem+json");

        var problem = await duplicateResponse.Content.ReadFromJsonAsync<ProblemDetails>();
        problem.Should().NotBeNull();
        problem!.Status.Should().Be(409);
        problem.Detail.Should().Contain("VND-DUP-01");
    }

    [Fact]
    public async Task Material_AndWarehouse_CrudAndDuplicateCodeChecks_WorkEndToEnd()
    {
        var adminClient = await _factory.CreateAuthenticatedClientAsync(
            "admin",
            PostgresWebApplicationFactory.TestAdminPassword);

        // Material CRUD + duplicate
        var createMat = await adminClient.PostAsJsonAsync(
            "/api/v1/materials",
            new CreateMaterialRequest("mat-100", "Carbon Steel Rod", "kg", 45000.25m));
        createMat.StatusCode.Should().Be(HttpStatusCode.Created);
        var material = await createMat.Content.ReadFromJsonAsync<MaterialDto>();
        material!.Code.Should().Be("MAT-100");
        material.BaseUom.Should().Be("KG");

        var dupMat = await adminClient.PostAsJsonAsync(
            "/api/v1/materials",
            new CreateMaterialRequest("MAT-100", "Duplicate Material", "KG", 10m));
        dupMat.StatusCode.Should().Be(HttpStatusCode.Conflict);

        var updateMat = await adminClient.PutAsJsonAsync(
            $"/api/v1/materials/{material.Id}",
            new UpdateMaterialRequest("Carbon Steel Rod Grade A", "KG", 48000m));
        updateMat.StatusCode.Should().Be(HttpStatusCode.OK);

        var deactivateMat = await adminClient.DeleteAsync($"/api/v1/materials/{material.Id}");
        deactivateMat.StatusCode.Should().Be(HttpStatusCode.NoContent);

        // Warehouse CRUD + duplicate
        var createWh = await adminClient.PostAsJsonAsync(
            "/api/v1/warehouses",
            new CreateWarehouseRequest("wh-01", "Central Warehouse"));
        createWh.StatusCode.Should().Be(HttpStatusCode.Created);
        var warehouse = await createWh.Content.ReadFromJsonAsync<WarehouseDto>();
        warehouse!.Code.Should().Be("WH-01");

        var dupWh = await adminClient.PostAsJsonAsync(
            "/api/v1/warehouses",
            new CreateWarehouseRequest("WH-01", "Duplicate Warehouse"));
        dupWh.StatusCode.Should().Be(HttpStatusCode.Conflict);

        var updateWh = await adminClient.PutAsJsonAsync(
            $"/api/v1/warehouses/{warehouse.Id}",
            new UpdateWarehouseRequest("Central Distribution Hub"));
        updateWh.StatusCode.Should().Be(HttpStatusCode.OK);

        var deactivateWh = await adminClient.DeleteAsync($"/api/v1/warehouses/{warehouse.Id}");
        deactivateWh.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }
}

