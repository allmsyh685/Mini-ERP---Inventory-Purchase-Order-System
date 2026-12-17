using MiniErp.Domain.Common;
using MiniErp.Domain.Enums;

namespace MiniErp.Domain.Entities;

public sealed class User : BaseEntity
{
    private User()
    {
    }

    public User(string username, string passwordHash, UserRole role, bool isActive = true)
    {
        Username = Guard.AgainstNullOrWhiteSpace(username, nameof(username)).ToLowerInvariant();
        PasswordHash = Guard.AgainstNullOrWhiteSpace(passwordHash, nameof(passwordHash));
        Role = role;
        IsActive = isActive;
    }

    public string Username { get; private set; } = string.Empty;
    public string PasswordHash { get; private set; } = string.Empty;
    public UserRole Role { get; private set; }
    public bool IsActive { get; private set; } = true;

    public void UpdatePasswordHash(string passwordHash)
    {
        PasswordHash = Guard.AgainstNullOrWhiteSpace(passwordHash, nameof(passwordHash));
    }

    public void Deactivate() => IsActive = false;

    public void Activate() => IsActive = true;
}

