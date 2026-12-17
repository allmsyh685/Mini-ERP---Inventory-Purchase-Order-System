using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MiniErp.Domain.Entities;

namespace MiniErp.Infrastructure.Persistence.Configurations;

internal sealed class StockMovementConfiguration : IEntityTypeConfiguration<StockMovement>
{
    public void Configure(EntityTypeBuilder<StockMovement> builder)
    {
        builder.ToTable("stock_movements", tableBuilder =>
        {
            tableBuilder.HasCheckConstraint(
                "ck_stock_movements_movement_type",
                "movement_type IN (101, 261)");
            tableBuilder.HasCheckConstraint(
                "ck_stock_movements_quantity_non_zero",
                "quantity <> 0");
        });

        builder.ConfigureBaseEntity();

        builder.Property(x => x.MaterialId)
            .HasColumnName("material_id")
            .IsRequired();

        builder.Property(x => x.WarehouseId)
            .HasColumnName("warehouse_id")
            .IsRequired();

        builder.Property(x => x.MovementType)
            .HasColumnName("movement_type")
            .HasConversion<int>()
            .IsRequired();

        builder.Property(x => x.Quantity)
            .HasColumnName("quantity")
            .HasPrecision(18, 4)
            .IsRequired();

        builder.Property(x => x.ReferenceType)
            .HasColumnName("reference_type")
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(x => x.ReferenceId)
            .HasColumnName("reference_id")
            .IsRequired();

        builder.Property(x => x.PostedAt)
            .HasColumnName("posted_at")
            .IsRequired();

        builder.Property(x => x.PostedBy)
            .HasColumnName("posted_by")
            .IsRequired();

        builder.HasOne(x => x.Material)
            .WithMany()
            .HasForeignKey(x => x.MaterialId)
            .HasConstraintName("fk_stock_movements_material_id")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Warehouse)
            .WithMany()
            .HasForeignKey(x => x.WarehouseId)
            .HasConstraintName("fk_stock_movements_warehouse_id")
            .OnDelete(DeleteBehavior.Restrict);

        // Mandatory composite index for stock ledger queries & EXPLAIN verification (PRD §6 / CP-4.6)
        builder.HasIndex(x => new { x.MaterialId, x.WarehouseId, x.PostedAt })
            .IsDescending(false, false, true)
            .HasDatabaseName("ix_stock_movements_material_id_warehouse_id_posted_at");
    }
}

