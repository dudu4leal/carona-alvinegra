using CaronaAlvinegra.Domain.Enums;

namespace CaronaAlvinegra.Domain.Entities;

public class Alocacao
{
    private readonly List<VanAlocada> _vans = new();
    private readonly List<Guid> _participantesEscalados = new();

    public Guid Id { get; private set; }
    public Guid JogoId { get; private set; }
    public Rota Rota { get; private set; }
    public IReadOnlyList<VanAlocada> Vans => _vans.AsReadOnly();
    public SpinAlocado? Spin { get; private set; }
    public IReadOnlyList<Guid> ParticipantesEscalados => _participantesEscalados.AsReadOnly();

    public Alocacao(Guid jogoId, Rota rota)
    {
        Id = Guid.NewGuid();
        JogoId = jogoId;
        Rota = rota;
    }

    public void AdicionarVan(VanAlocada van) => _vans.Add(van);

    public void RemoverVan(Guid vanId) => _vans.RemoveAll(v => v.Id == vanId);

    public void DefinirSpin(SpinAlocado spin) => Spin = spin;

    public void RemoverSpin() => Spin = null;

    public VanAlocada? ObterVan(Guid vanId) => _vans.FirstOrDefault(v => v.Id == vanId);

    public void Escalar(IEnumerable<Guid> participanteIds)
    {
        foreach (var participanteId in participanteIds.Distinct())
        {
            if (!_participantesEscalados.Contains(participanteId))
                _participantesEscalados.Add(participanteId);
        }
    }

    /// <summary>
    /// Remove os participantes de tudo o que é "posição" nesta alocação: vans, spin e escalados.
    /// Usado antes de inserir no destino, inclusive quando o destino é de outra rota
    /// (movimentação manual entre rotas).
    /// </summary>
    public void RemoverParticipantes(IEnumerable<Guid> participanteIds)
    {
        var ids = participanteIds.ToList();

        foreach (var van in _vans)
            van.RemoverParticipantes(ids);

        Spin?.RemoverParticipantes(ids);

        var remover = ids.ToHashSet();
        _participantesEscalados.RemoveAll(id => remover.Contains(id));
    }
}
