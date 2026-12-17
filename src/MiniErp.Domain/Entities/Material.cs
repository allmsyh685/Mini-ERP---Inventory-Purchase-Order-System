using MiniErp.Domain.Common;

namespace MiniErp.Domain.Entities;

public sealed class Material : BaseEntity, IAuditableEntity
{
    private Material()
    {
    }

    public Material(string code, string description, string baseUom, decimal standardPrice)
    {
        Code = Guard.AgainstNullOrWhiteSpace(code, nameof(code)).ToUpperInvariant();
        Description = Guard.AgainstNullOrWhiteSpace(description, nameof(description));
        BaseUom = Guard.AgainstNullOrWhiteSpace(baseUom, nameof(baseUom)).ToUpperInvariant();
        StandardPrice = Guard.AgainstNegative(standardPrice, nameof(standardPrice));
        IsActive = true;
    }

    public string Code { get; private set; } = string.Empty;
    public string Description { get; private set; } = string.Empty;
    public string BaseUom { get; private set; } = string.Empty;
    public decimal StandardPrice { get; private set; }
    public bool IsActive { get; private set; } = true;

    public void Update(string description, string baseUom, decimal standardPrice)
    {
        Description = Guard.AgainstNullOrWhiteSpace(description, nameof(description));
        BaseUom = Guard.AgainstNullOrWhiteSpace(baseUom, nameof(baseUom)).ToUpperInvariant();
        StandardPrice = Guard.AgainstNegative(standardPrice, nameof(standardPrice));
    }

    public void Deactivate() => IsActive = false;

    public void Activate() => IsActive = true;
}

