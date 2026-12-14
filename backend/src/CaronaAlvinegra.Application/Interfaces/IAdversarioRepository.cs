using CaronaAlvinegra.Domain.Entities;

namespace CaronaAlvinegra.Application.Interfaces;

public interface IAdversarioRepository
{
    Task<Adversario?> GetByIdAsync(Guid id);
    Task<List<Adversario>> GetAllAsync();
    Task<bool> ExistsByNomeAsync(string nome, Guid? ignorarId = null);
    Task AddAsync(Adversario adversario);
    void Update(Adversario adversario);
    void Remove(Adversario adversario);
    Task SaveChangesAsync();
}
