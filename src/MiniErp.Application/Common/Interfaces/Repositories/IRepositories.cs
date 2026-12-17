using MiniErp.Application.Common.Models;
using MiniErp.Application.Features.AuditLogs;
using MiniErp.Application.Features.GoodsReceipts;
using MiniErp.Application.Features.PurchaseOrders;
using MiniErp.Application.Features.Reports;
using MiniErp.Application.Features.Stock;
using MiniErp.Domain.Entities;

namespace MiniErp.Application.Common.Interfaces.Repositories;

public interface IUserRepository
{
    Task<User?> GetByUsernameAsync(string normalizedUsername, CancellationToken cancellationToken = default);
}

public interface IVendorRepository
{
    Task<Vendor?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<bool> ExistsByCodeAsync(string normalizedCode, CancellationToken cancellationToken = default);
    Task<(IReadOnlyList<Vendor> Items, int TotalCount)> GetPagedAsync(
        MasterDataQuery query,
        CancellationToken cancellationToken = default);
    Task AddAsync(Vendor vendor, CancellationToken cancellationToken = default);
}

public interface IMaterialRepository
{
    Task<Material?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Material>> GetByIdsAsync(
        IEnumerable<Guid> ids,
        CancellationToken cancellationToken = default);
    Task<bool> ExistsByCodeAsync(string normalizedCode, CancellationToken cancellationToken = default);
    Task<(IReadOnlyList<Material> Items, int TotalCount)> GetPagedAsync(
        MasterDataQuery query,
        CancellationToken cancellationToken = default);
    Task AddAsync(Material material, CancellationToken cancellationToken = default);
}

public interface IWarehouseRepository
{
    Task<Warehouse?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Warehouse>> GetByIdsAsync(
        IEnumerable<Guid> ids,
        CancellationToken cancellationToken = default);
    Task<bool> ExistsByCodeAsync(string normalizedCode, CancellationToken cancellationToken = default);
    Task<(IReadOnlyList<Warehouse> Items, int TotalCount)> GetPagedAsync(
        MasterDataQuery query,
        CancellationToken cancellationToken = default);
    Task AddAsync(Warehouse warehouse, CancellationToken cancellationToken = default);
}

public interface IPurchaseOrderRepository
{
    Task<PurchaseOrder?> GetByIdWithItemsAsync(Guid id, CancellationToken cancellationToken = default);
    Task<PurchaseOrderDetailDto?> GetDetailByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<(IReadOnlyList<PurchaseOrderSummaryDto> Items, int TotalCount)> GetPagedAsync(
        PurchaseOrderQuery query,
        CancellationToken cancellationToken = default);
    Task AddAsync(PurchaseOrder purchaseOrder, CancellationToken cancellationToken = default);
    Task DeleteItemsByPurchaseOrderIdAsync(Guid purchaseOrderId, CancellationToken cancellationToken = default);
    Task AddItemsAsync(IEnumerable<PurchaseOrderItem> items, CancellationToken cancellationToken = default);
    Task<bool> HasOpenPurchaseOrdersForVendorAsync(Guid vendorId, CancellationToken cancellationToken = default);
    Task<bool> HasOpenPurchaseOrdersForMaterialAsync(Guid materialId, CancellationToken cancellationToken = default);
    Task<bool> HasGoodsReceiptsAsync(Guid purchaseOrderId, CancellationToken cancellationToken = default);
}

public interface IGoodsReceiptRepository
{
    Task<GoodsReceiptDetailDto?> GetDetailByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<(IReadOnlyList<GoodsReceiptSummaryDto> Items, int TotalCount)> GetPagedAsync(
        GoodsReceiptQuery query,
        CancellationToken cancellationToken = default);
    Task AddAsync(GoodsReceipt goodsReceipt, CancellationToken cancellationToken = default);
}

public interface IStockRepository
{
    Task<StockBalance?> GetBalanceAsync(
        Guid materialId,
        Guid warehouseId,
        CancellationToken cancellationToken = default);
    Task AddBalanceAsync(StockBalance balance, CancellationToken cancellationToken = default);
    Task AddMovementAsync(StockMovement movement, CancellationToken cancellationToken = default);
    Task<(IReadOnlyList<StockBalanceDto> Items, int TotalCount)> GetBalancesPagedAsync(
        StockBalanceQuery query,
        CancellationToken cancellationToken = default);
    Task<(IReadOnlyList<StockMovementDto> Items, int TotalCount)> GetMovementsPagedAsync(
        StockMovementQuery query,
        CancellationToken cancellationToken = default);
}

public interface IReportRepository
{
    Task<(IReadOnlyList<OpenPurchaseOrderDto> Items, int TotalCount)> GetOpenPurchaseOrdersPagedAsync(
        OpenPurchaseOrdersQuery query,
        CancellationToken cancellationToken = default);
}

public interface IAuditLogRepository
{
    Task<(IReadOnlyList<AuditLogDto> Items, int TotalCount)> GetPagedAsync(
        AuditLogQuery query,
        CancellationToken cancellationToken = default);
}
