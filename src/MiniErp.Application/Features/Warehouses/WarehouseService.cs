using FluentValidation;
using MiniErp.Application.Common.Interfaces;
using MiniErp.Application.Common.Interfaces.Repositories;
using MiniErp.Application.Common.Models;
using MiniErp.Domain.Entities;
using MiniErp.Domain.Exceptions;

namespace MiniErp.Application.Features.Warehouses;

public sealed record WarehouseDto(
    Guid Id,
    string Code,
    string Name,
    bool IsActive,
    DateTimeOffset CreatedAt,
    string CreatedBy,
    DateTimeOffset UpdatedAt,
    string UpdatedBy);

public sealed record CreateWarehouseRequest(
    string Code,
    string Name);

public sealed record UpdateWarehouseRequest(
    string Name);

public sealed class CreateWarehouseRequestValidator : AbstractValidator<CreateWarehouseRequest>
{
    public CreateWarehouseRequestValidator()
    {
        RuleFor(x => x.Code)
            .NotEmpty()
            .MaximumLength(50)
            .Matches("^[A-Za-z0-9_-]+$")
            .WithMessage("Code may only contain letters, digits, hyphens, and underscores.");

        RuleFor(x => x.Name)
            .NotEmpty()
            .MaximumLength(200);
    }
}

public sealed class UpdateWarehouseRequestValidator : AbstractValidator<UpdateWarehouseRequest>
{
    public UpdateWarehouseRequestValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty()
            .MaximumLength(200);
    }
}

public interface IWarehouseService
{
    Task<PagedResponse<WarehouseDto>> GetPagedAsync(MasterDataQuery query, CancellationToken cancellationToken = default);
    Task<WarehouseDto> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<WarehouseDto> CreateAsync(CreateWarehouseRequest request, CancellationToken cancellationToken = default);
    Task<WarehouseDto> UpdateAsync(Guid id, UpdateWarehouseRequest request, CancellationToken cancellationToken = default);
    Task DeactivateAsync(Guid id, CancellationToken cancellationToken = default);
}

public sealed class WarehouseService : IWarehouseService
{
    private readonly IWarehouseRepository _warehouseRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IValidator<MasterDataQuery> _queryValidator;
    private readonly IValidator<CreateWarehouseRequest> _createValidator;
    private readonly IValidator<UpdateWarehouseRequest> _updateValidator;

    public WarehouseService(
        IWarehouseRepository warehouseRepository,
        IUnitOfWork unitOfWork,
        IValidator<MasterDataQuery> queryValidator,
        IValidator<CreateWarehouseRequest> createValidator,
        IValidator<UpdateWarehouseRequest> updateValidator)
    {
        _warehouseRepository = warehouseRepository;
        _unitOfWork = unitOfWork;
        _queryValidator = queryValidator;
        _createValidator = createValidator;
        _updateValidator = updateValidator;
    }

    public async Task<PagedResponse<WarehouseDto>> GetPagedAsync(
        MasterDataQuery query,
        CancellationToken cancellationToken = default)
    {
        await _queryValidator.ValidateAndThrowAsync(query, cancellationToken);

        var (items, totalCount) = await _warehouseRepository.GetPagedAsync(query, cancellationToken);
        var dtos = items.Select(MapToDto).ToList();

        return new PagedResponse<WarehouseDto>(dtos, query.Page, query.PageSize, totalCount);
    }

    public async Task<WarehouseDto> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var warehouse = await _warehouseRepository.GetByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException(nameof(Warehouse), id);

        return MapToDto(warehouse);
    }

    public async Task<WarehouseDto> CreateAsync(
        CreateWarehouseRequest request,
        CancellationToken cancellationToken = default)
    {
        await _createValidator.ValidateAndThrowAsync(request, cancellationToken);

        var normalizedCode = request.Code.Trim().ToUpperInvariant();
        if (await _warehouseRepository.ExistsByCodeAsync(normalizedCode, cancellationToken))
        {
            throw new DomainConflictException($"Warehouse with code '{normalizedCode}' already exists.");
        }

        var warehouse = new Warehouse(normalizedCode, request.Name);

        await _warehouseRepository.AddAsync(warehouse, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return MapToDto(warehouse);
    }

    public async Task<WarehouseDto> UpdateAsync(
        Guid id,
        UpdateWarehouseRequest request,
        CancellationToken cancellationToken = default)
    {
        await _updateValidator.ValidateAndThrowAsync(request, cancellationToken);

        var warehouse = await _warehouseRepository.GetByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException(nameof(Warehouse), id);

        warehouse.Update(request.Name);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return MapToDto(warehouse);
    }

    public async Task DeactivateAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var warehouse = await _warehouseRepository.GetByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException(nameof(Warehouse), id);

        if (!warehouse.IsActive)
        {
            return;
        }

        warehouse.Deactivate();
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    private static WarehouseDto MapToDto(Warehouse warehouse) => new(
        warehouse.Id,
        warehouse.Code,
        warehouse.Name,
        warehouse.IsActive,
        warehouse.CreatedAt,
        warehouse.CreatedBy,
        warehouse.UpdatedAt,
        warehouse.UpdatedBy);
}

