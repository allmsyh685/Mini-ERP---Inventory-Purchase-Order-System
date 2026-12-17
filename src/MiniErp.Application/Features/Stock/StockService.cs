using FluentValidation;
using MiniErp.Application.Common.Interfaces;
using MiniErp.Application.Common.Interfaces.Repositories;
using MiniErp.Application.Common.Models;
using MiniErp.Domain.Entities;
using MiniErp.Domain.Enums;
using MiniErp.Domain.Exceptions;

namespace MiniErp.Application.Features.Stock;

public sealed record GoodsIssueRequest(
    Guid MaterialId,
    Guid WarehouseId,
    decimal Quantity,
    string? Notes);

public sealed record GoodsIssueResponse(
    Guid MovementId,
    Guid ReferenceId,
    Guid MaterialId,
    Guid WarehouseId,
    decimal IssuedQuantity,
    decimal RemainingBalance,
    DateTimeOffset PostedAt);

public sealed class StockBalanceQuery
{
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 20;
    public Guid? MaterialId { get; init; }
    public Guid? WarehouseId { get; init; }
    public string? Search { get; init; }
}

public sealed record StockBalanceDto(
    Guid Id,
    Guid MaterialId,
    string MaterialCode,
    string MaterialDescription,
    string BaseUom,
    Guid WarehouseId,
    string WarehouseCode,
    string WarehouseName,
    decimal Quantity,
    DateTimeOffset UpdatedAt);

public sealed class StockMovementQuery
{
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 20;
    public Guid? MaterialId { get; init; }
    public Guid? WarehouseId { get; init; }
    public MovementType? MovementType { get; init; }
    public DateTimeOffset? FromDate { get; init; }
    public DateTimeOffset? ToDate { get; init; }
}

public sealed record StockMovementDto(
    Guid Id,
    Guid MaterialId,
    string MaterialCode,
    string MaterialDescription,
    Guid WarehouseId,
    string WarehouseCode,
    string WarehouseName,
    int MovementType,
    string MovementTypeName,
    decimal Quantity,
    string ReferenceType,
    Guid ReferenceId,
    DateTimeOffset PostedAt,
    Guid PostedBy);

public sealed class GoodsIssueRequestValidator : AbstractValidator<GoodsIssueRequest>
{
    public GoodsIssueRequestValidator()
    {
        RuleFor(x => x.MaterialId).NotEmpty();
        RuleFor(x => x.WarehouseId).NotEmpty();
        RuleFor(x => x.Quantity).GreaterThan(0m);
        RuleFor(x => x.Notes).MaximumLength(500).When(x => x.Notes is not null);
    }
}

public sealed class StockBalanceQueryValidator : AbstractValidator<StockBalanceQuery>
{
    public StockBalanceQueryValidator()
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        RuleFor(x => x.Search).MaximumLength(100).When(x => x.Search is not null);
    }
}

public sealed class StockMovementQueryValidator : AbstractValidator<StockMovementQuery>
{
    public StockMovementQueryValidator()
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        RuleFor(x => x.ToDate)
            .GreaterThanOrEqualTo(x => x.FromDate!.Value)
            .When(x => x.FromDate.HasValue && x.ToDate.HasValue)
            .WithMessage("ToDate must be greater than or equal to FromDate.");
    }
}

public interface IStockService
{
    Task<GoodsIssueResponse> PostGoodsIssueAsync(
        GoodsIssueRequest request,
        CancellationToken cancellationToken = default);
    Task<PagedResponse<StockBalanceDto>> GetBalancesAsync(
        StockBalanceQuery query,
        CancellationToken cancellationToken = default);
    Task<PagedResponse<StockMovementDto>> GetMovementsAsync(
        StockMovementQuery query,
        CancellationToken cancellationToken = default);
}

public sealed class StockService : IStockService
{
    private readonly IStockRepository _stockRepository;
    private readonly IMaterialRepository _materialRepository;
    private readonly IWarehouseRepository _warehouseRepository;
    private readonly ICurrentUserService _currentUserService;
    private readonly IDateTimeProvider _dateTimeProvider;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IValidator<GoodsIssueRequest> _goodsIssueValidator;
    private readonly IValidator<StockBalanceQuery> _balanceQueryValidator;
    private readonly IValidator<StockMovementQuery> _movementQueryValidator;

    public StockService(
        IStockRepository stockRepository,
        IMaterialRepository materialRepository,
        IWarehouseRepository warehouseRepository,
        ICurrentUserService currentUserService,
        IDateTimeProvider dateTimeProvider,
        IUnitOfWork unitOfWork,
        IValidator<GoodsIssueRequest> goodsIssueValidator,
        IValidator<StockBalanceQuery> balanceQueryValidator,
        IValidator<StockMovementQuery> movementQueryValidator)
    {
        _stockRepository = stockRepository;
        _materialRepository = materialRepository;
        _warehouseRepository = warehouseRepository;
        _currentUserService = currentUserService;
        _dateTimeProvider = dateTimeProvider;
        _unitOfWork = unitOfWork;
        _goodsIssueValidator = goodsIssueValidator;
        _balanceQueryValidator = balanceQueryValidator;
        _movementQueryValidator = movementQueryValidator;
    }

    public async Task<GoodsIssueResponse> PostGoodsIssueAsync(
        GoodsIssueRequest request,
        CancellationToken cancellationToken = default)
    {
        await _goodsIssueValidator.ValidateAndThrowAsync(request, cancellationToken);

        var userId = _currentUserService.UserId
            ?? throw new UnauthorizedException("Authenticated user id claim is missing.");

        var material = await _materialRepository.GetByIdAsync(request.MaterialId, cancellationToken)
            ?? throw new NotFoundException(nameof(Material), request.MaterialId);

        var warehouse = await _warehouseRepository.GetByIdAsync(request.WarehouseId, cancellationToken)
            ?? throw new NotFoundException(nameof(Warehouse), request.WarehouseId);

        var referenceId = Guid.NewGuid();
        GoodsIssueResponse? response = null;

        await _unitOfWork.ExecuteWithOptimisticConcurrencyRetryAsync(async ct =>
        {
            var utcNow = _dateTimeProvider.UtcNow;

            var balance = await _stockRepository.GetBalanceAsync(request.MaterialId, request.WarehouseId, ct);
            if (balance is null)
            {
                throw new DomainConflictException(
                    $"Insufficient stock balance for material '{material.Code}' in warehouse '{warehouse.Code}'. Available: 0, requested: {request.Quantity}.");
            }

            balance.Decrease(request.Quantity);

            var movement = StockMovement.CreateGoodsIssue(
                request.MaterialId,
                request.WarehouseId,
                request.Quantity,
                referenceId,
                utcNow,
                userId);

            await _stockRepository.AddMovementAsync(movement, ct);
            await _unitOfWork.SaveChangesAsync(ct);

            response = new GoodsIssueResponse(
                movement.Id,
                referenceId,
                request.MaterialId,
                request.WarehouseId,
                request.Quantity,
                balance.Quantity,
                utcNow);
        }, maxRetries: 3, cancellationToken: cancellationToken);

        return response!;
    }

    public async Task<PagedResponse<StockBalanceDto>> GetBalancesAsync(
        StockBalanceQuery query,
        CancellationToken cancellationToken = default)
    {
        await _balanceQueryValidator.ValidateAndThrowAsync(query, cancellationToken);

        var (items, totalCount) = await _stockRepository.GetBalancesPagedAsync(query, cancellationToken);
        return new PagedResponse<StockBalanceDto>(items, query.Page, query.PageSize, totalCount);
    }

    public async Task<PagedResponse<StockMovementDto>> GetMovementsAsync(
        StockMovementQuery query,
        CancellationToken cancellationToken = default)
    {
        await _movementQueryValidator.ValidateAndThrowAsync(query, cancellationToken);

        var (items, totalCount) = await _stockRepository.GetMovementsPagedAsync(query, cancellationToken);
        return new PagedResponse<StockMovementDto>(items, query.Page, query.PageSize, totalCount);
    }
}
