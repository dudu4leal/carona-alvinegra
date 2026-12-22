using System.Net.Mail;
using CaronaAlvinegra.Application.Dtos;
using CaronaAlvinegra.Application.Interfaces;
using CaronaAlvinegra.Domain.Entities;
using CaronaAlvinegra.Domain.Exceptions;

namespace CaronaAlvinegra.Application.Services;

public class UsuarioService
{
    private readonly IUsuariosIdentity _identity;
    private readonly IResponsavelVanRepository _responsaveis;
    private readonly IParticipanteRepository _participantes;

    public UsuarioService(
        IUsuariosIdentity identity,
        IResponsavelVanRepository responsaveis,
        IParticipanteRepository participantes)
    {
        _identity = identity;
        _responsaveis = responsaveis;
        _participantes = participantes;
    }

    public async Task<List<UsuarioResponse>> ListarAsync()
    {
        var usuarios = await _identity.ListarAsync();
        var vinculos = await _responsaveis.GetAllAsync();
        var ids = vinculos.Select(v => v.ParticipanteId).ToList();
        var participantes = ids.Count == 0
            ? new List<Participante>()
            : await _participantes.GetByIdsAsync(ids);
        var nomes = participantes.ToDictionary(p => p.Id, p => p.Nome);
        var porUsuario = vinculos.ToDictionary(v => v.UsuarioId, v => v.ParticipanteId);

        var resultado = new List<UsuarioResponse>();

        foreach (var usuario in usuarios)
        {
            var perfil = usuario.Papeis.Contains(Papeis.Admin)
                ? Papeis.Admin
                : usuario.Papeis.Contains(Papeis.Responsavel) ? Papeis.Responsavel : null;

            if (perfil is null)
                continue;

            Guid? participanteId = null;
            string? participanteNome = null;

            if (perfil == Papeis.Responsavel &&
                porUsuario.TryGetValue(usuario.Id, out var vinculado) &&
                nomes.TryGetValue(vinculado, out var nome))
            {
                participanteId = vinculado;
                participanteNome = nome;
            }

            resultado.Add(new UsuarioResponse(usuario.Id, usuario.Email, perfil, participanteId, participanteNome));
        }

        return resultado.OrderBy(u => u.Email, StringComparer.OrdinalIgnoreCase).ToList();
    }

    public async Task<UsuarioResponse> CriarAsync(CriarUsuarioRequest request)
    {
        var email = (request.Email ?? string.Empty).Trim();

        if (email.Length == 0 || !MailAddress.TryCreate(email, out _))
            throw new DomainException("Informe um e-mail válido.");

        if (request.Perfil != Papeis.Admin && request.Perfil != Papeis.Responsavel)
            throw new DomainException("Perfil inválido.");

        if ((request.Senha ?? string.Empty).Length < 6)
            throw new DomainException("A senha deve ter ao menos 6 caracteres.");

        Participante? participante = null;

        if (request.Perfil == Papeis.Responsavel)
        {
            if (request.ParticipanteId is null)
                throw new DomainException("Selecione o participante responsável.");

            participante = await _participantes.GetByIdAsync(request.ParticipanteId.Value)
                ?? throw new DomainException("Participante não encontrado.");

            if (await _responsaveis.ExistePorParticipanteAsync(participante.Id))
                throw new DomainException("Este participante já possui um acesso.");
        }

        if (await _identity.EmailExisteAsync(email))
            throw new DomainException("E-mail já cadastrado.");

        var usuarioId = await _identity.CriarAsync(email, request.Senha!);

        try
        {
            await _identity.AdicionarPapelAsync(usuarioId, request.Perfil);

            if (request.Perfil == Papeis.Responsavel)
            {
                await _responsaveis.AddAsync(new ResponsavelVan(usuarioId, participante!.Id));
                await _responsaveis.SaveChangesAsync();
            }
        }
        catch
        {
            await _identity.ExcluirAsync(usuarioId);
            throw;
        }

        return new UsuarioResponse(
            usuarioId,
            email,
            request.Perfil,
            request.Perfil == Papeis.Responsavel ? participante!.Id : null,
            request.Perfil == Papeis.Responsavel ? participante!.Nome : null);
    }

    /// <summary>
    /// Repara instalações anteriores aos papéis (Spec 370): se não existe nenhum Admin, promove o
    /// usuário do e-mail semeado ou, na falta dele, o único usuário sem papel.
    /// Devolve o e-mail promovido (ou null quando nada foi feito).
    /// </summary>
    public async Task<string?> GarantirAdministradorAsync(string? emailSemeado)
    {
        if (await _identity.ContarAdminsAsync() > 0)
            return null;

        var usuarios = await _identity.ListarAsync();
        var semente = (emailSemeado ?? string.Empty).Trim();
        var alvo = semente.Length == 0
            ? null
            : usuarios.FirstOrDefault(u =>
                string.Equals(u.Email, semente, StringComparison.OrdinalIgnoreCase));

        alvo ??= usuarios.Count(u => u.Papeis.Count == 0) == 1
            ? usuarios.First(u => u.Papeis.Count == 0)
            : null;

        if (alvo is null)
            return null;

        await _identity.AdicionarPapelAsync(alvo.Id, Papeis.Admin);
        return alvo.Email;
    }

    public async Task<bool> ExcluirAsync(string usuarioId, string usuarioAtualId)
    {
        var usuario = await _identity.ObterAsync(usuarioId);

        if (usuario is null)
            return false;

        if (usuarioId == usuarioAtualId)
            throw new DomainException("Não é possível excluir o próprio usuário.");

        if (usuario.Papeis.Contains(Papeis.Admin) && await _identity.ContarAdminsAsync() <= 1)
            throw new DomainException("Não é possível excluir o último administrador.");

        var vinculo = await _responsaveis.GetByUsuarioAsync(usuarioId);

        if (vinculo is not null)
        {
            _responsaveis.Remove(vinculo);
            await _responsaveis.SaveChangesAsync();
        }

        await _identity.ExcluirAsync(usuarioId);
        return true;
    }
}
