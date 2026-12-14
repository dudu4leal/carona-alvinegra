using CaronaAlvinegra.Domain.Services;

namespace CaronaAlvinegra.Application.Interfaces;

public interface IPrevisorDemanda
{
    Task<ResultadoPrevisao> PreverAsync(
        IReadOnlyList<ObservacaoDemanda> observacoes,
        DadosJogoAlvo alvo,
        CancellationToken cancellationToken = default);
}
