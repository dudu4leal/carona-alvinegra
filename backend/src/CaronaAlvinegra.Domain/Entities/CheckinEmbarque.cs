namespace CaronaAlvinegra.Domain.Entities;

public class CheckinEmbarque
{
    public Guid Id { get; private set; }
    public Guid ParticipanteId { get; private set; }
    public Guid JogoId { get; private set; }
    public bool Embarcou { get; private set; }
    public DateTime? HorarioCheckin { get; private set; }

    private CheckinEmbarque() { }

    public CheckinEmbarque(Guid participanteId, Guid jogoId, DateTime horarioCheckin)
    {
        Id = Guid.NewGuid();
        ParticipanteId = participanteId;
        JogoId = jogoId;
        Embarcou = true;
        HorarioCheckin = horarioCheckin;
    }

    public void Embarcar(DateTime horarioCheckin)
    {
        if (Embarcou)
            return;

        Embarcou = true;
        HorarioCheckin = horarioCheckin;
    }

    public void Desembarcar()
    {
        Embarcou = false;
        HorarioCheckin = null;
    }
}
