using System.Globalization;
using CaronaAlvinegra.Application.Dtos;
using CaronaAlvinegra.Application.Interfaces;
using CaronaAlvinegra.Domain.Entities;

namespace CaronaAlvinegra.Application.Services;

public class ResponsavelVanService
{
    private static readonly StringComparer ComparadorNome =
        StringComparer.Create(CultureInfo.GetCultureInfo("pt-BR"), ignoreCase: true);

    private readonly IResponsavelVanRepository _responsaveis;
    private readonly IJogoRepository _jogos;
    private readonly IAlocacaoRepository _alocacoes;
    private readonly IParticipanteRepository _participantes;

    public ResponsavelVanService(
        IResponsavelVanRepository responsaveis,
        IJogoRepository jogos,
        IAlocacaoRepository alocacoes,
        IParticipanteRepository participantes)
    {
        _responsaveis = responsaveis;
        _jogos = jogos;
        _alocacoes = alocacoes;
        _participantes = participantes;
    }

    public async Task<List<JogoResponse>> ListarJogosAsync(string usuarioId)
    {
        var participanteId = await _responsaveis.GetParticipanteIdByUsuarioAsync(usuarioId);

        if (participanteId is null)
            return new List<JogoResponse>();

        var jogoIds = (await _alocacoes.GetJogoIdsPorResponsavelAsync(participanteId.Value)).ToHashSet();

        return (await _jogos.GetAllAsync())
            .Where(jogo => jogoIds.Contains(jogo.Id))
            .Select(jogo => JogoService.ParaResponse(jogo, jogo.Competicao, jogo.Adversario))
            .ToList();
    }

    public async Task<ResponsavelJogoResponse?> ObterJogoAsync(string usuarioId, Guid jogoId)
    {
        var (alocacao, van) = await ObterVanAsync(usuarioId, jogoId);

        if (alocacao is null || van is null)
            return null;

        var jogo = await _jogos.GetByIdAsync(jogoId);

        if (jogo is null)
            return null;

        var participantes = await _participantes.GetByIdsAsync(van.ParticipanteIds);
        var pessoas = participantes
            .OrderBy(p => p.Nome, ComparadorNome)
            .Select(p => new ResponsavelPessoaResponse(p.Id, p.Nome))
            .ToList();

        return new ResponsavelJogoResponse(
            jogo.Id,
            van.Id,
            alocacao.Rota,
            van.ResponsavelId,
            jogo.Finalizado,
            pessoas);
    }

    public async Task<List<Guid>?> ObterParticipantesDaVanAsync(string usuarioId, Guid jogoId)
    {
        var (_, van) = await ObterVanAsync(usuarioId, jogoId);
        return van?.ParticipanteIds.ToList();
    }

    private async Task<(Alocacao? alocacao, VanAlocada? van)> ObterVanAsync(string usuarioId, Guid jogoId)
    {
        var participanteId = await _responsaveis.GetParticipanteIdByUsuarioAsync(usuarioId);

        if (participanteId is null)
            return (null, null);

        if (await _jogos.GetByIdAsync(jogoId) is null)
            return (null, null);

        var alocacoes = await _alocacoes.GetByJogoAsync(jogoId);

        foreach (var alocacao in alocacoes)
        {
            var van = alocacao.Vans.FirstOrDefault(v => v.ResponsavelId == participanteId.Value);

            if (van is not null)
                return (alocacao, van);
        }

        return (null, null);
    }
}
