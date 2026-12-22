using CaronaAlvinegra.Application.Dtos;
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

    public Task<List<PartidaContagem>> ContarPartidasPorAnoAsync(int ano)
    {
        // Lição L3/L4: Jogo.Data é data de calendário em 00:00 UTC; intervalo UTC evita
        // depender do fuso da sessão do Postgres (nada de EXTRACT(YEAR FROM ...)).
        var inicio = new DateTime(ano, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var fim = inicio.AddYears(1);

        return (from c in _context.CheckinsEmbarque
                join j in _context.Jogos on c.JogoId equals j.Id
                where c.EmbarcouIda && j.Finalizado && j.Data >= inicio && j.Data < fim
                group c by c.ParticipanteId into g
                select new PartidaContagem(g.Key, g.Count()))
            .ToListAsync();
    }

    public async Task AddAsync(CheckinEmbarque checkin)
    {
        await _context.CheckinsEmbarque.AddAsync(checkin);
    }

    public void Update(CheckinEmbarque checkin) => _context.CheckinsEmbarque.Update(checkin);

    public void Remove(CheckinEmbarque checkin) => _context.CheckinsEmbarque.Remove(checkin);

    public Task SaveChangesAsync() => _context.SaveChangesAsync();
}
