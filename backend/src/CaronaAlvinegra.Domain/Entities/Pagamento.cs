using CaronaAlvinegra.Domain.Exceptions;

namespace CaronaAlvinegra.Domain.Entities;

public class Pagamento
{
    public Guid Id { get; private set; }
    public Guid ParticipanteId { get; private set; }
    public Guid JogoId { get; private set; }
    public bool Pago { get; private set; }
    public DateTime? PagoEm { get; private set; }

    public Pagamento(Guid participanteId, Guid jogoId)
    {
        Id = Guid.NewGuid();
        ParticipanteId = participanteId;
        JogoId = jogoId;
        Pago = false;
    }

    public void MarcarPago(DateTime pagoEmUtc)
    {
        if (pagoEmUtc.Kind != DateTimeKind.Utc)
            throw new DomainException("A data do pagamento deve ser UTC.");

        if (Pago)
            return;

        Pago = true;
        PagoEm = pagoEmUtc;
    }

    public void DesmarcarPago()
    {
        Pago = false;
        PagoEm = null;
    }
}
