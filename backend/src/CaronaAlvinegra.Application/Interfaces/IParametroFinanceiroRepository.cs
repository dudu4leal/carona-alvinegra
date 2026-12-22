using CaronaAlvinegra.Domain.Entities;

namespace CaronaAlvinegra.Application.Interfaces;

public interface IParametroFinanceiroRepository
{
    Task<ParametroFinanceiro?> GetAsync();
    Task AddAsync(ParametroFinanceiro parametro);
    void Update(ParametroFinanceiro parametro);
    Task SaveChangesAsync();
}
