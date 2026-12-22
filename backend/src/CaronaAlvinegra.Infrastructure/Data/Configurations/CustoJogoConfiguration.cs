using CaronaAlvinegra.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CaronaAlvinegra.Infrastructure.Data.Configurations;

public class CustoJogoConfiguration : IEntityTypeConfiguration<CustoJogo>
{
    public void Configure(EntityTypeBuilder<CustoJogo> builder)
    {
        builder.ToTable("CustosJogo");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Nome).HasMaxLength(CustoJogo.NomeMaximo).IsRequired();
        builder.Property(c => c.Valor).HasPrecision(10, 2).IsRequired();

        builder.HasOne<Jogo>()
            .WithMany()
            .HasForeignKey(c => c.JogoId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
