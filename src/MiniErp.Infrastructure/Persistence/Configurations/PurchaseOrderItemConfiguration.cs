using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MiniErp.Domain.Entities;

namespace MiniErp.Infrastructure.Persistence.Configurations;

internal sealed class PurchaseOrderItemConfiguration : IEntityTypeConfiguration<PurchaseOrderItem>
{
    public void Configure(EntityTypeBuilder<PurchaseOrderItem> builder)
    {
        builder.ToTable("purchase_order_items", tableBuilder =>
        {
            tableBuilder.HasCheckConstraint(
                "ck_purchase_order_items_ordered_qty_positive",
                "ordered_qty > 0");
            tableBuilder.HasCheckConstraint(
                "ck_purchase_order_items_received_qty_non_negative",
                "received_qty >= 0");
            tableBuilder.HasCheckConstraint(
                "ck_purchase_order_items_unit_price_non_negative",
                "unit_price >= 0");
        });

        builder.ConfigureBaseEntity();

        builder.Property(x => x.PurchaseOrderId)
            .HasColumnName("po_id")
            .IsRequired();

        builder.Property(x => x.LineNo)
            .HasColumnName("line_no")
            .IsRequired();

        builder.Property(x => x.MaterialId)
            .HasColumnName("material_id")
            .IsRequired();

        builder.Property(x => x.OrderedQty)
            .HasColumnName("ordered_qty")
            .HasPrecision(18, 4)
            .IsRequired();

        builder.Property(x => x.ReceivedQty)
            .HasColumnName("received_qty")
            .HasPrecision(18, 4)
            .HasDefaultValue(0m)
            .IsRequired();

        builder.Property(x => x.UnitPrice)
            .HasColumnName("unit_price")
            .HasPrecision(18, 4)
            .IsRequired();

        builder.Property(x => x.WarehouseId)
            .HasColumnName("warehouse_id")
            .IsRequired();

        builder.HasOne(x => x.Material)
            .WithMany()
            .HasForeignKey(x => x.MaterialId)
            .HasConstraintName("fk_purchase_order_items_material_id")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Warehouse)
            .WithMany()
            .HasForeignKey(x => x.WarehouseId)
            .HasConstraintName("fk_purchase_order_items_warehouse_id")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.PurchaseOrderId, x.LineNo })
            .IsUnique()
            .HasDatabaseName("ux_purchase_order_items_po_id_line_no");

        builder.HasIndex(x => x.MaterialId)
            .HasDatabaseName("ix_purchase_order_items_material_id");

        builder.HasIndex(x => x.WarehouseId)
            .HasDatabaseName("ix_purchase_order_items_warehouse_id");
    }
}

