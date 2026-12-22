using CaronaAlvinegra.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CaronaAlvinegra.Infrastructure.Data.Configurations;

public class CreditoParticipanteConfiguration : IEntityTypeConfiguration<CreditoParticipante>
{
    public void Configure(EntityTypeBuilder<CreditoParticipante> builder)
    {
        builder.ToTable("CreditosParticipante");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.CriadoEm).IsRequired();
        builder.Ignore(c => c.Disponivel);

        builder.HasOne<Participante>()
            .WithMany()
            .HasForeignKey(c => c.ParticipanteId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne<Jogo>()
            .WithMany()
            .HasForeignKey(c => c.JogoOrigemId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne<Jogo>()
            .WithMany()
            .HasForeignKey(c => c.JogoUsoId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasIndex(c => new { c.ParticipanteId, c.JogoOrigemId }).IsUnique();
        builder.HasIndex(c => new { c.ParticipanteId, c.JogoUsoId }).IsUnique();
    }
}
