using CaronaAlvinegra.Domain.Entities;

namespace CaronaAlvinegra.Application.Interfaces;

public interface ICheckinEmbarqueRepository
{
    Task<CheckinEmbarque?> GetByParticipanteJogoAsync(Guid participanteId, Guid jogoId);
    Task<List<CheckinEmbarque>> GetByJogoAsync(Guid jogoId);
    Task<List<CheckinEmbarque>> GetAllAsync();
    Task AddAsync(CheckinEmbarque checkin);
    void Update(CheckinEmbarque checkin);
    void Remove(CheckinEmbarque checkin);
    Task SaveChangesAsync();
}
