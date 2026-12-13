using CaronaAlvinegra.Domain.Exceptions;

namespace CaronaAlvinegra.Domain.Entities;

public class SpinAlocado
{
    private List<Guid> _participanteIds = new();

    public Guid Id { get; private set; }
    public IReadOnlyList<Guid> ParticipanteIds => _participanteIds.AsReadOnly();
    public int Ocupacao => _participanteIds.Count;

    private SpinAlocado() { }

    public SpinAlocado(IReadOnlyList<Guid> participanteIds)
    {
        Id = Guid.NewGuid();
        DefinirParticipantes(participanteIds);
    }

    public void DefinirParticipantes(IReadOnlyList<Guid> participanteIds)
    {
        var ids = (participanteIds ?? Array.Empty<Guid>()).Distinct().ToList();
        ValidarCapacidade(ids.Count);
        _participanteIds = ids;
    }

    public void AdicionarParticipantes(IEnumerable<Guid> participanteIds)
    {
        var ids = _participanteIds.Concat(participanteIds).Distinct().ToList();
        ValidarCapacidade(ids.Count);
        _participanteIds = ids;
    }

    public void RemoverParticipantes(IEnumerable<Guid> participanteIds)
    {
        var remover = participanteIds.ToHashSet();
        _participanteIds = _participanteIds.Where(id => !remover.Contains(id)).ToList();
    }

    private static void ValidarCapacidade(int total)
    {
        if (total > Spin.Capacidade)
            throw new DomainException($"Spin lotada: capacidade {Spin.Capacidade}.");
    }
}
