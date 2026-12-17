using MiniErp.Domain.Common;
using MiniErp.Domain.Exceptions;

namespace MiniErp.Domain.Entities;

public sealed class PurchaseOrderItem : BaseEntity
{
    private PurchaseOrderItem()
    {
    }

    internal PurchaseOrderItem(
        Guid purchaseOrderId,
        int lineNo,
        Guid materialId,
        decimal orderedQty,
        decimal unitPrice,
        Guid warehouseId)
    {
        if (purchaseOrderId == Guid.Empty)
        {
            throw new DomainValidationException("PurchaseOrderId is required.");
        }

        if (lineNo <= 0)
        {
            throw new DomainValidationException("LineNo must be greater than zero.");
        }

        if (materialId == Guid.Empty)
        {
            throw new DomainValidationException("MaterialId is required.");
        }

        if (warehouseId == Guid.Empty)
        {
            throw new DomainValidationException("WarehouseId is required.");
        }

        PurchaseOrderId = purchaseOrderId;
        LineNo = lineNo;
        MaterialId = materialId;
        OrderedQty = Guard.AgainstNonPositive(orderedQty, nameof(orderedQty));
        ReceivedQty = 0m;
        UnitPrice = Guard.AgainstNegative(unitPrice, nameof(unitPrice));
        WarehouseId = warehouseId;
    }

    public Guid PurchaseOrderId { get; private set; }
    public int LineNo { get; private set; }
    public Guid MaterialId { get; private set; }
    public decimal OrderedQty { get; private set; }
    public decimal ReceivedQty { get; private set; }
    public decimal UnitPrice { get; private set; }
    public Guid WarehouseId { get; private set; }

    public PurchaseOrder? PurchaseOrder { get; private set; }
    public Material? Material { get; private set; }
    public Warehouse? Warehouse { get; private set; }

    public bool IsFullyReceived => ReceivedQty >= OrderedQty;
    public decimal RemainingQty => Math.Max(0m, OrderedQty - ReceivedQty);

    public decimal GetMaxReceivableQty(decimal overDeliveryTolerancePercent)
    {
        var tolerance = Guard.AgainstNegative(overDeliveryTolerancePercent, nameof(overDeliveryTolerancePercent));
        var maxTotal = OrderedQty * (1m + (tolerance / 100m));
        return Math.Max(0m, maxTotal - ReceivedQty);
    }

    internal void RecordReceipt(decimal quantity, decimal overDeliveryTolerancePercent)
    {
        Guard.AgainstNonPositive(quantity, nameof(quantity));
        var maxReceivable = GetMaxReceivableQty(overDeliveryTolerancePercent);

        if (quantity > maxReceivable)
        {
            throw new DomainConflictException(
                $"Received quantity {quantity} for line {LineNo} exceeds allowed remaining quantity {maxReceivable}.");
        }

        ReceivedQty += quantity;
    }
}

