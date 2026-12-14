using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using CaronaAlvinegra.Application.Interfaces;
using CaronaAlvinegra.Application.Options;
using CaronaAlvinegra.Domain.Exceptions;
using Microsoft.Extensions.Options;

namespace CaronaAlvinegra.Infrastructure.Services;

public sealed class OpenAiCompativelLlmProvider : ILlmProvider
{
    private const string MensagemNaoConfigurado = "Serviço de IA não configurado.";
    private const string MensagemFalha = "Não foi possível obter resposta da IA. Tente novamente.";

    private static readonly JsonSerializerOptions JsonOpcoes = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly HttpClient _http;
    private readonly IOptions<LlmOptions> _options;

    public OpenAiCompativelLlmProvider(HttpClient http, IOptions<LlmOptions> options)
    {
        _http = http;
        _options = options;
        _http.Timeout = TimeSpan.FromSeconds(_options.Value.TimeoutSeconds > 0 ? _options.Value.TimeoutSeconds : 30);
    }

    public async Task<string> GerarAsync(
        string promptSistema,
        string promptUsuario,
        CancellationToken cancellationToken = default)
    {
        var o = _options.Value;

        if (string.IsNullOrWhiteSpace(o.ApiKey) ||
            string.IsNullOrWhiteSpace(o.BaseUrl) ||
            string.IsNullOrWhiteSpace(o.Model))
        {
            throw new DomainException(MensagemNaoConfigurado);
        }

        var url = $"{o.BaseUrl.TrimEnd('/')}/chat/completions";

        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            throw new DomainException(MensagemNaoConfigurado);
        }

        var corpo = JsonSerializer.Serialize(new
        {
            model = o.Model,
            messages = new[]
            {
                new { role = "system", content = promptSistema },
                new { role = "user", content = promptUsuario }
            },
            temperature = 0.2,
            max_tokens = o.MaxTokens
        });

        using var request = new HttpRequestMessage(HttpMethod.Post, uri)
        {
            Content = new StringContent(corpo, Encoding.UTF8, "application/json")
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", o.ApiKey);

        try
        {
            using var response = await _http.SendAsync(request, cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                throw new DomainException(MensagemFalha);
            }

            var conteudoResposta = response.Content;
            var conteudo = conteudoResposta is null
                ? string.Empty
                : await conteudoResposta.ReadAsStringAsync(cancellationToken);
            var resposta = JsonSerializer.Deserialize<ChatCompletionResponse>(conteudo, JsonOpcoes);
            var texto = resposta?.Choices?.FirstOrDefault()?.Message?.Content;

            if (string.IsNullOrWhiteSpace(texto))
            {
                throw new DomainException(MensagemFalha);
            }

            return texto;
        }
        catch (HttpRequestException)
        {
            throw new DomainException(MensagemFalha);
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new DomainException(MensagemFalha);
        }
        catch (JsonException)
        {
            throw new DomainException(MensagemFalha);
        }
    }

    private sealed record ChatCompletionResponse(List<ChatChoice>? Choices);

    private sealed record ChatChoice(ChatMessage? Message);

    private sealed record ChatMessage(string? Content);
}
