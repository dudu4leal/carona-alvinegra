namespace CaronaAlvinegra.Application.Dtos;

public record CompeticaoRequest(string Nome, string Codigo);
public record CompeticaoResponse(Guid Id, string Nome, string Codigo);
