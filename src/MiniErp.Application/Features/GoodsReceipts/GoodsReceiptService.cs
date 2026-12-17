using FluentValidation;
using MiniErp.Application.Common.Interfaces;
using MiniErp.Application.Common.Interfaces.Repositories;
using MiniErp.Application.Common.Models;
using MiniErp.Domain.Entities;
using MiniErp.Domain.Enums;
using MiniErp.Domain.Exceptions;

namespace MiniErp.Application.Features.GoodsReceipts;

public sealed record PostGoodsReceiptItemRequest(
    Guid PoItemId,
    decimal ReceivedQty);

public sealed record PostGoodsReceiptRequest(
    Guid PoId,
    DateOnly? PostingDate,
    string? DeliveryNote,
    IReadOnlyList<PostGoodsReceiptItemRequest> Items);

public sealed class GoodsReceiptQuery
{
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 20;
    public Guid? PoId { get; init; }
    public DateOnly? FromDate { get; init; }
    public DateOnly? ToDate { get; init; }
}

public sealed record GoodsReceiptSummaryDto(
    Guid Id,
    string GrNumber,
    Guid PoId,
    string PoNumber,
    DateOnly PostingDate,
    string? DeliveryNote,
    Guid PostedBy,
    int ItemCount,
    decimal TotalReceivedQty,
    DateTimeOffset CreatedAt,
    string CreatedBy);

public sealed record GoodsReceiptItemDto(
    Guid Id,
    Guid PoItemId,
    int LineNo,
    Guid MaterialId,
    string MaterialCode,
    string MaterialDescription,
    Guid WarehouseId,
    string WarehouseCode,
    decimal ReceivedQty);

public sealed record GoodsReceiptDetailDto(
    Guid Id,
    string GrNumber,
    Guid PoId,
    string PoNumber,
    string PoStatus,
    DateOnly PostingDate,
    string? DeliveryNote,
    Guid PostedBy,
    IReadOnlyList<GoodsReceiptItemDto> Items,
    DateTimeOffset CreatedAt,
    string CreatedBy);

public sealed class PostGoodsReceiptItemRequestValidator : AbstractValidator<PostGoodsReceiptItemRequest>
{
    public PostGoodsReceiptItemRequestValidator()
    {
        RuleFor(x => x.PoItemId).NotEmpty();
        RuleFor(x => x.ReceivedQty).GreaterThan(0m);
    }
}

public sealed class PostGoodsReceiptRequestValidator : AbstractValidator<PostGoodsReceiptRequest>
{
    public PostGoodsReceiptRequestValidator()
    {
        RuleFor(x => x.PoId).NotEmpty();
        RuleFor(x => x.DeliveryNote).MaximumLength(200).When(x => x.DeliveryNote is not null);
        RuleFor(x => x.Items)
            .NotEmpty()
            .WithMessage("At least one goods receipt item is required.")
            .Must(items => items is null || items.Select(i => i.PoItemId).Distinct().Count() == items.Count)
            .WithMessage("Duplicate purchase order item IDs are not allowed in the same goods receipt.");
        RuleForEach(x => x.Items).SetValidator(new PostGoodsReceiptItemRequestValidator());
    }
}

public sealed class GoodsReceiptQueryValidator : AbstractValidator<GoodsReceiptQuery>
{
    public GoodsReceiptQueryValidator()
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        RuleFor(x => x.ToDate)
            .GreaterThanOrEqualTo(x => x.FromDate!.Value)
            .When(x => x.FromDate.HasValue && x.ToDate.HasValue)
            .WithMessage("ToDate must be greater than or equal to FromDate.");
    }
}

public interface IGoodsReceiptService
{
    Task<PagedResponse<GoodsReceiptSummaryDto>> GetPagedAsync(
        GoodsReceiptQuery query,
        CancellationToken cancellationToken = default);
    Task<GoodsReceiptDetailDto> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<GoodsReceiptDetailDto> PostAsync(
        PostGoodsReceiptRequest request,
        CancellationToken cancellationToken = default);
}

public sealed class GoodsReceiptService : IGoodsReceiptService
{
    private readonly IGoodsReceiptRepository _goodsReceiptRepository;
    private readonly IPurchaseOrderRepository _purchaseOrderRepository;
    private readonly IStockRepository _stockRepository;
    private readonly IDocumentNumberGenerator _documentNumberGenerator;
    private readonly ICurrentUserService _currentUserService;
    private readonly IDateTimeProvider _dateTimeProvider;
    private readonly IProcurementSettings _procurementSettings;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IValidator<GoodsReceiptQuery> _queryValidator;
    private readonly IValidator<PostGoodsReceiptRequest> _postValidator;

    public GoodsReceiptService(
        IGoodsReceiptRepository goodsReceiptRepository,
        IPurchaseOrderRepository purchaseOrderRepository,
        IStockRepository stockRepository,
        IDocumentNumberGenerator documentNumberGenerator,
        ICurrentUserService currentUserService,
        IDateTimeProvider dateTimeProvider,
        IProcurementSettings procurementSettings,
        IUnitOfWork unitOfWork,
        IValidator<GoodsReceiptQuery> queryValidator,
        IValidator<PostGoodsReceiptRequest> postValidator)
    {
        _goodsReceiptRepository = goodsReceiptRepository;
        _purchaseOrderRepository = purchaseOrderRepository;
        _stockRepository = stockRepository;
        _documentNumberGenerator = documentNumberGenerator;
        _currentUserService = currentUserService;
        _dateTimeProvider = dateTimeProvider;
        _procurementSettings = procurementSettings;
        _unitOfWork = unitOfWork;
        _queryValidator = queryValidator;
        _postValidator = postValidator;
    }

    public async Task<PagedResponse<GoodsReceiptSummaryDto>> GetPagedAsync(
        GoodsReceiptQuery query,
        CancellationToken cancellationToken = default)
    {
        await _queryValidator.ValidateAndThrowAsync(query, cancellationToken);

        var (items, totalCount) = await _goodsReceiptRepository.GetPagedAsync(query, cancellationToken);
        return new PagedResponse<GoodsReceiptSummaryDto>(items, query.Page, query.PageSize, totalCount);
    }

    public async Task<GoodsReceiptDetailDto> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return await _goodsReceiptRepository.GetDetailByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException(nameof(GoodsReceipt), id);
    }

    public async Task<GoodsReceiptDetailDto> PostAsync(
        PostGoodsReceiptRequest request,
        CancellationToken cancellationToken = default)
    {
        await _postValidator.ValidateAndThrowAsync(request, cancellationToken);

        var userId = _currentUserService.UserId
            ?? throw new UnauthorizedException("Authenticated user id claim is missing.");

        // Pre-validate PO existence & status (read-only) before consuming a GR document sequence number
        var preCheckPo = await _purchaseOrderRepository.GetDetailByIdAsync(request.PoId, cancellationToken)
            ?? throw new NotFoundException(nameof(PurchaseOrder), request.PoId);

        if (preCheckPo.Status is not (nameof(PurchaseOrderStatus.Approved) or nameof(PurchaseOrderStatus.PartiallyReceived)))
        {
            throw new DomainConflictException(
                $"Goods receipt can only be posted against Approved or PartiallyReceived purchase orders (current status: {preCheckPo.Status}).");
        }

        var grNumber = await _documentNumberGenerator.GenerateGrNumberAsync(cancellationToken);
        var createdGrId = Guid.Empty;

        await _unitOfWork.ExecuteWithOptimisticConcurrencyRetryAsync(async ct =>
        {
            var utcNow = _dateTimeProvider.UtcNow;
            var postingDate = request.PostingDate ?? DateOnly.FromDateTime(utcNow.UtcDateTime);

            var purchaseOrder = await _purchaseOrderRepository.GetByIdWithItemsAsync(request.PoId, ct)
                ?? throw new NotFoundException(nameof(PurchaseOrder), request.PoId);

            if (purchaseOrder.Status is not (PurchaseOrderStatus.Approved or PurchaseOrderStatus.PartiallyReceived))
            {
                throw new DomainConflictException(
                    $"Goods receipt can only be posted against Approved or PartiallyReceived purchase orders (current status: {purchaseOrder.Status}).");
            }

            var goodsReceipt = new GoodsReceipt(
                grNumber,
                purchaseOrder.Id,
                postingDate,
                request.DeliveryNote,
                userId);

            var localBalances = new Dictionary<(Guid MaterialId, Guid WarehouseId), StockBalance>();

            foreach (var reqItem in request.Items)
            {
                var poItem = purchaseOrder.Items.FirstOrDefault(i => i.Id == reqItem.PoItemId)
                    ?? throw new NotFoundException(nameof(PurchaseOrderItem), reqItem.PoItemId);

                // BR-07 & BR-09: validate over-delivery tolerance and auto-update PO status
                purchaseOrder.RecordReceipt(
                    reqItem.PoItemId,
                    reqItem.ReceivedQty,
                    _procurementSettings.OverDeliveryTolerancePercent);

                goodsReceipt.AddItem(reqItem.PoItemId, reqItem.ReceivedQty);

                var balanceKey = (poItem.MaterialId, poItem.WarehouseId);
                if (!localBalances.TryGetValue(balanceKey, out var balance))
                {
                    balance = await _stockRepository.GetBalanceAsync(poItem.MaterialId, poItem.WarehouseId, ct);
                    if (balance is null)
                    {
                        balance = new StockBalance(poItem.MaterialId, poItem.WarehouseId, 0m);
                        await _stockRepository.AddBalanceAsync(balance, ct);
                    }

                    localBalances[balanceKey] = balance;
                }

                balance.Increase(reqItem.ReceivedQty);

                var movement = StockMovement.CreateGoodsReceipt(
                    poItem.MaterialId,
                    poItem.WarehouseId,
                    reqItem.ReceivedQty,
                    goodsReceipt.Id,
                    utcNow,
                    userId);

                await _stockRepository.AddMovementAsync(movement, ct);
            }

            await _goodsReceiptRepository.AddAsync(goodsReceipt, ct);
            await _unitOfWork.SaveChangesAsync(ct);
            createdGrId = goodsReceipt.Id;
        }, maxRetries: 3, cancellationToken: cancellationToken);

        return await GetByIdAsync(createdGrId, cancellationToken);
    }
}
