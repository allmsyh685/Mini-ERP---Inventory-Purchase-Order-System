using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MiniErp.Domain.Entities;

namespace MiniErp.Infrastructure.Persistence.Configurations;

internal sealed class PurchaseOrderConfiguration : IEntityTypeConfiguration<PurchaseOrder>
{
    public void Configure(EntityTypeBuilder<PurchaseOrder> builder)
    {
        builder.ToTable("purchase_orders");
        builder.ConfigureBaseEntity();

        builder.Property(x => x.PoNumber)
            .HasColumnName("po_number")
            .HasMaxLength(30)
            .IsRequired();

        builder.Property(x => x.VendorId)
            .HasColumnName("vendor_id")
            .IsRequired();

        builder.Property(x => x.OrderDate)
            .HasColumnName("order_date")
            .HasColumnType("date")
            .IsRequired();

        builder.Property(x => x.Status)
            .HasColumnName("status")
            .HasConversion<string>()
            .HasMaxLength(32)
            .IsRequired();

        builder.Property(x => x.Notes)
            .HasColumnName("notes")
            .HasMaxLength(1000);

        builder.Property(x => x.SubmittedBy)
            .HasColumnName("submitted_by");

        builder.Property(x => x.ApprovedBy)
            .HasColumnName("approved_by");

        builder.Property(x => x.ApprovedAt)
            .HasColumnName("approved_at");

        builder.Property(x => x.RejectionReason)
            .HasColumnName("rejection_reason")
            .HasMaxLength(500);

        // Maps natively to PostgreSQL system column 'xmin' for optimistic concurrency (BR-11 / CP-2.7)
        builder.Property(x => x.Version)
            .IsRowVersion();

        builder.HasOne(x => x.Vendor)
            .WithMany()
            .HasForeignKey(x => x.VendorId)
            .HasConstraintName("fk_purchase_orders_vendor_id")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(x => x.Items)
            .WithOne(x => x.PurchaseOrder)
            .HasForeignKey(x => x.PurchaseOrderId)
            .HasConstraintName("fk_purchase_order_items_po_id")
            .OnDelete(DeleteBehavior.Cascade);

        builder.Navigation(x => x.Items)
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasIndex(x => x.PoNumber)
            .IsUnique()
            .HasDatabaseName("ux_purchase_orders_po_number");

        builder.HasIndex(x => new { x.Status, x.VendorId })
            .HasDatabaseName("ix_purchase_orders_status_vendor_id");

        builder.HasIndex(x => x.OrderDate)
            .HasDatabaseName("ix_purchase_orders_order_date");
    }
}

