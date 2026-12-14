using System.Globalization;
using System.Text;
using System.Text.Json;
using CaronaAlvinegra.Application.Interfaces;
using CaronaAlvinegra.Application.Options;
using CaronaAlvinegra.Domain.Enums;
using CaronaAlvinegra.Domain.Exceptions;
using CaronaAlvinegra.Domain.Services;
using Microsoft.Extensions.Options;

namespace CaronaAlvinegra.Infrastructure.Services;

public sealed class PrevisorDemandaPythonClient : IPrevisorDemanda
{
    private const string MensagemNaoConfigurado = "Serviço de previsão não configurado.";
    private const string MensagemFalha = "Não foi possível obter a previsão de demanda. Tente novamente.";

    private static readonly string[] MetodosValidos = { "regressao", "media-movel", "sem-historico" };

    private static readonly JsonSerializerOptions JsonOpcoes = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly HttpClient _http;
    private readonly IOptions<PrevisaoOptions> _options;

    public PrevisorDemandaPythonClient(HttpClient http, IOptions<PrevisaoOptions> options)
    {
        _http = http;
        _options = options;
        _http.Timeout = TimeSpan.FromSeconds(_options.Value.TimeoutSeconds > 0 ? _options.Value.TimeoutSeconds : 10);
    }

    public async Task<ResultadoPrevisao> PreverAsync(
        IReadOnlyList<ObservacaoDemanda> observacoes,
        DadosJogoAlvo alvo,
        CancellationToken cancellationToken = default)
    {
        var baseUrl = _options.Value.BaseUrl;

        if (string.IsNullOrWhiteSpace(baseUrl) ||
            !Uri.TryCreate($"{baseUrl.TrimEnd('/')}/prever", UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            throw new DomainException(MensagemNaoConfigurado);
        }

        var corpo = JsonSerializer.Serialize(new
        {
            observacoes = observacoes.Select(o => new
            {
                data = o.Data.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                horarioSaida = o.HorarioSaida.ToString("HH:mm", CultureInfo.InvariantCulture),
                adversarioId = o.AdversarioId,
                competicaoId = o.CompeticaoId,
                rota = o.Rota.ToString(),
                embarcados = o.Embarcados
            }),
            alvo = new
            {
                data = alvo.Data.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                horarioSaida = alvo.HorarioSaida.ToString("HH:mm", CultureInfo.InvariantCulture),
                adversarioId = alvo.AdversarioId,
                competicaoId = alvo.CompeticaoId
            }
        });

        using var request = new HttpRequestMessage(HttpMethod.Post, uri)
        {
            Content = new StringContent(corpo, Encoding.UTF8, "application/json")
        };

        try
        {
            using var response = await _http.SendAsync(request, cancellationToken);

            if (!response.IsSuccessStatusCode)
                throw new DomainException(MensagemFalha);

            var conteudo = await response.Content.ReadAsStringAsync(cancellationToken);
            var bruta = JsonSerializer.Deserialize<RespostaPrevisao>(conteudo, JsonOpcoes);

            if (bruta is null ||
                bruta.Metodo is null ||
                !MetodosValidos.Contains(bruta.Metodo) ||
                bruta.Rotas is null ||
                bruta.Rotas.Count != 2 ||
                bruta.Rotas.Any(r => r is null))
            {
                throw new DomainException(MensagemFalha);
            }

            var rotas = bruta.Rotas
                .Select(r => new ResultadoPrevisaoRota(
                    ConverterRota(r.Rota),
                    r.Previsto,
                    r.FaixaMin,
                    r.FaixaMax))
                .ToList();

            if (rotas.Select(r => r.Rota).Distinct().Count() != 2)
                throw new DomainException(MensagemFalha);

            return new ResultadoPrevisao(bruta.Metodo, rotas);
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

    private static Rota ConverterRota(string? valor)
    {
        var texto = valor?.Trim();

        if (string.IsNullOrEmpty(texto) ||
            !Enum.TryParse<Rota>(texto, ignoreCase: true, out var rota) ||
            !Enum.IsDefined(typeof(Rota), rota) ||
            !string.Equals(Enum.GetName(typeof(Rota), rota), texto, StringComparison.OrdinalIgnoreCase))
        {
            throw new DomainException(MensagemFalha);
        }

        return rota;
    }

    private sealed record RespostaPrevisao(string? Metodo, List<RotaPrevisao>? Rotas);

    private sealed record RotaPrevisao(string? Rota, int? Previsto, int? FaixaMin, int? FaixaMax);
}
