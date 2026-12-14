using CaronaAlvinegra.Application.Interfaces;
using CaronaAlvinegra.Domain.Entities;
using CaronaAlvinegra.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace CaronaAlvinegra.Infrastructure.Repositories;

public class CheckinEmbarqueRepository : ICheckinEmbarqueRepository
{
    private readonly ApplicationDbContext _context;

    public CheckinEmbarqueRepository(ApplicationDbContext context)
    {
        _context = context;
    }

    public Task<CheckinEmbarque?> GetByParticipanteJogoAsync(Guid participanteId, Guid jogoId) =>
        _context.CheckinsEmbarque.FirstOrDefaultAsync(c =>
            c.ParticipanteId == participanteId && c.JogoId == jogoId);

    public Task<List<CheckinEmbarque>> GetByJogoAsync(Guid jogoId) =>
        _context.CheckinsEmbarque.Where(c => c.JogoId == jogoId).ToListAsync();

    public Task<List<CheckinEmbarque>> GetAllAsync() =>
        _context.CheckinsEmbarque.ToListAsync();

    public async Task AddAsync(CheckinEmbarque checkin)
    {
        await _context.CheckinsEmbarque.AddAsync(checkin);
    }

    public void Update(CheckinEmbarque checkin) => _context.CheckinsEmbarque.Update(checkin);

    public void Remove(CheckinEmbarque checkin) => _context.CheckinsEmbarque.Remove(checkin);

    public Task SaveChangesAsync() => _context.SaveChangesAsync();
}
