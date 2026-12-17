using MiniErp.Domain.Common;
using MiniErp.Domain.Enums;
using MiniErp.Domain.Exceptions;

namespace MiniErp.Domain.Entities;

public sealed record PurchaseOrderItemDraft(
    Guid MaterialId,
    decimal OrderedQty,
    decimal UnitPrice,
    Guid WarehouseId);

public sealed class PurchaseOrder : BaseEntity, IAuditableEntity
{
    private readonly List<PurchaseOrderItem> _items = [];

    private PurchaseOrder()
    {
    }

    public PurchaseOrder(
        string poNumber,
        Guid vendorId,
        DateOnly orderDate,
        string? notes,
        IEnumerable<PurchaseOrderItemDraft> items)
    {
        PoNumber = Guard.AgainstNullOrWhiteSpace(poNumber, nameof(poNumber));

        if (vendorId == Guid.Empty)
        {
            throw new DomainValidationException("VendorId is required.");
        }

        VendorId = vendorId;
        OrderDate = orderDate;
        Status = PurchaseOrderStatus.Draft;
        Notes = NormalizeOptional(notes);

        SetItems(items);
    }

    public string PoNumber { get; private set; } = string.Empty;
    public Guid VendorId { get; private set; }
    public DateOnly OrderDate { get; private set; }
    public PurchaseOrderStatus Status { get; private set; }
    public string? Notes { get; private set; }
    public Guid? SubmittedBy { get; private set; }
    public Guid? ApprovedBy { get; private set; }
    public DateTimeOffset? ApprovedAt { get; private set; }
    public string? RejectionReason { get; private set; }
    public uint Version { get; private set; }

    public Vendor? Vendor { get; private set; }
    public IReadOnlyCollection<PurchaseOrderItem> Items => _items.AsReadOnly();

    public static bool IsOpenStatus(PurchaseOrderStatus status)
        => status is not (PurchaseOrderStatus.Received or PurchaseOrderStatus.Cancelled);

    public void UpdateDraft(
        Guid vendorId,
        DateOnly orderDate,
        string? notes,
        IEnumerable<PurchaseOrderItemDraft> items)
    {
        if (Status != PurchaseOrderStatus.Draft)
        {
            throw new DomainConflictException(
                $"Purchase order '{PoNumber}' can only be updated in Draft status (current status: {Status}).");
        }

        if (vendorId == Guid.Empty)
        {
            throw new DomainValidationException("VendorId is required.");
        }

        VendorId = vendorId;
        OrderDate = orderDate;
        Notes = NormalizeOptional(notes);

        SetItems(items);
    }

    public void Submit(Guid submitterUserId)
    {
        if (Status != PurchaseOrderStatus.Draft)
        {
            throw new DomainConflictException(
                $"Purchase order '{PoNumber}' can only be submitted from Draft status (current status: {Status}).");
        }

        if (submitterUserId == Guid.Empty)
        {
            throw new DomainValidationException("Submitter user id is required.");
        }

        if (_items.Count == 0)
        {
            throw new DomainValidationException(
                $"Purchase order '{PoNumber}' must contain at least one item before submission.");
        }

        foreach (var item in _items)
        {
            Guard.AgainstNonPositive(item.OrderedQty, nameof(item.OrderedQty));
            Guard.AgainstNegative(item.UnitPrice, nameof(item.UnitPrice));
        }

        Status = PurchaseOrderStatus.Submitted;
        SubmittedBy = submitterUserId;
        RejectionReason = null;
    }

    public void Approve(Guid approverUserId, DateTimeOffset utcNow)
    {
        if (Status != PurchaseOrderStatus.Submitted)
        {
            throw new DomainConflictException(
                $"Purchase order '{PoNumber}' can only be approved from Submitted status (current status: {Status}).");
        }

        if (approverUserId == Guid.Empty)
        {
            throw new DomainValidationException("Approver user id is required.");
        }

        if (SubmittedBy.HasValue && SubmittedBy.Value == approverUserId)
        {
            throw new DomainConflictException(
                "Segregation of duties violation: the user who submitted this purchase order cannot approve it.");
        }

        Status = PurchaseOrderStatus.Approved;
        ApprovedBy = approverUserId;
        ApprovedAt = utcNow;
        RejectionReason = null;
    }

    public void Reject(Guid approverUserId, string? reason)
    {
        if (Status != PurchaseOrderStatus.Submitted)
        {
            throw new DomainConflictException(
                $"Purchase order '{PoNumber}' can only be rejected from Submitted status (current status: {Status}).");
        }

        if (approverUserId == Guid.Empty)
        {
            throw new DomainValidationException("Approver user id is required.");
        }

        if (SubmittedBy.HasValue && SubmittedBy.Value == approverUserId)
        {
            throw new DomainConflictException(
                "Segregation of duties violation: the user who submitted this purchase order cannot reject it.");
        }

        if (string.IsNullOrWhiteSpace(reason))
        {
            throw new DomainValidationException("Rejection reason is required.");
        }

        Status = PurchaseOrderStatus.Rejected;
        RejectionReason = reason.Trim();
    }

    public void Reopen()
    {
        if (Status != PurchaseOrderStatus.Rejected)
        {
            throw new DomainConflictException(
                $"Purchase order '{PoNumber}' can only be reopened from Rejected status (current status: {Status}).");
        }

        Status = PurchaseOrderStatus.Draft;
        SubmittedBy = null;
        RejectionReason = null;
    }

    public void Cancel(bool hasGoodsReceipts = false)
    {
        if (hasGoodsReceipts || _items.Any(i => i.ReceivedQty > 0m))
        {
            throw new DomainConflictException(
                $"Purchase order '{PoNumber}' cannot be cancelled because goods receipt(s) have already been posted.");
        }

        if (Status is not (PurchaseOrderStatus.Draft or PurchaseOrderStatus.Submitted or PurchaseOrderStatus.Approved))
        {
            throw new DomainConflictException(
                $"Purchase order '{PoNumber}' cannot be cancelled from {Status} status.");
        }

        Status = PurchaseOrderStatus.Cancelled;
    }

    public void RecordReceipt(Guid purchaseOrderItemId, decimal quantity, decimal overDeliveryTolerancePercent = 0m)
    {
        if (Status is not (PurchaseOrderStatus.Approved or PurchaseOrderStatus.PartiallyReceived))
        {
            throw new DomainConflictException(
                $"Goods receipt can only be posted against Approved or PartiallyReceived purchase orders (current status: {Status}).");
        }

        var item = _items.FirstOrDefault(i => i.Id == purchaseOrderItemId)
            ?? throw new NotFoundException(nameof(PurchaseOrderItem), purchaseOrderItemId);

        item.RecordReceipt(quantity, overDeliveryTolerancePercent);

        Status = _items.All(i => i.IsFullyReceived)
            ? PurchaseOrderStatus.Received
            : PurchaseOrderStatus.PartiallyReceived;
    }

    private void SetItems(IEnumerable<PurchaseOrderItemDraft> items)
    {
        ArgumentNullException.ThrowIfNull(items);

        _items.Clear();
        var lineNo = 1;
        foreach (var draft in items)
        {
            _items.Add(new PurchaseOrderItem(
                Id,
                lineNo++,
                draft.MaterialId,
                draft.OrderedQty,
                draft.UnitPrice,
                draft.WarehouseId));
        }
    }

    private static string? NormalizeOptional(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }
}

