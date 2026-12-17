using Microsoft.EntityFrameworkCore;
using MiniErp.Application.Common.Interfaces.Repositories;
using MiniErp.Application.Common.Models;
using MiniErp.Application.Features.GoodsReceipts;
using MiniErp.Application.Features.PurchaseOrders;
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
}
