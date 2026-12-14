using CaronaAlvinegra.Domain.Enums;

namespace CaronaAlvinegra.Application.Dtos;

public record PrevisaoRotaResponse(
    Rota Rota,
    int? Previsto,
    int? FaixaMin,
    int? FaixaMax,
    int Vans,
    int Spins,
    int Escalar,
    string Mensagem);

public record PrevisaoDemandaResponse(
    Guid JogoId,
    string Metodo,
    int Observacoes,
    List<PrevisaoRotaResponse> Rotas);
