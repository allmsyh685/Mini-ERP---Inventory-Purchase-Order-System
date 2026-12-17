using MiniErp.Domain.Entities;

namespace MiniErp.Application.Common.Interfaces;

public interface ICurrentUserService
{
    Guid? UserId { get; }
    string Username { get; }
    string? Role { get; }
    bool IsAuthenticated { get; }
}

public interface IDateTimeProvider
{
    DateTimeOffset UtcNow { get; }
}

public interface IPasswordHasherService
{
    string HashPassword(User user, string password);
    bool VerifyPassword(User user, string password);
}

public sealed record JwtTokenResult(string AccessToken, DateTimeOffset ExpiresAtUtc);

public interface IJwtTokenGenerator
{
    JwtTokenResult GenerateToken(User user);
}

public interface IDocumentNumberGenerator
{
    Task<string> GeneratePoNumberAsync(CancellationToken cancellationToken = default);
}

public interface IUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
    Task ExecuteInTransactionAsync(
        Func<CancellationToken, Task> operation,
        CancellationToken cancellationToken = default);
}

