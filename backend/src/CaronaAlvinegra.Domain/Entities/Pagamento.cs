using CaronaAlvinegra.Domain.Enums;
using CaronaAlvinegra.Domain.Exceptions;

namespace CaronaAlvinegra.Domain.Entities;

public class Pagamento
{
    public Guid Id { get; private set; }
    public Guid ParticipanteId { get; private set; }
    public Guid JogoId { get; private set; }
    public bool Pago { get; private set; }
    public DateTime? PagoEm { get; private set; }
    public OrigemPagamento Origem { get; private set; } = OrigemPagamento.Dinheiro;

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

    /// <summary>Marcar pago usando 1 crédito. Idempotente no crédito; recusa se já pago em dinheiro.</summary>
    public void MarcarPagoComCredito(DateTime pagoEmUtc)
    {
        if (pagoEmUtc.Kind != DateTimeKind.Utc)
            throw new DomainException("A data do pagamento deve ser UTC.");

        if (Pago && Origem == OrigemPagamento.Dinheiro)
            throw new DomainException("Pagamento já foi marcado como pago.");

        if (Pago && Origem == OrigemPagamento.Credito)
            return;

        Pago = true;
        PagoEm = pagoEmUtc;
        Origem = OrigemPagamento.Credito;
    }

    public void DesmarcarPago()
    {
        Pago = false;
        PagoEm = null;
        Origem = OrigemPagamento.Dinheiro;
    }
}
