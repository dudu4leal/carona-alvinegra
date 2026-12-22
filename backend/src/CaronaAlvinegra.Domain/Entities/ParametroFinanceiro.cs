using CaronaAlvinegra.Domain.Exceptions;

namespace CaronaAlvinegra.Domain.Entities;

/// <summary>Valores vigentes da operação (linha única em ParametrosFinanceiros).</summary>
public class ParametroFinanceiro
{
    public const decimal ValorParticipantePadrao = 65m;
    public const decimal ValorVanPadrao = 800m;
    public const decimal ValorSpinPadrao = 460m;

    public Guid Id { get; private set; }
    public decimal ValorParticipante { get; private set; }
    public decimal ValorVan { get; private set; }
    public decimal ValorSpin { get; private set; }

    private ParametroFinanceiro() { }

    public ParametroFinanceiro(decimal valorParticipante, decimal valorVan, decimal valorSpin)
    {
        Id = Guid.NewGuid();
        (ValorParticipante, ValorVan, ValorSpin) = Validar(valorParticipante, valorVan, valorSpin);
    }

    public static ParametroFinanceiro Padrao() =>
        new(ValorParticipantePadrao, ValorVanPadrao, ValorSpinPadrao);

    public void Atualizar(decimal valorParticipante, decimal valorVan, decimal valorSpin)
    {
        var (vp, vv, vs) = Validar(valorParticipante, valorVan, valorSpin);

        ValorParticipante = vp;
        ValorVan = vv;
        ValorSpin = vs;
    }

    /// <summary>Valida antes de atribuir (atômico) e normaliza para 2 casas (AwayFromZero).</summary>
    internal static (decimal ValorParticipante, decimal ValorVan, decimal ValorSpin) Validar(
        decimal valorParticipante, decimal valorVan, decimal valorSpin)
    {
        var vp = Normalizar(valorParticipante);
        var vv = Normalizar(valorVan);
        var vs = Normalizar(valorSpin);

        if (vp <= 0)
            throw new DomainException("Valor do participante deve ser maior que zero.");

        if (vv <= 0)
            throw new DomainException("Custo da van deve ser maior que zero.");

        if (vs <= 0)
            throw new DomainException("Custo do spin deve ser maior que zero.");

        return (vp, vv, vs);
    }

    internal static decimal Normalizar(decimal valor) =>
        decimal.Round(valor, 2, MidpointRounding.AwayFromZero);
}
