using MiniErp.Application.Common.Models;
using MiniErp.Application.Features.PurchaseOrders;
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
