using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using CaronaAlvinegra.Application.Dtos;
using CaronaAlvinegra.Application.Interfaces;
using CaronaAlvinegra.Domain.Entities;
using CaronaAlvinegra.Domain.Enums;
using CaronaAlvinegra.Domain.Exceptions;

namespace CaronaAlvinegra.Application.Services;

public sealed class ExplicacaoAlocacaoService
{
    private const string PromptSistema =
        """
        Você explica a alocação de vans de uma carona em português do Brasil.
        Regras obrigatórias:
        - Use exclusivamente os dados do JSON fornecido; não calcule nem recalcule nada.
        - Não invente nomes, números, veículos ou rotas.
        - Não proponha alterações; apenas explique o resultado atual.
        - Ao citar pessoas, use exatamente os rótulos fornecidos (P1, P2, ...); eles serão substituídos pelos nomes reais depois.
        - Ao citar grupos, use exatamente os rótulos fornecidos (G1, G2, ...).
        - Responda em no máximo 8 linhas de texto simples, sem markdown complexo.
        """;

    private static readonly JsonSerializerOptions JsonOpcoes = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private readonly IJogoRepository _jogos;
    private readonly AlocacaoService _alocacoes;
    private readonly IParticipanteRepository _participantes;
    private readonly IGrupoRepository _grupos;
    private readonly ILlmProvider _llm;
    private readonly Pseudonimizador _pseudonimizador;

    public ExplicacaoAlocacaoService(
        IJogoRepository jogos,
        AlocacaoService alocacoes,
        IParticipanteRepository participantes,
        IGrupoRepository grupos,
        ILlmProvider llm,
        Pseudonimizador pseudonimizador)
    {
        _jogos = jogos;
        _alocacoes = alocacoes;
        _participantes = participantes;
        _grupos = grupos;
        _llm = llm;
        _pseudonimizador = pseudonimizador;
    }

    public async Task<ExplicacaoAlocacaoResponse?> ExplicarAsync(
        Guid jogoId,
        Rota? rota,
        CancellationToken cancellationToken = default)
    {
        var jogo = await _jogos.GetByIdAsync(jogoId);

        if (jogo is null)
            return null;

        var alocacoes = await _alocacoes.ObterAsync(jogoId) ?? new List<AlocacaoResponse>();
        var resumo = await _alocacoes.ObterResumoAsync(jogoId) ?? new List<RotaResumoResponse>();

        if (alocacoes.Count == 0)
            throw new DomainException("Nenhuma alocação encontrada para o jogo. Rode a alocação antes de pedir a explicação.");

        if (rota is not null)
        {
            alocacoes = alocacoes.Where(a => a.Rota == rota.Value).ToList();
            resumo = resumo.Where(r => r.Rota == rota.Value).ToList();

            if (alocacoes.Count == 0)
                throw new DomainException("Não há alocação para a rota informada.");
        }

        alocacoes = alocacoes.OrderBy(a => a.Rota).ToList();

        var ids = new HashSet<Guid>();
        foreach (var alocacao in alocacoes)
        {
            foreach (var van in alocacao.Vans)
                ids.UnionWith(van.ParticipanteIds);

            if (alocacao.Spin is not null)
                ids.UnionWith(alocacao.Spin.ParticipanteIds);

            ids.UnionWith(alocacao.ParticipantesEscalados);
            ids.UnionWith(alocacao.ParticipantesPendentes);
        }

        var idsPessoas = ids.ToList();
        var encontrados = await _participantes.GetByIdsAsync(idsPessoas);
        var nomesPorId = encontrados.ToDictionary(p => p.Id, p => p.Nome);

        var entradasPessoas = idsPessoas
            .Select(id => new EntidadePseudonimizada(
                id,
                nomesPorId.TryGetValue(id, out var nome) ? nome : "(participante removido)"))
            .ToList();

        var todosGrupos = await _grupos.GetAllAsync();
        var gruposIds = encontrados
            .Where(p => p.GrupoId is not null)
            .Select(p => p.GrupoId!.Value)
            .ToHashSet();

        var gruposReferenciados = todosGrupos
            .Where(g => gruposIds.Contains(g.Id))
            .ToList();

        var mapa = _pseudonimizador.Criar(
            entradasPessoas,
            gruposReferenciados.Select(g => new EntidadePseudonimizada(g.Id, g.Nome)));

        var snapshot = new
        {
            jogo = new
            {
                competicao = jogo.Competicao.Codigo,
                adversario = jogo.Adversario.Nome,
                data = jogo.Data.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                horarioSaida = jogo.HorarioSaida.ToString("HH:mm", CultureInfo.InvariantCulture),
                pontoEmbarque = jogo.PontoEmbarque
            },
            rotas = alocacoes.Select(alocacao =>
            {
                var resumoRota = resumo.FirstOrDefault(r => r.Rota == alocacao.Rota);

                object? resumoObj = resumoRota is null
                    ? null
                    : new
                    {
                        confirmados = resumoRota.Confirmados,
                        pendentes = resumoRota.Pendentes,
                        faltamParaVan = resumoRota.FaltamParaVan,
                        vanPossivel = resumoRota.VanPossivel,
                        mensagem = resumoRota.Mensagem
                    };

                object? spinObj = alocacao.Spin is null
                    ? null
                    : new
                    {
                        ocupacao = alocacao.Spin.Ocupacao,
                        capacidade = Spin.Capacidade,
                        pessoas = alocacao.Spin.ParticipanteIds.Select(mapa.RotularPessoa)
                    };

                return new
                {
                    rota = alocacao.Rota.ToString(),
                    resumo = resumoObj,
                    vans = alocacao.Vans.Select((van, indice) => new
                    {
                        numero = indice + 1,
                        ocupacao = van.Ocupacao,
                        capacidade = Van.Capacidade,
                        pessoas = van.ParticipanteIds.Select(mapa.RotularPessoa),
                        responsavel = van.ParticipanteIds.Contains(van.ResponsavelId)
                            ? mapa.RotularPessoa(van.ResponsavelId)
                            : null
                    }),
                    spin = spinObj,
                    escalados = alocacao.ParticipantesEscalados.Select(mapa.RotularPessoa),
                    pendentes = alocacao.ParticipantesPendentes.Select(mapa.RotularPessoa)
                };
            }),
            grupos = gruposReferenciados
                .Select(g => new
                {
                    grupo = mapa.RotularGrupo(g.Id),
                    pessoas = encontrados
                        .Where(p => p.GrupoId == g.Id)
                        .OrderBy(p => p.Nome, StringComparer.Ordinal)
                        .ThenBy(p => p.Id)
                        .Select(p => mapa.RotularPessoa(p.Id))
                        .ToList()
                })
                .OrderBy(item => int.Parse(item.grupo![1..]))
                .ToList()
        };

        var json = JsonSerializer.Serialize(snapshot, JsonOpcoes);
        var texto = await _llm.GerarAsync(
            PromptSistema,
            $"Explique a alocação abaixo.\n\n{json}",
            cancellationToken);

        return new ExplicacaoAlocacaoResponse(mapa.Restaurar(texto));
    }
}
