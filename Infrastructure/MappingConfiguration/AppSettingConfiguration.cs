using Domain.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.MappingConfiguration
{
    public class AppSettingConfiguration : IEntityTypeConfiguration<AppSetting>
    {
        public void Configure(EntityTypeBuilder<AppSetting> builder)
        {
            builder.ToTable("VO_AppSetting");

            builder.HasKey(s => s.Key);

            builder.Property(s => s.Key)
                .HasColumnName("Key")
                .HasMaxLength(100)
                .IsRequired();

            builder.Property(s => s.Value)
                .HasColumnName("Value")
                .HasMaxLength(2000)
                .IsRequired();

            builder.Property(s => s.UpdatedAt)
                .HasColumnName("UpdatedAt")
                .IsRequired();

            builder.Property(s => s.UpdatedBy)
                .HasColumnName("UpdatedBy")
                .HasMaxLength(256);
        }
    }
}
