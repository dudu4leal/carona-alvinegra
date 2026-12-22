using CaronaAlvinegra.Domain.Exceptions;

namespace CaronaAlvinegra.Domain.Entities;

/// <summary>Crédito de uma viagem do participante (1 crédito = 1 viagem).</summary>
public class CreditoParticipante
{
    public Guid Id { get; private set; }
    public Guid ParticipanteId { get; private set; }
    public Guid? JogoOrigemId { get; private set; }
    public Guid? JogoUsoId { get; private set; }
    public DateTime CriadoEm { get; private set; }

    public bool Disponivel => JogoUsoId is null;

    private CreditoParticipante() { }

    public CreditoParticipante(Guid participanteId, Guid jogoOrigemId, DateTime criadoEmUtc)
    {
        if (participanteId == Guid.Empty)
            throw new DomainException("Participante é obrigatório.");

        if (jogoOrigemId == Guid.Empty)
            throw new DomainException("Jogo é obrigatório.");

        if (criadoEmUtc.Kind != DateTimeKind.Utc)
            throw new DomainException("A data do crédito deve ser UTC.");

        Id = Guid.NewGuid();
        ParticipanteId = participanteId;
        JogoOrigemId = jogoOrigemId;
        CriadoEm = criadoEmUtc;
    }

    public void Usar(Guid jogoUsoId)
    {
        if (!Disponivel)
            throw new DomainException("Crédito já utilizado.");

        if (jogoUsoId == Guid.Empty)
            throw new DomainException("Jogo é obrigatório.");

        JogoUsoId = jogoUsoId;
    }

    /// <summary>Volta o crédito a ficar disponível (desfaz o uso). Idempotente.</summary>
    public void Liberar() => JogoUsoId = null;
}
