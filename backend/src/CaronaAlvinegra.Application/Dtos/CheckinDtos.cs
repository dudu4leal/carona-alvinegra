namespace CaronaAlvinegra.Application.Dtos;

public record CheckinResponse(
    Guid ParticipanteId,
    Guid JogoId,
    bool Embarcou,
    DateTime? HorarioCheckin);
