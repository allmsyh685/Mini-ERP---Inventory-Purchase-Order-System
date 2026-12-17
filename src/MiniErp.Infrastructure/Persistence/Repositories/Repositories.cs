using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MiniErp.Application.Common.Interfaces.Repositories;
using MiniErp.Application.Common.Models;
using MiniErp.Application.Features.AuditLogs;
using MiniErp.Application.Features.GoodsReceipts;
using MiniErp.Application.Features.PurchaseOrders;
using MiniErp.Application.Features.Reports;
using MiniErp.Application.Features.Stock;
using MiniErp.Domain.Entities;
using MiniErp.Domain.Enums;

namespace MiniErp.Infrastructure.Persistence.Repositories;

public sealed class UserRepository : IUserRepository
{
    private readonly AppDbContext _dbContext;

    public UserRepository(AppDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public Task<User?> GetByUsernameAsync(
        string normalizedUsername,
        CancellationToken cancellationToken = default)
    {
        return _dbContext.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Username == normalizedUsername, cancellationToken);
    }
}

public sealed class VendorRepository : IVendorRepository
{
    private readonly AppDbContext _dbContext;

    public VendorRepository(AppDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public Task<Vendor?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return _dbContext.Vendors.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
    }

    public Task<bool> ExistsByCodeAsync(string normalizedCode, CancellationToken cancellationToken = default)
    {
        return _dbContext.Vendors.AnyAsync(x => x.Code == normalizedCode, cancellationToken);
    }

    public async Task<(IReadOnlyList<Vendor> Items, int TotalCount)> GetPagedAsync(
        MasterDataQuery query,
        CancellationToken cancellationToken = default)
    {
        var dbQuery = _dbContext.Vendors.AsNoTracking().AsQueryable();

        if (query.IsActive.HasValue)
        {
            dbQuery = dbQuery.Where(x => x.IsActive == query.IsActive.Value);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var pattern = $"%{query.Search.Trim()}%";
            dbQuery = dbQuery.Where(x =>
                EF.Functions.ILike(x.Code, pattern) ||
                EF.Functions.ILike(x.Name, pattern));
        }

        var totalCount = await dbQuery.CountAsync(cancellationToken);
        var items = await dbQuery
            .OrderBy(x => x.Code)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .ToListAsync(cancellationToken);

        return (items, totalCount);
    }

    public async Task AddAsync(Vendor vendor, CancellationToken cancellationToken = default)
    {
        await _dbContext.Vendors.AddAsync(vendor, cancellationToken);
    }
}

public sealed class MaterialRepository : IMaterialRepository
{
    private readonly AppDbContext _dbContext;

    public MaterialRepository(AppDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public Task<Material?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return _dbContext.Materials.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
    }

    public async Task<IReadOnlyList<Material>> GetByIdsAsync(
        IEnumerable<Guid> ids,
        CancellationToken cancellationToken = default)
    {
        var idList = ids.Distinct().ToList();
        if (idList.Count == 0)
        {
            return [];
        }

        return await _dbContext.Materials
            .AsNoTracking()
            .Where(x => idList.Contains(x.Id))
            .ToListAsync(cancellationToken);
    }

    public Task<bool> ExistsByCodeAsync(string normalizedCode, CancellationToken cancellationToken = default)
    {
        return _dbContext.Materials.AnyAsync(x => x.Code == normalizedCode, cancellationToken);
    }

    public async Task<(IReadOnlyList<Material> Items, int TotalCount)> GetPagedAsync(
        MasterDataQuery query,
        CancellationToken cancellationToken = default)
    {
        var dbQuery = _dbContext.Materials.AsNoTracking().AsQueryable();

        if (query.IsActive.HasValue)
        {
            dbQuery = dbQuery.Where(x => x.IsActive == query.IsActive.Value);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var pattern = $"%{query.Search.Trim()}%";
            dbQuery = dbQuery.Where(x =>
                EF.Functions.ILike(x.Code, pattern) ||
                EF.Functions.ILike(x.Description, pattern));
        }

        var totalCount = await dbQuery.CountAsync(cancellationToken);
        var items = await dbQuery
            .OrderBy(x => x.Code)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .ToListAsync(cancellationToken);

        return (items, totalCount);
    }

    public async Task AddAsync(Material material, CancellationToken cancellationToken = default)
    {
        await _dbContext.Materials.AddAsync(material, cancellationToken);
    }
}

public sealed class WarehouseRepository : IWarehouseRepository
{
    private readonly AppDbContext _dbContext;

    public WarehouseRepository(AppDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public Task<Warehouse?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return _dbContext.Warehouses.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
    }

    public async Task<IReadOnlyList<Warehouse>> GetByIdsAsync(
        IEnumerable<Guid> ids,
        CancellationToken cancellationToken = default)
    {
        var idList = ids.Distinct().ToList();
        if (idList.Count == 0)
        {
            return [];
        }

        return await _dbContext.Warehouses
            .AsNoTracking()
            .Where(x => idList.Contains(x.Id))
            .ToListAsync(cancellationToken);
    }

    public Task<bool> ExistsByCodeAsync(string normalizedCode, CancellationToken cancellationToken = default)
    {
        return _dbContext.Warehouses.AnyAsync(x => x.Code == normalizedCode, cancellationToken);
    }

    public async Task<(IReadOnlyList<Warehouse> Items, int TotalCount)> GetPagedAsync(
        MasterDataQuery query,
        CancellationToken cancellationToken = default)
    {
        var dbQuery = _dbContext.Warehouses.AsNoTracking().AsQueryable();

        if (query.IsActive.HasValue)
        {
            dbQuery = dbQuery.Where(x => x.IsActive == query.IsActive.Value);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var pattern = $"%{query.Search.Trim()}%";
            dbQuery = dbQuery.Where(x =>
                EF.Functions.ILike(x.Code, pattern) ||
                EF.Functions.ILike(x.Name, pattern));
        }

        var totalCount = await dbQuery.CountAsync(cancellationToken);
        var items = await dbQuery
            .OrderBy(x => x.Code)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .ToListAsync(cancellationToken);

        return (items, totalCount);
    }

    public async Task AddAsync(Warehouse warehouse, CancellationToken cancellationToken = default)
    {
        await _dbContext.Warehouses.AddAsync(warehouse, cancellationToken);
    }
}

public sealed class PurchaseOrderRepository : IPurchaseOrderRepository
{
    private readonly AppDbContext _dbContext;

    public PurchaseOrderRepository(AppDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public Task<PurchaseOrder?> GetByIdWithItemsAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return _dbContext.PurchaseOrders
            .Include(x => x.Items)
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
    }

    public Task<PurchaseOrderDetailDto?> GetDetailByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return _dbContext.PurchaseOrders
            .AsNoTracking()
            .Where(po => po.Id == id)
            .Select(po => new PurchaseOrderDetailDto(
                po.Id,
                po.PoNumber,
                po.VendorId,
                po.Vendor!.Code,
                po.Vendor.Name,
                po.OrderDate,
                po.Status.ToString(),
                po.Notes,
                po.SubmittedBy,
                po.ApprovedBy,
                po.ApprovedAt,
                po.RejectionReason,
                po.Items
                    .OrderBy(item => item.LineNo)
                    .Select(item => new PurchaseOrderItemDto(
                        item.Id,
                        item.LineNo,
                        item.MaterialId,
                        item.Material!.Code,
                        item.Material.Description,
                        item.OrderedQty,
                        item.ReceivedQty,
                        item.OrderedQty > item.ReceivedQty ? item.OrderedQty - item.ReceivedQty : 0m,
                        item.UnitPrice,
                        item.WarehouseId,
                        item.Warehouse!.Code,
                        item.Warehouse.Name))
                    .ToList(),
                po.CreatedAt,
                po.CreatedBy,
                po.UpdatedAt,
                po.UpdatedBy))
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<(IReadOnlyList<PurchaseOrderSummaryDto> Items, int TotalCount)> GetPagedAsync(
        PurchaseOrderQuery query,
        CancellationToken cancellationToken = default)
    {
        var dbQuery = _dbContext.PurchaseOrders.AsNoTracking().AsQueryable();

        if (query.Status.HasValue)
        {
            dbQuery = dbQuery.Where(po => po.Status == query.Status.Value);
        }

        if (query.VendorId.HasValue)
        {
            dbQuery = dbQuery.Where(po => po.VendorId == query.VendorId.Value);
        }

        if (query.FromDate.HasValue)
        {
            dbQuery = dbQuery.Where(po => po.OrderDate >= query.FromDate.Value);
        }

        if (query.ToDate.HasValue)
        {
            dbQuery = dbQuery.Where(po => po.OrderDate <= query.ToDate.Value);
        }

        var totalCount = await dbQuery.CountAsync(cancellationToken);

        var items = await dbQuery
            .OrderByDescending(po => po.CreatedAt)
            .ThenByDescending(po => po.PoNumber)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(po => new PurchaseOrderSummaryDto(
                po.Id,
                po.PoNumber,
                po.VendorId,
                po.Vendor!.Code,
                po.Vendor.Name,
                po.OrderDate,
                po.Status.ToString(),
                po.Items.Count,
                po.Items.Sum(i => i.OrderedQty * i.UnitPrice),
                po.CreatedAt,
                po.CreatedBy))
            .ToListAsync(cancellationToken);

        return (items, totalCount);
    }

    public async Task AddAsync(PurchaseOrder purchaseOrder, CancellationToken cancellationToken = default)
    {
        await _dbContext.PurchaseOrders.AddAsync(purchaseOrder, cancellationToken);
    }

    public async Task DeleteItemsByPurchaseOrderIdAsync(
        Guid purchaseOrderId,
        CancellationToken cancellationToken = default)
    {
        var trackedItems = _dbContext.ChangeTracker
            .Entries<PurchaseOrderItem>()
            .Where(e => e.Entity.PurchaseOrderId == purchaseOrderId)
            .ToList();

        foreach (var entry in trackedItems)
        {
            entry.State = EntityState.Detached;
        }

        await _dbContext.PurchaseOrderItems
            .Where(item => item.PurchaseOrderId == purchaseOrderId)
            .ExecuteDeleteAsync(cancellationToken);
    }

    public async Task AddItemsAsync(
        IEnumerable<PurchaseOrderItem> items,
        CancellationToken cancellationToken = default)
    {
        await _dbContext.PurchaseOrderItems.AddRangeAsync(items, cancellationToken);
    }

    public Task<bool> HasOpenPurchaseOrdersForVendorAsync(
        Guid vendorId,
        CancellationToken cancellationToken = default)
    {
        return _dbContext.PurchaseOrders.AnyAsync(
            po => po.VendorId == vendorId
                && po.Status != PurchaseOrderStatus.Received
                && po.Status != PurchaseOrderStatus.Cancelled,
            cancellationToken);
    }

    public Task<bool> HasOpenPurchaseOrdersForMaterialAsync(
        Guid materialId,
        CancellationToken cancellationToken = default)
    {
        return _dbContext.PurchaseOrderItems.AnyAsync(
            item => item.MaterialId == materialId
                && item.PurchaseOrder!.Status != PurchaseOrderStatus.Received
                && item.PurchaseOrder.Status != PurchaseOrderStatus.Cancelled,
            cancellationToken);
    }

    public Task<bool> HasGoodsReceiptsAsync(
        Guid purchaseOrderId,
        CancellationToken cancellationToken = default)
    {
        return _dbContext.GoodsReceipts.AnyAsync(
            gr => gr.PurchaseOrderId == purchaseOrderId,
            cancellationToken);
    }
}

public sealed class GoodsReceiptRepository : IGoodsReceiptRepository
{
    private readonly AppDbContext _dbContext;

    public GoodsReceiptRepository(AppDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public Task<GoodsReceiptDetailDto?> GetDetailByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        return _dbContext.GoodsReceipts
            .AsNoTracking()
            .Where(gr => gr.Id == id)
            .Select(gr => new GoodsReceiptDetailDto(
                gr.Id,
                gr.GrNumber,
                gr.PurchaseOrderId,
                gr.PurchaseOrder!.PoNumber,
                gr.PurchaseOrder.Status.ToString(),
                gr.PostingDate,
                gr.DeliveryNote,
                gr.PostedBy,
                gr.Items
                    .OrderBy(i => i.PurchaseOrderItem!.LineNo)
                    .Select(i => new GoodsReceiptItemDto(
                        i.Id,
                        i.PurchaseOrderItemId,
                        i.PurchaseOrderItem!.LineNo,
                        i.PurchaseOrderItem.MaterialId,
                        i.PurchaseOrderItem.Material!.Code,
                        i.PurchaseOrderItem.Material.Description,
                        i.PurchaseOrderItem.WarehouseId,
                        i.PurchaseOrderItem.Warehouse!.Code,
                        i.ReceivedQty))
                    .ToList(),
                gr.CreatedAt,
                gr.CreatedBy))
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<(IReadOnlyList<GoodsReceiptSummaryDto> Items, int TotalCount)> GetPagedAsync(
        GoodsReceiptQuery query,
        CancellationToken cancellationToken = default)
    {
        var dbQuery = _dbContext.GoodsReceipts.AsNoTracking().AsQueryable();

        if (query.PoId.HasValue)
        {
            dbQuery = dbQuery.Where(gr => gr.PurchaseOrderId == query.PoId.Value);
        }

        if (query.FromDate.HasValue)
        {
            dbQuery = dbQuery.Where(gr => gr.PostingDate >= query.FromDate.Value);
        }

        if (query.ToDate.HasValue)
        {
            dbQuery = dbQuery.Where(gr => gr.PostingDate <= query.ToDate.Value);
        }

        var totalCount = await dbQuery.CountAsync(cancellationToken);

        var items = await dbQuery
            .OrderByDescending(gr => gr.CreatedAt)
            .ThenByDescending(gr => gr.GrNumber)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(gr => new GoodsReceiptSummaryDto(
                gr.Id,
                gr.GrNumber,
                gr.PurchaseOrderId,
                gr.PurchaseOrder!.PoNumber,
                gr.PostingDate,
                gr.DeliveryNote,
                gr.PostedBy,
                gr.Items.Count,
                gr.Items.Sum(i => i.ReceivedQty),
                gr.CreatedAt,
                gr.CreatedBy))
            .ToListAsync(cancellationToken);

        return (items, totalCount);
    }

    public async Task AddAsync(GoodsReceipt goodsReceipt, CancellationToken cancellationToken = default)
    {
        await _dbContext.GoodsReceipts.AddAsync(goodsReceipt, cancellationToken);
    }
}

public sealed class StockRepository : IStockRepository
{
    private readonly AppDbContext _dbContext;

    public StockRepository(AppDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public Task<StockBalance?> GetBalanceAsync(
        Guid materialId,
        Guid warehouseId,
        CancellationToken cancellationToken = default)
    {
        return _dbContext.StockBalances.FirstOrDefaultAsync(
            x => x.MaterialId == materialId && x.WarehouseId == warehouseId,
            cancellationToken);
    }

    public async Task AddBalanceAsync(StockBalance balance, CancellationToken cancellationToken = default)
    {
        await _dbContext.StockBalances.AddAsync(balance, cancellationToken);
    }

    public async Task AddMovementAsync(StockMovement movement, CancellationToken cancellationToken = default)
    {
        await _dbContext.StockMovements.AddAsync(movement, cancellationToken);
    }

    public async Task<(IReadOnlyList<StockBalanceDto> Items, int TotalCount)> GetBalancesPagedAsync(
        StockBalanceQuery query,
        CancellationToken cancellationToken = default)
    {
        var dbQuery = _dbContext.StockBalances.AsNoTracking().AsQueryable();

        if (query.MaterialId.HasValue)
        {
            dbQuery = dbQuery.Where(x => x.MaterialId == query.MaterialId.Value);
        }

        if (query.WarehouseId.HasValue)
        {
            dbQuery = dbQuery.Where(x => x.WarehouseId == query.WarehouseId.Value);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var pattern = $"%{query.Search.Trim()}%";
            dbQuery = dbQuery.Where(x =>
                EF.Functions.ILike(x.Material!.Code, pattern) ||
                EF.Functions.ILike(x.Material.Description, pattern) ||
                EF.Functions.ILike(x.Warehouse!.Code, pattern) ||
                EF.Functions.ILike(x.Warehouse.Name, pattern));
        }

        var totalCount = await dbQuery.CountAsync(cancellationToken);

        var items = await dbQuery
            .OrderBy(x => x.Material!.Code)
            .ThenBy(x => x.Warehouse!.Code)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(x => new StockBalanceDto(
                x.Id,
                x.MaterialId,
                x.Material!.Code,
                x.Material.Description,
                x.Material.BaseUom,
                x.WarehouseId,
                x.Warehouse!.Code,
                x.Warehouse.Name,
                x.Quantity,
                x.UpdatedAt))
            .ToListAsync(cancellationToken);

        return (items, totalCount);
    }

    public async Task<(IReadOnlyList<StockMovementDto> Items, int TotalCount)> GetMovementsPagedAsync(
        StockMovementQuery query,
        CancellationToken cancellationToken = default)
    {
        var dbQuery = _dbContext.StockMovements.AsNoTracking().AsQueryable();

        if (query.MaterialId.HasValue)
        {
            dbQuery = dbQuery.Where(x => x.MaterialId == query.MaterialId.Value);
        }

        if (query.WarehouseId.HasValue)
        {
            dbQuery = dbQuery.Where(x => x.WarehouseId == query.WarehouseId.Value);
        }

        if (query.MovementType.HasValue)
        {
            dbQuery = dbQuery.Where(x => x.MovementType == query.MovementType.Value);
        }

        if (query.FromDate.HasValue)
        {
            var fromUtc = query.FromDate.Value.ToUniversalTime();
            dbQuery = dbQuery.Where(x => x.PostedAt >= fromUtc);
        }

        if (query.ToDate.HasValue)
        {
            var toUtc = query.ToDate.Value.ToUniversalTime();
            dbQuery = dbQuery.Where(x => x.PostedAt <= toUtc);
        }

        var totalCount = await dbQuery.CountAsync(cancellationToken);

        var items = await dbQuery
            .OrderByDescending(x => x.PostedAt)
            .ThenByDescending(x => x.Id)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(x => new StockMovementDto(
                x.Id,
                x.MaterialId,
                x.Material!.Code,
                x.Material.Description,
                x.WarehouseId,
                x.Warehouse!.Code,
                x.Warehouse.Name,
                (int)x.MovementType,
                x.MovementType.ToString(),
                x.Quantity,
                x.ReferenceType,
                x.ReferenceId,
                x.PostedAt,
                x.PostedBy))
            .ToListAsync(cancellationToken);

        return (items, totalCount);
    }
}

public sealed class ReportRepository : IReportRepository
{
    private readonly AppDbContext _dbContext;

    public ReportRepository(AppDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<(IReadOnlyList<OpenPurchaseOrderDto> Items, int TotalCount)> GetOpenPurchaseOrdersPagedAsync(
        OpenPurchaseOrdersQuery query,
        CancellationToken cancellationToken = default)
    {
        var dbQuery = _dbContext.PurchaseOrders
            .AsNoTracking()
            .Where(po => po.Status == PurchaseOrderStatus.Approved
                || po.Status == PurchaseOrderStatus.PartiallyReceived);

        if (query.VendorId.HasValue)
        {
            dbQuery = dbQuery.Where(po => po.VendorId == query.VendorId.Value);
        }

        if (query.FromDate.HasValue)
        {
            dbQuery = dbQuery.Where(po => po.OrderDate >= query.FromDate.Value);
        }

        if (query.ToDate.HasValue)
        {
            dbQuery = dbQuery.Where(po => po.OrderDate <= query.ToDate.Value);
        }

        var totalCount = await dbQuery.CountAsync(cancellationToken);

        var items = await dbQuery
            .OrderBy(po => po.OrderDate)
            .ThenBy(po => po.PoNumber)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(po => new OpenPurchaseOrderDto(
                po.Id,
                po.PoNumber,
                po.VendorId,
                po.Vendor!.Code,
                po.Vendor.Name,
                po.OrderDate,
                po.Status.ToString(),
                po.ApprovedAt,
                po.Items.Sum(i => i.OrderedQty),
                po.Items.Sum(i => i.ReceivedQty),
                po.Items.Sum(i => i.OrderedQty > i.ReceivedQty ? i.OrderedQty - i.ReceivedQty : 0m),
                po.Items
                    .OrderBy(i => i.LineNo)
                    .Select(i => new OpenPurchaseOrderItemDto(
                        i.Id,
                        i.LineNo,
                        i.MaterialId,
                        i.Material!.Code,
                        i.Material.Description,
                        i.WarehouseId,
                        i.Warehouse!.Code,
                        i.OrderedQty,
                        i.ReceivedQty,
                        i.OrderedQty > i.ReceivedQty ? i.OrderedQty - i.ReceivedQty : 0m,
                        i.UnitPrice))
                    .ToList()))
            .ToListAsync(cancellationToken);

        return (items, totalCount);
    }
}

public sealed class AuditLogRepository : IAuditLogRepository
{
    private readonly AppDbContext _dbContext;

    public AuditLogRepository(AppDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<(IReadOnlyList<AuditLogDto> Items, int TotalCount)> GetPagedAsync(
        AuditLogQuery query,
        CancellationToken cancellationToken = default)
    {
        var dbQuery = _dbContext.AuditLogs.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(query.EntityName))
        {
            var entityName = query.EntityName.Trim();
            dbQuery = dbQuery.Where(x => EF.Functions.ILike(x.EntityName, entityName));
        }

        if (query.EntityId.HasValue)
        {
            dbQuery = dbQuery.Where(x => x.EntityId == query.EntityId.Value);
        }

        if (!string.IsNullOrWhiteSpace(query.Action))
        {
            var action = query.Action.Trim();
            dbQuery = dbQuery.Where(x => EF.Functions.ILike(x.Action, action));
        }

        if (query.UserId.HasValue)
        {
            dbQuery = dbQuery.Where(x => x.UserId == query.UserId.Value);
        }

        if (query.FromDate.HasValue)
        {
            var fromUtc = query.FromDate.Value.ToUniversalTime();
            dbQuery = dbQuery.Where(x => x.Timestamp >= fromUtc);
        }

        if (query.ToDate.HasValue)
        {
            var toUtc = query.ToDate.Value.ToUniversalTime();
            dbQuery = dbQuery.Where(x => x.Timestamp <= toUtc);
        }

        var totalCount = await dbQuery.CountAsync(cancellationToken);

        var rows = await dbQuery
            .OrderByDescending(x => x.Timestamp)
            .ThenByDescending(x => x.Id)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(x => new
            {
                x.Id,
                x.EntityName,
                x.EntityId,
                x.Action,
                x.OldValues,
                x.NewValues,
                x.UserId,
                x.Timestamp,
                x.CreatedBy
            })
            .ToListAsync(cancellationToken);

        var items = rows
            .Select(r => new AuditLogDto(
                r.Id,
                r.EntityName,
                r.EntityId,
                r.Action,
                ParseJson(r.OldValues),
                ParseJson(r.NewValues),
                r.UserId,
                r.Timestamp,
                r.CreatedBy))
            .ToList();

        return (items, totalCount);
    }

    private static JsonElement? ParseJson(string? rawJson)
    {
        if (string.IsNullOrWhiteSpace(rawJson))
        {
            return null;
        }

        using var document = JsonDocument.Parse(rawJson);
        return document.RootElement.Clone();
    }
}
