using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;
using CaronaAlvinegra.Application.Dtos;
using CaronaAlvinegra.Application.Interfaces;
using CaronaAlvinegra.Domain.Entities;
using CaronaAlvinegra.Domain.Enums;
using CaronaAlvinegra.Domain.Exceptions;

namespace CaronaAlvinegra.Application.Services;

public sealed class CopilotoService
{
    private const int MaxItensHistorico = 6;
    private const int MaxCaracteresItemHistorico = 800;

    private const string MensagemJsonInvalido = "Não foi possível interpretar o comando. Tente reformular.";
    private const string MensagemSemAcoes = "A IA não propôs nenhuma ação.";

    private const string PromptSistema =
        """
        Você é o Biriba, assistente do sistema de caronas "Carona Alvinegra", em português do Brasil.
        Responda APENAS com um objeto JSON válido, sem texto fora do JSON.
        Use exclusivamente os dados do JSON de estado e o histórico fornecidos; nunca invente pessoas, grupos, veículos, ids ou números.

        Escolha UMA das respostas:
        1. Se o comando atual for uma PERGUNTA ou pedido de informação, responda:
        {"resposta":"<resposta curta em pt-BR>"}
        2. Se o comando pedir a lista oficial do jogo, responda:
        {"consulta":"lista_oficial"}
        3. Se o comando pedir previsão de demanda (quantas pessoas vão no jogo ou quantas vans abrir), responda:
        {"consulta":"previsao_demanda"}
        4. Se o comando pedir informações financeiras do jogo (receita, custo, lucro, quanto sobrou), responda:
        {"consulta":"financas"}
        5. Se o comando perguntar quem tem crédito (créditos disponíveis), responda:
        {"consulta":"creditos"}
        6. Se o comando pedir uma AÇÃO, proponha (não execute):
        {"resumo":"<frase curta em pt-BR>","acoes":[ ... ]}

        Ações permitidas (campo "tipo"):
        - {"tipo":"alocar"}
        - {"tipo":"criarVan","rota":"Quitandinha"|"Bingen","ref":"<ref>"}
        - {"tipo":"criarSpin","rota":"Quitandinha"|"Bingen","ref":"<ref>"}
        - {"tipo":"mover","pessoas":["P1"],"destino":"Van"|"Spin"|"Fora","destinoRef":"<ref>"|null}
        - {"tipo":"removerVan","ref":"v1"}
        - {"tipo":"removerSpin","ref":"s1"}
        - {"tipo":"definirResponsavel","ref":"v1","pessoas":["P1"],"motorista":"<texto opcional>"}
        - {"tipo":"convocar","pessoas":["P1"]}
        - {"tipo":"desconvocar","pessoas":["P1"]}
        - {"tipo":"marcarPagamento","pessoas":["P1"]}
        - {"tipo":"desmarcarPagamento","pessoas":["P1"]}
        - {"tipo":"usarCredito","pessoas":["P1"]}

        Regras obrigatórias:
        - Use somente rótulos de pessoas (P1, P2, ...), grupos (G1, G2, ...) e referências de veículo (v1, v2, ..., s1, s2, ...) fornecidos no JSON; nunca invente pessoas, grupos, veículos ou ids.
        - Responda perguntas usando somente os dados do JSON; se a informação não estiver nos dados, diga que não encontrou.
        - Para criar um veículo, escolha uma "ref" nova (letras minúsculas e dígitos, até 8 caracteres) diferente das referências existentes; ações posteriores podem usar essa ref em "destinoRef".
        - "mover" para "Fora" exige "destinoRef": null. "mover" para "Van" ou "Spin" exige "destinoRef" apontando para um veículo existente ou criado antes nesta mesma proposta.
        - "removerVan", "removerSpin" e "definirResponsavel" só aceitam veículos existentes (v#/s#) e apenas quando o comando pedir explicitamente; "definirResponsavel" usa exatamente uma pessoa que já esteja nessa van e motorista opcional (até 100 caracteres).
        - "convocar", "desconvocar", "marcarPagamento" e "desmarcarPagamento" usam rótulos P#; "desconvocar" e "marcarPagamento" só para quem está convocado e "desmarcarPagamento" só para quem está pago.
        - "usarCredito" usa exatamente um rótulo P# de quem está convocado, não está pago e tem crédito disponível.
        - "alocar" recalcula a alocação e descarta ajustes manuais; use somente se o comando pedir para alocar ou recalcular.
        - No "resumo", use os rótulos (P1, G1) ao citar pessoas e grupos; eles serão substituídos pelos nomes reais.
        - O histórico é apenas contexto: interprete somente o comando atual do Jones.
        - Não execute nada; apenas proponha as ações ou responda.
        - Para previsão de demanda, responda somente {"consulta":"previsao_demanda"}; nunca calcule nem estime números.
        - Para finanças, responda somente {"consulta":"financas"}; nunca calcule nem estime valores.
        - Para créditos, responda somente {"consulta":"creditos"}; nunca calcule nem estime valores.
        """;

    private static readonly JsonSerializerOptions JsonOpcoes = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private readonly IJogoRepository _jogos;
    private readonly AlocacaoService _alocacoes;
    private readonly IParticipanteRepository _participantes;
    private readonly IGrupoRepository _grupos;
    private readonly IParticipanteJogoRepository _convocacoes;
    private readonly IPagamentoRepository _pagamentos;
    private readonly ListaOficialService _listaOficial;
    private readonly ILlmProvider _llm;
    private readonly Pseudonimizador _pseudonimizador;
    private readonly PrevisaoDemandaService _previsaoDemanda;
    private readonly FinancasService _financas;
    private readonly CreditoService _creditos;

    public CopilotoService(
        IJogoRepository jogos,
        AlocacaoService alocacoes,
        IParticipanteRepository participantes,
        IGrupoRepository grupos,
        IParticipanteJogoRepository convocacoes,
        IPagamentoRepository pagamentos,
        ListaOficialService listaOficial,
        ILlmProvider llm,
        Pseudonimizador pseudonimizador,
        PrevisaoDemandaService previsaoDemanda,
        FinancasService financas,
        CreditoService creditos)
    {
        _jogos = jogos;
        _alocacoes = alocacoes;
        _participantes = participantes;
        _grupos = grupos;
        _convocacoes = convocacoes;
        _pagamentos = pagamentos;
        _listaOficial = listaOficial;
        _llm = llm;
        _pseudonimizador = pseudonimizador;
        _previsaoDemanda = previsaoDemanda;
        _financas = financas;
        _creditos = creditos;
    }

    public async Task<CopilotoRespostaResponse?> InterpretarAsync(
        Guid jogoId,
        string? comando,
        IReadOnlyList<HistoricoChatRequest>? historico = null,
        CancellationToken cancellationToken = default)
    {
        var jogo = await _jogos.GetByIdAsync(jogoId);

        if (jogo is null)
            return null;

        if (string.IsNullOrWhiteSpace(comando))
            throw new DomainException("Informe um comando.");

        var convocadoIds = await _convocacoes.GetParticipanteIdsAsync(jogoId);
        var convocados = await _participantes.GetByIdsAsync(convocadoIds);

        if (convocados.Count == 0)
            throw new DomainException("Nenhum participante convocado para este jogo.");

        var convocadosIdsConjunto = convocados.Select(p => p.Id).ToHashSet();

        var alocacoes = await _alocacoes.ObterAsync(jogoId) ?? new List<AlocacaoResponse>();
        var resumoRotas = (await _alocacoes.ObterResumoAsync(jogoId) ?? new List<RotaResumoResponse>())
            .OrderBy(r => r.Rota)
            .ToList();

        var pagamentos = await _pagamentos.GetByJogoAsync(jogoId);
        var pagos = pagamentos.Where(p => p.Pago).Select(p => p.ParticipanteId).ToHashSet();

        var creditosPorParticipante = (await _creditos.ListarDisponiveisAsync())
            .GroupBy(c => c.ParticipanteId)
            .ToDictionary(g => g.Key, g => g.Count());
        var comCredito = creditosPorParticipante.Keys.ToHashSet();

        var todosParticipantes = await _participantes.GetAllAsync();
        var todosGrupos = await _grupos.GetAllAsync();
        var idsConhecidos = todosParticipantes.Select(p => p.Id).ToHashSet();

        var mapa = _pseudonimizador.Criar(
            todosParticipantes.Select(p => new EntidadePseudonimizada(p.Id, p.Nome)),
            todosGrupos.Select(g => new EntidadePseudonimizada(g.Id, g.Nome)));

        var pessoasOrdenadas = todosParticipantes
            .OrderBy(p => p.Nome, StringComparer.Ordinal)
            .ThenBy(p => p.Id)
            .ToList();

        var veiculos = new List<VeiculoReferenciado>();
        var veiculosPorRef = new Dictionary<string, VeiculoReferenciado>(StringComparer.Ordinal);
        var numeroVan = 0;
        var numeroSpin = 0;

        foreach (var alocacao in alocacoes.OrderBy(a => a.Rota))
        {
            for (var i = 0; i < alocacao.Vans.Count; i++)
            {
                var van = alocacao.Vans[i];
                numeroVan++;
                var referencia = $"v{numeroVan}";
                var veiculo = new VeiculoReferenciado(
                    referencia,
                    DestinoAlocacao.Van,
                    alocacao.Rota,
                    i + 1,
                    van.Ocupacao,
                    Van.Capacidade,
                    van.Id,
                    van.ParticipanteIds,
                    van.ResponsavelId);

                veiculos.Add(veiculo);
                veiculosPorRef[referencia] = veiculo;
            }

            if (alocacao.Spin is not null)
            {
                numeroSpin++;
                var referencia = $"s{numeroSpin}";
                var veiculo = new VeiculoReferenciado(
                    referencia,
                    DestinoAlocacao.Spin,
                    alocacao.Rota,
                    null,
                    alocacao.Spin.Ocupacao,
                    Spin.Capacidade,
                    alocacao.Spin.Id,
                    alocacao.Spin.ParticipanteIds,
                    Guid.Empty);

                veiculos.Add(veiculo);
                veiculosPorRef[referencia] = veiculo;
            }
        }

        var gruposSnapshot = todosGrupos
            .Select(g => new
            {
                Rotulo = mapa.RotularGrupo(g.Id)!,
                Quantidade = convocados.Count(p => p.GrupoId == g.Id)
            })
            .Where(item => item.Quantidade > 0)
            .OrderBy(item => int.Parse(item.Rotulo[1..]))
            .ToDictionary(item => item.Rotulo, item => item.Quantidade);

        var snapshot = new
        {
            jogo = new
            {
                competicao = jogo.Competicao.Codigo,
                adversario = jogo.Adversario.Nome,
                data = jogo.Data.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                horarioSaida = jogo.HorarioSaida.ToString("HH:mm", CultureInfo.InvariantCulture)
            },
            rotas = resumoRotas.Select(r => new
            {
                rota = r.Rota.ToString(),
                confirmados = r.Confirmados,
                pendentes = r.Pendentes,
                faltamParaVan = r.FaltamParaVan,
                vanPossivel = r.VanPossivel,
                mensagem = r.Mensagem
            }),
            veiculos = veiculos.Select(v => new VeiculoSnapshot(
                v.Ref,
                v.Tipo.ToString(),
                v.Rota.ToString(),
                v.Numero,
                v.Ocupacao,
                v.Capacidade,
                v.ParticipanteIds
                    .Where(id => idsConhecidos.Contains(id))
                    .Select(mapa.RotularPessoa)
                    .ToList(),
                v.ResponsavelId != Guid.Empty &&
                v.ParticipanteIds.Contains(v.ResponsavelId) &&
                idsConhecidos.Contains(v.ResponsavelId)
                    ? mapa.RotularPessoa(v.ResponsavelId)
                    : null)),
            nao_alocados = alocacoes.OrderBy(a => a.Rota).Select(a => new
            {
                rota = a.Rota.ToString(),
                escalados = a.ParticipantesEscalados
                    .Where(id => idsConhecidos.Contains(id))
                    .Select(mapa.RotularPessoa),
                pendentes = a.ParticipantesPendentes
                    .Where(id => idsConhecidos.Contains(id))
                    .Select(mapa.RotularPessoa)
            }),
            pessoas = pessoasOrdenadas.Select(p => new
            {
                rotulo = mapa.RotularPessoa(p.Id),
                rota = p.Rota.ToString(),
                grupo = mapa.RotularGrupo(p.GrupoId),
                convocado = convocadosIdsConjunto.Contains(p.Id),
                pago = pagos.Contains(p.Id),
                creditos = creditosPorParticipante.GetValueOrDefault(p.Id)
            }),
            grupos = gruposSnapshot
        };

        var comandoEnviado = mapa.Pseudonimizar(comando.Trim());
        var itensHistorico = MontarHistorico(historico, mapa);
        var historicoTexto = itensHistorico.Count == 0
            ? "Sem histórico."
            : string.Join("\n", itensHistorico.Select(item => $"- {item.Autor}: {item.Texto}"));
        var json = JsonSerializer.Serialize(snapshot, JsonOpcoes);
        var promptUsuario =
            $"Estado atual do jogo:\n{json}\n\nHistórico recente da conversa:\n{historicoTexto}\n\nComando atual do Jones:\n{comandoEnviado}";

        var resposta = await _llm.GerarAsync(PromptSistema, promptUsuario, cancellationToken);

        var inicio = resposta.IndexOf('{');
        var fim = resposta.LastIndexOf('}');

        if (inicio < 0 || fim <= inicio)
            throw new DomainException(MensagemJsonInvalido);

        var jsonResposta = resposta[inicio..(fim + 1)];
        RespostaBruta? bruta;

        try
        {
            bruta = JsonSerializer.Deserialize<RespostaBruta>(jsonResposta, JsonOpcoes);
        }
        catch (JsonException)
        {
            throw new DomainException(MensagemJsonInvalido);
        }

        if (bruta is null)
            throw new DomainException(MensagemJsonInvalido);

        var temResposta = !string.IsNullOrWhiteSpace(bruta.Resposta);
        var temConsulta = !string.IsNullOrWhiteSpace(bruta.Consulta);

        if ((temResposta && (temConsulta || bruta.Acoes is not null)) ||
            (temConsulta && bruta.Acoes is not null))
        {
            throw new DomainException("Proposta de IA inválida: resposta ambígua.");
        }

        if (temResposta)
        {
            return new CopilotoRespostaResponse(
                "resposta",
                string.Empty,
                mapa.Restaurar(bruta.Resposta!.Trim()),
                new List<CopilotoAcao>());
        }

        if (temConsulta)
        {
            var consulta = bruta.Consulta!.Trim();

            if (string.Equals(consulta, "lista_oficial", StringComparison.OrdinalIgnoreCase))
            {
                var lista = await _listaOficial.GerarAsync(jogoId);

                if (lista is null)
                    return null;

                return new CopilotoRespostaResponse("resposta", string.Empty, lista.Texto, new List<CopilotoAcao>());
            }

            if (string.Equals(consulta, "previsao_demanda", StringComparison.OrdinalIgnoreCase))
            {
                var previsao = await _previsaoDemanda.PreverAsync(jogoId, cancellationToken);

                if (previsao is null)
                    return null;

                var texto = PrevisaoDemandaService.FormatarTexto(
                    previsao,
                    jogo.Competicao.Codigo,
                    jogo.Adversario.Nome);

                return new CopilotoRespostaResponse("resposta", string.Empty, texto, new List<CopilotoAcao>());
            }

            if (string.Equals(consulta, "financas", StringComparison.OrdinalIgnoreCase))
            {
                var financas = await _financas.ObterDoJogoAsync(jogoId);

                if (financas is null)
                    return null;

                return new CopilotoRespostaResponse(
                    "resposta",
                    string.Empty,
                    FinancasService.FormatarTexto(financas),
                    new List<CopilotoAcao>());
            }

            if (string.Equals(consulta, "creditos", StringComparison.OrdinalIgnoreCase))
            {
                var lista = await _creditos.ListarDisponiveisAsync();
                return new CopilotoRespostaResponse(
                    "resposta",
                    string.Empty,
                    CreditoService.FormatarTexto(lista),
                    new List<CopilotoAcao>());
            }

            throw new DomainException("Proposta de IA inválida: consulta desconhecida.");
        }

        if (bruta.Acoes is null)
            throw new DomainException(MensagemJsonInvalido);

        if (bruta.Acoes.Count == 0)
            throw new DomainException(MensagemSemAcoes);

        var acoes = new List<CopilotoAcao>();
        var criadas = new Dictionary<string, DestinoAlocacao>(StringComparer.Ordinal);

        foreach (var acaoBruta in bruta.Acoes)
            acoes.Add(ValidarAcao(acaoBruta, mapa, veiculosPorRef, criadas, convocadosIdsConjunto, pagos, comCredito));

        return new CopilotoRespostaResponse(
            "proposta",
            mapa.Restaurar(bruta.Resumo ?? string.Empty),
            string.Empty,
            acoes);
    }

    private static List<(string Autor, string Texto)> MontarHistorico(
        IReadOnlyList<HistoricoChatRequest>? historico,
        MapaPseudonimos mapa)
    {
        if (historico is null)
            return new List<(string Autor, string Texto)>();

        return historico
            .Where(item => item is not null && !string.IsNullOrWhiteSpace(item.Texto))
            .TakeLast(MaxItensHistorico)
            .Select(item =>
            {
                var texto = mapa.Pseudonimizar(item.Texto!.Trim());

                if (texto.Length > MaxCaracteresItemHistorico)
                    texto = texto[..MaxCaracteresItemHistorico];

                var autor = string.Equals(item.Autor, "usuario", StringComparison.OrdinalIgnoreCase)
                    ? "Jones"
                    : "Biriba";

                return (Autor: autor, Texto: texto);
            })
            .ToList();
    }

    private static CopilotoAcao ValidarAcao(
        AcaoBruta acao,
        MapaPseudonimos mapa,
        IReadOnlyDictionary<string, VeiculoReferenciado> veiculosPorRef,
        Dictionary<string, DestinoAlocacao> criadas,
        IReadOnlySet<Guid> convocados,
        IReadOnlySet<Guid> pagos,
        IReadOnlySet<Guid> comCredito)
    {
        var tipo = acao.Tipo?.Trim().ToLowerInvariant();

        if (tipo == "alocar")
            return new CopilotoAcao("alocar");

        if (tipo == "criarvan" || tipo == "criarspin")
        {
            if (!TentarParsearNome<Rota>(acao.Rota, out var rotaEnum))
                throw new DomainException("Proposta de IA inválida: rota desconhecida.");

            var referencia = acao.Ref?.Trim();

            if (string.IsNullOrEmpty(referencia) ||
                !Regex.IsMatch(referencia, "^[a-z0-9]{1,8}$") ||
                veiculosPorRef.ContainsKey(referencia) ||
                criadas.ContainsKey(referencia))
            {
                throw new DomainException("Proposta de IA inválida: referência de veículo inválida.");
            }

            criadas[referencia] = tipo == "criarvan" ? DestinoAlocacao.Van : DestinoAlocacao.Spin;

            return new CopilotoAcao(
                tipo == "criarvan" ? "criarVan" : "criarSpin",
                Rota: rotaEnum,
                Ref: referencia);
        }

        if (tipo == "mover")
        {
            var participanteIds = ResolverPessoas(acao.Pessoas, mapa);

            if (!TentarParsearNome<DestinoAlocacao>(acao.Destino, out var destinoEnum))
                throw new DomainException("Proposta de IA inválida: destino desconhecido.");

            var referenciaDestino = string.IsNullOrWhiteSpace(acao.DestinoRef)
                ? null
                : acao.DestinoRef.Trim();

            if (destinoEnum == DestinoAlocacao.Fora)
            {
                if (referenciaDestino is not null)
                    throw new DomainException("Proposta de IA inválida: destino incompatível.");

                return new CopilotoAcao("mover", ParticipanteIds: participanteIds, Destino: DestinoAlocacao.Fora);
            }

            if (referenciaDestino is null)
                throw new DomainException("Proposta de IA inválida: destino incompatível.");

            if (veiculosPorRef.TryGetValue(referenciaDestino, out var veiculo))
            {
                if (veiculo.Tipo != destinoEnum)
                    throw new DomainException("Proposta de IA inválida: destino incompatível.");

                return new CopilotoAcao(
                    "mover",
                    ParticipanteIds: participanteIds,
                    Destino: destinoEnum,
                    DestinoId: veiculo.Id);
            }

            if (criadas.TryGetValue(referenciaDestino, out var tipoCriado))
            {
                if (tipoCriado != destinoEnum)
                    throw new DomainException("Proposta de IA inválida: destino incompatível.");

                return new CopilotoAcao(
                    "mover",
                    ParticipanteIds: participanteIds,
                    Destino: destinoEnum,
                    DestinoRef: referenciaDestino);
            }

            throw new DomainException("Proposta de IA inválida: destino desconhecido.");
        }

        if (tipo == "removervan")
        {
            var veiculo = ResolverVeiculoExistente(acao, DestinoAlocacao.Van, veiculosPorRef);
            return new CopilotoAcao("removerVan", DestinoId: veiculo.Id);
        }

        if (tipo == "removerspin")
        {
            var veiculo = ResolverVeiculoExistente(acao, DestinoAlocacao.Spin, veiculosPorRef);
            return new CopilotoAcao("removerSpin", DestinoId: veiculo.Id);
        }

        if (tipo == "definirresponsavel")
        {
            var veiculo = ResolverVeiculoExistente(acao, DestinoAlocacao.Van, veiculosPorRef);
            var ids = ResolverPessoas(acao.Pessoas, mapa);

            if (ids.Count != 1)
                throw new DomainException("Proposta de IA inválida: apenas uma pessoa por responsável.");

            if (!veiculo.ParticipanteIds.Contains(ids[0]))
                throw new DomainException("Proposta de IA inválida: responsável deve ser participante da van.");

            var motorista = acao.Motorista?.Trim() ?? string.Empty;

            if (motorista.Length > 100)
                throw new DomainException("Proposta de IA inválida: motorista deve ter no máximo 100 caracteres.");

            return new CopilotoAcao(
                "definirResponsavel",
                ParticipanteIds: ids,
                DestinoId: veiculo.Id,
                Motorista: motorista);
        }

        if (tipo == "convocar")
        {
            var ids = ResolverPessoas(acao.Pessoas, mapa);
            return new CopilotoAcao("convocar", ParticipanteIds: ids);
        }

        if (tipo == "desconvocar")
        {
            var ids = ResolverPessoas(acao.Pessoas, mapa);

            foreach (var id in ids)
            {
                if (!convocados.Contains(id))
                    throw new DomainException("Proposta de IA inválida: participante não convocado.");

                if (pagos.Contains(id))
                    throw new DomainException("Proposta de IA inválida: participante já pagou.");
            }

            return new CopilotoAcao("desconvocar", ParticipanteIds: ids);
        }

        if (tipo == "marcarpagamento")
        {
            var ids = ResolverPessoas(acao.Pessoas, mapa);

            foreach (var id in ids)
            {
                if (!convocados.Contains(id))
                    throw new DomainException("Proposta de IA inválida: participante não convocado.");
            }

            return new CopilotoAcao("marcarPagamento", ParticipanteIds: ids);
        }

        if (tipo == "desmarcarpagamento")
        {
            var ids = ResolverPessoas(acao.Pessoas, mapa);

            foreach (var id in ids)
            {
                if (!convocados.Contains(id))
                    throw new DomainException("Proposta de IA inválida: participante não convocado.");

                if (!pagos.Contains(id))
                    throw new DomainException("Proposta de IA inválida: pagamento não está marcado.");
            }

            return new CopilotoAcao("desmarcarPagamento", ParticipanteIds: ids);
        }

        if (tipo == "usarcredito")
        {
            var ids = ResolverPessoas(acao.Pessoas, mapa);

            if (ids.Count != 1)
                throw new DomainException("Proposta de IA inválida: participante sem crédito disponível.");

            var id = ids[0];

            if (!convocados.Contains(id) || pagos.Contains(id) || !comCredito.Contains(id))
                throw new DomainException("Proposta de IA inválida: participante sem crédito disponível.");

            return new CopilotoAcao("usarCredito", ParticipanteIds: ids);
        }

        throw new DomainException("Proposta de IA inválida: tipo de ação desconhecido.");
    }

    private static List<Guid> ResolverPessoas(IReadOnlyList<string>? pessoas, MapaPseudonimos mapa)
    {
        if (pessoas is null || pessoas.Count == 0)
            throw new DomainException("Proposta de IA inválida: nenhuma pessoa informada.");

        var ids = new List<Guid>();

        foreach (var rotulo in pessoas)
        {
            if (!mapa.TentarResolverPessoa(rotulo ?? string.Empty, out var idParticipante))
                throw new DomainException("Proposta de IA inválida: participante desconhecido.");

            if (!ids.Contains(idParticipante))
                ids.Add(idParticipante);
        }

        return ids;
    }

    private static VeiculoReferenciado ResolverVeiculoExistente(
        AcaoBruta acao,
        DestinoAlocacao tipoEsperado,
        IReadOnlyDictionary<string, VeiculoReferenciado> veiculosPorRef)
    {
        var referencia = acao.Ref?.Trim();

        if (string.IsNullOrEmpty(referencia) || !veiculosPorRef.TryGetValue(referencia, out var veiculo))
            throw new DomainException("Proposta de IA inválida: veículo desconhecido.");

        if (veiculo.Tipo != tipoEsperado)
            throw new DomainException("Proposta de IA inválida: veículo incompatível.");

        return veiculo;
    }

    private static bool TentarParsearNome<TEnum>(string? valor, out TEnum resultado)
        where TEnum : struct, Enum
    {
        resultado = default;
        var texto = valor?.Trim();

        if (string.IsNullOrEmpty(texto))
            return false;

        return Enum.TryParse(texto, ignoreCase: true, out resultado) &&
            Enum.IsDefined(resultado) &&
            string.Equals(Enum.GetName(typeof(TEnum), resultado), texto, StringComparison.OrdinalIgnoreCase);
    }

    private sealed record RespostaBruta(
        string? Resposta,
        string? Consulta,
        string? Resumo,
        List<AcaoBruta>? Acoes);

    private sealed record AcaoBruta(
        string? Tipo,
        string? Rota,
        string? Ref,
        List<string>? Pessoas,
        string? Destino,
        string? DestinoRef,
        string? Motorista);

    private sealed record VeiculoReferenciado(
        string Ref,
        DestinoAlocacao Tipo,
        Rota Rota,
        int? Numero,
        int Ocupacao,
        int Capacidade,
        Guid Id,
        IReadOnlyList<Guid> ParticipanteIds,
        Guid ResponsavelId);

    private sealed record VeiculoSnapshot(
        string Ref,
        string Tipo,
        string Rota,
        int? Numero,
        int Ocupacao,
        int Capacidade,
        List<string> Pessoas,
        string? Responsavel);
}
