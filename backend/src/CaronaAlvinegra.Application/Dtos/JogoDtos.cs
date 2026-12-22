namespace CaronaAlvinegra.Application.Dtos;

public record JogoCreateRequest(
    Guid CompeticaoId,
    Guid AdversarioId,
    Guid EstadioId,
    DateTime Data,
    TimeOnly HorarioSaida,
    string PontoEmbarque);

public record JogoUpdateRequest(
    Guid CompeticaoId,
    Guid AdversarioId,
    Guid EstadioId,
    DateTime Data,
    TimeOnly HorarioSaida,
    string PontoEmbarque);

public record JogoResponse(
    Guid Id,
    Guid CompeticaoId,
    string CompeticaoNome,
    string CompeticaoCodigo,
    Guid AdversarioId,
    string AdversarioNome,
    Guid? EstadioId,
    string? EstadioNome,
    string? EstadioCidade,
    DateTime Data,
    TimeOnly HorarioSaida,
    string PontoEmbarque,
    bool Finalizado,
    DateTime? FinalizadoEm);
