using CaronaAlvinegra.Application.Dtos;
using CaronaAlvinegra.Application.Interfaces;
using CaronaAlvinegra.Domain.Entities;
using CaronaAlvinegra.Domain.Enums;
using CaronaAlvinegra.Domain.Services;

namespace CaronaAlvinegra.Application.Services;

public class PrevisaoDemandaService
{
    private static readonly Rota[] RotasAtendidas = { Rota.Quitandinha, Rota.Bingen };

    private readonly IJogoRepository _jogos;
    private readonly ICheckinEmbarqueRepository _checkins;
    private readonly IParticipanteRepository _participantes;
    private readonly IPrevisorDemanda _previsor;

    public PrevisaoDemandaService(
        IJogoRepository jogos,
        ICheckinEmbarqueRepository checkins,
        IParticipanteRepository participantes,
        IPrevisorDemanda previsor)
    {
        _jogos = jogos;
        _checkins = checkins;
        _participantes = participantes;
        _previsor = previsor;
    }

    public async Task<PrevisaoDemandaResponse?> PreverAsync(
        Guid jogoId,
        CancellationToken cancellationToken = default)
    {
        var jogo = await _jogos.GetByIdAsync(jogoId);

        if (jogo is null)
            return null;

        var observacoes = await MontarObservacoesAsync(jogo);
        var alvo = new DadosJogoAlvo(jogo.Data, jogo.HorarioSaida, jogo.AdversarioId, jogo.CompeticaoId);
        var resultado = await _previsor.PreverAsync(observacoes, alvo, cancellationToken);

        var rotas = RotasAtendidas
            .Select(rota =>
            {
                var prevista = resultado.Rotas.First(r => r.Rota == rota);
                var sugestao = SugestorVeiculos.Calcular(prevista.Previsto ?? 0);

                return new PrevisaoRotaResponse(
                    rota,
                    prevista.Previsto,
                    prevista.FaixaMin,
                    prevista.FaixaMax,
                    sugestao.Vans,
                    sugestao.Spins,
                    sugestao.Escalar,
                    MontarMensagem(prevista, sugestao));
            })
            .ToList();

        return new PrevisaoDemandaResponse(jogoId, resultado.Metodo, observacoes.Count, rotas);
    }

    private async Task<List<ObservacaoDemanda>> MontarObservacoesAsync(Jogo jogoAlvo)
    {
        var checkins = await _checkins.GetAllAsync();
        var jogos = await _jogos.GetAllAsync();
        var participantes = await _participantes.GetAllAsync();

        var rotaPorParticipante = participantes.ToDictionary(p => p.Id, p => p.Rota);
        var observacoes = new List<ObservacaoDemanda>();

        foreach (var jogo in jogos.OrderBy(j => j.Data).ThenBy(j => j.Id))
        {
            if (jogo.Data >= jogoAlvo.Data)
                continue;

            var doJogo = checkins.Where(c => c.JogoId == jogo.Id).ToList();

            if (doJogo.Count == 0)
                continue;

            foreach (var rota in RotasAtendidas)
            {
                var embarcados = doJogo.Count(c =>
                    c.EmbarcouIda &&
                    rotaPorParticipante.TryGetValue(c.ParticipanteId, out var rotaParticipante) &&
                    rotaParticipante == rota);

                observacoes.Add(new ObservacaoDemanda(
                    jogo.Data,
                    jogo.HorarioSaida,
                    jogo.AdversarioId,
                    jogo.CompeticaoId,
                    rota,
                    embarcados));
            }
        }

        return observacoes
            .OrderBy(o => o.Data)
            .ThenBy(o => o.Rota)
            .ToList();
    }

    private static string MontarMensagem(ResultadoPrevisaoRota prevista, SugestaoVeiculos sugestao)
    {
        if (prevista.Previsto is null)
            return "Sem histórico de embarques para esta rota.";

        var previsto = prevista.Previsto.Value;
        var faixa = $"{prevista.FaixaMin}–{prevista.FaixaMax}";

        if (previsto == 0)
            return $"{previsto} embarcados ({faixa}): sem previsão de passageiros.";

        var vans = sugestao.Vans == 1 ? "1 van" : $"{sugestao.Vans} vans";
        var spins = sugestao.Spins == 1 ? "1 spin" : $"{sugestao.Spins} spins";

        if (sugestao.Vans > 0 && sugestao.Spins == 0)
            return $"{previsto} embarcados ({faixa}): abrir {vans}.";

        if (sugestao.Vans > 0 && sugestao.Spins > 0)
            return $"{previsto} embarcados ({faixa}): abrir {vans} + {spins}.";

        if (sugestao.Vans == 0 && sugestao.Spins > 0)
            return $"{previsto} embarcados ({faixa}): abrir {spins} (não fecha van).";

        return $"{previsto} embarcados ({faixa}): não fecha van nem spin — decidir.";
    }

    public static string FormatarTexto(
        PrevisaoDemandaResponse previsao,
        string competicaoCodigo,
        string adversarioNome)
    {
        var rotuloMetodo = previsao.Metodo switch
        {
            "regressao" => "regressão linear",
            "media-movel" => "média móvel",
            _ => "sem histórico"
        };

        var linhas = new List<string>
        {
            $"Previsão de demanda — {competicaoCodigo} x {adversarioNome}",
            $"Método: {rotuloMetodo} ({previsao.Observacoes} observações)"
        };

        foreach (var rota in previsao.Rotas)
            linhas.Add($"{rota.Rota}: {rota.Mensagem}");

        return string.Join("\n", linhas);
    }
}
