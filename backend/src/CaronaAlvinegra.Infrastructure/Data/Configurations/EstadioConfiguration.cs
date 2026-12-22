using CaronaAlvinegra.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CaronaAlvinegra.Infrastructure.Data.Configurations;

public class EstadioConfiguration : IEntityTypeConfiguration<Estadio>
{
    public void Configure(EntityTypeBuilder<Estadio> builder)
    {
        builder.ToTable("Estadios");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Nome).HasMaxLength(100).IsRequired();
        builder.Property(e => e.Cidade).HasMaxLength(100).IsRequired();
        builder.HasIndex(e => new { e.Nome, e.Cidade }).IsUnique();
    }
}
