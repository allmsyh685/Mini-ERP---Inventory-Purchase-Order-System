using FluentAssertions;
using MiniErp.Application.Common.Interfaces;
using MiniErp.Application.Common.Interfaces.Repositories;
using MiniErp.Application.Common.Models;
using MiniErp.Application.Features.AuditLogs;
using MiniErp.Application.Features.Auth;
using MiniErp.Application.Features.Materials;
using MiniErp.Application.Features.PurchaseOrders;
using MiniErp.Application.Features.Reports;
using MiniErp.Application.Features.Warehouses;
using MiniErp.Domain.Entities;
using MiniErp.Domain.Enums;
using MiniErp.Domain.Exceptions;

namespace MiniErp.UnitTests.Services;

public sealed class ApplicationServiceUnitTests
{
    [Fact]
    public void PagedResponse_CalculatesTotalPagesAccurately()
    {
        new PagedResponse<string>([], 1, 20, 0).TotalPages.Should().Be(0);
        new PagedResponse<string>(["a"], 1, 20, 20).TotalPages.Should().Be(1);
        new PagedResponse<string>(["a"], 1, 20, 21).TotalPages.Should().Be(2);
    }

    [Fact]
    public async Task AuthService_HandlesValidInvalidAndInactiveUsers()
    {
        var activeUser = new User("admin", "HASH:secret", UserRole.Admin, isActive: true);
        var inactiveUser = new User("disabled", "HASH:secret", UserRole.Purchaser, isActive: false);
        var repo = new FakeUserRepository([activeUser, inactiveUser]);
        var service = new AuthService(
            repo,
            new FakePasswordHasher(),
            new FakeJwtTokenGenerator(),
            new LoginRequestValidator());

        var success = await service.LoginAsync(new LoginRequest(" ADMIN ", "secret"));
        success.AccessToken.Should().Be("jwt-for-admin");
        success.Role.Should().Be("Admin");

        await service.Invoking(s => s.LoginAsync(new LoginRequest("admin", "wrong")))
            .Should().ThrowAsync<UnauthorizedException>();

        await service.Invoking(s => s.LoginAsync(new LoginRequest("disabled", "secret")))
            .Should().ThrowAsync<UnauthorizedException>();

        await service.Invoking(s => s.LoginAsync(new LoginRequest("missing", "secret")))
            .Should().ThrowAsync<UnauthorizedException>();
    }

    [Fact]
    public async Task MaterialService_CoversCrudDuplicateNotFoundAndBr12Guard()
    {
        var matRepo = new FakeMaterialRepository();
        var poRepo = new FakeOpenPoRepository();
        var uow = new SimpleUnitOfWork();
        var service = new MaterialService(
            matRepo,
            poRepo,
            uow,
            new MasterDataQueryValidator(),
            new CreateMaterialRequestValidator(),
            new UpdateMaterialRequestValidator());

        var created = await service.CreateAsync(new CreateMaterialRequest("mat-01", "Bolt M10", "ea", 500m));
        created.Code.Should().Be("MAT-01");
        created.BaseUom.Should().Be("EA");

        await service.Invoking(s => s.CreateAsync(new CreateMaterialRequest("MAT-01", "Dup", "EA", 10m)))
            .Should().ThrowAsync<DomainConflictException>();

        var updated = await service.UpdateAsync(created.Id, new UpdateMaterialRequest("Bolt M10 SS", "PCS", 600m));
        updated.Description.Should().Be("Bolt M10 SS");
        updated.StandardPrice.Should().Be(600m);

        var paged = await service.GetPagedAsync(new MasterDataQuery { Page = 1, PageSize = 10 });
        paged.TotalCount.Should().Be(1);

        poRepo.OpenMaterialIds.Add(created.Id);
        await service.Invoking(s => s.DeactivateAsync(created.Id))
            .Should().ThrowAsync<DomainConflictException>();

        poRepo.OpenMaterialIds.Clear();
        await service.DeactivateAsync(created.Id);
        (await service.GetByIdAsync(created.Id)).IsActive.Should().BeFalse();

        // Idempotent second deactivate does not throw
        await service.DeactivateAsync(created.Id);

        await service.Invoking(s => s.GetByIdAsync(Guid.NewGuid()))
            .Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task WarehouseService_CoversCrudDuplicateNotFoundAndDeactivate()
    {
        var whRepo = new FakeWarehouseRepository();
        var uow = new SimpleUnitOfWork();
        var service = new WarehouseService(
            whRepo,
            uow,
            new MasterDataQueryValidator(),
            new CreateWarehouseRequestValidator(),
            new UpdateWarehouseRequestValidator());

        var created = await service.CreateAsync(new CreateWarehouseRequest("wh-01", "Main WH"));
        created.Code.Should().Be("WH-01");

        await service.Invoking(s => s.CreateAsync(new CreateWarehouseRequest("WH-01", "Dup WH")))
            .Should().ThrowAsync<DomainConflictException>();

        var updated = await service.UpdateAsync(created.Id, new UpdateWarehouseRequest("Central WH"));
        updated.Name.Should().Be("Central WH");

        var paged = await service.GetPagedAsync(new MasterDataQuery { Page = 1, PageSize = 10 });
        paged.Items.Should().ContainSingle();

        await service.DeactivateAsync(created.Id);
        (await service.GetByIdAsync(created.Id)).IsActive.Should().BeFalse();
        await service.DeactivateAsync(created.Id);

        await service.Invoking(s => s.GetByIdAsync(Guid.NewGuid()))
            .Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task ReportAndAuditLogServices_ReturnPagedResponses()
    {
        var reportService = new ReportService(new FakeReportRepository(), new OpenPurchaseOrdersQueryValidator());
        var report = await reportService.GetOpenPurchaseOrdersAsync(new OpenPurchaseOrdersQuery { Page = 1, PageSize = 10 });
        report.TotalCount.Should().Be(0);
        report.TotalPages.Should().Be(0);

        var auditService = new AuditLogService(new FakeAuditLogRepository(), new AuditLogQueryValidator());
        var logs = await auditService.GetPagedAsync(new AuditLogQuery { Page = 1, PageSize = 10 });
        logs.TotalCount.Should().Be(0);
    }

    [Fact]
    public void DomainEntities_GuardConstructorsRejectInvalidArguments()
    {
        var validId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;

        Action badGrPo = () => _ = new GoodsReceipt("GR-2026-000001", Guid.Empty, new DateOnly(2026, 12, 17), null, validId);
        badGrPo.Should().Throw<DomainValidationException>();

        Action badGrUser = () => _ = new GoodsReceipt("GR-2026-000001", validId, new DateOnly(2026, 12, 17), null, Guid.Empty);
        badGrUser.Should().Throw<DomainValidationException>();

        Action badBalMat = () => _ = new StockBalance(Guid.Empty, validId, 0m);
        badBalMat.Should().Throw<DomainValidationException>();

        Action badBalWh = () => _ = new StockBalance(validId, Guid.Empty, 0m);
        badBalWh.Should().Throw<DomainValidationException>();

        Action badBalNeg = () => _ = new StockBalance(validId, validId, -1m);
        badBalNeg.Should().Throw<DomainValidationException>();

        Action badMovQty = () => StockMovement.CreateGoodsReceipt(validId, validId, 0m, validId, now, validId);
        badMovQty.Should().Throw<DomainValidationException>();

        Action badPoVendor = () => _ = new PurchaseOrder("PO-2026-000001", Guid.Empty, new DateOnly(2026, 12, 17), null, []);
        badPoVendor.Should().Throw<DomainValidationException>();

        var audit = new AuditLog("Vendor", validId, "Created", null, "{}", validId, now);
        audit.EntityName.Should().Be("Vendor");
        audit.SetCreationAudit(now, "admin");
        audit.SetUpdateAudit(now, "admin");
        audit.CreatedBy.Should().Be("admin");
    }

    private sealed class SimpleUnitOfWork : IUnitOfWork
    {
        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) => Task.FromResult(1);
        public Task ExecuteInTransactionAsync(Func<CancellationToken, Task> operation, CancellationToken cancellationToken = default) => operation(cancellationToken);
        public Task ExecuteWithOptimisticConcurrencyRetryAsync(Func<CancellationToken, Task> operation, int maxRetries = 3, CancellationToken cancellationToken = default) => operation(cancellationToken);
    }

    private sealed class FakeUserRepository(List<User> users) : IUserRepository
    {
        public Task<User?> GetByUsernameAsync(string normalizedUsername, CancellationToken cancellationToken = default)
            => Task.FromResult(users.FirstOrDefault(u => u.Username == normalizedUsername));
    }

    private sealed class FakePasswordHasher : IPasswordHasherService
    {
        public string HashPassword(User user, string password) => $"HASH:{password}";
        public bool VerifyPassword(User user, string password) => user.PasswordHash == $"HASH:{password}";
    }

    private sealed class FakeJwtTokenGenerator : IJwtTokenGenerator
    {
        public JwtTokenResult GenerateToken(User user)
            => new($"jwt-for-{user.Username}", DateTimeOffset.UtcNow.AddHours(1));
    }

    private sealed class FakeMaterialRepository : IMaterialRepository
    {
        private readonly List<Material> _items = [];

        public Task<Material?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
            => Task.FromResult(_items.FirstOrDefault(x => x.Id == id));

        public Task<IReadOnlyList<Material>> GetByIdsAsync(IEnumerable<Guid> ids, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<Material>>(_items.Where(x => ids.Contains(x.Id)).ToList());

        public Task<bool> ExistsByCodeAsync(string normalizedCode, CancellationToken cancellationToken = default)
            => Task.FromResult(_items.Any(x => x.Code == normalizedCode));

        public Task<(IReadOnlyList<Material> Items, int TotalCount)> GetPagedAsync(MasterDataQuery query, CancellationToken cancellationToken = default)
            => Task.FromResult<(IReadOnlyList<Material>, int)>(_items.ToList() is var list ? (list, list.Count) : ([], 0));

        public Task AddAsync(Material material, CancellationToken cancellationToken = default)
        {
            _items.Add(material);
            return Task.CompletedTask;
        }
    }

    private sealed class FakeWarehouseRepository : IWarehouseRepository
    {
        private readonly List<Warehouse> _items = [];

        public Task<Warehouse?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
            => Task.FromResult(_items.FirstOrDefault(x => x.Id == id));

        public Task<IReadOnlyList<Warehouse>> GetByIdsAsync(IEnumerable<Guid> ids, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<Warehouse>>(_items.Where(x => ids.Contains(x.Id)).ToList());

        public Task<bool> ExistsByCodeAsync(string normalizedCode, CancellationToken cancellationToken = default)
            => Task.FromResult(_items.Any(x => x.Code == normalizedCode));

        public Task<(IReadOnlyList<Warehouse> Items, int TotalCount)> GetPagedAsync(MasterDataQuery query, CancellationToken cancellationToken = default)
            => Task.FromResult<(IReadOnlyList<Warehouse>, int)>(_items.ToList() is var list ? (list, list.Count) : ([], 0));

        public Task AddAsync(Warehouse warehouse, CancellationToken cancellationToken = default)
        {
            _items.Add(warehouse);
            return Task.CompletedTask;
        }
    }

    private sealed class FakeOpenPoRepository : IPurchaseOrderRepository
    {
        public HashSet<Guid> OpenMaterialIds { get; } = [];
        public Task<PurchaseOrder?> GetByIdWithItemsAsync(Guid id, CancellationToken cancellationToken = default) => Task.FromResult<PurchaseOrder?>(null);
        public Task<PurchaseOrderDetailDto?> GetDetailByIdAsync(Guid id, CancellationToken cancellationToken = default) => Task.FromResult<PurchaseOrderDetailDto?>(null);
        public Task<(IReadOnlyList<PurchaseOrderSummaryDto> Items, int TotalCount)> GetPagedAsync(PurchaseOrderQuery query, CancellationToken cancellationToken = default) => Task.FromResult<(IReadOnlyList<PurchaseOrderSummaryDto>, int)>(([], 0));
        public Task AddAsync(PurchaseOrder purchaseOrder, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task DeleteItemsByPurchaseOrderIdAsync(Guid purchaseOrderId, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task AddItemsAsync(IEnumerable<PurchaseOrderItem> items, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<bool> HasOpenPurchaseOrdersForVendorAsync(Guid vendorId, CancellationToken cancellationToken = default) => Task.FromResult(false);
        public Task<bool> HasOpenPurchaseOrdersForMaterialAsync(Guid materialId, CancellationToken cancellationToken = default) => Task.FromResult(OpenMaterialIds.Contains(materialId));
        public Task<bool> HasGoodsReceiptsAsync(Guid purchaseOrderId, CancellationToken cancellationToken = default) => Task.FromResult(false);
    }

    private sealed class FakeReportRepository : IReportRepository
    {
        public Task<(IReadOnlyList<OpenPurchaseOrderDto> Items, int TotalCount)> GetOpenPurchaseOrdersPagedAsync(OpenPurchaseOrdersQuery query, CancellationToken cancellationToken = default)
            => Task.FromResult<(IReadOnlyList<OpenPurchaseOrderDto>, int)>(([], 0));
    }

    private sealed class FakeAuditLogRepository : IAuditLogRepository
    {
        public Task<(IReadOnlyList<AuditLogDto> Items, int TotalCount)> GetPagedAsync(AuditLogQuery query, CancellationToken cancellationToken = default)
            => Task.FromResult<(IReadOnlyList<AuditLogDto>, int)>(([], 0));
    }
}

