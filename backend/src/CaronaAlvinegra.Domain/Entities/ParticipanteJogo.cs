namespace CaronaAlvinegra.Domain.Entities;

public class ParticipanteJogo
{
    public Guid JogoId { get; private set; }
    public Guid ParticipanteId { get; private set; }

    private ParticipanteJogo() { }

    public ParticipanteJogo(Guid jogoId, Guid participanteId)
    {
        JogoId = jogoId;
        ParticipanteId = participanteId;
    }
}
