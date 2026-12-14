using CaronaAlvinegra.Domain.Enums;

namespace CaronaAlvinegra.Domain.Services;

public record ObservacaoDemanda(
    DateTime Data,
    TimeOnly HorarioSaida,
    Guid AdversarioId,
    Guid CompeticaoId,
    Rota Rota,
    int Embarcados);

public record DadosJogoAlvo(
    DateTime Data,
    TimeOnly HorarioSaida,
    Guid AdversarioId,
    Guid CompeticaoId);

public record ResultadoPrevisaoRota(
    Rota Rota,
    int? Previsto,
    int? FaixaMin,
    int? FaixaMax);

public record ResultadoPrevisao(
    string Metodo,
    List<ResultadoPrevisaoRota> Rotas);
