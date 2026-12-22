using CaronaAlvinegra.Domain.Enums;

namespace CaronaAlvinegra.Application.Dtos;

public record ConvocadoResponse(
    Guid ParticipanteId,
    string Nome,
    Rota Rota,
    Guid? GrupoId,
    bool Pago,
    int CreditosDisponiveis,
    bool PagoComCredito);

public record ConvocarParticipantesRequest(List<Guid> ParticipanteIds);
public record RemoverParticipantesRequest(List<Guid> ParticipanteIds);
public record RemoverParticipantesResponse(int Removidos, int MantidosPorPago);
