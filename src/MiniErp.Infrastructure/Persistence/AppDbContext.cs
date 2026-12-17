using Microsoft.EntityFrameworkCore;
using MiniErp.Application.Common.Interfaces;
using MiniErp.Domain.Entities;
using MiniErp.Infrastructure.Persistence.Configurations;
using Npgsql;

namespace MiniErp.Infrastructure.Persistence;

public sealed class AppDbContext : DbContext, IUnitOfWork
{
    public const string PoNumberSequenceName = "po_number_seq";
    public const string GrNumberSequenceName = "gr_number_seq";

    public AppDbContext(DbContextOptions<AppDbContext> options)
        : base(options)
    {
    }

    public DbSet<User> Users => Set<User>();
    public DbSet<Vendor> Vendors => Set<Vendor>();
    public DbSet<Material> Materials => Set<Material>();
    public DbSet<Warehouse> Warehouses => Set<Warehouse>();
    public DbSet<PurchaseOrder> PurchaseOrders => Set<PurchaseOrder>();
    public DbSet<PurchaseOrderItem> PurchaseOrderItems => Set<PurchaseOrderItem>();
    public DbSet<GoodsReceipt> GoodsReceipts => Set<GoodsReceipt>();
    public DbSet<GoodsReceiptItem> GoodsReceiptItems => Set<GoodsReceiptItem>();
    public DbSet<StockBalance> StockBalances => Set<StockBalance>();
    public DbSet<StockMovement> StockMovements => Set<StockMovement>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    public async Task ExecuteInTransactionAsync(
        Func<CancellationToken, Task> operation,
        CancellationToken cancellationToken = default)
    {
        if (Database.CurrentTransaction is not null)
        {
            await operation(cancellationToken);
            return;
        }

        await using var transaction = await Database.BeginTransactionAsync(cancellationToken);
        try
        {
            await operation(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task ExecuteWithOptimisticConcurrencyRetryAsync(
        Func<CancellationToken, Task> operation,
        int maxRetries = 3,
        CancellationToken cancellationToken = default)
    {
        var retries = Math.Max(0, maxRetries);

        for (var attempt = 0; attempt <= retries; attempt++)
        {
            try
            {
                await ExecuteInTransactionAsync(operation, cancellationToken);
                return;
            }
            catch (Exception ex) when (IsRetryableConcurrencyConflict(ex))
            {
                ChangeTracker.Clear();

                if (attempt >= retries)
                {
                    throw;
                }

                var delayMs = Random.Shared.Next(15, 45) * (attempt + 1);
                await Task.Delay(delayMs, cancellationToken);
            }
        }
    }

    private static bool IsRetryableConcurrencyConflict(Exception exception)
    {
        if (exception is DbUpdateConcurrencyException)
        {
            return true;
        }

        return exception is DbUpdateException
        {
            InnerException: PostgresException
            {
                SqlState: PostgresErrorCodes.UniqueViolation,
                ConstraintName: StockBalanceConfiguration.UniqueMaterialWarehouseIndexName
            }
        };
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.HasSequence<long>(PoNumberSequenceName)
            .StartsAt(1)
            .IncrementsBy(1);

        modelBuilder.HasSequence<long>(GrNumberSequenceName)
            .StartsAt(1)
            .IncrementsBy(1);

        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }
}
