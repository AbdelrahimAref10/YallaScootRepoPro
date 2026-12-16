using Domain.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.MappingConfiguration
{
    public class PaymentMethodSettingConfiguration : IEntityTypeConfiguration<PaymentMethodSetting>
    {
        public void Configure(EntityTypeBuilder<PaymentMethodSetting> builder)
        {
            builder.ToTable("VO_PaymentMethodSetting");

            builder.HasKey(p => p.PaymentMethodSettingId);

            builder.Property(p => p.PaymentMethodSettingId)
                .HasColumnName("PaymentMethodSettingId")
                .ValueGeneratedOnAdd()
                .IsRequired();

            builder.Property(p => p.Method)
                .HasColumnName("Method")
                .IsRequired();

            builder.Property(p => p.NameEn)
                .HasColumnName("NameEn")
                .HasMaxLength(200)
                .IsRequired();

            builder.Property(p => p.NameAr)
                .HasColumnName("NameAr")
                .HasMaxLength(200)
                .IsRequired();

            builder.Property(p => p.IsEnabled)
                .HasColumnName("IsEnabled")
                .IsRequired();

            builder.Property(p => p.SortOrder)
                .HasColumnName("SortOrder")
                .IsRequired();

            builder.Property(p => p.UpdatedAt)
                .HasColumnName("UpdatedAt")
                .IsRequired();

            builder.Property(p => p.UpdatedBy)
                .HasColumnName("UpdatedBy")
                .HasMaxLength(256);

            builder.HasIndex(p => p.Method).IsUnique();
        }
    }
}
