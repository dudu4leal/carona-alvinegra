using CaronaAlvinegra.Domain.Entities;

namespace CaronaAlvinegra.Domain.Services;

public record SugestaoVeiculos(int Vans, int Spins, int Escalar);

public static class SugestorVeiculos
{
    public const int OcupacaoMinimaVan = 12;

    public static SugestaoVeiculos Calcular(int passageiros)
    {
        if (passageiros <= 0)
            return new SugestaoVeiculos(0, 0, 0);

        var k = (passageiros + Van.Capacidade - 1) / Van.Capacidade;

        if (OcupacaoMinimaVan * k <= passageiros)
            return new SugestaoVeiculos(k, 0, 0);

        var vans = k - 1;
        var sobra = passageiros - Van.Capacidade * vans;

        return sobra <= Spin.Capacidade
            ? new SugestaoVeiculos(vans, 1, 0)
            : new SugestaoVeiculos(vans, 0, sobra);
    }
}
