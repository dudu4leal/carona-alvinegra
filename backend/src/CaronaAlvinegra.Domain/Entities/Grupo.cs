using CaronaAlvinegra.Domain.Enums;
using CaronaAlvinegra.Domain.Exceptions;

namespace CaronaAlvinegra.Domain.Entities;

public class Grupo
{
    public const int CapacidadeMaxima = 15;

    private readonly List<Participante> _participantes = new();

    public Guid Id { get; private set; }
    public string Nome { get; private set; }
    public Rota Rota { get; private set; }
    public IReadOnlyCollection<Participante> Participantes => _participantes.AsReadOnly();

    public Grupo(string nome, Rota rota)
    {
        Id = Guid.NewGuid();
        Nome = ValidarNome(nome);
        Rota = rota;
    }

    public void Atualizar(string nome, Rota rota)
    {
        if (_participantes.Any(p => p.Rota != rota))
            throw new DomainException("Não é possível mudar a rota: há participantes com rota diferente.");

        Nome = ValidarNome(nome);
        Rota = rota;
    }

    private static string ValidarNome(string nome)
    {
        if (string.IsNullOrWhiteSpace(nome))
            throw new DomainException("Nome do grupo é obrigatório.");

        return nome.Trim();
    }

    public void AdicionarParticipante(Participante participante)
    {
        if (_participantes.Count >= CapacidadeMaxima)
            throw new DomainException($"Grupo já atingiu a capacidade máxima de {CapacidadeMaxima} participantes.");

        if (participante.Rota != Rota)
            throw new DomainException("Rota do participante deve ser a mesma do grupo.");

        _participantes.Add(participante);
    }

    public void RemoverParticipante(Guid participanteId)
    {
        _participantes.RemoveAll(p => p.Id == participanteId);
    }
}
