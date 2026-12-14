using CaronaAlvinegra.Domain.Enums;

namespace CaronaAlvinegra.Application.Dtos;

public record ExplicarAlocacaoRequest(Rota? Rota);

public record ExplicacaoAlocacaoResponse(string Texto);
