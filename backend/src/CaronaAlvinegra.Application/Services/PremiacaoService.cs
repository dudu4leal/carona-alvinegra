using System.Globalization;
using CaronaAlvinegra.Application.Dtos;
using CaronaAlvinegra.Application.Interfaces;
using CaronaAlvinegra.Domain.Entities;
using CaronaAlvinegra.Domain.Exceptions;

namespace CaronaAlvinegra.Application.Services;

public class PremiacaoService
{
    // Horário de Brasília (UTC-3, sem horário de verão desde 2019) — Lição L4.
    private static readonly TimeSpan FusoBrasilia = TimeSpan.FromHours(-3);

    private static readonly StringComparer ComparadorNome =
        StringComparer.Create(CultureInfo.GetCultureInfo("pt-BR"), ignoreCase: true);

    private readonly ICheckinEmbarqueRepository _checkins;
    private readonly IJogoRepository _jogos;
    private readonly IParticipanteRepository _participantes;
    private readonly TimeProvider _relogio;

    public PremiacaoService(
        ICheckinEmbarqueRepository checkins,
        IJogoRepository jogos,
        IParticipanteRepository participantes,
        TimeProvider relogio)
    {
        _checkins = checkins;
        _jogos = jogos;
        _participantes = participantes;
        _relogio = relogio;
    }

    public async Task<PremiacaoResponse> ObterAsync(int? ano)
    {
        var agoraUtc = _relogio.GetUtcNow().UtcDateTime;
        var anoAtual = agoraUtc.Add(FusoBrasilia).Year;
        var anoAlvo = ano ?? anoAtual;

        if (anoAlvo < 2000 || anoAlvo > 2100)
            throw new DomainException("Ano inválido.");

        var contagens = await _checkins.ContarPartidasPorAnoAsync(anoAlvo);
        var ids = contagens.Select(c => c.ParticipanteId).ToList();

        var participantes = ids.Count == 0
            ? new List<Participante>()
            : await _participantes.GetByIdsAsync(ids);

        var nomes = participantes.ToDictionary(p => p.Id, p => p.Nome);

        var itens = contagens
            .Where(c => nomes.ContainsKey(c.ParticipanteId))
            .Select(c => new PremiacaoItemResponse(c.ParticipanteId, nomes[c.ParticipanteId], c.Partidas))
            .OrderByDescending(i => i.Partidas)
            .ThenBy(i => i.Nome, ComparadorNome)
            .ToList();

        var anos = (await _jogos.GetAnosComJogoFinalizadoAsync())
            .Append(anoAtual)
            .Append(anoAlvo)
            .Distinct()
            .OrderByDescending(a => a)
            .ToList();

        return new PremiacaoResponse(anoAlvo, itens, anos);
    }
}
