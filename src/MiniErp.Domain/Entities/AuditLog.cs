using MiniErp.Domain.Common;

namespace MiniErp.Domain.Entities;

public sealed class AuditLog : BaseEntity
{
    private AuditLog()
    {
    }

    public AuditLog(
        string entityName,
        Guid entityId,
        string action,
        string? oldValues,
        string? newValues,
        Guid? userId,
        DateTimeOffset timestamp)
    {
        EntityName = Guard.AgainstNullOrWhiteSpace(entityName, nameof(entityName));
        EntityId = entityId;
        Action = Guard.AgainstNullOrWhiteSpace(action, nameof(action));
        OldValues = oldValues;
        NewValues = newValues;
        UserId = userId;
        Timestamp = timestamp;
    }

    public string EntityName { get; private set; } = string.Empty;
    public Guid EntityId { get; private set; }
    public string Action { get; private set; } = string.Empty;
    public string? OldValues { get; private set; }
    public string? NewValues { get; private set; }
    public Guid? UserId { get; private set; }
    public DateTimeOffset Timestamp { get; private set; }
}

