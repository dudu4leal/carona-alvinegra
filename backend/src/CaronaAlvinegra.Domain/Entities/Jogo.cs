using CaronaAlvinegra.Domain.Exceptions;

namespace CaronaAlvinegra.Domain.Entities;

public class Jogo
{
    public Guid Id { get; private set; }
    public Guid CompeticaoId { get; private set; }
    public Guid AdversarioId { get; private set; }
    public Guid? EstadioId { get; private set; }
    public Competicao Competicao { get; private set; } = null!;
    public Adversario Adversario { get; private set; } = null!;
    public Estadio? Estadio { get; private set; }
    public DateTime Data { get; private set; }
    public TimeOnly HorarioSaida { get; private set; }
    public string PontoEmbarque { get; private set; } = string.Empty;
    public bool Finalizado { get; private set; }
    public DateTime? FinalizadoEm { get; private set; }
    public decimal? ValorParticipante { get; private set; }
    public decimal? ValorVan { get; private set; }
    public decimal? ValorSpin { get; private set; }

    private Jogo() { }

    public Jogo(
        Competicao competicao,
        Adversario adversario,
        Estadio estadio,
        DateTime data,
        TimeOnly horarioSaida,
        string pontoEmbarque,
        decimal? valorParticipante = null,
        decimal? valorVan = null,
        decimal? valorSpin = null)
    {
        Id = Guid.NewGuid();
        Competicao = competicao;
        Adversario = adversario;
        Estadio = estadio;
        CompeticaoId = competicao.Id;
        AdversarioId = adversario.Id;
        EstadioId = estadio.Id;
        Data = data;
        HorarioSaida = horarioSaida;
        PontoEmbarque = ValidarPontoEmbarque(pontoEmbarque);
        AplicarValoresFinanceiros(valorParticipante, valorVan, valorSpin);
    }

    /// <summary>Snapshot da criação: os três valores juntos (ou nenhum, em jogo legado).</summary>
    private void AplicarValoresFinanceiros(decimal? valorParticipante, decimal? valorVan, decimal? valorSpin)
    {
        if (valorParticipante is null && valorVan is null && valorSpin is null)
            return;

        if (valorParticipante is null || valorVan is null || valorSpin is null)
            throw new DomainException("Valores financeiros do jogo devem ser informados por completo.");

        var (vp, vv, vs) = ParametroFinanceiro.Validar(valorParticipante.Value, valorVan.Value, valorSpin.Value);

        ValorParticipante = vp;
        ValorVan = vv;
        ValorSpin = vs;
    }

    public void Atualizar(
        Competicao competicao,
        Adversario adversario,
        Estadio estadio,
        DateTime data,
        TimeOnly horarioSaida,
        string pontoEmbarque)
    {
        GarantirAberto();

        Competicao = competicao;
        Adversario = adversario;
        Estadio = estadio;
        CompeticaoId = competicao.Id;
        AdversarioId = adversario.Id;
        EstadioId = estadio.Id;
        Data = data;
        HorarioSaida = horarioSaida;
        PontoEmbarque = ValidarPontoEmbarque(pontoEmbarque);
    }

    private static string ValidarPontoEmbarque(string pontoEmbarque)
    {
        if (string.IsNullOrWhiteSpace(pontoEmbarque))
            throw new DomainException("Ponto de embarque é obrigatório.");

        return pontoEmbarque.Trim();
    }

    /// <summary>Fecha o jogo. Idempotente: repetir preserva o primeiro horário.</summary>
    public void Finalizar(DateTime finalizadoEmUtc)
    {
        if (finalizadoEmUtc.Kind != DateTimeKind.Utc)
            throw new DomainException("A data de finalização deve ser UTC.");

        if (Finalizado)
            return;

        Finalizado = true;
        FinalizadoEm = finalizadoEmUtc;
    }

    /// <summary>Lança se o jogo já foi finalizado (usada por toda escrita no jogo).</summary>
    public void GarantirAberto()
    {
        if (Finalizado)
            throw new DomainException("Jogo finalizado. Não é possível alterar.");
    }
}
