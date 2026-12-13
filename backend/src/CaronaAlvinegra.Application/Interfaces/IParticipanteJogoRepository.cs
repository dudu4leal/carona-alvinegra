using CaronaAlvinegra.Domain.Entities;

namespace CaronaAlvinegra.Application.Interfaces;

public interface IParticipanteJogoRepository
{
    Task<List<Guid>> GetParticipanteIdsAsync(Guid jogoId);
    Task<bool> ExistsAsync(Guid jogoId, Guid participanteId);
    Task<ParticipanteJogo?> GetAsync(Guid jogoId, Guid participanteId);
    Task AddAsync(ParticipanteJogo item);
    void Remove(ParticipanteJogo item);
    Task SaveChangesAsync();
}
