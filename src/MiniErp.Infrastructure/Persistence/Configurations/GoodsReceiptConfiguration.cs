using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MiniErp.Domain.Entities;

namespace MiniErp.Infrastructure.Persistence.Configurations;

internal sealed class GoodsReceiptConfiguration : IEntityTypeConfiguration<GoodsReceipt>
{
    public void Configure(EntityTypeBuilder<GoodsReceipt> builder)
    {
        builder.ToTable("goods_receipts");
        builder.ConfigureBaseEntity();

        builder.Property(x => x.GrNumber)
            .HasColumnName("gr_number")
            .HasMaxLength(30)
            .IsRequired();

        builder.Property(x => x.PurchaseOrderId)
            .HasColumnName("po_id")
            .IsRequired();

        builder.Property(x => x.PostingDate)
            .HasColumnName("posting_date")
            .HasColumnType("date")
            .IsRequired();

        builder.Property(x => x.DeliveryNote)
            .HasColumnName("delivery_note")
            .HasMaxLength(200);

        builder.Property(x => x.PostedBy)
            .HasColumnName("posted_by")
            .IsRequired();

        builder.HasOne(x => x.PurchaseOrder)
            .WithMany()
            .HasForeignKey(x => x.PurchaseOrderId)
            .HasConstraintName("fk_goods_receipts_po_id")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(x => x.Items)
            .WithOne(x => x.GoodsReceipt)
            .HasForeignKey(x => x.GoodsReceiptId)
            .HasConstraintName("fk_goods_receipt_items_gr_id")
            .OnDelete(DeleteBehavior.Cascade);

        builder.Navigation(x => x.Items)
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasIndex(x => x.GrNumber)
            .IsUnique()
            .HasDatabaseName("ux_goods_receipts_gr_number");

        builder.HasIndex(x => x.PurchaseOrderId)
            .HasDatabaseName("ix_goods_receipts_po_id");

        builder.HasIndex(x => x.PostingDate)
            .HasDatabaseName("ix_goods_receipts_posting_date");
    }
}

