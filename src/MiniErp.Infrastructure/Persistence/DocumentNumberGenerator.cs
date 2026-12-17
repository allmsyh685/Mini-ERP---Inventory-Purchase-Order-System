using Microsoft.EntityFrameworkCore;
using MiniErp.Application.Common.Interfaces;

namespace MiniErp.Infrastructure.Persistence;

public sealed class DocumentNumberGenerator : IDocumentNumberGenerator
{
    private readonly AppDbContext _dbContext;
    private readonly IDateTimeProvider _dateTimeProvider;

    public DocumentNumberGenerator(AppDbContext dbContext, IDateTimeProvider dateTimeProvider)
    {
        _dbContext = dbContext;
        _dateTimeProvider = dateTimeProvider;
    }

    public async Task<string> GeneratePoNumberAsync(CancellationToken cancellationToken = default)
    {
        var nextValue = await _dbContext.Database
            .SqlQueryRaw<long>($"SELECT nextval('{AppDbContext.PoNumberSequenceName}') AS \"Value\"")
            .SingleAsync(cancellationToken);

        var year = _dateTimeProvider.UtcNow.UtcDateTime.Year;
        return $"PO-{year:D4}-{nextValue:D6}";
    }

    public async Task<string> GenerateGrNumberAsync(CancellationToken cancellationToken = default)
    {
        var nextValue = await _dbContext.Database
            .SqlQueryRaw<long>($"SELECT nextval('{AppDbContext.GrNumberSequenceName}') AS \"Value\"")
            .SingleAsync(cancellationToken);

        var year = _dateTimeProvider.UtcNow.UtcDateTime.Year;
        return $"GR-{year:D4}-{nextValue:D6}";
    }
}
