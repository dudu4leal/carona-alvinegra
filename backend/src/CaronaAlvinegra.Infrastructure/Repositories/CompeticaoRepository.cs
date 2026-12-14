using CaronaAlvinegra.Application.Interfaces;
using CaronaAlvinegra.Domain.Entities;
using CaronaAlvinegra.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace CaronaAlvinegra.Infrastructure.Repositories;

public class CompeticaoRepository : ICompeticaoRepository
{
    private readonly ApplicationDbContext _context;

    public CompeticaoRepository(ApplicationDbContext context)
    {
        _context = context;
    }

    public Task<Competicao?> GetByIdAsync(Guid id) =>
        _context.Competicoes.FirstOrDefaultAsync(c => c.Id == id);

    public Task<List<Competicao>> GetAllAsync() =>
        _context.Competicoes.OrderBy(c => c.Nome).ToListAsync();

    public Task<bool> ExistsByNomeAsync(string nome, Guid? ignorarId = null) =>
        _context.Competicoes.AnyAsync(c =>
            c.Nome.ToLower() == nome.ToLower() && (ignorarId == null || c.Id != ignorarId));

    public Task<bool> ExistsByCodigoAsync(string codigo, Guid? ignorarId = null) =>
        _context.Competicoes.AnyAsync(c =>
            c.Codigo.ToLower() == codigo.ToLower() && (ignorarId == null || c.Id != ignorarId));

    public async Task AddAsync(Competicao competicao) =>
        await _context.Competicoes.AddAsync(competicao);

    public void Update(Competicao competicao) => _context.Competicoes.Update(competicao);

    public void Remove(Competicao competicao) => _context.Competicoes.Remove(competicao);

    public Task SaveChangesAsync() => _context.SaveChangesAsync();
}
