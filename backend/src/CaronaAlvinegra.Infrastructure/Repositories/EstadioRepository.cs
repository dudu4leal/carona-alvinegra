using CaronaAlvinegra.Application.Interfaces;
using CaronaAlvinegra.Domain.Entities;
using CaronaAlvinegra.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace CaronaAlvinegra.Infrastructure.Repositories;

public class EstadioRepository : IEstadioRepository
{
    private readonly ApplicationDbContext _context;

    public EstadioRepository(ApplicationDbContext context)
    {
        _context = context;
    }

    public Task<Estadio?> GetByIdAsync(Guid id) =>
        _context.Estadios.FirstOrDefaultAsync(e => e.Id == id);

    public Task<List<Estadio>> GetAllAsync() =>
        _context.Estadios.OrderBy(e => e.Nome).ThenBy(e => e.Cidade).ToListAsync();

    public Task<bool> ExistsByNomeCidadeAsync(string nome, string cidade, Guid? ignorarId = null) =>
        _context.Estadios.AnyAsync(e =>
            e.Nome.ToLower() == nome.ToLower() &&
            e.Cidade.ToLower() == cidade.ToLower() &&
            (ignorarId == null || e.Id != ignorarId));

    public async Task AddAsync(Estadio estadio) =>
        await _context.Estadios.AddAsync(estadio);

    public void Update(Estadio estadio) => _context.Estadios.Update(estadio);

    public void Remove(Estadio estadio) => _context.Estadios.Remove(estadio);

    public Task SaveChangesAsync() => _context.SaveChangesAsync();
}
