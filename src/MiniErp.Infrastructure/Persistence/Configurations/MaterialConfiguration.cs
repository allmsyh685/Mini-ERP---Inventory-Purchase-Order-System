using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MiniErp.Domain.Entities;

namespace MiniErp.Infrastructure.Persistence.Configurations;

internal sealed class MaterialConfiguration : IEntityTypeConfiguration<Material>
{
    public void Configure(EntityTypeBuilder<Material> builder)
    {
        builder.ToTable("materials", tableBuilder =>
        {
            tableBuilder.HasCheckConstraint(
                "ck_materials_standard_price_non_negative",
                "standard_price >= 0");
        });

        builder.ConfigureBaseEntity();

        builder.Property(x => x.Code)
            .HasColumnName("code")
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(x => x.Description)
            .HasColumnName("description")
            .HasMaxLength(300)
            .IsRequired();

        builder.Property(x => x.BaseUom)
            .HasColumnName("base_uom")
            .HasMaxLength(20)
            .IsRequired();

        builder.Property(x => x.StandardPrice)
            .HasColumnName("standard_price")
            .HasPrecision(18, 4)
            .IsRequired();

        builder.Property(x => x.IsActive)
            .HasColumnName("is_active")
            .HasDefaultValue(true)
            .IsRequired();

        builder.HasIndex(x => x.Code)
            .IsUnique()
            .HasDatabaseName("ux_materials_code");
    }
}

