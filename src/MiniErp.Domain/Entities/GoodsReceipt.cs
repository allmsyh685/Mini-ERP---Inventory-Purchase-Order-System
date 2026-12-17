using MiniErp.Domain.Common;
using MiniErp.Domain.Exceptions;

namespace MiniErp.Domain.Entities;

public sealed class GoodsReceipt : BaseEntity, IAuditableEntity
{
    private readonly List<GoodsReceiptItem> _items = [];

    private GoodsReceipt()
    {
    }

    public GoodsReceipt(
        string grNumber,
        Guid purchaseOrderId,
        DateOnly postingDate,
        string? deliveryNote,
        Guid postedBy)
    {
        GrNumber = Guard.AgainstNullOrWhiteSpace(grNumber, nameof(grNumber));

        if (purchaseOrderId == Guid.Empty)
        {
            throw new DomainValidationException("PurchaseOrderId is required.");
        }

        if (postedBy == Guid.Empty)
        {
            throw new DomainValidationException("PostedBy is required.");
        }

        PurchaseOrderId = purchaseOrderId;
        PostingDate = postingDate;
        DeliveryNote = string.IsNullOrWhiteSpace(deliveryNote) ? null : deliveryNote.Trim();
        PostedBy = postedBy;
    }

    public string GrNumber { get; private set; } = string.Empty;
    public Guid PurchaseOrderId { get; private set; }
    public DateOnly PostingDate { get; private set; }
    public string? DeliveryNote { get; private set; }
    public Guid PostedBy { get; private set; }

    public PurchaseOrder? PurchaseOrder { get; private set; }
    public IReadOnlyCollection<GoodsReceiptItem> Items => _items.AsReadOnly();

    public GoodsReceiptItem AddItem(Guid purchaseOrderItemId, decimal receivedQty)
    {
        var item = new GoodsReceiptItem(Id, purchaseOrderItemId, receivedQty);
        _items.Add(item);
        return item;
    }
}

public sealed class GoodsReceiptItem : BaseEntity
{
    private GoodsReceiptItem()
    {
    }

    internal GoodsReceiptItem(Guid goodsReceiptId, Guid purchaseOrderItemId, decimal receivedQty)
    {
        if (goodsReceiptId == Guid.Empty)
        {
            throw new DomainValidationException("GoodsReceiptId is required.");
        }

        if (purchaseOrderItemId == Guid.Empty)
        {
            throw new DomainValidationException("PurchaseOrderItemId is required.");
        }

        GoodsReceiptId = goodsReceiptId;
        PurchaseOrderItemId = purchaseOrderItemId;
        ReceivedQty = Guard.AgainstNonPositive(receivedQty, nameof(receivedQty));
    }

    public Guid GoodsReceiptId { get; private set; }
    public Guid PurchaseOrderItemId { get; private set; }
    public decimal ReceivedQty { get; private set; }

    public GoodsReceipt? GoodsReceipt { get; private set; }
    public PurchaseOrderItem? PurchaseOrderItem { get; private set; }
}

