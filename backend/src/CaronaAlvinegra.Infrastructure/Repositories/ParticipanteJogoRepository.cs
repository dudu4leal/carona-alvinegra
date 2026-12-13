using CaronaAlvinegra.Application.Interfaces;
using CaronaAlvinegra.Domain.Entities;
using CaronaAlvinegra.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace CaronaAlvinegra.Infrastructure.Repositories;

public class ParticipanteJogoRepository : IParticipanteJogoRepository
{
    private readonly ApplicationDbContext _context;

    public ParticipanteJogoRepository(ApplicationDbContext context)
    {
        _context = context;
    }

    public Task<List<Guid>> GetParticipanteIdsAsync(Guid jogoId) =>
        _context.Set<ParticipanteJogo>()
            .Where(x => x.JogoId == jogoId)
            .Select(x => x.ParticipanteId)
            .ToListAsync();

    public Task<bool> ExistsAsync(Guid jogoId, Guid participanteId) =>
        _context.Set<ParticipanteJogo>()
            .AnyAsync(x => x.JogoId == jogoId && x.ParticipanteId == participanteId);

    public Task<ParticipanteJogo?> GetAsync(Guid jogoId, Guid participanteId) =>
        _context.Set<ParticipanteJogo>()
            .FirstOrDefaultAsync(x => x.JogoId == jogoId && x.ParticipanteId == participanteId);

    public async Task AddAsync(ParticipanteJogo item) =>
        await _context.Set<ParticipanteJogo>().AddAsync(item);

    public void Remove(ParticipanteJogo item) => _context.Set<ParticipanteJogo>().Remove(item);

    public Task SaveChangesAsync() => _context.SaveChangesAsync();
}
