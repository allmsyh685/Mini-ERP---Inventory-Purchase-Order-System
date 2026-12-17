using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MiniErp.Domain.Entities;

namespace MiniErp.Infrastructure.Persistence.Configurations;

internal sealed class GoodsReceiptItemConfiguration : IEntityTypeConfiguration<GoodsReceiptItem>
{
    public void Configure(EntityTypeBuilder<GoodsReceiptItem> builder)
    {
        builder.ToTable("goods_receipt_items", tableBuilder =>
        {
            tableBuilder.HasCheckConstraint(
                "ck_goods_receipt_items_received_qty_positive",
                "received_qty > 0");
        });

        builder.ConfigureBaseEntity();

        builder.Property(x => x.GoodsReceiptId)
            .HasColumnName("gr_id")
            .IsRequired();

        builder.Property(x => x.PurchaseOrderItemId)
            .HasColumnName("po_item_id")
            .IsRequired();

        builder.Property(x => x.ReceivedQty)
            .HasColumnName("received_qty")
            .HasPrecision(18, 4)
            .IsRequired();

        builder.HasOne(x => x.PurchaseOrderItem)
            .WithMany()
            .HasForeignKey(x => x.PurchaseOrderItemId)
            .HasConstraintName("fk_goods_receipt_items_po_item_id")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.GoodsReceiptId)
            .HasDatabaseName("ix_goods_receipt_items_gr_id");

        builder.HasIndex(x => x.PurchaseOrderItemId)
            .HasDatabaseName("ix_goods_receipt_items_po_item_id");
    }
}

