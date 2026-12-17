using MiniErp.Domain.Common;

namespace MiniErp.Domain.Entities;

public sealed class Vendor : BaseEntity, IAuditableEntity
{
    private Vendor()
    {
    }

    public Vendor(string code, string name, string? email, string? phone, string? address)
    {
        Code = Guard.AgainstNullOrWhiteSpace(code, nameof(code)).ToUpperInvariant();
        Name = Guard.AgainstNullOrWhiteSpace(name, nameof(name));
        Email = NormalizeOptional(email);
        Phone = NormalizeOptional(phone);
        Address = NormalizeOptional(address);
        IsActive = true;
    }

    public string Code { get; private set; } = string.Empty;
    public string Name { get; private set; } = string.Empty;
    public string? Email { get; private set; }
    public string? Phone { get; private set; }
    public string? Address { get; private set; }
    public bool IsActive { get; private set; } = true;

    public void Update(string name, string? email, string? phone, string? address)
    {
        Name = Guard.AgainstNullOrWhiteSpace(name, nameof(name));
        Email = NormalizeOptional(email);
        Phone = NormalizeOptional(phone);
        Address = NormalizeOptional(address);
    }

    public void Deactivate() => IsActive = false;

    public void Activate() => IsActive = true;

    private static string? NormalizeOptional(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }
}

