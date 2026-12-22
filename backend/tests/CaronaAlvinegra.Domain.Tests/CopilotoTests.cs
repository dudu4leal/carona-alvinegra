using System.Globalization;
using CaronaAlvinegra.Application.Dtos;
using CaronaAlvinegra.Domain.Entities;
using CaronaAlvinegra.Domain.Enums;
using CaronaAlvinegra.Domain.Exceptions;
using CaronaAlvinegra.Domain.Services;

namespace CaronaAlvinegra.Domain.Tests;

public class CopilotoTests
{
    private static (CenarioIa Ia, Jogo Jogo, Grupo Grupo) CriarCenario()
    {
        var ia = new CenarioIa();
        var jogo = ia.Base.CriarJogo();
        var grupo = ia.Base.CriarGrupo(1, Rota.Quitandinha);
        ia.Base.Convocar(jogo, grupo);
        ia.Base.Pagar(jogo, grupo);

        return (ia, jogo, grupo);
    }

    private static (CenarioIa Ia, Jogo Jogo, Grupo Grupo) CriarCenarioSemPagamento()
    {
        var ia = new CenarioIa();
        var jogo = ia.Base.CriarJogo();
        var grupo = ia.Base.CriarGrupo(1, Rota.Quitandinha);
        ia.Base.Convocar(jogo, grupo);

        return (ia, jogo, grupo);
    }

    private static async Task<(CenarioIa Ia, Jogo Jogo, Grupo Grupo, Alocacao Alocacao)> CriarCenarioComAlocacaoAsync(
        int tamanhoGrupo)
    {
        var ia = new CenarioIa();
        var jogo = ia.Base.CriarJogo();
        var grupo = ia.Base.CriarGrupo(tamanhoGrupo, Rota.Quitandinha);
        ia.Base.Convocar(jogo, grupo);
        ia.Base.Pagar(jogo, grupo);
        await ia.Base.Service.AlocarJogoAsync(jogo.Id);
        var alocacao = ia.Base.Alocacoes.Itens.Single();

        return (ia, jogo, grupo, alocacao);
    }

    private static Participante PessoaDoRotulo(Grupo grupo, int numero)
    {
        var ordenadas = grupo.Participantes
            .OrderBy(p => p.Nome, StringComparer.Ordinal)
            .ThenBy(p => p.Id)
            .ToList();

        return ordenadas[numero - 1];
    }

    [Fact]
    public async Task InterpretarAsync_JogoInexistente_RetornaNull()
    {
        var ia = new CenarioIa();

        var resultado = await ia.Copiloto.InterpretarAsync(Guid.NewGuid(), "coloca o pessoal em duas vans");

        Assert.Null(resultado);
    }

    [Fact]
    public async Task InterpretarAsync_ComandoVazio_LancaDomainException()
    {
        var ia = new CenarioIa();
        var jogo = ia.Base.CriarJogo();

        var ex = await Assert.ThrowsAsync<DomainException>(() => ia.Copiloto.InterpretarAsync(jogo.Id, "   "));

        Assert.Equal("Informe um comando.", ex.Message);
    }

    [Fact]
    public async Task InterpretarAsync_SemConvocados_LancaDomainException()
    {
        var ia = new CenarioIa();
        var jogo = ia.Base.CriarJogo();

        var ex = await Assert.ThrowsAsync<DomainException>(
            () => ia.Copiloto.InterpretarAsync(jogo.Id, "coloca todo mundo"));

        Assert.Equal("Nenhum participante convocado para este jogo.", ex.Message);
    }

    [Fact]
    public async Task InterpretarAsync_PromptNaoContemNomesReaisNemWhatsApp()
    {
        var (ia, jogo, grupo) = CriarCenario();
        var participante = grupo.Participantes.First();
        ia.Llm.Resposta = "{\"resumo\":\"ok\",\"acoes\":[{\"tipo\":\"alocar\"}]}";

        await ia.Copiloto.InterpretarAsync(jogo.Id, $"coloca {participante.Nome} e {grupo.Nome} na van");

        var chamada = Assert.Single(ia.Llm.Chamadas);
        var prompt = $"{chamada.Sistema}\n{chamada.Usuario}";

        Assert.DoesNotContain(participante.Nome, prompt);
        Assert.DoesNotContain(grupo.Nome, prompt);
        Assert.DoesNotContain(participante.WhatsApp, prompt);
        Assert.Contains("P1", prompt);
        Assert.Contains("G1", prompt);
        Assert.Contains("coloca P1 e G1 na van", prompt);
    }

    [Fact]
    public async Task InterpretarAsync_MoverParaVanExistente_ResolveDestinoId()
    {
        var (ia, jogo, grupo, alocacao) = await CriarCenarioComAlocacaoAsync(12);
        var van = alocacao.Vans.Single();
        var pessoa = PessoaDoRotulo(grupo, 1);
        ia.Llm.Resposta = "{\"resumo\":\"ok\",\"acoes\":[{\"tipo\":\"mover\",\"pessoas\":[\"P1\"],\"destino\":\"Van\",\"destinoRef\":\"v1\"}]}";

        var resultado = await ia.Copiloto.InterpretarAsync(jogo.Id, "move o P1 para a van 1");

        Assert.NotNull(resultado);
        var acao = Assert.Single(resultado!.Acoes);
        Assert.Equal("mover", acao.Tipo);
        Assert.Equal(new[] { pessoa.Id }, acao.ParticipanteIds);
        Assert.Equal(DestinoAlocacao.Van, acao.Destino);
        Assert.Equal(van.Id, acao.DestinoId);
        Assert.Null(acao.DestinoRef);
    }

    [Fact]
    public async Task InterpretarAsync_MoverParaSpinExistente_ResolveDestinoId()
    {
        var (ia, jogo, grupo, alocacao) = await CriarCenarioComAlocacaoAsync(1);
        var spin = alocacao.Spin!;
        var pessoa = PessoaDoRotulo(grupo, 1);
        ia.Llm.Resposta = "{\"resumo\":\"ok\",\"acoes\":[{\"tipo\":\"mover\",\"pessoas\":[\"P1\"],\"destino\":\"Spin\",\"destinoRef\":\"s1\"}]}";

        var resultado = await ia.Copiloto.InterpretarAsync(jogo.Id, "move o P1 para a spin");

        Assert.NotNull(resultado);
        var acao = Assert.Single(resultado!.Acoes);
        Assert.Equal("mover", acao.Tipo);
        Assert.Equal(new[] { pessoa.Id }, acao.ParticipanteIds);
        Assert.Equal(DestinoAlocacao.Spin, acao.Destino);
        Assert.Equal(spin.Id, acao.DestinoId);
        Assert.Null(acao.DestinoRef);
    }

    [Fact]
    public async Task InterpretarAsync_CriarVanEMoverViaRef_PropostaValida()
    {
        var (ia, jogo, grupo) = CriarCenario();
        var pessoa = PessoaDoRotulo(grupo, 1);
        ia.Llm.Resposta = "{\"resumo\":\"ok\",\"acoes\":[{\"tipo\":\"criarVan\",\"rota\":\"Quitandinha\",\"ref\":\"n1\"},{\"tipo\":\"mover\",\"pessoas\":[\"P1\"],\"destino\":\"Van\",\"destinoRef\":\"n1\"}]}";

        var resultado = await ia.Copiloto.InterpretarAsync(jogo.Id, "cria uma van e põe o P1 nela");

        Assert.NotNull(resultado);
        Assert.Equal(2, resultado!.Acoes.Count);

        var criar = resultado.Acoes[0];
        Assert.Equal("criarVan", criar.Tipo);
        Assert.Equal(Rota.Quitandinha, criar.Rota);
        Assert.Equal("n1", criar.Ref);

        var mover = resultado.Acoes[1];
        Assert.Equal("mover", mover.Tipo);
        Assert.Equal(new[] { pessoa.Id }, mover.ParticipanteIds);
        Assert.Equal(DestinoAlocacao.Van, mover.Destino);
        Assert.Null(mover.DestinoId);
        Assert.Equal("n1", mover.DestinoRef);
    }

    [Theory]
    [InlineData("isto não é json")]
    [InlineData("{\"acoes\":[}")]
    [InlineData("{\"resumo\":\"sem acoes\"}")]
    public async Task InterpretarAsync_JsonInvalido_LancaDomainException(string resposta)
    {
        var (ia, jogo, _) = CriarCenario();
        ia.Llm.Resposta = resposta;

        var ex = await Assert.ThrowsAsync<DomainException>(
            () => ia.Copiloto.InterpretarAsync(jogo.Id, "faz algo"));

        Assert.Equal("Não foi possível interpretar o comando. Tente reformular.", ex.Message);
    }

    [Fact]
    public async Task InterpretarAsync_AcoesVazias_LancaDomainException()
    {
        var (ia, jogo, _) = CriarCenario();
        ia.Llm.Resposta = "{\"resumo\":\"nada\",\"acoes\":[]}";

        var ex = await Assert.ThrowsAsync<DomainException>(
            () => ia.Copiloto.InterpretarAsync(jogo.Id, "faz algo"));

        Assert.Equal("A IA não propôs nenhuma ação.", ex.Message);
    }

    [Fact]
    public async Task InterpretarAsync_MarkdownFenceAceito()
    {
        var (ia, jogo, _) = CriarCenario();
        ia.Llm.Resposta = "```json\n{\"resumo\":\"ok\",\"acoes\":[{\"tipo\":\"alocar\"}]}\n```";

        var resultado = await ia.Copiloto.InterpretarAsync(jogo.Id, "recalcula a alocação");

        Assert.NotNull(resultado);
        var acao = Assert.Single(resultado!.Acoes);
        Assert.Equal("alocar", acao.Tipo);
    }

    [Fact]
    public async Task InterpretarAsync_TipoDesconhecido_LancaDomainException()
    {
        var (ia, jogo, _) = CriarCenario();
        ia.Llm.Resposta = "{\"resumo\":\"x\",\"acoes\":[{\"tipo\":\"arquivarJogo\"}]}";

        var ex = await Assert.ThrowsAsync<DomainException>(
            () => ia.Copiloto.InterpretarAsync(jogo.Id, "arquiva o jogo"));

        Assert.Equal("Proposta de IA inválida: tipo de ação desconhecido.", ex.Message);
    }

    [Theory]
    [InlineData("Centro")]
    [InlineData("0")]
    public async Task InterpretarAsync_RotaInvalida_LancaDomainException(string rota)
    {
        var (ia, jogo, _) = CriarCenario();
        ia.Llm.Resposta = $"{{\"resumo\":\"x\",\"acoes\":[{{\"tipo\":\"criarVan\",\"rota\":\"{rota}\",\"ref\":\"n1\"}}]}}";

        var ex = await Assert.ThrowsAsync<DomainException>(
            () => ia.Copiloto.InterpretarAsync(jogo.Id, "cria uma van"));

        Assert.Equal("Proposta de IA inválida: rota desconhecida.", ex.Message);
    }

    [Theory]
    [InlineData("{\"resumo\":\"x\",\"acoes\":[{\"tipo\":\"criarVan\",\"rota\":\"Quitandinha\",\"ref\":\"REF\"}]}")]
    [InlineData("{\"resumo\":\"x\",\"acoes\":[{\"tipo\":\"criarVan\",\"rota\":\"Quitandinha\",\"ref\":\"n1\"},{\"tipo\":\"criarSpin\",\"rota\":\"Bingen\",\"ref\":\"n1\"}]}")]
    public async Task InterpretarAsync_RefInvalida_LancaDomainException(string resposta)
    {
        var (ia, jogo, _) = CriarCenario();
        ia.Llm.Resposta = resposta;

        var ex = await Assert.ThrowsAsync<DomainException>(
            () => ia.Copiloto.InterpretarAsync(jogo.Id, "cria veículos"));

        Assert.Equal("Proposta de IA inválida: referência de veículo inválida.", ex.Message);
    }

    [Fact]
    public async Task InterpretarAsync_ParticipanteDesconhecido_LancaDomainException()
    {
        var (ia, jogo, _) = CriarCenario();
        ia.Llm.Resposta = "{\"resumo\":\"x\",\"acoes\":[{\"tipo\":\"mover\",\"pessoas\":[\"P99\"],\"destino\":\"Fora\",\"destinoRef\":null}]}";

        var ex = await Assert.ThrowsAsync<DomainException>(
            () => ia.Copiloto.InterpretarAsync(jogo.Id, "tira o P99"));

        Assert.Equal("Proposta de IA inválida: participante desconhecido.", ex.Message);
    }

    [Theory]
    [InlineData("{\"resumo\":\"x\",\"acoes\":[{\"tipo\":\"mover\",\"pessoas\":[\"P1\"],\"destino\":\"Lua\"}]}")]
    [InlineData("{\"resumo\":\"x\",\"acoes\":[{\"tipo\":\"mover\",\"pessoas\":[\"P1\"],\"destino\":\"0\"}]}")]
    [InlineData("{\"resumo\":\"x\",\"acoes\":[{\"tipo\":\"mover\",\"pessoas\":[\"P1\"],\"destino\":\"Van\",\"destinoRef\":\"v9\"}]}")]
    [InlineData("{\"resumo\":\"x\",\"acoes\":[{\"tipo\":\"mover\",\"pessoas\":[\"P1\"],\"destino\":\"Van\",\"destinoRef\":\"n1\"},{\"tipo\":\"criarVan\",\"rota\":\"Quitandinha\",\"ref\":\"n1\"}]}")]
    public async Task InterpretarAsync_DestinoDesconhecido_LancaDomainException(string resposta)
    {
        var (ia, jogo, _) = CriarCenario();
        ia.Llm.Resposta = resposta;

        var ex = await Assert.ThrowsAsync<DomainException>(
            () => ia.Copiloto.InterpretarAsync(jogo.Id, "move o P1"));

        Assert.Equal("Proposta de IA inválida: destino desconhecido.", ex.Message);
    }

    [Theory]
    [InlineData("{\"resumo\":\"x\",\"acoes\":[{\"tipo\":\"mover\",\"pessoas\":[\"P1\"],\"destino\":\"Fora\",\"destinoRef\":\"x\"}]}")]
    [InlineData("{\"resumo\":\"x\",\"acoes\":[{\"tipo\":\"mover\",\"pessoas\":[\"P1\"],\"destino\":\"Van\"}]}")]
    [InlineData("{\"resumo\":\"x\",\"acoes\":[{\"tipo\":\"criarSpin\",\"rota\":\"Bingen\",\"ref\":\"n1\"},{\"tipo\":\"mover\",\"pessoas\":[\"P1\"],\"destino\":\"Van\",\"destinoRef\":\"n1\"}]}")]
    public async Task InterpretarAsync_DestinoIncompativel_LancaDomainException(string resposta)
    {
        var (ia, jogo, _) = CriarCenario();
        ia.Llm.Resposta = resposta;

        var ex = await Assert.ThrowsAsync<DomainException>(
            () => ia.Copiloto.InterpretarAsync(jogo.Id, "move o P1"));

        Assert.Equal("Proposta de IA inválida: destino incompatível.", ex.Message);
    }

    [Fact]
    public async Task InterpretarAsync_ResumoRestauraRotulos()
    {
        var (ia, jogo, grupo) = CriarCenario();
        var participante = grupo.Participantes.First();
        ia.Llm.Resposta = "{\"resumo\":\"P1 do G1 vai para a van.\",\"acoes\":[{\"tipo\":\"alocar\"}]}";

        var resultado = await ia.Copiloto.InterpretarAsync(jogo.Id, "aloca");

        Assert.NotNull(resultado);
        Assert.Contains(participante.Nome, resultado!.Resumo);
        Assert.Contains(grupo.Nome, resultado.Resumo);
        Assert.DoesNotContain("P1", resultado.Resumo);
        Assert.DoesNotContain("G1", resultado.Resumo);
    }

    [Fact]
    public async Task InterpretarAsync_NaoAlteraRepositorios()
    {
        var (ia, jogo, _, alocacao) = await CriarCenarioComAlocacaoAsync(1);
        ia.Llm.Resposta = "{\"resumo\":\"ok\",\"acoes\":[{\"tipo\":\"mover\",\"pessoas\":[\"P1\"],\"destino\":\"Fora\",\"destinoRef\":null}]}";

        var alocacoesAntes = ia.Base.Alocacoes.Itens.Select(a => a.Id).ToList();
        var spinAntes = alocacao.Spin!.ParticipanteIds.ToList();
        var participantesAntes = ia.Base.Participantes.Participantes.Count;

        await ia.Copiloto.InterpretarAsync(jogo.Id, "tira o P1");

        Assert.Equal(alocacoesAntes, ia.Base.Alocacoes.Itens.Select(a => a.Id).ToList());
        Assert.Equal(spinAntes, ia.Base.Alocacoes.Itens.Single().Spin!.ParticipanteIds);
        Assert.Empty(ia.Base.Alocacoes.Itens.Single().ParticipantesEscalados);
        Assert.Equal(participantesAntes, ia.Base.Participantes.Participantes.Count);
    }

    [Fact]
    public async Task InterpretarAsync_EscaladoNaoConvocado_EntraNoMapa()
    {
        var (ia, jogo, _, alocacao) = await CriarCenarioComAlocacaoAsync(1);
        var extra = ia.Base.CriarSolo(Rota.Bingen);
        alocacao.Escalar(new[] { extra.Id });
        ia.Llm.Resposta = "{\"resumo\":\"ok\",\"acoes\":[{\"tipo\":\"mover\",\"pessoas\":[\"P2\"],\"destino\":\"Fora\",\"destinoRef\":null}]}";

        var resultado = await ia.Copiloto.InterpretarAsync(jogo.Id, "tira o extra");

        Assert.NotNull(resultado);
        var prompt = Assert.Single(ia.Llm.Chamadas).Usuario;
        Assert.Contains("\"rotulo\":\"P2\"", prompt);
        Assert.Contains("\"escalados\":[\"P2\"]", prompt);
        Assert.DoesNotContain(extra.Id.ToString(), prompt);

        var acao = Assert.Single(resultado!.Acoes);
        Assert.Equal("mover", acao.Tipo);
        Assert.Equal(new[] { extra.Id }, acao.ParticipanteIds);
        Assert.Equal(DestinoAlocacao.Fora, acao.Destino);
        Assert.Null(acao.DestinoId);
        Assert.Null(acao.DestinoRef);
    }

    [Fact]
    public async Task InterpretarAsync_IdSemCadastroNasAlocacoes_OmitidoDoSnapshot()
    {
        var (ia, jogo, _, alocacao) = await CriarCenarioComAlocacaoAsync(1);
        var fantasma = Guid.NewGuid();
        alocacao.Escalar(new[] { fantasma });
        ia.Llm.Resposta = "{\"resumo\":\"ok\",\"acoes\":[{\"tipo\":\"alocar\"}]}";

        var resultado = await ia.Copiloto.InterpretarAsync(jogo.Id, "realoca");

        Assert.NotNull(resultado);
        var prompt = Assert.Single(ia.Llm.Chamadas).Usuario;
        Assert.DoesNotContain(fantasma.ToString(), prompt);
        Assert.Contains("\"escalados\":[]", prompt);
    }

    [Fact]
    public async Task InterpretarAsync_SemResumoECamposExtras_IgnoraExtrasEResumoVazio()
    {
        var (ia, jogo, _) = CriarCenario();
        ia.Llm.Resposta = "{\"acoes\":[{\"tipo\":\"alocar\",\"campoExtra\":42}]}";

        var resultado = await ia.Copiloto.InterpretarAsync(jogo.Id, "recalcula");

        Assert.NotNull(resultado);
        Assert.Equal(string.Empty, resultado!.Resumo);
        var acao = Assert.Single(resultado.Acoes);
        Assert.Equal("alocar", acao.Tipo);
    }

    [Fact]
    public async Task InterpretarAsync_Pergunta_RetornaRespostaDeTexto()
    {
        var (ia, jogo, grupo) = CriarCenario();
        var participante = grupo.Participantes.First();
        ia.Llm.Resposta = """{"resposta":"P1 está confirmado na rota Quitandinha."}""";

        var resultado = await ia.Copiloto.InterpretarAsync(jogo.Id, "onde está P1?");

        Assert.NotNull(resultado);
        Assert.Equal("resposta", resultado!.Tipo);
        Assert.Empty(resultado.Acoes);
        Assert.Equal(string.Empty, resultado.Resumo);
        Assert.Contains(participante.Nome, resultado.Texto);
        Assert.DoesNotContain("P1", resultado.Texto);
    }

    [Fact]
    public async Task InterpretarAsync_ConsultaListaOficial_RetornaTextoDaLista()
    {
        var (ia, jogo, _, _) = await CriarCenarioComAlocacaoAsync(1);
        ia.Llm.Resposta = """{"consulta":"lista_oficial"}""";

        var resultado = await ia.Copiloto.InterpretarAsync(jogo.Id, "gera a lista oficial");

        Assert.NotNull(resultado);
        Assert.Equal("resposta", resultado!.Tipo);
        Assert.Empty(resultado.Acoes);
        Assert.Contains("LISTA OFICIAL", resultado.Texto);
    }

    [Fact]
    public async Task InterpretarAsync_ConsultaPrevisaoDemanda_DevolveTextoDeterministico()
    {
        var (ia, jogo, grupo) = CriarCenario();
        var anterior = new Jogo(
            ia.Base.Competicao,
            ia.Base.Adversario,
            ia.Base.Estadio,
            jogo.Data.AddDays(-7),
            new TimeOnly(17, 0),
            "Praça 14 bis");
        ia.Base.Jogos.Jogos.Add(anterior);
        ia.Base.Checkins.Checkins.Add(new CheckinEmbarque(
            grupo.Participantes.First().Id,
            anterior.Id,
            new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc)));
        ia.Previsor.Resultado = new ResultadoPrevisao(
            "regressao",
            new List<ResultadoPrevisaoRota>
            {
                new(Rota.Quitandinha, 18, 15, 21),
                new(Rota.Bingen, 9, 7, 11)
            });
        ia.Llm.Resposta = """{"consulta":"previsao_demanda"}""";

        var resultado = await ia.Copiloto.InterpretarAsync(jogo.Id, "quantas vans abrir?");

        Assert.NotNull(resultado);
        Assert.Equal("resposta", resultado!.Tipo);
        Assert.Empty(resultado.Acoes);
        Assert.Equal(string.Empty, resultado.Resumo);
        Assert.Equal(
            "Previsão de demanda — BR-26 x Vasco\n" +
            "Método: regressão linear (2 observações)\n" +
            "Quitandinha: 18 embarcados (15–21): abrir 1 van + 1 spin.\n" +
            "Bingen: 9 embarcados (7–11): não fecha van nem spin — decidir.",
            resultado.Texto);
        Assert.Contains("previsao_demanda", Assert.Single(ia.Llm.Chamadas).Sistema);
        Assert.Equal(2, ia.Previsor.UltimasObservacoes!.Count);
    }

    [Fact]
    public async Task InterpretarAsync_ConsultaDesconhecida_LancaDomainException()
    {
        var (ia, jogo, _) = CriarCenario();
        ia.Llm.Resposta = """{"consulta":"outra_coisa"}""";

        var ex = await Assert.ThrowsAsync<DomainException>(
            () => ia.Copiloto.InterpretarAsync(jogo.Id, "faz algo"));

        Assert.Equal("Proposta de IA inválida: consulta desconhecida.", ex.Message);
    }

    [Fact]
    public async Task ConsultaFinancas_SemVeiculos_TextoDeterministico()
    {
        var (ia, jogo, _) = CriarCenario();
        ia.Llm.Resposta = """{"consulta":"financas"}""";
        var data = jogo.Data.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);

        var resultado = await ia.Copiloto.InterpretarAsync(jogo.Id, "como está o financeiro?");

        Assert.NotNull(resultado);
        Assert.Equal("resposta", resultado!.Tipo);
        Assert.Equal(string.Empty, resultado.Resumo);
        Assert.Empty(resultado.Acoes);
        Assert.Equal(
            $"Financeiro — BR-26 — Botafogo x Vasco ({data})\n" +
            "Receita: R$ 65,00 — 1 pagante × R$ 65,00\n" +
            "Custo fixo: R$ 0,00 — 0 vans × R$ 800,00 + 0 spins × R$ 460,00\n" +
            "Custos variáveis: R$ 0,00 — 0 lançamentos\n" +
            "Lucro do jogo: R$ 65,00 — margem 100,0%\n" +
            "Veículos: nenhum veículo alocado.\n" +
            "Não alocados: R$ 65,00 de pagantes fora de veículo.",
            resultado.Texto);
        Assert.Contains("financas", Assert.Single(ia.Llm.Chamadas).Sistema);
    }

    [Fact]
    public async Task ConsultaFinancas_ComVan_TextoDeterministico()
    {
        var ia = new CenarioIa();
        var jogo = ia.Base.CriarJogo();
        var grupo = ia.Base.CriarGrupo(3, Rota.Quitandinha);
        ia.Base.Pagar(jogo, grupo);

        var responsavel = grupo.Participantes.First();
        var alocacao = new Alocacao(jogo.Id, Rota.Quitandinha);
        alocacao.AdicionarVan(new VanAlocada(
            "Motorista",
            responsavel.Id,
            grupo.Participantes.Select(p => p.Id).ToList()));
        ia.Base.Alocacoes.Itens.Add(alocacao);

        ia.Llm.Resposta = """{"consulta":"financas"}""";
        var data = jogo.Data.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);

        var resultado = await ia.Copiloto.InterpretarAsync(jogo.Id, "qual o lucro do jogo?");

        Assert.NotNull(resultado);
        Assert.Equal("resposta", resultado!.Tipo);
        Assert.Empty(resultado.Acoes);
        Assert.Equal(
            $"Financeiro — BR-26 — Botafogo x Vasco ({data})\n" +
            "Receita: R$ 130,00 — 2 pagantes × R$ 65,00 (1 responsável isento)\n" +
            "Custo fixo: R$ 800,00 — 1 van × R$ 800,00 + 0 spins × R$ 460,00\n" +
            "Custos variáveis: R$ 0,00 — 0 lançamentos\n" +
            "Lucro do jogo: -R$ 670,00 — margem -515,4%\n" +
            "Veículos:\n" +
            $"- Van 1 (Quitandinha) — 3 pessoas, responsável {responsavel.Nome}, 2 pagantes — receita R$ 130,00, custo R$ 800,00, lucro -R$ 670,00",
            resultado.Texto);
    }

    [Theory]
    [InlineData("{\"resposta\":\"x\",\"acoes\":[{\"tipo\":\"alocar\"}]}")]
    [InlineData("{\"consulta\":\"lista_oficial\",\"acoes\":[{\"tipo\":\"alocar\"}]}")]
    public async Task InterpretarAsync_RespostaAmbigua_LancaDomainException(string resposta)
    {
        var (ia, jogo, _) = CriarCenario();
        ia.Llm.Resposta = resposta;

        var ex = await Assert.ThrowsAsync<DomainException>(
            () => ia.Copiloto.InterpretarAsync(jogo.Id, "faz algo"));

        Assert.Equal("Proposta de IA inválida: resposta ambígua.", ex.Message);
    }

    [Fact]
    public async Task InterpretarAsync_SnapshotCompleto_ContemEstadoDePessoasERotas()
    {
        var (ia, jogo, _, _) = await CriarCenarioComAlocacaoAsync(12);
        var extra = ia.Base.CriarSolo(Rota.Bingen);
        ia.Llm.Resposta = """{"resposta":"ok"}""";

        var resultado = await ia.Copiloto.InterpretarAsync(jogo.Id, "situação");

        Assert.NotNull(resultado);
        var prompt = Assert.Single(ia.Llm.Chamadas).Usuario;
        Assert.Contains("\"rotas\":[{\"rota\":\"Quitandinha\"", prompt);
        Assert.Contains("\"convocado\":true,\"pago\":true", prompt);
        Assert.Contains("\"rotulo\":\"P13\"", prompt);
        Assert.Contains("\"convocado\":false,\"pago\":false", prompt);
        Assert.Contains("\"responsavel\":null", prompt);
        Assert.DoesNotContain(extra.Id.ToString(), prompt);
    }

    [Fact]
    public async Task InterpretarAsync_ComHistorico_IncluiHistoricoPseudonimizado()
    {
        var (ia, jogo, grupo) = CriarCenario();
        var participante = grupo.Participantes.First();
        ia.Llm.Resposta = """{"resposta":"ok"}""";
        var historico = new List<HistoricoChatRequest>
        {
            new("usuario", $"coloca {participante.Nome} na van"),
            new("biriba", $"{participante.Nome} está em espera.")
        };

        await ia.Copiloto.InterpretarAsync(jogo.Id, "e agora?", historico);

        var prompt = Assert.Single(ia.Llm.Chamadas).Usuario;
        Assert.Contains("- Jones: coloca P1 na van", prompt);
        Assert.Contains("- Biriba: P1 está em espera.", prompt);
        Assert.DoesNotContain(participante.Nome, prompt);
    }

    [Fact]
    public async Task InterpretarAsync_Historico_LimitaUltimos6Itens()
    {
        var (ia, jogo, _) = CriarCenario();
        ia.Llm.Resposta = """{"resposta":"ok"}""";
        var historico = Enumerable.Range(1, 8)
            .Select(i => new HistoricoChatRequest("usuario", $"TOKEN{i}"))
            .ToList();

        await ia.Copiloto.InterpretarAsync(jogo.Id, "continua", historico);

        var prompt = Assert.Single(ia.Llm.Chamadas).Usuario;
        Assert.DoesNotContain("TOKEN1", prompt);
        Assert.DoesNotContain("TOKEN2", prompt);
        Assert.Contains("TOKEN3", prompt);
        Assert.Contains("TOKEN8", prompt);
    }

    [Fact]
    public async Task InterpretarAsync_Convocar_ResolveParticipantes()
    {
        var (ia, jogo, _) = CriarCenario();
        var extra = ia.Base.CriarSolo(Rota.Bingen);
        ia.Llm.Resposta = """{"resumo":"ok","acoes":[{"tipo":"convocar","pessoas":["P2"]}]}""";

        var resultado = await ia.Copiloto.InterpretarAsync(jogo.Id, "convoca o P2");

        Assert.NotNull(resultado);
        Assert.Equal("proposta", resultado!.Tipo);
        var acao = Assert.Single(resultado.Acoes);
        Assert.Equal("convocar", acao.Tipo);
        Assert.Equal(new[] { extra.Id }, acao.ParticipanteIds);
    }

    [Fact]
    public async Task InterpretarAsync_Desconvocar_ResolveParticipantes()
    {
        var (ia, jogo, grupo) = CriarCenarioSemPagamento();
        var pessoa = PessoaDoRotulo(grupo, 1);
        ia.Llm.Resposta = """{"resumo":"ok","acoes":[{"tipo":"desconvocar","pessoas":["P1"]}]}""";

        var resultado = await ia.Copiloto.InterpretarAsync(jogo.Id, "desconvoca o P1");

        Assert.NotNull(resultado);
        var acao = Assert.Single(resultado!.Acoes);
        Assert.Equal("desconvocar", acao.Tipo);
        Assert.Equal(new[] { pessoa.Id }, acao.ParticipanteIds);
    }

    [Theory]
    [InlineData("{\"resumo\":\"x\",\"acoes\":[{\"tipo\":\"desconvocar\",\"pessoas\":[\"P2\"]}]}")]
    [InlineData("{\"resumo\":\"x\",\"acoes\":[{\"tipo\":\"marcarPagamento\",\"pessoas\":[\"P2\"]}]}")]
    [InlineData("{\"resumo\":\"x\",\"acoes\":[{\"tipo\":\"desmarcarPagamento\",\"pessoas\":[\"P2\"]}]}")]
    public async Task InterpretarAsync_AcaoParaNaoConvocado_LancaDomainException(string resposta)
    {
        var (ia, jogo, _) = CriarCenario();
        ia.Base.CriarSolo(Rota.Bingen);
        ia.Llm.Resposta = resposta;

        var ex = await Assert.ThrowsAsync<DomainException>(
            () => ia.Copiloto.InterpretarAsync(jogo.Id, "faz"));

        Assert.Equal("Proposta de IA inválida: participante não convocado.", ex.Message);
    }

    [Fact]
    public async Task InterpretarAsync_DesconvocarQuemPagou_LancaDomainException()
    {
        var (ia, jogo, _) = CriarCenario();
        ia.Llm.Resposta = """{"resumo":"x","acoes":[{"tipo":"desconvocar","pessoas":["P1"]}]}""";

        var ex = await Assert.ThrowsAsync<DomainException>(
            () => ia.Copiloto.InterpretarAsync(jogo.Id, "desconvoca"));

        Assert.Equal("Proposta de IA inválida: participante já pagou.", ex.Message);
    }

    [Fact]
    public async Task InterpretarAsync_MarcarPagamento_ResolveParticipantes()
    {
        var (ia, jogo, grupo) = CriarCenarioSemPagamento();
        var pessoa = PessoaDoRotulo(grupo, 1);
        ia.Llm.Resposta = """{"resumo":"ok","acoes":[{"tipo":"marcarPagamento","pessoas":["P1"]}]}""";

        var resultado = await ia.Copiloto.InterpretarAsync(jogo.Id, "marca o pagamento do P1");

        Assert.NotNull(resultado);
        var acao = Assert.Single(resultado!.Acoes);
        Assert.Equal("marcarPagamento", acao.Tipo);
        Assert.Equal(new[] { pessoa.Id }, acao.ParticipanteIds);
    }

    [Fact]
    public async Task InterpretarAsync_DesmarcarPagamento_ResolveParticipantes()
    {
        var (ia, jogo, grupo) = CriarCenario();
        var pessoa = PessoaDoRotulo(grupo, 1);
        ia.Llm.Resposta = """{"resumo":"ok","acoes":[{"tipo":"desmarcarPagamento","pessoas":["P1"]}]}""";

        var resultado = await ia.Copiloto.InterpretarAsync(jogo.Id, "desmarca o pagamento do P1");

        Assert.NotNull(resultado);
        var acao = Assert.Single(resultado!.Acoes);
        Assert.Equal("desmarcarPagamento", acao.Tipo);
        Assert.Equal(new[] { pessoa.Id }, acao.ParticipanteIds);
    }

    [Fact]
    public async Task InterpretarAsync_DesmarcarPagamentoNaoMarcado_LancaDomainException()
    {
        var (ia, jogo, _) = CriarCenarioSemPagamento();
        ia.Llm.Resposta = """{"resumo":"x","acoes":[{"tipo":"desmarcarPagamento","pessoas":["P1"]}]}""";

        var ex = await Assert.ThrowsAsync<DomainException>(
            () => ia.Copiloto.InterpretarAsync(jogo.Id, "desmarca"));

        Assert.Equal("Proposta de IA inválida: pagamento não está marcado.", ex.Message);
    }

    [Fact]
    public async Task InterpretarAsync_RemoverVan_ResolveDestinoId()
    {
        var (ia, jogo, _, alocacao) = await CriarCenarioComAlocacaoAsync(12);
        var van = alocacao.Vans.Single();
        ia.Llm.Resposta = """{"resumo":"ok","acoes":[{"tipo":"removerVan","ref":"v1"}]}""";

        var resultado = await ia.Copiloto.InterpretarAsync(jogo.Id, "remove a van 1");

        Assert.NotNull(resultado);
        var acao = Assert.Single(resultado!.Acoes);
        Assert.Equal("removerVan", acao.Tipo);
        Assert.Equal(van.Id, acao.DestinoId);
    }

    [Fact]
    public async Task InterpretarAsync_RemoverSpin_ResolveDestinoId()
    {
        var (ia, jogo, _, alocacao) = await CriarCenarioComAlocacaoAsync(1);
        var spin = alocacao.Spin!;
        ia.Llm.Resposta = """{"resumo":"ok","acoes":[{"tipo":"removerSpin","ref":"s1"}]}""";

        var resultado = await ia.Copiloto.InterpretarAsync(jogo.Id, "remove a spin");

        Assert.NotNull(resultado);
        var acao = Assert.Single(resultado!.Acoes);
        Assert.Equal("removerSpin", acao.Tipo);
        Assert.Equal(spin.Id, acao.DestinoId);
    }

    [Fact]
    public async Task InterpretarAsync_RemoverVeiculoDesconhecido_LancaDomainException()
    {
        var (ia, jogo, _) = CriarCenario();
        ia.Llm.Resposta = """{"resumo":"x","acoes":[{"tipo":"removerVan","ref":"v1"}]}""";

        var ex = await Assert.ThrowsAsync<DomainException>(
            () => ia.Copiloto.InterpretarAsync(jogo.Id, "remove a van"));

        Assert.Equal("Proposta de IA inválida: veículo desconhecido.", ex.Message);
    }

    [Fact]
    public async Task InterpretarAsync_RemoverSpinComRefDeVan_LancaDomainException()
    {
        var (ia, jogo, _, _) = await CriarCenarioComAlocacaoAsync(12);
        ia.Llm.Resposta = """{"resumo":"x","acoes":[{"tipo":"removerSpin","ref":"v1"}]}""";

        var ex = await Assert.ThrowsAsync<DomainException>(
            () => ia.Copiloto.InterpretarAsync(jogo.Id, "remove a spin"));

        Assert.Equal("Proposta de IA inválida: veículo incompatível.", ex.Message);
    }

    [Fact]
    public async Task InterpretarAsync_RemoverVanComRefDeSpin_LancaDomainException()
    {
        var (ia, jogo, _, _) = await CriarCenarioComAlocacaoAsync(1);
        ia.Llm.Resposta = """{"resumo":"x","acoes":[{"tipo":"removerVan","ref":"s1"}]}""";

        var ex = await Assert.ThrowsAsync<DomainException>(
            () => ia.Copiloto.InterpretarAsync(jogo.Id, "remove a van"));

        Assert.Equal("Proposta de IA inválida: veículo incompatível.", ex.Message);
    }

    [Fact]
    public async Task InterpretarAsync_DefinirResponsavel_ResolveIdsEMotorista()
    {
        var (ia, jogo, grupo, alocacao) = await CriarCenarioComAlocacaoAsync(12);
        var van = alocacao.Vans.Single();
        var pessoa = PessoaDoRotulo(grupo, 1);
        ia.Llm.Resposta = """{"resumo":"ok","acoes":[{"tipo":"definirResponsavel","ref":"v1","pessoas":["P1"],"motorista":"  Seu Zé  "}]}""";

        var resultado = await ia.Copiloto.InterpretarAsync(jogo.Id, "P1 é o responsável da van 1, motorista Seu Zé");

        Assert.NotNull(resultado);
        var acao = Assert.Single(resultado!.Acoes);
        Assert.Equal("definirResponsavel", acao.Tipo);
        Assert.Equal(new[] { pessoa.Id }, acao.ParticipanteIds);
        Assert.Equal(van.Id, acao.DestinoId);
        Assert.Equal("Seu Zé", acao.Motorista);
    }

    [Fact]
    public async Task InterpretarAsync_DefinirResponsavel_PessoaForaDaVan_LancaDomainException()
    {
        var (ia, jogo, _, _) = await CriarCenarioComAlocacaoAsync(12);
        ia.Base.CriarSolo(Rota.Bingen);
        ia.Llm.Resposta = """{"resumo":"x","acoes":[{"tipo":"definirResponsavel","ref":"v1","pessoas":["P13"]}]}""";

        var ex = await Assert.ThrowsAsync<DomainException>(
            () => ia.Copiloto.InterpretarAsync(jogo.Id, "define responsável"));

        Assert.Equal("Proposta de IA inválida: responsável deve ser participante da van.", ex.Message);
    }

    [Fact]
    public async Task InterpretarAsync_DefinirResponsavel_MultiplasPessoas_LancaDomainException()
    {
        var (ia, jogo, _, _) = await CriarCenarioComAlocacaoAsync(12);
        ia.Llm.Resposta = """{"resumo":"x","acoes":[{"tipo":"definirResponsavel","ref":"v1","pessoas":["P1","P2"]}]}""";

        var ex = await Assert.ThrowsAsync<DomainException>(
            () => ia.Copiloto.InterpretarAsync(jogo.Id, "define responsáveis"));

        Assert.Equal("Proposta de IA inválida: apenas uma pessoa por responsável.", ex.Message);
    }

    [Fact]
    public async Task InterpretarAsync_DefinirResponsavel_MotoristaLongo_LancaDomainException()
    {
        var (ia, jogo, _, _) = await CriarCenarioComAlocacaoAsync(12);
        ia.Llm.Resposta = $$"""{"resumo":"x","acoes":[{"tipo":"definirResponsavel","ref":"v1","pessoas":["P1"],"motorista":"{{new string('a', 101)}}"}]}""";

        var ex = await Assert.ThrowsAsync<DomainException>(
            () => ia.Copiloto.InterpretarAsync(jogo.Id, "define responsável"));

        Assert.Equal("Proposta de IA inválida: motorista deve ter no máximo 100 caracteres.", ex.Message);
    }

    [Fact]
    public async Task InterpretarAsync_DefinirResponsavel_RefCriadaNaMesmaProposta_LancaDomainException()
    {
        var (ia, jogo, _) = CriarCenario();
        ia.Llm.Resposta = """{"resumo":"x","acoes":[{"tipo":"criarVan","rota":"Quitandinha","ref":"n1"},{"tipo":"definirResponsavel","ref":"n1","pessoas":["P1"]}]}""";

        var ex = await Assert.ThrowsAsync<DomainException>(
            () => ia.Copiloto.InterpretarAsync(jogo.Id, "cria van e define responsável"));

        Assert.Equal("Proposta de IA inválida: veículo desconhecido.", ex.Message);
    }

    // ---------- créditos (Spec 390) ----------

    [Fact]
    public async Task ConsultaCreditos_SemCreditos_RetornaTextoFixo()
    {
        var (ia, jogo, _) = CriarCenario();
        ia.Llm.Resposta = """{"consulta":"creditos"}""";

        var resultado = await ia.Copiloto.InterpretarAsync(jogo.Id, "quem tem crédito?");

        Assert.NotNull(resultado);
        Assert.Equal("resposta", resultado!.Tipo);
        Assert.Equal("Nenhum crédito disponível.", resultado.Texto);
        Assert.Empty(resultado.Acoes);
        Assert.Contains("creditos", Assert.Single(ia.Llm.Chamadas).Sistema);
    }

    [Fact]
    public async Task ConsultaCreditos_ComCredito_TextoDeterministico()
    {
        var (ia, jogo, grupo) = CriarCenario();
        var participante = grupo.Participantes.First();
        var criadoEm = new DateTime(2026, 12, 20, 15, 0, 0, DateTimeKind.Utc);
        ia.Base.Creditos.Itens.Add(new CreditoParticipante(participante.Id, jogo.Id, criadoEm));
        ia.Llm.Resposta = """{"consulta":"creditos"}""";

        var resultado = await ia.Copiloto.InterpretarAsync(jogo.Id, "quem tem crédito?");

        Assert.NotNull(resultado);
        Assert.Equal("resposta", resultado!.Tipo);
        Assert.Empty(resultado.Acoes);
        Assert.Equal(
            $"Créditos — 1 disponível:\n- {participante.Nome}: BR-26 x Vasco (20/12/2026)",
            resultado.Texto);
    }

    [Fact]
    public async Task InterpretarAsync_UsarCredito_Valido_RetornaProposta()
    {
        var (ia, jogo, grupo) = CriarCenarioSemPagamento();
        var participante = grupo.Participantes.First();
        ia.Base.Creditos.Itens.Add(new CreditoParticipante(
            participante.Id, Guid.NewGuid(), new DateTime(2026, 12, 1, 15, 0, 0, DateTimeKind.Utc)));
        ia.Llm.Resposta = """{"resumo":"Usar crédito de P1.","acoes":[{"tipo":"usarCredito","pessoas":["P1"]}]}""";

        var resultado = await ia.Copiloto.InterpretarAsync(jogo.Id, "usa o crédito do P1");

        Assert.NotNull(resultado);
        Assert.Equal("proposta", resultado!.Tipo);
        var acao = Assert.Single(resultado.Acoes);
        Assert.Equal("usarCredito", acao.Tipo);
        Assert.Equal(new[] { participante.Id }, acao.ParticipanteIds);
    }

    [Fact]
    public async Task InterpretarAsync_UsarCredito_SemCredito_LancaDomainException()
    {
        var (ia, jogo, _) = CriarCenarioSemPagamento();
        ia.Llm.Resposta = """{"resumo":"x","acoes":[{"tipo":"usarCredito","pessoas":["P1"]}]}""";

        var ex = await Assert.ThrowsAsync<DomainException>(
            () => ia.Copiloto.InterpretarAsync(jogo.Id, "usa o crédito do P1"));

        Assert.Equal("Proposta de IA inválida: participante sem crédito disponível.", ex.Message);
    }

    [Fact]
    public async Task InterpretarAsync_SnapshotPessoas_IncluiCreditos()
    {
        var (ia, jogo, grupo) = CriarCenario();
        var participante = grupo.Participantes.First();
        ia.Base.Creditos.Itens.Add(new CreditoParticipante(
            participante.Id, jogo.Id, new DateTime(2026, 12, 20, 15, 0, 0, DateTimeKind.Utc)));
        ia.Llm.Resposta = """{"resposta":"ok"}""";

        await ia.Copiloto.InterpretarAsync(jogo.Id, "oi");

        Assert.Contains("\"creditos\":1", Assert.Single(ia.Llm.Chamadas).Usuario);
    }
}
