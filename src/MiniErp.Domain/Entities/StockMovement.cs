using MiniErp.Domain.Common;
using MiniErp.Domain.Enums;
using MiniErp.Domain.Exceptions;

namespace MiniErp.Domain.Entities;

public sealed class StockMovement : BaseEntity
{
    public const string GoodsReceiptReferenceType = "GoodsReceipt";
    public const string GoodsIssueReferenceType = "GoodsIssue";

    private StockMovement()
    {
    }

    private StockMovement(
        Guid materialId,
        Guid warehouseId,
        MovementType movementType,
        decimal signedQuantity,
        string referenceType,
        Guid referenceId,
        DateTimeOffset postedAt,
        Guid postedBy)
    {
        if (materialId == Guid.Empty)
        {
            throw new DomainValidationException("MaterialId is required.");
        }

        if (warehouseId == Guid.Empty)
        {
            throw new DomainValidationException("WarehouseId is required.");
        }

        if (signedQuantity == 0m)
        {
            throw new DomainValidationException("Stock movement quantity cannot be zero.");
        }

        if (referenceId == Guid.Empty)
        {
            throw new DomainValidationException("ReferenceId is required.");
        }

        if (postedBy == Guid.Empty)
        {
            throw new DomainValidationException("PostedBy is required.");
        }

        MaterialId = materialId;
        WarehouseId = warehouseId;
        MovementType = movementType;
        Quantity = signedQuantity;
        ReferenceType = Guard.AgainstNullOrWhiteSpace(referenceType, nameof(referenceType));
        ReferenceId = referenceId;
        PostedAt = postedAt;
        PostedBy = postedBy;
    }

    public Guid MaterialId { get; private set; }
    public Guid WarehouseId { get; private set; }
    public MovementType MovementType { get; private set; }
    public decimal Quantity { get; private set; }
    public string ReferenceType { get; private set; } = string.Empty;
    public Guid ReferenceId { get; private set; }
    public DateTimeOffset PostedAt { get; private set; }
    public Guid PostedBy { get; private set; }

    public Material? Material { get; private set; }
    public Warehouse? Warehouse { get; private set; }

    public static StockMovement CreateGoodsReceipt(
        Guid materialId,
        Guid warehouseId,
        decimal quantity,
        Guid goodsReceiptId,
        DateTimeOffset postedAt,
        Guid postedBy)
    {
        var positiveQty = Guard.AgainstNonPositive(quantity, nameof(quantity));
        return new StockMovement(
            materialId,
            warehouseId,
            MovementType.GoodsReceipt,
            positiveQty,
            GoodsReceiptReferenceType,
            goodsReceiptId,
            postedAt,
            postedBy);
    }

    public static StockMovement CreateGoodsIssue(
        Guid materialId,
        Guid warehouseId,
        decimal quantity,
        Guid referenceId,
        DateTimeOffset postedAt,
        Guid postedBy)
    {
        var positiveQty = Guard.AgainstNonPositive(quantity, nameof(quantity));
        return new StockMovement(
            materialId,
            warehouseId,
            MovementType.GoodsIssue,
            -positiveQty,
            GoodsIssueReferenceType,
            referenceId,
            postedAt,
            postedBy);
    }
}

