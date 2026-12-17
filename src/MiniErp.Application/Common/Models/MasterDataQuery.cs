using FluentValidation;

namespace MiniErp.Application.Common.Models;

public sealed class MasterDataQuery
{
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 20;
    public string? Search { get; init; }
    public bool? IsActive { get; init; }
}

public sealed class MasterDataQueryValidator : AbstractValidator<MasterDataQuery>
{
    public MasterDataQueryValidator()
    {
        RuleFor(x => x.Page)
            .GreaterThanOrEqualTo(1);

        RuleFor(x => x.PageSize)
            .InclusiveBetween(1, 100);

        RuleFor(x => x.Search)
            .MaximumLength(100)
            .When(x => x.Search is not null);
    }
}

