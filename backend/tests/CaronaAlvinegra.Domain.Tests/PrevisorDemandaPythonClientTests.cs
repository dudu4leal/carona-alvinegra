using System.Net;
using System.Text;
using System.Text.Json;
using CaronaAlvinegra.Application.Options;
using CaronaAlvinegra.Domain.Enums;
using CaronaAlvinegra.Domain.Exceptions;
using CaronaAlvinegra.Domain.Services;
using CaronaAlvinegra.Infrastructure.Services;
using Microsoft.Extensions.Options;

namespace CaronaAlvinegra.Domain.Tests;

public class PrevisorDemandaPythonClientTests
{
    private const string MensagemFalha = "Não foi possível obter a previsão de demanda. Tente novamente.";

    private static readonly Guid AdversarioId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid CompeticaoId = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private static PrevisaoOptions CriarOpcoes() => new()
    {
        BaseUrl = "http://predictor:8000",
        TimeoutSeconds = 5
    };

    private static PrevisorDemandaPythonClient CriarCliente(
        StubHttpMessageHandler handler,
        PrevisaoOptions? opcoes = null) =>
        new(new HttpClient(handler), Options.Create(opcoes ?? CriarOpcoes()));

    private static List<ObservacaoDemanda> CriarObservacoes() => new()
    {
        new(
            new DateTime(2026, 1, 7, 0, 0, 0, DateTimeKind.Utc),
            new TimeOnly(17, 0),
            AdversarioId,
            CompeticaoId,
            Rota.Quitandinha,
            12)
    };

    private static DadosJogoAlvo CriarAlvo() => new(
        new DateTime(2026, 3, 4, 0, 0, 0, DateTimeKind.Utc),
        new TimeOnly(12, 0),
        AdversarioId,
        CompeticaoId);

    private static HttpResponseMessage RespostaJson(string conteudo, HttpStatusCode status = HttpStatusCode.OK) =>
        new(status)
        {
            Content = new StringContent(conteudo, Encoding.UTF8, "application/json")
        };

    private static HttpResponseMessage RespostaValida() => RespostaJson(
        """
        {
          "metodo": "regressao",
          "rotas": [
            { "rota": "Quitandinha", "previsto": 18, "faixaMin": 15, "faixaMax": 21 },
            { "rota": "Bingen", "previsto": 9, "faixaMin": 7, "faixaMax": 11 }
          ]
        }
        """);

    [Fact]
    public async Task PreverAsync_SemBaseUrl_LancaDomainException()
    {
        var handler = new StubHttpMessageHandler();
        var client = CriarCliente(handler, new PrevisaoOptions { BaseUrl = string.Empty });

        var ex = await Assert.ThrowsAsync<DomainException>(
            () => client.PreverAsync(CriarObservacoes(), CriarAlvo()));

        Assert.Equal("Serviço de previsão não configurado.", ex.Message);
        Assert.Null(handler.UltimaRequisicao);
    }

    [Theory]
    [InlineData("nao-e-url")]
    [InlineData("ftp://predictor:8000")]
    public async Task PreverAsync_BaseUrlInvalida_LancaDomainException(string baseUrl)
    {
        var handler = new StubHttpMessageHandler();
        var client = CriarCliente(handler, new PrevisaoOptions { BaseUrl = baseUrl, TimeoutSeconds = 5 });

        var ex = await Assert.ThrowsAsync<DomainException>(
            () => client.PreverAsync(CriarObservacoes(), CriarAlvo()));

        Assert.Equal("Serviço de previsão não configurado.", ex.Message);
        Assert.Null(handler.UltimaRequisicao);
    }

    [Fact]
    public async Task PreverAsync_EnviaContratoEParseiaResposta()
    {
        var handler = new StubHttpMessageHandler { Responder = _ => RespostaValida() };
        var client = CriarCliente(handler);

        var resultado = await client.PreverAsync(CriarObservacoes(), CriarAlvo());

        Assert.Equal("regressao", resultado.Metodo);
        Assert.Equal(2, resultado.Rotas.Count);
        Assert.Equal(new ResultadoPrevisaoRota(Rota.Quitandinha, 18, 15, 21), resultado.Rotas[0]);
        Assert.Equal(new ResultadoPrevisaoRota(Rota.Bingen, 9, 7, 11), resultado.Rotas[1]);

        var requisicao = handler.UltimaRequisicao;
        Assert.NotNull(requisicao);
        Assert.Equal(HttpMethod.Post, requisicao!.Method);
        Assert.Equal("http://predictor:8000/prever", requisicao.RequestUri!.ToString());

        using var doc = JsonDocument.Parse(handler.UltimoCorpo!);
        var root = doc.RootElement;

        var observacao = root.GetProperty("observacoes")[0];
        Assert.Equal("2026-01-07", observacao.GetProperty("data").GetString());
        Assert.Equal("17:00", observacao.GetProperty("horarioSaida").GetString());
        Assert.Equal(AdversarioId.ToString(), observacao.GetProperty("adversarioId").GetString());
        Assert.Equal(CompeticaoId.ToString(), observacao.GetProperty("competicaoId").GetString());
        Assert.Equal("Quitandinha", observacao.GetProperty("rota").GetString());
        Assert.Equal(12, observacao.GetProperty("embarcados").GetInt32());

        var alvo = root.GetProperty("alvo");
        Assert.Equal("2026-03-04", alvo.GetProperty("data").GetString());
        Assert.Equal("12:00", alvo.GetProperty("horarioSaida").GetString());
        Assert.Equal(AdversarioId.ToString(), alvo.GetProperty("adversarioId").GetString());
        Assert.Equal(CompeticaoId.ToString(), alvo.GetProperty("competicaoId").GetString());
    }

    [Fact]
    public async Task PreverAsync_FalhasELancaDomainException()
    {
        var cenarios = new (string Nome, Func<HttpResponseMessage> Responder)[]
        {
            ("não-2xx", () => new HttpResponseMessage(HttpStatusCode.InternalServerError)),
            ("erro de rede", () => throw new HttpRequestException("falha")),
            ("timeout", () => throw new TaskCanceledException("timeout")),
            ("json inválido", () => RespostaJson("{ isto não é json")),
            ("método desconhecido", () => RespostaJson(
                """
                {"metodo":"magia","rotas":[
                  {"rota":"Quitandinha","previsto":1,"faixaMin":1,"faixaMax":1},
                  {"rota":"Bingen","previsto":1,"faixaMin":1,"faixaMax":1}]}
                """)),
            ("rota faltando", () => RespostaJson(
                """
                {"metodo":"regressao","rotas":[
                  {"rota":"Quitandinha","previsto":1,"faixaMin":1,"faixaMax":1}]}
                """)),
            ("rota duplicada", () => RespostaJson(
                """
                {"metodo":"regressao","rotas":[
                  {"rota":"Quitandinha","previsto":1,"faixaMin":1,"faixaMax":1},
                  {"rota":"Quitandinha","previsto":1,"faixaMin":1,"faixaMax":1}]}
                """)),
            ("rota desconhecida", () => RespostaJson(
                """
                {"metodo":"regressao","rotas":[
                  {"rota":"Centro","previsto":1,"faixaMin":1,"faixaMax":1},
                  {"rota":"Bingen","previsto":1,"faixaMin":1,"faixaMax":1}]}
                """)),
            ("rota numérica", () => RespostaJson(
                """
                {"metodo":"regressao","rotas":[
                  {"rota":"0","previsto":1,"faixaMin":1,"faixaMax":1},
                  {"rota":"1","previsto":1,"faixaMin":1,"faixaMax":1}]}
                """)),
            ("rota nula", () => RespostaJson(
                """
                {"metodo":"regressao","rotas":[null,null]}
                """))
        };

        foreach (var cenario in cenarios)
        {
            var handler = new StubHttpMessageHandler { Responder = _ => cenario.Responder() };
            var client = CriarCliente(handler);

            var ex = await Assert.ThrowsAsync<DomainException>(
                () => client.PreverAsync(CriarObservacoes(), CriarAlvo()));

            Assert.True(ex.Message == MensagemFalha, $"Cenário '{cenario.Nome}' devolveu: {ex.Message}");
        }
    }
}
