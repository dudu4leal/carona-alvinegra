using CaronaAlvinegra.Domain.Entities;

namespace CaronaAlvinegra.Application.Interfaces;

public interface IJogoRepository
{
    Task<Jogo?> GetByIdAsync(Guid id);
    Task<List<Jogo>> GetAllAsync();
    Task<bool> ExistsByAdversarioAsync(Guid adversarioId);
    Task<bool> ExistsByCompeticaoAsync(Guid competicaoId);
    Task<bool> ExistsByEstadioAsync(Guid estadioId);
    Task<List<int>> GetAnosComJogoFinalizadoAsync();
    Task AddAsync(Jogo jogo);
    void Update(Jogo jogo);
    void Remove(Jogo jogo);
    Task SaveChangesAsync();
}
