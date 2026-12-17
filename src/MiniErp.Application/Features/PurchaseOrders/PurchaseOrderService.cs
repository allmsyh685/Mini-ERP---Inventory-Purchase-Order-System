using FluentValidation;
using MiniErp.Application.Common.Interfaces;
using MiniErp.Application.Common.Interfaces.Repositories;
using MiniErp.Application.Common.Models;
using MiniErp.Domain.Entities;
using MiniErp.Domain.Enums;
using MiniErp.Domain.Exceptions;

namespace MiniErp.Application.Features.PurchaseOrders;

public sealed record PurchaseOrderItemRequest(
    Guid MaterialId,
    decimal OrderedQty,
    decimal UnitPrice,
    Guid WarehouseId);

public sealed record CreatePurchaseOrderRequest(
    Guid VendorId,
    DateOnly OrderDate,
    string? Notes,
    IReadOnlyList<PurchaseOrderItemRequest> Items);

public sealed record UpdatePurchaseOrderRequest(
    Guid VendorId,
    DateOnly OrderDate,
    string? Notes,
    IReadOnlyList<PurchaseOrderItemRequest> Items);

public sealed record RejectPurchaseOrderRequest(string Reason);

public sealed class PurchaseOrderQuery
{
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 20;
    public PurchaseOrderStatus? Status { get; init; }
    public Guid? VendorId { get; init; }
    public DateOnly? FromDate { get; init; }
    public DateOnly? ToDate { get; init; }
}

public sealed record PurchaseOrderSummaryDto(
    Guid Id,
    string PoNumber,
    Guid VendorId,
    string VendorCode,
    string VendorName,
    DateOnly OrderDate,
    string Status,
    int ItemCount,
    decimal TotalAmount,
    DateTimeOffset CreatedAt,
    string CreatedBy);

public sealed record PurchaseOrderItemDto(
    Guid Id,
    int LineNo,
    Guid MaterialId,
    string MaterialCode,
    string MaterialDescription,
    decimal OrderedQty,
    decimal ReceivedQty,
    decimal RemainingQty,
    decimal UnitPrice,
    Guid WarehouseId,
    string WarehouseCode,
    string WarehouseName);

public sealed record PurchaseOrderDetailDto(
    Guid Id,
    string PoNumber,
    Guid VendorId,
    string VendorCode,
    string VendorName,
    DateOnly OrderDate,
    string Status,
    string? Notes,
    Guid? SubmittedBy,
    Guid? ApprovedBy,
    DateTimeOffset? ApprovedAt,
    string? RejectionReason,
    IReadOnlyList<PurchaseOrderItemDto> Items,
    DateTimeOffset CreatedAt,
    string CreatedBy,
    DateTimeOffset UpdatedAt,
    string UpdatedBy);

public sealed class PurchaseOrderItemRequestValidator : AbstractValidator<PurchaseOrderItemRequest>
{
    public PurchaseOrderItemRequestValidator()
    {
        RuleFor(x => x.MaterialId).NotEmpty();
        RuleFor(x => x.WarehouseId).NotEmpty();
        RuleFor(x => x.OrderedQty).GreaterThan(0m);
        RuleFor(x => x.UnitPrice).GreaterThanOrEqualTo(0m);
    }
}

public sealed class CreatePurchaseOrderRequestValidator : AbstractValidator<CreatePurchaseOrderRequest>
{
    public CreatePurchaseOrderRequestValidator()
    {
        RuleFor(x => x.VendorId).NotEmpty();
        RuleFor(x => x.OrderDate).NotEmpty();
        RuleFor(x => x.Notes).MaximumLength(1000).When(x => x.Notes is not null);
        RuleFor(x => x.Items).NotNull();
        RuleForEach(x => x.Items).SetValidator(new PurchaseOrderItemRequestValidator());
    }
}

public sealed class UpdatePurchaseOrderRequestValidator : AbstractValidator<UpdatePurchaseOrderRequest>
{
    public UpdatePurchaseOrderRequestValidator()
    {
        RuleFor(x => x.VendorId).NotEmpty();
        RuleFor(x => x.OrderDate).NotEmpty();
        RuleFor(x => x.Notes).MaximumLength(1000).When(x => x.Notes is not null);
        RuleFor(x => x.Items).NotNull();
        RuleForEach(x => x.Items).SetValidator(new PurchaseOrderItemRequestValidator());
    }
}

public sealed class RejectPurchaseOrderRequestValidator : AbstractValidator<RejectPurchaseOrderRequest>
{
    public RejectPurchaseOrderRequestValidator()
    {
        RuleFor(x => x.Reason)
            .NotEmpty()
            .MaximumLength(500);
    }
}

public sealed class PurchaseOrderQueryValidator : AbstractValidator<PurchaseOrderQuery>
{
    public PurchaseOrderQueryValidator()
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        RuleFor(x => x.ToDate)
            .GreaterThanOrEqualTo(x => x.FromDate!.Value)
            .When(x => x.FromDate.HasValue && x.ToDate.HasValue)
            .WithMessage("ToDate must be greater than or equal to FromDate.");
    }
}

public interface IPurchaseOrderService
{
    Task<PagedResponse<PurchaseOrderSummaryDto>> GetPagedAsync(
        PurchaseOrderQuery query,
        CancellationToken cancellationToken = default);
    Task<PurchaseOrderDetailDto> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<PurchaseOrderDetailDto> CreateAsync(
        CreatePurchaseOrderRequest request,
        CancellationToken cancellationToken = default);
    Task<PurchaseOrderDetailDto> UpdateAsync(
        Guid id,
        UpdatePurchaseOrderRequest request,
        CancellationToken cancellationToken = default);
    Task<PurchaseOrderDetailDto> SubmitAsync(Guid id, CancellationToken cancellationToken = default);
    Task<PurchaseOrderDetailDto> ApproveAsync(Guid id, CancellationToken cancellationToken = default);
    Task<PurchaseOrderDetailDto> RejectAsync(
        Guid id,
        RejectPurchaseOrderRequest request,
        CancellationToken cancellationToken = default);
    Task<PurchaseOrderDetailDto> ReopenAsync(Guid id, CancellationToken cancellationToken = default);
    Task<PurchaseOrderDetailDto> CancelAsync(Guid id, CancellationToken cancellationToken = default);
}

public sealed class PurchaseOrderService : IPurchaseOrderService
{
    private readonly IPurchaseOrderRepository _purchaseOrderRepository;
    private readonly IVendorRepository _vendorRepository;
    private readonly IMaterialRepository _materialRepository;
    private readonly IWarehouseRepository _warehouseRepository;
    private readonly IDocumentNumberGenerator _documentNumberGenerator;
    private readonly ICurrentUserService _currentUserService;
    private readonly IDateTimeProvider _dateTimeProvider;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IValidator<PurchaseOrderQuery> _queryValidator;
    private readonly IValidator<CreatePurchaseOrderRequest> _createValidator;
    private readonly IValidator<UpdatePurchaseOrderRequest> _updateValidator;
    private readonly IValidator<RejectPurchaseOrderRequest> _rejectValidator;

    public PurchaseOrderService(
        IPurchaseOrderRepository purchaseOrderRepository,
        IVendorRepository vendorRepository,
        IMaterialRepository materialRepository,
        IWarehouseRepository warehouseRepository,
        IDocumentNumberGenerator documentNumberGenerator,
        ICurrentUserService currentUserService,
        IDateTimeProvider dateTimeProvider,
        IUnitOfWork unitOfWork,
        IValidator<PurchaseOrderQuery> queryValidator,
        IValidator<CreatePurchaseOrderRequest> createValidator,
        IValidator<UpdatePurchaseOrderRequest> updateValidator,
        IValidator<RejectPurchaseOrderRequest> rejectValidator)
    {
        _purchaseOrderRepository = purchaseOrderRepository;
        _vendorRepository = vendorRepository;
        _materialRepository = materialRepository;
        _warehouseRepository = warehouseRepository;
        _documentNumberGenerator = documentNumberGenerator;
        _currentUserService = currentUserService;
        _dateTimeProvider = dateTimeProvider;
        _unitOfWork = unitOfWork;
        _queryValidator = queryValidator;
        _createValidator = createValidator;
        _updateValidator = updateValidator;
        _rejectValidator = rejectValidator;
    }

    public async Task<PagedResponse<PurchaseOrderSummaryDto>> GetPagedAsync(
        PurchaseOrderQuery query,
        CancellationToken cancellationToken = default)
    {
        await _queryValidator.ValidateAndThrowAsync(query, cancellationToken);

        var (items, totalCount) = await _purchaseOrderRepository.GetPagedAsync(query, cancellationToken);
        return new PagedResponse<PurchaseOrderSummaryDto>(items, query.Page, query.PageSize, totalCount);
    }

    public async Task<PurchaseOrderDetailDto> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return await _purchaseOrderRepository.GetDetailByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException(nameof(PurchaseOrder), id);
    }

    public async Task<PurchaseOrderDetailDto> CreateAsync(
        CreatePurchaseOrderRequest request,
        CancellationToken cancellationToken = default)
    {
        await _createValidator.ValidateAndThrowAsync(request, cancellationToken);

        await EnsureReferencesExistAsync(request.VendorId, request.Items, cancellationToken);

        var poNumber = await _documentNumberGenerator.GeneratePoNumberAsync(cancellationToken);
        var drafts = request.Items
            .Select(i => new PurchaseOrderItemDraft(i.MaterialId, i.OrderedQty, i.UnitPrice, i.WarehouseId))
            .ToList();

        var purchaseOrder = new PurchaseOrder(poNumber, request.VendorId, request.OrderDate, request.Notes, drafts);

        await _purchaseOrderRepository.AddAsync(purchaseOrder, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return await GetByIdAsync(purchaseOrder.Id, cancellationToken);
    }

    public async Task<PurchaseOrderDetailDto> UpdateAsync(
        Guid id,
        UpdatePurchaseOrderRequest request,
        CancellationToken cancellationToken = default)
    {
        await _updateValidator.ValidateAndThrowAsync(request, cancellationToken);

        var purchaseOrder = await _purchaseOrderRepository.GetByIdWithItemsAsync(id, cancellationToken)
            ?? throw new NotFoundException(nameof(PurchaseOrder), id);

        if (purchaseOrder.Status != PurchaseOrderStatus.Draft)
        {
            throw new DomainConflictException(
                $"Purchase order '{purchaseOrder.PoNumber}' can only be updated in Draft status (current status: {purchaseOrder.Status}).");
        }

        await EnsureReferencesExistAsync(request.VendorId, request.Items, cancellationToken);

        var drafts = request.Items
            .Select(i => new PurchaseOrderItemDraft(i.MaterialId, i.OrderedQty, i.UnitPrice, i.WarehouseId))
            .ToList();

        await _unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            await _purchaseOrderRepository.DeleteItemsByPurchaseOrderIdAsync(purchaseOrder.Id, ct);
            purchaseOrder.UpdateDraft(request.VendorId, request.OrderDate, request.Notes, drafts);
            await _purchaseOrderRepository.AddItemsAsync(purchaseOrder.Items, ct);
            await _unitOfWork.SaveChangesAsync(ct);
        }, cancellationToken);

        return await GetByIdAsync(purchaseOrder.Id, cancellationToken);
    }

    public async Task<PurchaseOrderDetailDto> SubmitAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var userId = RequireCurrentUserId();

        var purchaseOrder = await _purchaseOrderRepository.GetByIdWithItemsAsync(id, cancellationToken)
            ?? throw new NotFoundException(nameof(PurchaseOrder), id);

        if (purchaseOrder.Status != PurchaseOrderStatus.Draft)
        {
            throw new DomainConflictException(
                $"Purchase order '{purchaseOrder.PoNumber}' can only be submitted from Draft status (current status: {purchaseOrder.Status}).");
        }

        if (purchaseOrder.Items.Count == 0)
        {
            throw new DomainValidationException(
                $"Purchase order '{purchaseOrder.PoNumber}' must contain at least one item before submission.");
        }

        var vendor = await _vendorRepository.GetByIdAsync(purchaseOrder.VendorId, cancellationToken)
            ?? throw new NotFoundException(nameof(Vendor), purchaseOrder.VendorId);

        if (!vendor.IsActive)
        {
            throw new DomainConflictException(
                $"Vendor '{vendor.Code}' is inactive and cannot be used to submit purchase order '{purchaseOrder.PoNumber}'.");
        }

        var materialIds = purchaseOrder.Items.Select(i => i.MaterialId).Distinct().ToList();
        var materials = await _materialRepository.GetByIdsAsync(materialIds, cancellationToken);
        var inactiveMaterial = materials.FirstOrDefault(m => !m.IsActive);
        if (inactiveMaterial is not null)
        {
            throw new DomainConflictException(
                $"Material '{inactiveMaterial.Code}' is inactive and cannot be used to submit purchase order '{purchaseOrder.PoNumber}'.");
        }

        var warehouseIds = purchaseOrder.Items.Select(i => i.WarehouseId).Distinct().ToList();
        var warehouses = await _warehouseRepository.GetByIdsAsync(warehouseIds, cancellationToken);
        var inactiveWarehouse = warehouses.FirstOrDefault(w => !w.IsActive);
        if (inactiveWarehouse is not null)
        {
            throw new DomainConflictException(
                $"Warehouse '{inactiveWarehouse.Code}' is inactive and cannot be used to submit purchase order '{purchaseOrder.PoNumber}'.");
        }

        purchaseOrder.Submit(userId);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return await GetByIdAsync(purchaseOrder.Id, cancellationToken);
    }

    public async Task<PurchaseOrderDetailDto> ApproveAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var userId = RequireCurrentUserId();

        var purchaseOrder = await _purchaseOrderRepository.GetByIdWithItemsAsync(id, cancellationToken)
            ?? throw new NotFoundException(nameof(PurchaseOrder), id);

        purchaseOrder.Approve(userId, _dateTimeProvider.UtcNow);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return await GetByIdAsync(purchaseOrder.Id, cancellationToken);
    }

    public async Task<PurchaseOrderDetailDto> RejectAsync(
        Guid id,
        RejectPurchaseOrderRequest request,
        CancellationToken cancellationToken = default)
    {
        await _rejectValidator.ValidateAndThrowAsync(request, cancellationToken);

        var userId = RequireCurrentUserId();

        var purchaseOrder = await _purchaseOrderRepository.GetByIdWithItemsAsync(id, cancellationToken)
            ?? throw new NotFoundException(nameof(PurchaseOrder), id);

        purchaseOrder.Reject(userId, request.Reason);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return await GetByIdAsync(purchaseOrder.Id, cancellationToken);
    }

    public async Task<PurchaseOrderDetailDto> ReopenAsync(Guid id, CancellationToken cancellationToken = default)
    {
        _ = RequireCurrentUserId();

        var purchaseOrder = await _purchaseOrderRepository.GetByIdWithItemsAsync(id, cancellationToken)
            ?? throw new NotFoundException(nameof(PurchaseOrder), id);

        purchaseOrder.Reopen();
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return await GetByIdAsync(purchaseOrder.Id, cancellationToken);
    }

    public async Task<PurchaseOrderDetailDto> CancelAsync(Guid id, CancellationToken cancellationToken = default)
    {
        _ = RequireCurrentUserId();

        var purchaseOrder = await _purchaseOrderRepository.GetByIdWithItemsAsync(id, cancellationToken)
            ?? throw new NotFoundException(nameof(PurchaseOrder), id);

        var hasGoodsReceipts = await _purchaseOrderRepository.HasGoodsReceiptsAsync(purchaseOrder.Id, cancellationToken);
        purchaseOrder.Cancel(hasGoodsReceipts);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return await GetByIdAsync(purchaseOrder.Id, cancellationToken);
    }

    private Guid RequireCurrentUserId()
    {
        return _currentUserService.UserId
            ?? throw new UnauthorizedException("Authenticated user id claim is missing.");
    }

    private async Task EnsureReferencesExistAsync(
        Guid vendorId,
        IReadOnlyList<PurchaseOrderItemRequest> items,
        CancellationToken cancellationToken)
    {
        var vendor = await _vendorRepository.GetByIdAsync(vendorId, cancellationToken);
        if (vendor is null)
        {
            throw new NotFoundException(nameof(Vendor), vendorId);
        }

        if (items.Count == 0)
        {
            return;
        }

        var materialIds = items.Select(i => i.MaterialId).Distinct().ToList();
        var existingMaterials = await _materialRepository.GetByIdsAsync(materialIds, cancellationToken);
        var existingMaterialSet = existingMaterials.Select(m => m.Id).ToHashSet();
        var missingMaterialId = materialIds.FirstOrDefault(id => !existingMaterialSet.Contains(id));
        if (missingMaterialId != Guid.Empty)
        {
            throw new NotFoundException(nameof(Material), missingMaterialId);
        }

        var warehouseIds = items.Select(i => i.WarehouseId).Distinct().ToList();
        var existingWarehouses = await _warehouseRepository.GetByIdsAsync(warehouseIds, cancellationToken);
        var existingWarehouseSet = existingWarehouses.Select(w => w.Id).ToHashSet();
        var missingWarehouseId = warehouseIds.FirstOrDefault(id => !existingWarehouseSet.Contains(id));
        if (missingWarehouseId != Guid.Empty)
        {
            throw new NotFoundException(nameof(Warehouse), missingWarehouseId);
        }
    }
}

