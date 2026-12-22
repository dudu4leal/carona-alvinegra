namespace CaronaAlvinegra.Application.Dtos;

public record UsuarioResponse(
    string Id,
    string Email,
    string Perfil,
    Guid? ParticipanteId,
    string? ParticipanteNome);

public record CriarUsuarioRequest(
    string Email,
    string Senha,
    string Perfil,
    Guid? ParticipanteId);

public record UsuarioIdentity(
    string Id,
    string Email,
    IList<string> Papeis);
