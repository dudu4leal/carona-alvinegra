using CaronaAlvinegra.Application.Interfaces;
using CaronaAlvinegra.Domain.Entities;
using CaronaAlvinegra.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace CaronaAlvinegra.Infrastructure.Repositories;

public class CreditoParticipanteRepository : ICreditoParticipanteRepository
{
    private readonly ApplicationDbContext _context;

    public CreditoParticipanteRepository(ApplicationDbContext context)
    {
        _context = context;
    }

    public Task<CreditoParticipante?> GetByIdAsync(Guid id) =>
        _context.CreditosParticipante.FirstOrDefaultAsync(c => c.Id == id);

    public Task<List<CreditoParticipante>> GetByParticipanteAsync(Guid participanteId) =>
        _context.CreditosParticipante
            .Where(c => c.ParticipanteId == participanteId)
            .OrderBy(c => c.CriadoEm)
            .ThenBy(c => c.Id)
            .ToListAsync();

    public Task<List<CreditoParticipante>> GetDisponiveisAsync(IReadOnlyCollection<Guid> participanteIds)
    {
        if (participanteIds.Count == 0)
            return Task.FromResult(new List<CreditoParticipante>());

        return _context.CreditosParticipante
            .Where(c => c.JogoUsoId == null && participanteIds.Contains(c.ParticipanteId))
            .OrderBy(c => c.CriadoEm)
            .ThenBy(c => c.Id)
            .ToListAsync();
    }

    public Task<List<CreditoParticipante>> GetTodosDisponiveisAsync() =>
        _context.CreditosParticipante
            .Where(c => c.JogoUsoId == null)
            .OrderBy(c => c.CriadoEm)
            .ThenBy(c => c.Id)
            .ToListAsync();

    public Task<CreditoParticipante?> GetUsadoAsync(Guid participanteId, Guid jogoId) =>
        _context.CreditosParticipante.FirstOrDefaultAsync(c =>
            c.ParticipanteId == participanteId && c.JogoUsoId == jogoId);

    public Task<List<CreditoParticipante>> GetGeradosNoJogoAsync(Guid jogoId) =>
        _context.CreditosParticipante
            .Where(c => c.JogoOrigemId == jogoId)
            .OrderBy(c => c.CriadoEm)
            .ThenBy(c => c.Id)
            .ToListAsync();

    public Task<int> ContarUsadosNoJogoAsync(Guid jogoId) =>
        _context.CreditosParticipante.CountAsync(c => c.JogoUsoId == jogoId);

    public async Task AddAsync(CreditoParticipante credito) =>
        await _context.CreditosParticipante.AddAsync(credito);

    public void Update(CreditoParticipante credito) => _context.CreditosParticipante.Update(credito);

    public void Remove(CreditoParticipante credito) => _context.CreditosParticipante.Remove(credito);

    public Task SaveChangesAsync() => _context.SaveChangesAsync();
}
