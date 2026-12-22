using CaronaAlvinegra.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CaronaAlvinegra.Infrastructure.Data.Configurations;

public class JogoConfiguration : IEntityTypeConfiguration<Jogo>
{
    public void Configure(EntityTypeBuilder<Jogo> builder)
    {
        builder.ToTable("Jogos");
        builder.HasKey(j => j.Id);
        builder.Property(j => j.Data).IsRequired();
        builder.Property(j => j.HorarioSaida).IsRequired();
        builder.Property(j => j.PontoEmbarque).HasMaxLength(200).IsRequired();
        builder.Property(j => j.Finalizado).IsRequired();
        builder.Property(j => j.FinalizadoEm);
        builder.Property(j => j.ValorParticipante).HasPrecision(10, 2);
        builder.Property(j => j.ValorVan).HasPrecision(10, 2);
        builder.Property(j => j.ValorSpin).HasPrecision(10, 2);

        builder.HasOne(j => j.Competicao)
            .WithMany()
            .HasForeignKey(j => j.CompeticaoId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(j => j.Adversario)
            .WithMany()
            .HasForeignKey(j => j.AdversarioId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(j => j.Estadio)
            .WithMany()
            .HasForeignKey(j => j.EstadioId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
