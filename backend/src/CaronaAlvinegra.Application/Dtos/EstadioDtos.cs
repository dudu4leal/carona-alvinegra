namespace CaronaAlvinegra.Application.Dtos;

public record EstadioRequest(string Nome, string Cidade);

public record EstadioResponse(Guid Id, string Nome, string Cidade);
