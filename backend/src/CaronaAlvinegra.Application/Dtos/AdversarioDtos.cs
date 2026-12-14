namespace CaronaAlvinegra.Application.Dtos;

public record AdversarioRequest(string Nome);
public record AdversarioLogoRequest(string Logo);
public record AdversarioResponse(Guid Id, string Nome, string? Logo);
