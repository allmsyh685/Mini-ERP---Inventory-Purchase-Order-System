using FluentValidation;
using MiniErp.Application.Common.Interfaces;
using MiniErp.Application.Common.Interfaces.Repositories;
using MiniErp.Application.Common.Models;
using MiniErp.Domain.Entities;
using MiniErp.Domain.Exceptions;

namespace MiniErp.Application.Features.Vendors;

public sealed record VendorDto(
    Guid Id,
    string Code,
    string Name,
    string? Email,
    string? Phone,
    string? Address,
    bool IsActive,
    DateTimeOffset CreatedAt,
    string CreatedBy,
    DateTimeOffset UpdatedAt,
    string UpdatedBy);

public sealed record CreateVendorRequest(
    string Code,
    string Name,
    string? Email,
    string? Phone,
    string? Address);

public sealed record UpdateVendorRequest(
    string Name,
    string? Email,
    string? Phone,
    string? Address);

public sealed class CreateVendorRequestValidator : AbstractValidator<CreateVendorRequest>
{
    public CreateVendorRequestValidator()
    {
        RuleFor(x => x.Code)
            .NotEmpty()
            .MaximumLength(50)
            .Matches("^[A-Za-z0-9_-]+$")
            .WithMessage("Code may only contain letters, digits, hyphens, and underscores.");

        RuleFor(x => x.Name)
            .NotEmpty()
            .MaximumLength(200);

        RuleFor(x => x.Email)
            .MaximumLength(200)
            .EmailAddress()
            .When(x => !string.IsNullOrWhiteSpace(x.Email));

        RuleFor(x => x.Phone)
            .MaximumLength(50)
            .When(x => !string.IsNullOrWhiteSpace(x.Phone));

        RuleFor(x => x.Address)
            .MaximumLength(500)
            .When(x => !string.IsNullOrWhiteSpace(x.Address));
    }
}

public sealed class UpdateVendorRequestValidator : AbstractValidator<UpdateVendorRequest>
{
    public UpdateVendorRequestValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty()
            .MaximumLength(200);

        RuleFor(x => x.Email)
            .MaximumLength(200)
            .EmailAddress()
            .When(x => !string.IsNullOrWhiteSpace(x.Email));

        RuleFor(x => x.Phone)
            .MaximumLength(50)
            .When(x => !string.IsNullOrWhiteSpace(x.Phone));

        RuleFor(x => x.Address)
            .MaximumLength(500)
            .When(x => !string.IsNullOrWhiteSpace(x.Address));
    }
}

public interface IVendorService
{
    Task<PagedResponse<VendorDto>> GetPagedAsync(MasterDataQuery query, CancellationToken cancellationToken = default);
    Task<VendorDto> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<VendorDto> CreateAsync(CreateVendorRequest request, CancellationToken cancellationToken = default);
    Task<VendorDto> UpdateAsync(Guid id, UpdateVendorRequest request, CancellationToken cancellationToken = default);
    Task DeactivateAsync(Guid id, CancellationToken cancellationToken = default);
}

public sealed class VendorService : IVendorService
{
    private readonly IVendorRepository _vendorRepository;
    private readonly IPurchaseOrderRepository _purchaseOrderRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IValidator<MasterDataQuery> _queryValidator;
    private readonly IValidator<CreateVendorRequest> _createValidator;
    private readonly IValidator<UpdateVendorRequest> _updateValidator;

    public VendorService(
        IVendorRepository vendorRepository,
        IPurchaseOrderRepository purchaseOrderRepository,
        IUnitOfWork unitOfWork,
        IValidator<MasterDataQuery> queryValidator,
        IValidator<CreateVendorRequest> createValidator,
        IValidator<UpdateVendorRequest> updateValidator)
    {
        _vendorRepository = vendorRepository;
        _purchaseOrderRepository = purchaseOrderRepository;
        _unitOfWork = unitOfWork;
        _queryValidator = queryValidator;
        _createValidator = createValidator;
        _updateValidator = updateValidator;
    }

    public async Task<PagedResponse<VendorDto>> GetPagedAsync(
        MasterDataQuery query,
        CancellationToken cancellationToken = default)
    {
        await _queryValidator.ValidateAndThrowAsync(query, cancellationToken);

        var (items, totalCount) = await _vendorRepository.GetPagedAsync(query, cancellationToken);
        var dtos = items.Select(MapToDto).ToList();

        return new PagedResponse<VendorDto>(dtos, query.Page, query.PageSize, totalCount);
    }

    public async Task<VendorDto> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var vendor = await _vendorRepository.GetByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException(nameof(Vendor), id);

        return MapToDto(vendor);
    }

    public async Task<VendorDto> CreateAsync(
        CreateVendorRequest request,
        CancellationToken cancellationToken = default)
    {
        await _createValidator.ValidateAndThrowAsync(request, cancellationToken);

        var normalizedCode = request.Code.Trim().ToUpperInvariant();
        if (await _vendorRepository.ExistsByCodeAsync(normalizedCode, cancellationToken))
        {
            throw new DomainConflictException($"Vendor with code '{normalizedCode}' already exists.");
        }

        var vendor = new Vendor(normalizedCode, request.Name, request.Email, request.Phone, request.Address);

        await _vendorRepository.AddAsync(vendor, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return MapToDto(vendor);
    }

    public async Task<VendorDto> UpdateAsync(
        Guid id,
        UpdateVendorRequest request,
        CancellationToken cancellationToken = default)
    {
        await _updateValidator.ValidateAndThrowAsync(request, cancellationToken);

        var vendor = await _vendorRepository.GetByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException(nameof(Vendor), id);

        vendor.Update(request.Name, request.Email, request.Phone, request.Address);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return MapToDto(vendor);
    }

    public async Task DeactivateAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var vendor = await _vendorRepository.GetByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException(nameof(Vendor), id);

        if (!vendor.IsActive)
        {
            return;
        }

        if (await _purchaseOrderRepository.HasOpenPurchaseOrdersForVendorAsync(id, cancellationToken))
        {
            throw new DomainConflictException(
                $"Vendor '{vendor.Code}' cannot be deactivated while referenced by open purchase orders.");
        }

        vendor.Deactivate();
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    private static VendorDto MapToDto(Vendor vendor) => new(
        vendor.Id,
        vendor.Code,
        vendor.Name,
        vendor.Email,
        vendor.Phone,
        vendor.Address,
        vendor.IsActive,
        vendor.CreatedAt,
        vendor.CreatedBy,
        vendor.UpdatedAt,
        vendor.UpdatedBy);
}

