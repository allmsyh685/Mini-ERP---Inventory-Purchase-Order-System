namespace MiniErp.Domain.Common;

public abstract class BaseEntity
{
    public Guid Id { get; protected set; } = Guid.NewGuid();
    public DateTimeOffset CreatedAt { get; private set; }
    public string CreatedBy { get; private set; } = "system";
    public DateTimeOffset UpdatedAt { get; private set; }
    public string UpdatedBy { get; private set; } = "system";

    public void SetCreationAudit(DateTimeOffset utcNow, string actor)
    {
        var normalizedActor = string.IsNullOrWhiteSpace(actor) ? "system" : actor.Trim();
        CreatedAt = utcNow;
        CreatedBy = normalizedActor;
        UpdatedAt = utcNow;
        UpdatedBy = normalizedActor;
    }

    public void SetUpdateAudit(DateTimeOffset utcNow, string actor)
    {
        var normalizedActor = string.IsNullOrWhiteSpace(actor) ? "system" : actor.Trim();
        UpdatedAt = utcNow;
        UpdatedBy = normalizedActor;
    }
}

