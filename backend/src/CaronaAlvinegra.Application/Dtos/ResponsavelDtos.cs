using CaronaAlvinegra.Domain.Enums;

namespace CaronaAlvinegra.Application.Dtos;

public record ResponsavelPessoaResponse(Guid ParticipanteId, string Nome);

public record ResponsavelJogoResponse(
    Guid JogoId,
    Guid VanId,
    Rota Rota,
    Guid ResponsavelParticipanteId,
    bool Finalizado,
    List<ResponsavelPessoaResponse> Pessoas);
