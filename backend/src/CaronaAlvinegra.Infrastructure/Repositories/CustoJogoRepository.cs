using CaronaAlvinegra.Application.Interfaces;
using CaronaAlvinegra.Domain.Entities;
using CaronaAlvinegra.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace CaronaAlvinegra.Infrastructure.Repositories;

public class CustoJogoRepository : ICustoJogoRepository
{
    private readonly ApplicationDbContext _context;

    public CustoJogoRepository(ApplicationDbContext context)
    {
        _context = context;
    }

    public Task<CustoJogo?> GetByIdAsync(Guid id) =>
        _context.CustosJogo.FirstOrDefaultAsync(c => c.Id == id);

    public Task<List<CustoJogo>> GetByJogoAsync(Guid jogoId) =>
        _context.CustosJogo
            .Where(c => c.JogoId == jogoId)
            .OrderBy(c => c.Nome)
            .ThenBy(c => c.Id)
            .ToListAsync();

    public Task<List<CustoJogo>> GetByJogosAsync(IReadOnlyCollection<Guid> jogoIds)
    {
        if (jogoIds.Count == 0)
            return Task.FromResult(new List<CustoJogo>());

        return _context.CustosJogo
            .Where(c => jogoIds.Contains(c.JogoId))
            .OrderBy(c => c.Nome)
            .ThenBy(c => c.Id)
            .ToListAsync();
    }

    public async Task AddAsync(CustoJogo custo) =>
        await _context.CustosJogo.AddAsync(custo);

    public void Update(CustoJogo custo) => _context.CustosJogo.Update(custo);

    public void Remove(CustoJogo custo) => _context.CustosJogo.Remove(custo);

    public Task SaveChangesAsync() => _context.SaveChangesAsync();
}
