using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using MiniErp.Application.Common.Interfaces;
using MiniErp.Domain.Common;
using MiniErp.Domain.Entities;

namespace MiniErp.Infrastructure.Persistence.Interceptors;

public sealed class AuditSaveChangesInterceptor : SaveChangesInterceptor
{
    private static readonly HashSet<string> ExcludedDiffProperties =
    [
        nameof(BaseEntity.CreatedAt),
        nameof(BaseEntity.CreatedBy),
        nameof(BaseEntity.UpdatedAt),
        nameof(BaseEntity.UpdatedBy)
    ];

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly ICurrentUserService _currentUserService;
    private readonly IDateTimeProvider _dateTimeProvider;

    public AuditSaveChangesInterceptor(
        ICurrentUserService currentUserService,
        IDateTimeProvider dateTimeProvider)
    {
        _currentUserService = currentUserService;
        _dateTimeProvider = dateTimeProvider;
    }

    public override InterceptionResult<int> SavingChanges(
        DbContextEventData eventData,
        InterceptionResult<int> result)
    {
        ApplyAuditInfoAndLogs(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        ApplyAuditInfoAndLogs(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    private void ApplyAuditInfoAndLogs(DbContext? context)
    {
        if (context is null)
        {
            return;
        }

        var utcNow = _dateTimeProvider.UtcNow;
        var username = _currentUserService.Username;
        var userId = _currentUserService.UserId;

        foreach (var entry in context.ChangeTracker.Entries<BaseEntity>().ToList())
        {
            if (entry.State == EntityState.Added)
            {
                entry.Entity.SetCreationAudit(utcNow, username);
            }
            else if (entry.State == EntityState.Modified)
            {
                entry.Property(x => x.CreatedAt).IsModified = false;
                entry.Property(x => x.CreatedBy).IsModified = false;
                entry.Entity.SetUpdateAudit(utcNow, username);
            }
        }

        var auditLogs = new List<AuditLog>();

        foreach (var entry in context.ChangeTracker.Entries<IAuditableEntity>().ToList())
        {
            if (entry.State is not (EntityState.Added or EntityState.Modified or EntityState.Deleted))
            {
                continue;
            }

            var entityName = entry.Entity.GetType().Name;
            var entityId = entry.Entity.Id;

            if (entry.State == EntityState.Added)
            {
                var newValues = new Dictionary<string, object?>();
                foreach (var property in entry.Properties)
                {
                    if (property.Metadata.IsConcurrencyToken || ExcludedDiffProperties.Contains(property.Metadata.Name))
                    {
                        continue;
                    }

                    var columnName = property.Metadata.GetColumnName();
                    newValues[columnName] = property.CurrentValue;
                }

                var log = new AuditLog(
                    entityName,
                    entityId,
                    "Created",
                    oldValues: null,
                    newValues: JsonSerializer.Serialize(newValues, SerializerOptions),
                    userId,
                    utcNow);
                log.SetCreationAudit(utcNow, username);
                auditLogs.Add(log);
            }
            else if (entry.State == EntityState.Modified)
            {
                var oldValues = new Dictionary<string, object?>();
                var newValues = new Dictionary<string, object?>();
                var isDeactivationOnly = false;

                foreach (var property in entry.Properties)
                {
                    if (!property.IsModified
                        || property.Metadata.IsConcurrencyToken
                        || ExcludedDiffProperties.Contains(property.Metadata.Name))
                    {
                        continue;
                    }

                    if (Equals(property.OriginalValue, property.CurrentValue))
                    {
                        continue;
                    }

                    var columnName = property.Metadata.GetColumnName();
                    oldValues[columnName] = property.OriginalValue;
                    newValues[columnName] = property.CurrentValue;
                }

                if (oldValues.Count == 0 && newValues.Count == 0)
                {
                    continue;
                }

                if (oldValues.Count == 1
                    && oldValues.TryGetValue("is_active", out var oldActive)
                    && newValues.TryGetValue("is_active", out var newActive)
                    && Equals(oldActive, true)
                    && Equals(newActive, false))
                {
                    isDeactivationOnly = true;
                }

                var action = isDeactivationOnly ? "Deactivated" : "Updated";
                var log = new AuditLog(
                    entityName,
                    entityId,
                    action,
                    oldValues: JsonSerializer.Serialize(oldValues, SerializerOptions),
                    newValues: JsonSerializer.Serialize(newValues, SerializerOptions),
                    userId,
                    utcNow);
                log.SetCreationAudit(utcNow, username);
                auditLogs.Add(log);
            }
            else if (entry.State == EntityState.Deleted)
            {
                var oldValues = new Dictionary<string, object?>();
                foreach (var property in entry.Properties)
                {
                    if (property.Metadata.IsConcurrencyToken || ExcludedDiffProperties.Contains(property.Metadata.Name))
                    {
                        continue;
                    }

                    var columnName = property.Metadata.GetColumnName();
                    oldValues[columnName] = property.OriginalValue;
                }

                var log = new AuditLog(
                    entityName,
                    entityId,
                    "Deleted",
                    oldValues: JsonSerializer.Serialize(oldValues, SerializerOptions),
                    newValues: null,
                    userId,
                    utcNow);
                log.SetCreationAudit(utcNow, username);
                auditLogs.Add(log);
            }
        }

        if (auditLogs.Count > 0)
        {
            context.Set<AuditLog>().AddRange(auditLogs);
        }
    }
}

