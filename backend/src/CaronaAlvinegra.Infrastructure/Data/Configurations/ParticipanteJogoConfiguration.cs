using CaronaAlvinegra.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CaronaAlvinegra.Infrastructure.Data.Configurations;

public class ParticipanteJogoConfiguration : IEntityTypeConfiguration<ParticipanteJogo>
{
    public void Configure(EntityTypeBuilder<ParticipanteJogo> builder)
    {
        builder.ToTable("ParticipantesJogo");
        builder.HasKey(x => new { x.JogoId, x.ParticipanteId });

        builder.HasOne<Jogo>()
            .WithMany()
            .HasForeignKey(x => x.JogoId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne<Participante>()
            .WithMany()
            .HasForeignKey(x => x.ParticipanteId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
