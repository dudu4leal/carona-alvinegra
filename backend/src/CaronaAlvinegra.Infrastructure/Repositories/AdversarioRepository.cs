using CaronaAlvinegra.Application.Interfaces;
using CaronaAlvinegra.Domain.Entities;
using CaronaAlvinegra.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace CaronaAlvinegra.Infrastructure.Repositories;

public class AdversarioRepository : IAdversarioRepository
{
    private readonly ApplicationDbContext _context;

    public AdversarioRepository(ApplicationDbContext context)
    {
        _context = context;
    }

    public Task<Adversario?> GetByIdAsync(Guid id) =>
        _context.Adversarios.FirstOrDefaultAsync(a => a.Id == id);

    public Task<List<Adversario>> GetAllAsync() =>
        _context.Adversarios.OrderBy(a => a.Nome).ToListAsync();

    public Task<bool> ExistsByNomeAsync(string nome, Guid? ignorarId = null) =>
        _context.Adversarios.AnyAsync(a =>
            a.Nome.ToLower() == nome.ToLower() && (ignorarId == null || a.Id != ignorarId));

    public async Task AddAsync(Adversario adversario) =>
        await _context.Adversarios.AddAsync(adversario);

    public void Update(Adversario adversario) => _context.Adversarios.Update(adversario);

    public void Remove(Adversario adversario) => _context.Adversarios.Remove(adversario);

    public Task SaveChangesAsync() => _context.SaveChangesAsync();
}
