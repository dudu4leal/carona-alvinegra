using CaronaAlvinegra.Application.Dtos;

namespace CaronaAlvinegra.Application.Interfaces;

public interface IUsuariosIdentity
{
    Task<bool> EmailExisteAsync(string email);
    Task<string> CriarAsync(string email, string senha);
    Task AdicionarPapelAsync(string usuarioId, string papel);
    Task<UsuarioIdentity?> ObterAsync(string usuarioId);
    Task<List<UsuarioIdentity>> ListarAsync();
    Task<int> ContarAdminsAsync();
    Task ExcluirAsync(string usuarioId);
}
