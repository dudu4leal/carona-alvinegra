namespace CaronaAlvinegra.Application.Interfaces;

public interface ILlmProvider
{
    Task<string> GerarAsync(
        string promptSistema,
        string promptUsuario,
        CancellationToken cancellationToken = default);
}
