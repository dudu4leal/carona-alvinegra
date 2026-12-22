namespace CaronaAlvinegra.Domain.Entities;

public class CheckinEmbarque
{
    public Guid Id { get; private set; }
    public Guid ParticipanteId { get; private set; }
    public Guid JogoId { get; private set; }
    public bool EmbarcouIda { get; private set; }
    public DateTime? HorarioIda { get; private set; }
    public bool EmbarcouVolta { get; private set; }
    public DateTime? HorarioVolta { get; private set; }

    private CheckinEmbarque() { }

    public CheckinEmbarque(Guid participanteId, Guid jogoId, DateTime horarioIda)
        : this(participanteId, jogoId)
    {
        EmbarcouIda = true;
        HorarioIda = horarioIda;
    }

    public CheckinEmbarque(Guid participanteId, Guid jogoId)
    {
        Id = Guid.NewGuid();
        ParticipanteId = participanteId;
        JogoId = jogoId;
    }

    public void EmbarcarIda(DateTime horario)
    {
        if (EmbarcouIda)
            return;

        EmbarcouIda = true;
        HorarioIda = horario;
    }

    public void DesembarcarIda()
    {
        EmbarcouIda = false;
        HorarioIda = null;
    }

    public void EmbarcarVolta(DateTime horario)
    {
        if (EmbarcouVolta)
            return;

        EmbarcouVolta = true;
        HorarioVolta = horario;
    }

    public void DesembarcarVolta()
    {
        EmbarcouVolta = false;
        HorarioVolta = null;
    }
}
