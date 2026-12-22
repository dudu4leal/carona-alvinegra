using CaronaAlvinegra.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CaronaAlvinegra.Infrastructure.Data.Configurations;

public class CheckinEmbarqueConfiguration : IEntityTypeConfiguration<CheckinEmbarque>
{
    public void Configure(EntityTypeBuilder<CheckinEmbarque> builder)
    {
        builder.ToTable("CheckinsEmbarque");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.ParticipanteId).IsRequired();
        builder.Property(c => c.JogoId).IsRequired();
        builder.Property(c => c.EmbarcouIda).IsRequired();
        builder.Property(c => c.HorarioIda);
        builder.Property(c => c.EmbarcouVolta).IsRequired();
        builder.Property(c => c.HorarioVolta);

        builder.HasOne<Participante>()
            .WithMany()
            .HasForeignKey(c => c.ParticipanteId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne<Jogo>()
            .WithMany()
            .HasForeignKey(c => c.JogoId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(c => new { c.ParticipanteId, c.JogoId }).IsUnique();
    }
}
