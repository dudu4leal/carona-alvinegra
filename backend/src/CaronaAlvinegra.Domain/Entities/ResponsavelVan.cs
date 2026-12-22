using CaronaAlvinegra.Domain.Exceptions;

namespace CaronaAlvinegra.Domain.Entities;

public class ResponsavelVan
{
    public string UsuarioId { get; private set; } = string.Empty;
    public Guid ParticipanteId { get; private set; }
    public Participante Participante { get; private set; } = null!;

    private ResponsavelVan() { }

    public ResponsavelVan(string usuarioId, Guid participanteId)
    {
        if (string.IsNullOrWhiteSpace(usuarioId))
            throw new DomainException("Usuário é obrigatório.");

        if (participanteId == Guid.Empty)
            throw new DomainException("Participante é obrigatório.");

        UsuarioId = usuarioId.Trim();
        ParticipanteId = participanteId;
    }
}
