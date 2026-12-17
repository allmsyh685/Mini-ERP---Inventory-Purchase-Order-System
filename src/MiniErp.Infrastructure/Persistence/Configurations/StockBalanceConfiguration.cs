using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MiniErp.Domain.Entities;

namespace MiniErp.Infrastructure.Persistence.Configurations;

internal sealed class StockBalanceConfiguration : IEntityTypeConfiguration<StockBalance>
{
    public const string UniqueMaterialWarehouseIndexName = "ux_stock_balances_material_id_warehouse_id";

    public void Configure(EntityTypeBuilder<StockBalance> builder)
    {
        builder.ToTable("stock_balances", tableBuilder =>
        {
            tableBuilder.HasCheckConstraint(
                "ck_stock_balances_quantity_non_negative",
                "quantity >= 0");
        });

        builder.ConfigureBaseEntity();

        builder.Property(x => x.MaterialId)
            .HasColumnName("material_id")
            .IsRequired();

        builder.Property(x => x.WarehouseId)
            .HasColumnName("warehouse_id")
            .IsRequired();

        builder.Property(x => x.Quantity)
            .HasColumnName("quantity")
            .HasPrecision(18, 4)
            .IsRequired();

        // Maps natively to PostgreSQL system column 'xmin' for optimistic concurrency (BR-11)
        builder.Property(x => x.Version)
            .IsRowVersion();

        builder.HasOne(x => x.Material)
            .WithMany()
            .HasForeignKey(x => x.MaterialId)
            .HasConstraintName("fk_stock_balances_material_id")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Warehouse)
            .WithMany()
            .HasForeignKey(x => x.WarehouseId)
            .HasConstraintName("fk_stock_balances_warehouse_id")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.MaterialId, x.WarehouseId })
            .IsUnique()
            .HasDatabaseName(UniqueMaterialWarehouseIndexName);
    }
}

