using MiniErp.Domain.Common;

namespace MiniErp.Domain.Entities;

public sealed class Warehouse : BaseEntity, IAuditableEntity
{
    private Warehouse()
    {
    }

    public Warehouse(string code, string name)
    {
        Code = Guard.AgainstNullOrWhiteSpace(code, nameof(code)).ToUpperInvariant();
        Name = Guard.AgainstNullOrWhiteSpace(name, nameof(name));
        IsActive = true;
    }

    public string Code { get; private set; } = string.Empty;
    public string Name { get; private set; } = string.Empty;
    public bool IsActive { get; private set; } = true;

    public void Update(string name)
    {
        Name = Guard.AgainstNullOrWhiteSpace(name, nameof(name));
    }

    public void Deactivate() => IsActive = false;

    public void Activate() => IsActive = true;
}

