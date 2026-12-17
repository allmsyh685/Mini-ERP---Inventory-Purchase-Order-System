using FluentValidation;
using MiniErp.Application.Common.Interfaces.Repositories;
using MiniErp.Application.Common.Models;

namespace MiniErp.Application.Features.Reports;

public sealed class OpenPurchaseOrdersQuery
{
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 20;
    public Guid? VendorId { get; init; }
    public DateOnly? FromDate { get; init; }
    public DateOnly? ToDate { get; init; }
}

public sealed record OpenPurchaseOrderItemDto(
    Guid PoItemId,
    int LineNo,
    Guid MaterialId,
    string MaterialCode,
    string MaterialDescription,
    Guid WarehouseId,
    string WarehouseCode,
    decimal OrderedQty,
    decimal ReceivedQty,
    decimal RemainingQty,
    decimal UnitPrice);

public sealed record OpenPurchaseOrderDto(
    Guid PoId,
    string PoNumber,
    Guid VendorId,
    string VendorCode,
    string VendorName,
    DateOnly OrderDate,
    string Status,
    DateTimeOffset? ApprovedAt,
    decimal TotalOrderedQty,
    decimal TotalReceivedQty,
    decimal TotalRemainingQty,
    IReadOnlyList<OpenPurchaseOrderItemDto> Items);

public sealed class OpenPurchaseOrdersQueryValidator : AbstractValidator<OpenPurchaseOrdersQuery>
{
    public OpenPurchaseOrdersQueryValidator()
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        RuleFor(x => x.ToDate)
            .GreaterThanOrEqualTo(x => x.FromDate!.Value)
            .When(x => x.FromDate.HasValue && x.ToDate.HasValue)
            .WithMessage("ToDate must be greater than or equal to FromDate.");
    }
}

public interface IReportService
{
    Task<PagedResponse<OpenPurchaseOrderDto>> GetOpenPurchaseOrdersAsync(
        OpenPurchaseOrdersQuery query,
        CancellationToken cancellationToken = default);
}

public sealed class ReportService : IReportService
{
    private readonly IReportRepository _reportRepository;
    private readonly IValidator<OpenPurchaseOrdersQuery> _queryValidator;

    public ReportService(
        IReportRepository reportRepository,
        IValidator<OpenPurchaseOrdersQuery> queryValidator)
    {
        _reportRepository = reportRepository;
        _queryValidator = queryValidator;
    }

    public async Task<PagedResponse<OpenPurchaseOrderDto>> GetOpenPurchaseOrdersAsync(
        OpenPurchaseOrdersQuery query,
        CancellationToken cancellationToken = default)
    {
        await _queryValidator.ValidateAndThrowAsync(query, cancellationToken);

        var (items, totalCount) = await _reportRepository.GetOpenPurchaseOrdersPagedAsync(query, cancellationToken);
        return new PagedResponse<OpenPurchaseOrderDto>(items, query.Page, query.PageSize, totalCount);
    }
}

