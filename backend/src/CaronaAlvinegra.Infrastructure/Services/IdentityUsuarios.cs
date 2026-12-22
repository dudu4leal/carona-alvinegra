using CaronaAlvinegra.Application;
using CaronaAlvinegra.Application.Dtos;
using CaronaAlvinegra.Application.Interfaces;
using CaronaAlvinegra.Domain.Exceptions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace CaronaAlvinegra.Infrastructure.Services;

public class IdentityUsuarios : IUsuariosIdentity
{
    private readonly UserManager<IdentityUser> _users;

    public IdentityUsuarios(UserManager<IdentityUser> users)
    {
        _users = users;
    }

    public async Task<bool> EmailExisteAsync(string email) =>
        await _users.FindByEmailAsync(email) is not null;

    public async Task<string> CriarAsync(string email, string senha)
    {
        var user = new IdentityUser { UserName = email, Email = email };
        var resultado = await _users.CreateAsync(user, senha);

        if (resultado.Succeeded)
            return user.Id;

        if (resultado.Errors.Any(e => e.Code is "DuplicateUserName" or "DuplicateEmail"))
            throw new DomainException("E-mail já cadastrado.");

        if (resultado.Errors.Any(e => e.Code.StartsWith("Password", StringComparison.Ordinal)))
            throw new DomainException("A senha deve ter ao menos 6 caracteres.");

        throw new DomainException(resultado.Errors.First().Description);
    }

    public async Task AdicionarPapelAsync(string usuarioId, string papel)
    {
        var user = await _users.FindByIdAsync(usuarioId)
            ?? throw new DomainException("Usuário não encontrado.");

        var resultado = await _users.AddToRoleAsync(user, papel);

        if (!resultado.Succeeded)
            throw new DomainException(resultado.Errors.First().Description);
    }

    public async Task<UsuarioIdentity?> ObterAsync(string usuarioId)
    {
        var user = await _users.FindByIdAsync(usuarioId);

        if (user is null)
            return null;

        return new UsuarioIdentity(user.Id, user.Email ?? string.Empty, (await _users.GetRolesAsync(user)).ToList());
    }

    public async Task<List<UsuarioIdentity>> ListarAsync()
    {
        var resultado = new List<UsuarioIdentity>();

        foreach (var user in await _users.Users.ToListAsync())
            resultado.Add(new UsuarioIdentity(user.Id, user.Email ?? string.Empty, (await _users.GetRolesAsync(user)).ToList()));

        return resultado;
    }

    public async Task<int> ContarAdminsAsync() =>
        (await _users.GetUsersInRoleAsync(Papeis.Admin)).Count;

    public async Task ExcluirAsync(string usuarioId)
    {
        var user = await _users.FindByIdAsync(usuarioId);

        if (user is null)
            return;

        var resultado = await _users.DeleteAsync(user);

        if (!resultado.Succeeded)
            throw new DomainException(resultado.Errors.First().Description);
    }
}
