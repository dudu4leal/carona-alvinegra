namespace CaronaAlvinegra.Application.Dtos;

public record CheckinResponse(
    Guid ParticipanteId,
    Guid JogoId,
    bool EmbarcouIda,
    DateTime? HorarioIda,
    bool EmbarcouVolta,
    DateTime? HorarioVolta);
