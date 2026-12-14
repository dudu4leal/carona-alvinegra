using CaronaAlvinegra.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CaronaAlvinegra.Infrastructure.Data.Configurations;

public class CompeticaoConfiguration : IEntityTypeConfiguration<Competicao>
{
    public void Configure(EntityTypeBuilder<Competicao> builder)
    {
        builder.ToTable("Competicoes");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Nome).HasMaxLength(100).IsRequired();
        builder.Property(c => c.Codigo).HasMaxLength(20).IsRequired();
        builder.HasIndex(c => c.Nome).IsUnique();
        builder.HasIndex(c => c.Codigo).IsUnique();
    }
}
