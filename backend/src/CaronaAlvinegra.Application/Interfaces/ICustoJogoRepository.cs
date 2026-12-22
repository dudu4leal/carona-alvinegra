using CaronaAlvinegra.Domain.Entities;

namespace CaronaAlvinegra.Application.Interfaces;

public interface ICustoJogoRepository
{
    Task<CustoJogo?> GetByIdAsync(Guid id);
    Task<List<CustoJogo>> GetByJogoAsync(Guid jogoId);
    Task<List<CustoJogo>> GetByJogosAsync(IReadOnlyCollection<Guid> jogoIds);
    Task AddAsync(CustoJogo custo);
    void Update(CustoJogo custo);
    void Remove(CustoJogo custo);
    Task SaveChangesAsync();
}
