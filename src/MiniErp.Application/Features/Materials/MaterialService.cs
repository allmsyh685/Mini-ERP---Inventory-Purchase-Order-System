using FluentValidation;
using MiniErp.Application.Common.Interfaces;
using MiniErp.Application.Common.Interfaces.Repositories;
using MiniErp.Application.Common.Models;
using MiniErp.Domain.Entities;
using MiniErp.Domain.Exceptions;

namespace MiniErp.Application.Features.Materials;

public sealed record MaterialDto(
    Guid Id,
    string Code,
    string Description,
    string BaseUom,
    decimal StandardPrice,
    bool IsActive,
    DateTimeOffset CreatedAt,
    string CreatedBy,
    DateTimeOffset UpdatedAt,
    string UpdatedBy);

public sealed record CreateMaterialRequest(
    string Code,
    string Description,
    string BaseUom,
    decimal StandardPrice);

public sealed record UpdateMaterialRequest(
    string Description,
    string BaseUom,
    decimal StandardPrice);

public sealed class CreateMaterialRequestValidator : AbstractValidator<CreateMaterialRequest>
{
    public CreateMaterialRequestValidator()
    {
        RuleFor(x => x.Code)
            .NotEmpty()
            .MaximumLength(50)
            .Matches("^[A-Za-z0-9_-]+$")
            .WithMessage("Code may only contain letters, digits, hyphens, and underscores.");

        RuleFor(x => x.Description)
            .NotEmpty()
            .MaximumLength(300);

        RuleFor(x => x.BaseUom)
            .NotEmpty()
            .MaximumLength(20)
            .Matches("^[A-Za-z0-9_-]+$")
            .WithMessage("BaseUom may only contain letters, digits, hyphens, and underscores.");

        RuleFor(x => x.StandardPrice)
            .GreaterThanOrEqualTo(0m);
    }
}

public sealed class UpdateMaterialRequestValidator : AbstractValidator<UpdateMaterialRequest>
{
    public UpdateMaterialRequestValidator()
    {
        RuleFor(x => x.Description)
            .NotEmpty()
            .MaximumLength(300);

        RuleFor(x => x.BaseUom)
            .NotEmpty()
            .MaximumLength(20)
            .Matches("^[A-Za-z0-9_-]+$")
            .WithMessage("BaseUom may only contain letters, digits, hyphens, and underscores.");

        RuleFor(x => x.StandardPrice)
            .GreaterThanOrEqualTo(0m);
    }
}

public interface IMaterialService
{
    Task<PagedResponse<MaterialDto>> GetPagedAsync(MasterDataQuery query, CancellationToken cancellationToken = default);
    Task<MaterialDto> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<MaterialDto> CreateAsync(CreateMaterialRequest request, CancellationToken cancellationToken = default);
    Task<MaterialDto> UpdateAsync(Guid id, UpdateMaterialRequest request, CancellationToken cancellationToken = default);
    Task DeactivateAsync(Guid id, CancellationToken cancellationToken = default);
}

public sealed class MaterialService : IMaterialService
{
    private readonly IMaterialRepository _materialRepository;
    private readonly IPurchaseOrderRepository _purchaseOrderRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IValidator<MasterDataQuery> _queryValidator;
    private readonly IValidator<CreateMaterialRequest> _createValidator;
    private readonly IValidator<UpdateMaterialRequest> _updateValidator;

    public MaterialService(
        IMaterialRepository materialRepository,
        IPurchaseOrderRepository purchaseOrderRepository,
        IUnitOfWork unitOfWork,
        IValidator<MasterDataQuery> queryValidator,
        IValidator<CreateMaterialRequest> createValidator,
        IValidator<UpdateMaterialRequest> updateValidator)
    {
        _materialRepository = materialRepository;
        _purchaseOrderRepository = purchaseOrderRepository;
        _unitOfWork = unitOfWork;
        _queryValidator = queryValidator;
        _createValidator = createValidator;
        _updateValidator = updateValidator;
    }

    public async Task<PagedResponse<MaterialDto>> GetPagedAsync(
        MasterDataQuery query,
        CancellationToken cancellationToken = default)
    {
        await _queryValidator.ValidateAndThrowAsync(query, cancellationToken);

        var (items, totalCount) = await _materialRepository.GetPagedAsync(query, cancellationToken);
        var dtos = items.Select(MapToDto).ToList();

        return new PagedResponse<MaterialDto>(dtos, query.Page, query.PageSize, totalCount);
    }

    public async Task<MaterialDto> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var material = await _materialRepository.GetByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException(nameof(Material), id);

        return MapToDto(material);
    }

    public async Task<MaterialDto> CreateAsync(
        CreateMaterialRequest request,
        CancellationToken cancellationToken = default)
    {
        await _createValidator.ValidateAndThrowAsync(request, cancellationToken);

        var normalizedCode = request.Code.Trim().ToUpperInvariant();
        if (await _materialRepository.ExistsByCodeAsync(normalizedCode, cancellationToken))
        {
            throw new DomainConflictException($"Material with code '{normalizedCode}' already exists.");
        }

        var material = new Material(normalizedCode, request.Description, request.BaseUom, request.StandardPrice);

        await _materialRepository.AddAsync(material, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return MapToDto(material);
    }

    public async Task<MaterialDto> UpdateAsync(
        Guid id,
        UpdateMaterialRequest request,
        CancellationToken cancellationToken = default)
    {
        await _updateValidator.ValidateAndThrowAsync(request, cancellationToken);

        var material = await _materialRepository.GetByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException(nameof(Material), id);

        material.Update(request.Description, request.BaseUom, request.StandardPrice);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return MapToDto(material);
    }

    public async Task DeactivateAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var material = await _materialRepository.GetByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException(nameof(Material), id);

        if (!material.IsActive)
        {
            return;
        }

        if (await _purchaseOrderRepository.HasOpenPurchaseOrdersForMaterialAsync(id, cancellationToken))
        {
            throw new DomainConflictException(
                $"Material '{material.Code}' cannot be deactivated while referenced by open purchase orders.");
        }

        material.Deactivate();
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    private static MaterialDto MapToDto(Material material) => new(
        material.Id,
        material.Code,
        material.Description,
        material.BaseUom,
        material.StandardPrice,
        material.IsActive,
        material.CreatedAt,
        material.CreatedBy,
        material.UpdatedAt,
        material.UpdatedBy);
}

