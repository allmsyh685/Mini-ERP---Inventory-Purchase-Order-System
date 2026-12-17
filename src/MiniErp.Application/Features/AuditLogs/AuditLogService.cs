using System.Text.Json;
using FluentValidation;
using MiniErp.Application.Common.Interfaces.Repositories;
using MiniErp.Application.Common.Models;

namespace MiniErp.Application.Features.AuditLogs;

public sealed class AuditLogQuery
{
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 20;
    public string? EntityName { get; init; }
    public Guid? EntityId { get; init; }
    public string? Action { get; init; }
    public Guid? UserId { get; init; }
    public DateTimeOffset? FromDate { get; init; }
    public DateTimeOffset? ToDate { get; init; }
}

public sealed record AuditLogDto(
    Guid Id,
    string EntityName,
    Guid EntityId,
    string Action,
    JsonElement? OldValues,
    JsonElement? NewValues,
    Guid? UserId,
    DateTimeOffset Timestamp,
    string CreatedBy);

public sealed class AuditLogQueryValidator : AbstractValidator<AuditLogQuery>
{
    public AuditLogQueryValidator()
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        RuleFor(x => x.EntityName).MaximumLength(100).When(x => x.EntityName is not null);
        RuleFor(x => x.Action).MaximumLength(50).When(x => x.Action is not null);
        RuleFor(x => x.ToDate)
            .GreaterThanOrEqualTo(x => x.FromDate!.Value)
            .When(x => x.FromDate.HasValue && x.ToDate.HasValue)
            .WithMessage("ToDate must be greater than or equal to FromDate.");
    }
}

public interface IAuditLogService
{
    Task<PagedResponse<AuditLogDto>> GetPagedAsync(
        AuditLogQuery query,
        CancellationToken cancellationToken = default);
}

public sealed class AuditLogService : IAuditLogService
{
    private readonly IAuditLogRepository _auditLogRepository;
    private readonly IValidator<AuditLogQuery> _queryValidator;

    public AuditLogService(
        IAuditLogRepository auditLogRepository,
        IValidator<AuditLogQuery> queryValidator)
    {
        _auditLogRepository = auditLogRepository;
        _queryValidator = queryValidator;
    }

    public async Task<PagedResponse<AuditLogDto>> GetPagedAsync(
        AuditLogQuery query,
        CancellationToken cancellationToken = default)
    {
        await _queryValidator.ValidateAndThrowAsync(query, cancellationToken);

        var (items, totalCount) = await _auditLogRepository.GetPagedAsync(query, cancellationToken);
        return new PagedResponse<AuditLogDto>(items, query.Page, query.PageSize, totalCount);
    }
}

