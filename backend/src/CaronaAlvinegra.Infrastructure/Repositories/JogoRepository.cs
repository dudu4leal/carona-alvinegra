using CaronaAlvinegra.Application.Interfaces;
using CaronaAlvinegra.Domain.Entities;
using CaronaAlvinegra.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace CaronaAlvinegra.Infrastructure.Repositories;

public class JogoRepository : IJogoRepository
{
    private readonly ApplicationDbContext _context;

    public JogoRepository(ApplicationDbContext context)
    {
        _context = context;
    }

    public Task<Jogo?> GetByIdAsync(Guid id) =>
        _context.Jogos
            .Include(j => j.Competicao)
            .Include(j => j.Adversario)
            .Include(j => j.Estadio)
            .FirstOrDefaultAsync(j => j.Id == id);

    public Task<List<Jogo>> GetAllAsync() =>
        _context.Jogos
            .Include(j => j.Competicao)
            .Include(j => j.Adversario)
            .Include(j => j.Estadio)
            .OrderBy(j => j.Data)
            .ToListAsync();

    public Task<bool> ExistsByAdversarioAsync(Guid adversarioId) =>
        _context.Jogos.AnyAsync(j => j.AdversarioId == adversarioId);

    public Task<bool> ExistsByCompeticaoAsync(Guid competicaoId) =>
        _context.Jogos.AnyAsync(j => j.CompeticaoId == competicaoId);

    public Task<bool> ExistsByEstadioAsync(Guid estadioId) =>
        _context.Jogos.AnyAsync(j => j.EstadioId == estadioId);

    public async Task<List<int>> GetAnosComJogoFinalizadoAsync()
    {
        var datas = await _context.Jogos
            .Where(j => j.Finalizado)
            .Select(j => j.Data)
            .ToListAsync();

        // .Year em C# sobre o DateTime UTC materializado (sem EXTRACT no SQL).
        return datas.Select(d => d.Year).Distinct().ToList();
    }

    public async Task AddAsync(Jogo jogo)
    {
        await _context.Jogos.AddAsync(jogo);
    }

    public void Update(Jogo jogo) => _context.Jogos.Update(jogo);

    public void Remove(Jogo jogo) => _context.Jogos.Remove(jogo);

    public Task SaveChangesAsync() => _context.SaveChangesAsync();
}
