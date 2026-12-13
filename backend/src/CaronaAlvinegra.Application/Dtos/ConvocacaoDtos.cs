using CaronaAlvinegra.Domain.Enums;

namespace CaronaAlvinegra.Application.Dtos;

public record ConvocadoResponse(
    Guid ParticipanteId,
    string Nome,
    Rota Rota,
    Guid? GrupoId,
    bool Pago);

public record ConvocarParticipantesRequest(List<Guid> ParticipanteIds);
