using CaronaAlvinegra.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CaronaAlvinegra.Infrastructure.Data.Configurations;

public class ParametroFinanceiroConfiguration : IEntityTypeConfiguration<ParametroFinanceiro>
{
    public void Configure(EntityTypeBuilder<ParametroFinanceiro> builder)
    {
        builder.ToTable("ParametrosFinanceiros");
        builder.HasKey(p => p.Id);
        builder.Property(p => p.ValorParticipante).HasPrecision(10, 2).IsRequired();
        builder.Property(p => p.ValorVan).HasPrecision(10, 2).IsRequired();
        builder.Property(p => p.ValorSpin).HasPrecision(10, 2).IsRequired();
    }
}
