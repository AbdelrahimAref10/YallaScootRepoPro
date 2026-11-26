using Domain.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.MappingConfiguration
{
    public class PanicAlertConfiguration : IEntityTypeConfiguration<PanicAlert>
    {
        public void Configure(EntityTypeBuilder<PanicAlert> builder)
        {
            builder.ToTable("VO_PanicAlert");

            builder.HasKey(p => p.PanicAlertId);

            builder.Property(p => p.PanicAlertId)
                .HasColumnName("PanicAlertId")
                .ValueGeneratedOnAdd()
                .IsRequired();

            builder.Property(p => p.CustomerId)
                .HasColumnName("CustomerId")
                .IsRequired();

            builder.Property(p => p.OrderId)
                .HasColumnName("OrderId");

            builder.Property(p => p.Latitude)
                .HasColumnName("Latitude")
                .HasColumnType("float");

            builder.Property(p => p.Longitude)
                .HasColumnName("Longitude")
                .HasColumnType("float");

            builder.Property(p => p.CreatedAt)
                .HasColumnName("CreatedAt")
                .IsRequired();

            builder.Property(p => p.Status)
                .HasColumnName("Status")
                .IsRequired();

            builder.Property(p => p.ResolvedAt)
                .HasColumnName("ResolvedAt");

            builder.Property(p => p.ResolvedBy)
                .HasColumnName("ResolvedBy")
                .HasMaxLength(256);

            builder.Property(p => p.Note)
                .HasColumnName("Note")
                .HasMaxLength(1000);

            builder.Ignore(p => p.MapUrl);

            builder.HasOne(p => p.Customer)
                .WithMany()
                .HasForeignKey(p => p.CustomerId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasOne(p => p.Order)
                .WithMany()
                .HasForeignKey(p => p.OrderId)
                .OnDelete(DeleteBehavior.SetNull);

            builder.HasIndex(p => new { p.Status, p.CreatedAt });
            builder.HasIndex(p => p.CustomerId);
            builder.HasIndex(p => p.OrderId);
        }
    }
}
