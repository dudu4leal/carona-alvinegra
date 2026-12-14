using CaronaAlvinegra.Domain.Exceptions;

namespace CaronaAlvinegra.Domain.Entities;

public class Jogo
{
    public Guid Id { get; private set; }
    public Guid CompeticaoId { get; private set; }
    public Guid AdversarioId { get; private set; }
    public Competicao Competicao { get; private set; } = null!;
    public Adversario Adversario { get; private set; } = null!;
    public DateTime Data { get; private set; }
    public TimeOnly HorarioSaida { get; private set; }
    public string PontoEmbarque { get; private set; } = string.Empty;

    private Jogo() { }

    public Jogo(
        Competicao competicao,
        Adversario adversario,
        DateTime data,
        TimeOnly horarioSaida,
        string pontoEmbarque)
    {
        Id = Guid.NewGuid();
        Competicao = competicao;
        Adversario = adversario;
        CompeticaoId = competicao.Id;
        AdversarioId = adversario.Id;
        Data = data;
        HorarioSaida = horarioSaida;
        PontoEmbarque = ValidarPontoEmbarque(pontoEmbarque);
    }

    public void Atualizar(
        Competicao competicao,
        Adversario adversario,
        DateTime data,
        TimeOnly horarioSaida,
        string pontoEmbarque)
    {
        Competicao = competicao;
        Adversario = adversario;
        CompeticaoId = competicao.Id;
        AdversarioId = adversario.Id;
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
}
