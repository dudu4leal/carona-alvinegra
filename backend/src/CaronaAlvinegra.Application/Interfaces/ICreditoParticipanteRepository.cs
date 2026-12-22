using CaronaAlvinegra.Domain.Entities;

namespace CaronaAlvinegra.Application.Interfaces;

public interface ICreditoParticipanteRepository
{
    Task<CreditoParticipante?> GetByIdAsync(Guid id);
    Task<List<CreditoParticipante>> GetByParticipanteAsync(Guid participanteId);
    Task<List<CreditoParticipante>> GetDisponiveisAsync(IReadOnlyCollection<Guid> participanteIds);
    Task<List<CreditoParticipante>> GetTodosDisponiveisAsync();
    Task<CreditoParticipante?> GetUsadoAsync(Guid participanteId, Guid jogoId);
    Task<List<CreditoParticipante>> GetGeradosNoJogoAsync(Guid jogoId);
    Task<int> ContarUsadosNoJogoAsync(Guid jogoId);
    Task AddAsync(CreditoParticipante credito);
    void Update(CreditoParticipante credito);
    void Remove(CreditoParticipante credito);
    Task SaveChangesAsync();
}
