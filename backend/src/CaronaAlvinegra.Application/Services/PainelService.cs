using CaronaAlvinegra.Application.Dtos;
using CaronaAlvinegra.Application.Interfaces;
using CaronaAlvinegra.Domain.Entities;

namespace CaronaAlvinegra.Application.Services;

public class PainelService
{
    private const int MaxProximosJogos = 5;

    // Horário de Brasília (UTC-3, sem horário de verão desde 2019) — Lição L4.
    private static readonly TimeSpan FusoBrasilia = TimeSpan.FromHours(-3);

    private readonly IJogoRepository _jogos;
    private readonly IParticipanteRepository _participantes;
    private readonly IGrupoRepository _grupos;
    private readonly IAdversarioRepository _adversarios;
    private readonly ICompeticaoRepository _competicoes;
    private readonly AlocacaoService _alocacao;
    private readonly ConvocacaoService _convocacao;
    private readonly CheckinService _checkin;
    private readonly TimeProvider _relogio;

    public PainelService(
        IJogoRepository jogos,
        IParticipanteRepository participantes,
        IGrupoRepository grupos,
        IAdversarioRepository adversarios,
        ICompeticaoRepository competicoes,
        AlocacaoService alocacao,
        ConvocacaoService convocacao,
        CheckinService checkin,
        TimeProvider relogio)
    {
        _jogos = jogos;
        _participantes = participantes;
        _grupos = grupos;
        _adversarios = adversarios;
        _competicoes = competicoes;
        _alocacao = alocacao;
        _convocacao = convocacao;
        _checkin = checkin;
        _relogio = relogio;
    }

    public async Task<PainelResponse> ObterAsync()
    {
        var agoraUtc = _relogio.GetUtcNow().UtcDateTime;
        var hojeBrasilia = DateOnly.FromDateTime(agoraUtc.Add(FusoBrasilia));

        // Jogo.Data é a data de calendário gravada em 00:00 UTC (Lição L3): compara-se a data.
        // FusoBrasilia é o offset (UTC-3): local = UTC + offset.
        var futuros = (await _jogos.GetAllAsync())
            .Where(jogo => DateOnly.FromDateTime(jogo.Data) >= hojeBrasilia)
            .OrderBy(jogo => jogo.Data)
            .ThenBy(jogo => jogo.HorarioSaida)
            .ThenBy(jogo => jogo.Id)
            .ToList();

        var cadastros = new PainelCadastrosResponse(
            (await _participantes.GetAllAsync()).Count,
            (await _grupos.GetAllAsync()).Count,
            (await _adversarios.GetAllAsync()).Count,
            (await _competicoes.GetAllAsync()).Count);

        var proximo = futuros.FirstOrDefault();

        if (proximo is null)
        {
            return new PainelResponse(
                agoraUtc,
                hojeBrasilia,
                ProximoJogo: null,
                EhDiaDoJogo: false,
                DiasAteProximoJogo: null,
                JogosFuturos: 0,
                ProximosJogos: new List<JogoPainelResponse>(),
                Rotas: new List<RotaResumoResponse>(),
                Convocacao: new PainelConvocacaoResponse(0, 0, 0),
                Checkin: new PainelCheckinResponse(0, 0),
                Cadastros: cadastros);
        }

        var dias = DateOnly.FromDateTime(proximo.Data).DayNumber - hojeBrasilia.DayNumber;
        var convocados = await _convocacao.ListarAsync(proximo.Id) ?? new List<ConvocadoResponse>();
        var pagos = convocados.Count(convocado => convocado.Pago);
        var checkins = await _checkin.ListarAsync(proximo.Id) ?? new List<CheckinResponse>();
        var rotas = await _alocacao.ObterResumoAsync(proximo.Id) ?? new List<RotaResumoResponse>();

        return new PainelResponse(
            agoraUtc,
            hojeBrasilia,
            ParaJogo(proximo),
            EhDiaDoJogo: dias == 0,
            DiasAteProximoJogo: dias,
            JogosFuturos: futuros.Count,
            ProximosJogos: futuros.Take(MaxProximosJogos).Select(ParaJogo).ToList(),
            Rotas: rotas,
            Convocacao: new PainelConvocacaoResponse(convocados.Count, pagos, convocados.Count - pagos),
            Checkin: new PainelCheckinResponse(checkins.Count(c => c.Embarcou), convocados.Count),
            Cadastros: cadastros);
    }

    private static JogoPainelResponse ParaJogo(Jogo jogo) => new(
        jogo.Id,
        jogo.CompeticaoId,
        jogo.Competicao.Nome,
        jogo.Competicao.Codigo,
        jogo.AdversarioId,
        jogo.Adversario.Nome,
        LogoAdversario.DataUrl(jogo.Adversario),
        jogo.Data,
        jogo.HorarioSaida,
        jogo.PontoEmbarque);
}
