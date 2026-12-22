using CaronaAlvinegra.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CaronaAlvinegra.Infrastructure.Data.Configurations;

public class ResponsavelVanConfiguration : IEntityTypeConfiguration<ResponsavelVan>
{
    public void Configure(EntityTypeBuilder<ResponsavelVan> builder)
    {
        builder.ToTable("ResponsaveisVan");
        builder.HasKey(r => r.UsuarioId);
        builder.Property(r => r.UsuarioId).IsRequired();

        builder.HasOne(r => r.Participante)
            .WithMany()
            .HasForeignKey(r => r.ParticipanteId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(r => r.ParticipanteId).IsUnique();
    }
}
