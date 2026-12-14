using CaronaAlvinegra.Domain.Entities;

namespace CaronaAlvinegra.Application.Interfaces;

public interface ICompeticaoRepository
{
    Task<Competicao?> GetByIdAsync(Guid id);
    Task<List<Competicao>> GetAllAsync();
    Task<bool> ExistsByNomeAsync(string nome, Guid? ignorarId = null);
    Task<bool> ExistsByCodigoAsync(string codigo, Guid? ignorarId = null);
    Task AddAsync(Competicao competicao);
    void Update(Competicao competicao);
    void Remove(Competicao competicao);
    Task SaveChangesAsync();
}
