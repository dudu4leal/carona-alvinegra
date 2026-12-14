using CaronaAlvinegra.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CaronaAlvinegra.Infrastructure.Data.Configurations;

public class AdversarioConfiguration : IEntityTypeConfiguration<Adversario>
{
    public void Configure(EntityTypeBuilder<Adversario> builder)
    {
        builder.ToTable("Adversarios");
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Nome).HasMaxLength(100).IsRequired();
        builder.HasIndex(a => a.Nome).IsUnique();
        builder.Property(a => a.LogoContentType).HasMaxLength(100);
    }
}
