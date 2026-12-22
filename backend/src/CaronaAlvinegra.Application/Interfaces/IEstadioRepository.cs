using CaronaAlvinegra.Domain.Entities;

namespace CaronaAlvinegra.Application.Interfaces;

public interface IEstadioRepository
{
    Task<Estadio?> GetByIdAsync(Guid id);
    Task<List<Estadio>> GetAllAsync();
    Task<bool> ExistsByNomeCidadeAsync(string nome, string cidade, Guid? ignorarId = null);
    Task AddAsync(Estadio estadio);
    void Update(Estadio estadio);
    void Remove(Estadio estadio);
    Task SaveChangesAsync();
}
