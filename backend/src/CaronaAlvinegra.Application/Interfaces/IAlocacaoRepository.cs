using CaronaAlvinegra.Domain.Entities;

namespace CaronaAlvinegra.Application.Interfaces;

public interface IAlocacaoRepository
{
    Task AddAsync(Alocacao alocacao);
    Task<List<Alocacao>> GetByJogoAsync(Guid jogoId);
    Task<List<Guid>> GetJogoIdsPorResponsavelAsync(Guid participanteId);
    Task RemoveByJogoAsync(Guid jogoId);
    void AddVan(VanAlocada van);
    void AddSpin(SpinAlocado spin);
    Task SaveChangesAsync();
}
