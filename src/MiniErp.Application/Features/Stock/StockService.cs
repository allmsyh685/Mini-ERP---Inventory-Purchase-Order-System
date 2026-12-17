using FluentValidation;
using MiniErp.Application.Common.Interfaces;
using MiniErp.Application.Common.Interfaces.Repositories;
using MiniErp.Domain.Entities;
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

public interface IStockService
{
    Task<GoodsIssueResponse> PostGoodsIssueAsync(
        GoodsIssueRequest request,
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

    public StockService(
        IStockRepository stockRepository,
        IMaterialRepository materialRepository,
        IWarehouseRepository warehouseRepository,
        ICurrentUserService currentUserService,
        IDateTimeProvider dateTimeProvider,
        IUnitOfWork unitOfWork,
        IValidator<GoodsIssueRequest> goodsIssueValidator)
    {
        _stockRepository = stockRepository;
        _materialRepository = materialRepository;
        _warehouseRepository = warehouseRepository;
        _currentUserService = currentUserService;
        _dateTimeProvider = dateTimeProvider;
        _unitOfWork = unitOfWork;
        _goodsIssueValidator = goodsIssueValidator;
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
}

