using System.Net;
using System.Text;
using System.Text.Json;
using CaronaAlvinegra.Application.Options;
using CaronaAlvinegra.Domain.Exceptions;
using CaronaAlvinegra.Infrastructure.Services;
using Microsoft.Extensions.Options;

namespace CaronaAlvinegra.Domain.Tests;

public class LlmProviderTests
{
    private static LlmOptions CriarOpcoes() => new()
    {
        ApiKey = "chave-teste",
        BaseUrl = "https://exemplo.test/v1/",
        Model = "modelo-teste",
        MaxTokens = 321,
        TimeoutSeconds = 30
    };

    private static OpenAiCompativelLlmProvider CriarProvider(
        StubHttpMessageHandler handler,
        LlmOptions? opcoes = null) =>
        new(new HttpClient(handler), Options.Create(opcoes ?? CriarOpcoes()));

    private static HttpResponseMessage RespostaOk(string conteudo) => new(HttpStatusCode.OK)
    {
        Content = new StringContent(
            JsonSerializer.Serialize(new
            {
                choices = new[]
                {
                    new { message = new { role = "assistant", content = conteudo } }
                }
            }),
            Encoding.UTF8,
            "application/json")
    };

    [Fact]
    public async Task GerarAsync_SemConfiguracao_LancaDomainException()
    {
        var handler = new StubHttpMessageHandler();
        var provider = CriarProvider(handler, new LlmOptions { ApiKey = "", BaseUrl = "https://x", Model = "m" });

        var ex = await Assert.ThrowsAsync<DomainException>(() => provider.GerarAsync("sys", "user"));

        Assert.Equal("Serviço de IA não configurado.", ex.Message);
        Assert.Null(handler.UltimaRequisicao);
    }

    [Fact]
    public async Task GerarAsync_RequisicaoHttpCorreta()
    {
        var handler = new StubHttpMessageHandler { Responder = _ => RespostaOk("explicação") };
        var provider = CriarProvider(handler);

        var texto = await provider.GerarAsync("prompt-sistema", "prompt-usuario");

        Assert.Equal("explicação", texto);

        var requisicao = handler.UltimaRequisicao;
        Assert.NotNull(requisicao);
        Assert.Equal(HttpMethod.Post, requisicao!.Method);
        Assert.Equal("https://exemplo.test/v1/chat/completions", requisicao.RequestUri!.ToString());
        Assert.Equal("Bearer", requisicao.Headers.Authorization?.Scheme);
        Assert.Equal("chave-teste", requisicao.Headers.Authorization?.Parameter);

        using var doc = JsonDocument.Parse(handler.UltimoCorpo!);
        var root = doc.RootElement;
        Assert.Equal("modelo-teste", root.GetProperty("model").GetString());
        Assert.Equal(0.2, root.GetProperty("temperature").GetDouble());
        Assert.Equal(321, root.GetProperty("max_tokens").GetInt32());

        var messages = root.GetProperty("messages");
        Assert.Equal(2, messages.GetArrayLength());
        Assert.Equal("system", messages[0].GetProperty("role").GetString());
        Assert.Equal("prompt-sistema", messages[0].GetProperty("content").GetString());
        Assert.Equal("user", messages[1].GetProperty("role").GetString());
        Assert.Equal("prompt-usuario", messages[1].GetProperty("content").GetString());
    }

    [Fact]
    public async Task GerarAsync_HttpNao2xx_LancaDomainException()
    {
        var handler = new StubHttpMessageHandler
        {
            Responder = _ => new HttpResponseMessage(HttpStatusCode.InternalServerError)
        };
        var provider = CriarProvider(handler);

        var ex = await Assert.ThrowsAsync<DomainException>(() => provider.GerarAsync("sys", "user"));

        Assert.Equal("Não foi possível obter resposta da IA. Tente novamente.", ex.Message);
    }

    [Fact]
    public async Task GerarAsync_ContentVazio_LancaDomainException()
    {
        var handler = new StubHttpMessageHandler { Responder = _ => RespostaOk("   ") };
        var provider = CriarProvider(handler);

        var ex = await Assert.ThrowsAsync<DomainException>(() => provider.GerarAsync("sys", "user"));

        Assert.Equal("Não foi possível obter resposta da IA. Tente novamente.", ex.Message);
    }

    [Fact]
    public async Task GerarAsync_JsonInvalido_LancaDomainException()
    {
        var handler = new StubHttpMessageHandler
        {
            Responder = _ => new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("isto não é json", Encoding.UTF8, "application/json")
            }
        };
        var provider = CriarProvider(handler);

        var ex = await Assert.ThrowsAsync<DomainException>(() => provider.GerarAsync("sys", "user"));

        Assert.Equal("Não foi possível obter resposta da IA. Tente novamente.", ex.Message);
    }

    [Fact]
    public async Task GerarAsync_Timeout_LancaDomainException()
    {
        var handler = new StubHttpMessageHandler
        {
            Responder = _ => throw new TaskCanceledException("timeout")
        };
        var provider = CriarProvider(handler);

        var ex = await Assert.ThrowsAsync<DomainException>(() => provider.GerarAsync("sys", "user"));

        Assert.Equal("Não foi possível obter resposta da IA. Tente novamente.", ex.Message);
    }

    [Theory]
    [InlineData("nao-e-url")]
    [InlineData("ftp://exemplo.test")]
    public async Task GerarAsync_BaseUrlInvalida_LancaDomainException(string baseUrl)
    {
        var handler = new StubHttpMessageHandler();
        var provider = CriarProvider(handler, new LlmOptions { ApiKey = "chave", BaseUrl = baseUrl, Model = "m" });

        var ex = await Assert.ThrowsAsync<DomainException>(() => provider.GerarAsync("sys", "user"));

        Assert.Equal("Serviço de IA não configurado.", ex.Message);
        Assert.Null(handler.UltimaRequisicao);
    }

    [Fact]
    public async Task GerarAsync_ContentNulo_LancaDomainException()
    {
        var handler = new StubHttpMessageHandler
        {
            Responder = _ => new HttpResponseMessage(HttpStatusCode.OK)
        };
        var provider = CriarProvider(handler);

        var ex = await Assert.ThrowsAsync<DomainException>(() => provider.GerarAsync("sys", "user"));

        Assert.Equal("Não foi possível obter resposta da IA. Tente novamente.", ex.Message);
    }
}
