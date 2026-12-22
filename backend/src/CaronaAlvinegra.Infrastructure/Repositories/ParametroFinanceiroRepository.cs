using CaronaAlvinegra.Application.Interfaces;
using CaronaAlvinegra.Domain.Entities;
using CaronaAlvinegra.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace CaronaAlvinegra.Infrastructure.Repositories;

public class ParametroFinanceiroRepository : IParametroFinanceiroRepository
{
    private readonly ApplicationDbContext _context;

    public ParametroFinanceiroRepository(ApplicationDbContext context)
    {
        _context = context;
    }

    public Task<ParametroFinanceiro?> GetAsync() =>
        _context.ParametrosFinanceiros.OrderBy(p => p.Id).FirstOrDefaultAsync();

    public async Task AddAsync(ParametroFinanceiro parametro) =>
        await _context.ParametrosFinanceiros.AddAsync(parametro);

    public void Update(ParametroFinanceiro parametro) =>
        _context.ParametrosFinanceiros.Update(parametro);

    public Task SaveChangesAsync() => _context.SaveChangesAsync();
}
