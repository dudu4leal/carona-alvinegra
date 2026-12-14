using CaronaAlvinegra.Domain.Services;

namespace CaronaAlvinegra.Domain.Tests;

public class SugestorVeiculosTests
{
    [Theory]
    [InlineData(0, 0, 0, 0)]
    [InlineData(5, 0, 1, 0)]
    [InlineData(9, 0, 0, 9)]
    [InlineData(12, 1, 0, 0)]
    [InlineData(20, 1, 1, 0)]
    [InlineData(24, 2, 0, 0)]
    [InlineData(30, 2, 0, 0)]
    public void Calcular_TabelaDeReferencia(int passageiros, int vans, int spins, int escalar)
    {
        var sugestao = SugestorVeiculos.Calcular(passageiros);

        Assert.Equal(new SugestaoVeiculos(vans, spins, escalar), sugestao);
    }
}
