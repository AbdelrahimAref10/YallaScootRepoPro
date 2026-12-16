using Domain.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.MappingConfiguration
{
    public class SiteContentConfiguration : IEntityTypeConfiguration<SiteContent>
    {
        public void Configure(EntityTypeBuilder<SiteContent> builder)
        {
            builder.ToTable("VO_SiteContent");
            builder.HasKey(s => s.SiteContentId);
            builder.Property(s => s.SiteContentId).ValueGeneratedOnAdd();

            builder.Property(s => s.CustomerAppStoreUrl).HasMaxLength(1000);
            builder.Property(s => s.CustomerPlayStoreUrl).HasMaxLength(1000);
            builder.Property(s => s.RiderAppStoreUrl).HasMaxLength(1000);
            builder.Property(s => s.RiderPlayStoreUrl).HasMaxLength(1000);

            builder.Property(s => s.BiographyTitleEn).HasMaxLength(200);
            builder.Property(s => s.BiographyTitleDe).HasMaxLength(200);
            builder.Property(s => s.BiographyTitleRu).HasMaxLength(200);
            builder.Property(s => s.BiographyBodyEn).HasMaxLength(8000);
            builder.Property(s => s.BiographyBodyDe).HasMaxLength(8000);
            builder.Property(s => s.BiographyBodyRu).HasMaxLength(8000);

            // Stored as a JSON array (EF Core 8 primitive collection).
            builder.PrimitiveCollection(s => s.BiographyImageUrls).IsRequired();

            builder.Property(s => s.CreatedBy).HasMaxLength(256);
            builder.Property(s => s.LastModifiedBy).HasMaxLength(256);
        }
    }
}
