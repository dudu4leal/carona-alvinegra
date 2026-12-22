using CaronaAlvinegra.Domain.Entities;

namespace CaronaAlvinegra.Application.Interfaces;

public interface IResponsavelVanRepository
{
    Task<Guid?> GetParticipanteIdByUsuarioAsync(string usuarioId);
    Task<ResponsavelVan?> GetByUsuarioAsync(string usuarioId);
    Task<List<ResponsavelVan>> GetAllAsync();
    Task<bool> ExistePorParticipanteAsync(Guid participanteId);
    Task AddAsync(ResponsavelVan responsavelVan);
    void Remove(ResponsavelVan responsavelVan);
    Task SaveChangesAsync();
}
