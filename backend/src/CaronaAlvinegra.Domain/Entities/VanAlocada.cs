using CaronaAlvinegra.Domain.Exceptions;

namespace CaronaAlvinegra.Domain.Entities;

public class VanAlocada
{
    private List<Guid> _participanteIds = new();

    public Guid Id { get; private set; }
    public string Motorista { get; private set; } = string.Empty;
    public Guid ResponsavelId { get; private set; }
    public IReadOnlyList<Guid> ParticipanteIds => _participanteIds.AsReadOnly();
    public int Ocupacao => _participanteIds.Count;

    /// <summary>
    /// Responsável é isento (Spec 380/DA-003) só enquanto está na própria van; sai ao remover o
    /// participante. Regra única usada pelo financeiro e pelo uso de crédito (Spec 390).
    /// </summary>
    public bool ResponsavelNaVan => ResponsavelId != Guid.Empty && _participanteIds.Contains(ResponsavelId);

    private VanAlocada() { }

    public VanAlocada(string motorista, Guid responsavelId, IReadOnlyList<Guid> participanteIds)
    {
        Id = Guid.NewGuid();
        Motorista = motorista ?? string.Empty;
        ResponsavelId = responsavelId;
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

        if (remover.Contains(ResponsavelId))
            ResponsavelId = Guid.Empty;
    }

    public void DefinirResponsavel(string motorista, Guid responsavelId)
    {
        var motoristaNormalizado = (motorista ?? string.Empty).Trim();

        if (motoristaNormalizado.Length > 100)
            throw new DomainException("Motorista deve ter no máximo 100 caracteres.");

        Motorista = motoristaNormalizado;
        ResponsavelId = responsavelId;
    }

    private static void ValidarCapacidade(int total)
    {
        if (total > Van.Capacidade)
            throw new DomainException($"Van lotada: capacidade {Van.Capacidade}.");
    }
}
