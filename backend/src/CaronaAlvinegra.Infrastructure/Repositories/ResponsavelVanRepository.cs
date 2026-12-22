using CaronaAlvinegra.Application.Interfaces;
using CaronaAlvinegra.Domain.Entities;
using CaronaAlvinegra.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace CaronaAlvinegra.Infrastructure.Repositories;

public class ResponsavelVanRepository : IResponsavelVanRepository
{
    private readonly ApplicationDbContext _context;

    public ResponsavelVanRepository(ApplicationDbContext context)
    {
        _context = context;
    }

    public Task<Guid?> GetParticipanteIdByUsuarioAsync(string usuarioId) =>
        _context.ResponsaveisVan
            .Where(r => r.UsuarioId == usuarioId)
            .Select(r => (Guid?)r.ParticipanteId)
            .FirstOrDefaultAsync();

    public Task<ResponsavelVan?> GetByUsuarioAsync(string usuarioId) =>
        _context.ResponsaveisVan.FirstOrDefaultAsync(r => r.UsuarioId == usuarioId);

    public Task<List<ResponsavelVan>> GetAllAsync() =>
        _context.ResponsaveisVan.ToListAsync();

    public Task<bool> ExistePorParticipanteAsync(Guid participanteId) =>
        _context.ResponsaveisVan.AnyAsync(r => r.ParticipanteId == participanteId);

    public async Task AddAsync(ResponsavelVan responsavelVan) =>
        await _context.ResponsaveisVan.AddAsync(responsavelVan);

    public void Remove(ResponsavelVan responsavelVan) =>
        _context.ResponsaveisVan.Remove(responsavelVan);

    public Task SaveChangesAsync() => _context.SaveChangesAsync();
}
