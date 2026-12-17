using MiniErp.Domain.Common;
using MiniErp.Domain.Exceptions;

namespace MiniErp.Domain.Entities;

public sealed class StockBalance : BaseEntity
{
    private StockBalance()
    {
    }

    public StockBalance(Guid materialId, Guid warehouseId, decimal initialQuantity = 0m)
    {
        if (materialId == Guid.Empty)
        {
            throw new DomainValidationException("MaterialId is required.");
        }

        if (warehouseId == Guid.Empty)
        {
            throw new DomainValidationException("WarehouseId is required.");
        }

        MaterialId = materialId;
        WarehouseId = warehouseId;
        Quantity = Guard.AgainstNegative(initialQuantity, nameof(initialQuantity));
    }

    public Guid MaterialId { get; private set; }
    public Guid WarehouseId { get; private set; }
    public decimal Quantity { get; private set; }
    public uint Version { get; private set; }

    public Material? Material { get; private set; }
    public Warehouse? Warehouse { get; private set; }

    public void Increase(decimal quantity)
    {
        var amount = Guard.AgainstNonPositive(quantity, nameof(quantity));
        Quantity += amount;
    }

    public void Decrease(decimal quantity)
    {
        var amount = Guard.AgainstNonPositive(quantity, nameof(quantity));
        if (Quantity < amount)
        {
            throw new DomainConflictException(
                $"Insufficient stock balance for material '{MaterialId}' in warehouse '{WarehouseId}'. Available: {Quantity}, requested: {amount}.");
        }

        Quantity -= amount;
    }
}

