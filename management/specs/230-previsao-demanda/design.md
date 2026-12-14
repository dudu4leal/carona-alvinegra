# Spec 230: Previsão de demanda — passageiros e vans por rota — Design

## Design Approach

Tudo em **C#, sem dependências novas e sem artefato de modelo**: a matemática fica num serviço de domínio puro (`PrevisorDemanda` em `Domain/Services`, como o `Alocador`), a derivação de veículos em `SugestorVeiculos` (também Domain), o I/O num serviço de aplicação (`PrevisaoDemandaService`) e a exposição num controller `[Authorize]` + na consulta `previsao_demanda` do Biriba.

O modelo é uma **regressão linear (OLS) ajustada em memória a cada consulta**, sobre as observações (jogo × rota) extraídas de `CheckinsEmbarque` (Spec 211) e dos jogos (com `Competicao`/`Adversario` da Spec 220). Como o histórico é pequeno (dezenas de linhas) e o cálculo é O(n·p²) com p = 6, não há cache, treino assíncrono nem modelo versionado: o resultado é sempre reproduzível a partir do banco.

```
Domain        PrevisorDemanda (OLS + média móvel + sem histórico) · SugestorVeiculos (12/15/6)
Application   PrevisaoDemandaService (dataset + PreverAsync + FormatarTexto) · PrevisaoDemandaDtos
API           PrevisaoDemandaController (api/jogos/{jogoId}/previsao-demanda)
Biriba        CopilotoService: consulta "previsao_demanda" → PrevisaoDemandaService
Dados         ICheckinEmbarqueRepository.GetAllAsync() (novo) · IJogoRepository · IParticipanteRepository
Frontend      nenhuma mudança (o chat Biriba já renderiza o tipo "resposta")
```

## Architecture Decisions

- **ADR-001 (DDD tático):** matemática pura no Domain (`PrevisorDemanda`, `SugestorVeiculos`), sem `DateTime.Now`/`Random`/I/O; `PrevisaoDemandaService` só carrega dados e monta o response.
- **ADR-006 (LLM só narra):** o número **nunca** sai do LLM. O `CopilotoService` só reconhece a intenção `{"consulta":"previsao_demanda"}` e devolve o texto montado por `FormatarTexto`; o modelo escolhe entre `resposta`, `consulta` ou `proposta` como já faz hoje.
- **OLS em memória em vez de artefato `modelo.json` (KISS):** elimina versionamento, obsolescência e um segundo processo de treino; o mesmo banco gera sempre o mesmo modelo. Python/ONNX ficam fora de escopo (exploração opcional).
- **`PrevisorDemanda` não altera o `Alocador`:** a constante `OcupacaoMinimaVan = 12` é declarada em `SugestorVeiculos` (o `Alocador` mantém a sua) — a spec não toca o motor de alocação (V12).
- **Sem dados do jogo-alvo no treino:** as observações usadas são as de jogos com `Data` estritamente anterior à do jogo-alvo.
- **Fallback em cascata:** `regressao` (≥ 20 observações e matriz não singular) → `media-movel` → `sem-historico`.
- **Classificação de rota pelo participante:** `Embarcados` usa `Participante.Rota` (rota de origem da pessoa), estável mesmo se a alocação mudar.

## Component: `PrevisorDemanda` (Domain)

**File:** `backend/src/CaronaAlvinegra.Domain/Services/PrevisorDemanda.cs` (novo)

```csharp
using CaronaAlvinegra.Domain.Enums;

namespace CaronaAlvinegra.Domain.Services;

public record ObservacaoDemanda(
    DateTime Data,
    TimeOnly HorarioSaida,
    Guid AdversarioId,
    Guid CompeticaoId,
    Rota Rota,
    int Embarcados);

public record DadosJogoAlvo(
    DateTime Data,
    TimeOnly HorarioSaida,
    Guid AdversarioId,
    Guid CompeticaoId,
    Rota Rota);

public record ResultadoPrevisao(
    string Metodo,
    int? Previsto,
    int? FaixaMin,
    int? FaixaMax);

public class PrevisorDemanda
{
    public const int MinimoObservacoes = 20;
    public const int JanelaMediaMovel = 4;
    public const double Suavizacao = 5.0;

    private const int Colunas = 6;
    private const double ToleranciaPivo = 1e-9;

    public ResultadoPrevisao Prever(IReadOnlyList<ObservacaoDemanda> observacoes, DadosJogoAlvo alvo)
    {
        var ordenadas = observacoes
            .OrderBy(o => o.Data)
            .ThenBy(o => o.Rota)
            .ToList();

        if (ordenadas.Count == 0)
            return new ResultadoPrevisao("sem-historico", null, null, null);

        if (ordenadas.Count >= MinimoObservacoes)
        {
            var porRegressao = TentarRegressao(ordenadas, alvo);

            if (porRegressao is not null)
                return porRegressao;
        }

        return MediaMovel(ordenadas, alvo.Rota);
    }

    private static ResultadoPrevisao? TentarRegressao(
        IReadOnlyList<ObservacaoDemanda> observacoes,
        DadosJogoAlvo alvo)
    {
        var n = observacoes.Count;
        var x = new double[n][];
        var y = new double[n];

        for (var i = 0; i < n; i++)
        {
            var o = observacoes[i];
            x[i] = Features(observacoes, o.Data, o.HorarioSaida, o.AdversarioId, o.CompeticaoId, o.Rota);
            y[i] = o.Embarcados;
        }

        var beta = ResolverOls(x, y);

        if (beta is null)
            return null;

        var alvoFeatures = Features(
            observacoes, alvo.Data, alvo.HorarioSaida, alvo.AdversarioId, alvo.CompeticaoId, alvo.Rota);

        var previsto = Math.Max(0, (int)Math.Round(Produto(beta, alvoFeatures), MidpointRounding.AwayFromZero));

        var mae = 0.0;

        for (var i = 0; i < n; i++)
            mae += Math.Abs(y[i] - Produto(beta, x[i]));

        mae /= n;

        var erro = Math.Max(1, (int)Math.Round(mae, MidpointRounding.AwayFromZero));

        return new ResultadoPrevisao("regressao", previsto, Math.Max(0, previsto - erro), previsto + erro);
    }

    private static ResultadoPrevisao MediaMovel(IReadOnlyList<ObservacaoDemanda> observacoes, Rota rota)
    {
        var daRota = observacoes
            .Where(o => o.Rota == rota)
            .OrderByDescending(o => o.Data)
            .Take(JanelaMediaMovel)
            .ToList();

        if (daRota.Count == 0)
            return new ResultadoPrevisao("media-movel", null, null, null);

        var media = daRota.Average(o => o.Embarcados);
        var previsto = Math.Max(0, (int)Math.Round(media, MidpointRounding.AwayFromZero));
        var desvio = daRota.Average(o => Math.Abs(o.Embarcados - media));
        var erro = Math.Max(1, (int)Math.Round(desvio, MidpointRounding.AwayFromZero));

        return new ResultadoPrevisao("media-movel", previsto, Math.Max(0, previsto - erro), previsto + erro);
    }

    private static double[] Features(
        IReadOnlyList<ObservacaoDemanda> todas,
        DateTime data,
        TimeOnly horarioSaida,
        Guid adversarioId,
        Guid competicaoId,
        Rota rota)
    {
        var anteriores = todas.Where(o => o.Data < data).ToList();

        return new[]
        {
            1.0,
            EhFimDeSemana(data) ? 1.0 : 0.0,
            horarioSaida.Hour + (horarioSaida.Minute / 60.0),
            Atratividade(anteriores, o => o.AdversarioId == adversarioId),
            Atratividade(anteriores, o => o.CompeticaoId == competicaoId),
            rota == Rota.Bingen ? 1.0 : 0.0
        };
    }

    private static double Atratividade(
        IReadOnlyList<ObservacaoDemanda> anteriores,
        Func<ObservacaoDemanda, bool> mesmoGrupo)
    {
        if (anteriores.Count == 0)
            return 0;

        var mediaGeral = anteriores.Average(o => o.Embarcados);
        var doGrupo = anteriores.Where(mesmoGrupo).ToList();
        var quantidade = doGrupo.Count;
        var mediaGrupo = quantidade == 0 ? 0 : doGrupo.Average(o => o.Embarcados);

        return (quantidade * mediaGrupo + Suavizacao * mediaGeral) / (quantidade + Suavizacao);
    }

    private static bool EhFimDeSemana(DateTime data) =>
        data.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;

    private static double[]? ResolverOls(double[][] x, double[] y)
    {
        var a = new double[Colunas, Colunas + 1];

        for (var i = 0; i < Colunas; i++)
        {
            for (var j = 0; j < Colunas; j++)
            {
                var soma = 0.0;

                for (var k = 0; k < x.Length; k++)
                    soma += x[k][i] * x[k][j];

                a[i, j] = soma;
            }

            var somaY = 0.0;

            for (var k = 0; k < x.Length; k++)
                somaY += x[k][i] * y[k];

            a[i, Colunas] = somaY;
        }

        for (var coluna = 0; coluna < Colunas; coluna++)
        {
            var pivo = coluna;

            for (var linha = coluna + 1; linha < Colunas; linha++)
            {
                if (Math.Abs(a[linha, coluna]) > Math.Abs(a[pivo, coluna]))
                    pivo = linha;
            }

            if (Math.Abs(a[pivo, coluna]) < ToleranciaPivo)
                return null;

            if (pivo != coluna)
            {
                for (var j = 0; j <= Colunas; j++)
                    (a[coluna, j], a[pivo, j]) = (a[pivo, j], a[coluna, j]);
            }

            for (var linha = coluna + 1; linha < Colunas; linha++)
            {
                var fator = a[linha, coluna] / a[coluna, coluna];

                for (var j = coluna; j <= Colunas; j++)
                    a[linha, j] -= fator * a[coluna, j];
            }
        }

        var beta = new double[Colunas];

        for (var i = Colunas - 1; i >= 0; i--)
        {
            var soma = a[i, Colunas];

            for (var j = i + 1; j < Colunas; j++)
                soma -= a[i, j] * beta[j];

            beta[i] = soma / a[i, i];
        }

        return beta;
    }

    private static double Produto(double[] beta, double[] features)
    {
        var soma = 0.0;

        for (var i = 0; i < beta.Length; i++)
            soma += beta[i] * features[i];

        return soma;
    }
}
```

## Component: `SugestorVeiculos` (Domain)

**File:** `backend/src/CaronaAlvinegra.Domain/Services/SugestorVeiculos.cs` (novo)

```csharp
using CaronaAlvinegra.Domain.Entities;

namespace CaronaAlvinegra.Domain.Services;

public record SugestaoVeiculos(int Vans, int Spins, int Escalar);

public static class SugestorVeiculos
{
    public const int OcupacaoMinimaVan = 12;

    public static SugestaoVeiculos Calcular(int passageiros)
    {
        if (passageiros <= 0)
            return new SugestaoVeiculos(0, 0, 0);

        var vans = (int)Math.Ceiling(passageiros / (double)Van.Capacidade);

        if (OcupacaoMinimaVan * vans <= passageiros)
            return new SugestaoVeiculos(vans, 0, 0);

        vans -= 1;
        var sobra = passageiros - Van.Capacidade * vans;

        return sobra <= Spin.Capacidade
            ? new SugestaoVeiculos(vans, 1, 0)
            : new SugestaoVeiculos(vans, 0, sobra);
    }
}
```

## Component: `ICheckinEmbarqueRepository.GetAllAsync` (alteração da Spec 211)

**Interface:** acrescentar em `backend/src/CaronaAlvinegra.Application/Interfaces/ICheckinEmbarqueRepository.cs`:

```csharp
Task<List<CheckinEmbarque>> GetAllAsync();
```

**Implementação (`backend/src/CaronaAlvinegra.Infrastructure/Repositories/CheckinEmbarqueRepository.cs`):**

```csharp
public Task<List<CheckinEmbarque>> GetAllAsync() =>
    _context.CheckinsEmbarque.ToListAsync();
```

## Component: DTOs

**File:** `backend/src/CaronaAlvinegra.Application/Dtos/PrevisaoDemandaDtos.cs` (novo)

```csharp
using CaronaAlvinegra.Domain.Enums;

namespace CaronaAlvinegra.Application.Dtos;

public record PrevisaoRotaResponse(
    Rota Rota,
    int? Previsto,
    int? FaixaMin,
    int? FaixaMax,
    int Vans,
    int Spins,
    int Escalar,
    string Mensagem);

public record PrevisaoDemandaResponse(
    Guid JogoId,
    string Metodo,
    int Observacoes,
    List<PrevisaoRotaResponse> Rotas);
```

## Component: `PrevisaoDemandaService` (Application)

**File:** `backend/src/CaronaAlvinegra.Application/Services/PrevisaoDemandaService.cs` (novo)

```csharp
using CaronaAlvinegra.Application.Dtos;
using CaronaAlvinegra.Application.Interfaces;
using CaronaAlvinegra.Domain.Enums;
using CaronaAlvinegra.Domain.Services;

namespace CaronaAlvinegra.Application.Services;

public class PrevisaoDemandaService
{
    private static readonly Rota[] RotasOrdenadas = { Rota.Quitandinha, Rota.Bingen };

    private readonly IJogoRepository _jogos;
    private readonly ICheckinEmbarqueRepository _checkins;
    private readonly IParticipanteRepository _participantes;
    private readonly PrevisorDemanda _previsor;

    public PrevisaoDemandaService(
        IJogoRepository jogos,
        ICheckinEmbarqueRepository checkins,
        IParticipanteRepository participantes,
        PrevisorDemanda previsor)
    {
        _jogos = jogos;
        _checkins = checkins;
        _participantes = participantes;
        _previsor = previsor;
    }

    public async Task<PrevisaoDemandaResponse?> PreverAsync(Guid jogoId)
    {
        var alvo = await _jogos.GetByIdAsync(jogoId);

        if (alvo is null)
            return null;

        var checkins = await _checkins.GetAllAsync();
        var jogos = (await _jogos.GetAllAsync()).ToDictionary(j => j.Id);
        var participantes = (await _participantes.GetAllAsync()).ToDictionary(p => p.Id);

        var jogosObservados = checkins
            .Where(c => jogos.ContainsKey(c.JogoId) && participantes.ContainsKey(c.ParticipanteId))
            .Select(c => c.JogoId)
            .Distinct()
            .ToList();

        var todas = new List<ObservacaoDemanda>();

        foreach (var observadoId in jogosObservados)
        {
            var jogo = jogos[observadoId];

            foreach (var rota in RotasOrdenadas)
            {
                var embarcados = checkins.Count(c =>
                    c.JogoId == observadoId
                    && c.Embarcou
                    && participantes[c.ParticipanteId].Rota == rota);

                todas.Add(new ObservacaoDemanda(
                    jogo.Data,
                    jogo.HorarioSaida,
                    jogo.AdversarioId,
                    jogo.CompeticaoId,
                    rota,
                    embarcados));
            }
        }

        var treino = todas
            .Where(o => o.Data < alvo.Data)
            .OrderBy(o => o.Data)
            .ThenBy(o => o.Rota)
            .ToList();

        var resultados = RotasOrdenadas
            .Select(rota => _previsor.Prever(treino, new DadosJogoAlvo(
                alvo.Data, alvo.HorarioSaida, alvo.AdversarioId, alvo.CompeticaoId, rota)))
            .ToList();

        var rotas = new List<PrevisaoRotaResponse>();

        for (var i = 0; i < RotasOrdenadas.Length; i++)
        {
            var resultado = resultados[i];
            var sugestao = resultado.Previsto is null
                ? new SugestaoVeiculos(0, 0, 0)
                : SugestorVeiculos.Calcular(resultado.Previsto.Value);

            rotas.Add(new PrevisaoRotaResponse(
                RotasOrdenadas[i],
                resultado.Previsto,
                resultado.FaixaMin,
                resultado.FaixaMax,
                sugestao.Vans,
                sugestao.Spins,
                sugestao.Escalar,
                MontarMensagem(resultado, sugestao)));
        }

        return new PrevisaoDemandaResponse(alvo.Id, resultados[0].Metodo, treino.Count, rotas);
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

    private static string MontarMensagem(ResultadoPrevisao resultado, SugestaoVeiculos sugestao)
    {
        if (resultado.Previsto is null)
            return "Sem histórico de embarques para esta rota.";

        var previsto = resultado.Previsto.Value;
        var faixa = $"{resultado.FaixaMin}–{resultado.FaixaMax}";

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
}
```

## Component: `PrevisaoDemandaController` (API)

**File:** `backend/src/CaronaAlvinegra.Api/Controllers/PrevisaoDemandaController.cs` (novo)

```csharp
using CaronaAlvinegra.Application.Dtos;
using CaronaAlvinegra.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CaronaAlvinegra.Api.Controllers;

[ApiController]
[Route("api/jogos/{jogoId}/previsao-demanda")]
[Authorize]
public class PrevisaoDemandaController : ControllerBase
{
    private readonly PrevisaoDemandaService _service;

    public PrevisaoDemandaController(PrevisaoDemandaService service)
    {
        _service = service;
    }

    [HttpGet]
    public async Task<ActionResult<PrevisaoDemandaResponse>> Obter(Guid jogoId)
    {
        var previsao = await _service.PreverAsync(jogoId);
        return previsao is null ? NotFound() : Ok(previsao);
    }
}
```

**`Program.cs`:**

```csharp
builder.Services.AddScoped<PrevisorDemanda>();
builder.Services.AddScoped<PrevisaoDemandaService>();
```

(`SugestorVeiculos` é classe estática — não é registrada no DI.)

## Component: `CopilotoService` — consulta `previsao_demanda`

**File:** `backend/src/CaronaAlvinegra.Application/Services/CopilotoService.cs`

1. Construtor ganha, como **último** parâmetro, `PrevisaoDemandaService previsaoDemanda` (campo `_previsaoDemanda`).
2. `PromptSistema`: substituir o bloco "Escolha UMA das respostas" por (a opção de previsão entra como **3** e a de ação passa a **4**):

```
        Escolha UMA das respostas:
        1. Se o comando atual for uma PERGUNTA ou pedido de informação, responda:
        {"resposta":"<resposta curta em pt-BR>"}
        2. Se o comando pedir a lista oficial do jogo, responda:
        {"consulta":"lista_oficial"}
        3. Se o comando pedir previsão de demanda (quantas pessoas vão no jogo ou quantas vans abrir), responda:
        {"consulta":"previsao_demanda"}
        4. Se o comando pedir uma AÇÃO, proponha (não execute):
        {"resumo":"<frase curta em pt-BR>","acoes":[ ... ]}
```

   E acrescentar uma linha em "Regras obrigatórias":

```
        - Para previsão de demanda, responda somente {"consulta":"previsao_demanda"}; nunca calcule nem estime números.
```

3. Substituir o bloco `if (temConsulta) { ... }` por:

```csharp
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
                var previsao = await _previsaoDemanda.PreverAsync(jogoId);

                if (previsao is null)
                    return null;

                var texto = PrevisaoDemandaService.FormatarTexto(
                    previsao,
                    jogo.Competicao.Codigo,
                    jogo.Adversario.Nome);

                return new CopilotoRespostaResponse("resposta", string.Empty, texto, new List<CopilotoAcao>());
            }

            throw new DomainException("Proposta de IA inválida: consulta desconhecida.");
        }
```

`_jogos` já existe no `CopilotoService` (Spec 170/180) e **não** é usado neste ramo: `jogo` é o local já carregado no início de `InterpretarAsync` (`var jogo = await _jogos.GetByIdAsync(jogoId); … if (jogo is null) return null;`) — **não redeclarar** `var jogo` dentro do `if` (C# rejeita sombreamento de local, CS0136). A única dependência nova é `_previsaoDemanda`.

## Data Flow

**Consulta via Biriba:**
1. Frontend `ChatBiriba` → `POST /api/jogos/{id}/copiloto/interpretar { comando }`.
2. `CopilotoService` monta o snapshot (jogo, rotas, veículos, pessoas pseudonimizadas) e chama o LLM.
3. LLM responde `{"consulta":"previsao_demanda"}`.
4. `CopilotoService` → `PrevisaoDemandaService.PreverAsync(jogoId)`:
   - `GetByIdAsync(jogoId)` (com `Competicao`/`Adversario` — Spec 220) → `null` ⇒ 404 / resposta nula;
   - `GetAllAsync` de check-ins (Spec 211), jogos e participantes;
   - monta as observações (jogo × rota) dos jogos com check-in;
   - filtra `Data < alvo.Data`, ordena por `Data`/`Rota`;
   - `PrevisorDemanda.Prever` para `Quitandinha` e `Bingen`;
   - `SugestorVeiculos.Calcular(previsto)` → `vans/spins/escalar`;
   - monta `Mensagem` e `PrevisaoDemandaResponse`.
5. `CopilotoService` devolve `CopilotoRespostaResponse("resposta", "", FormatarTexto(...), [])`.
6. `ChatBiriba` renderiza o texto como mensagem do Biriba (sem `Aplicar`/`Descartar`).

**Endpoint direto:** `GET /api/jogos/{jogoId}/previsao-demanda` → mesmo `PreverAsync` → `200` com o JSON ou `404`.

## Data Structures

**`ObservacaoDemanda`** (Domain, em memória): `Data` (`DateTime`), `HorarioSaida` (`TimeOnly`), `AdversarioId` (`Guid`), `CompeticaoId` (`Guid`), `Rota`, `Embarcados` (`int`).

**`DadosJogoAlvo`** (Domain, em memória): `Data`, `HorarioSaida`, `AdversarioId`, `CompeticaoId`, `Rota`.

**`ResultadoPrevisao`**: `Metodo` (`"regressao"` | `"media-movel"` | `"sem-historico"`), `Previsto`, `FaixaMin`, `FaixaMax` (`int?`).

**`PrevisaoDemandaResponse` (JSON camelCase):**

```json
{
  "jogoId": "guid",
  "metodo": "media-movel",
  "observacoes": 4,
  "rotas": [
    {
      "rota": "Quitandinha",
      "previsto": 20,
      "faixaMin": 18,
      "faixaMax": 22,
      "vans": 1,
      "spins": 1,
      "escalar": 0,
      "mensagem": "20 embarcados (18–22): abrir 1 van + 1 spin."
    },
    {
      "rota": "Bingen",
      "previsto": null,
      "faixaMin": null,
      "faixaMax": null,
      "vans": 0,
      "spins": 0,
      "escalar": 0,
      "mensagem": "Sem histórico de embarques para esta rota."
    }
  ]
}
```

**Texto do Biriba (`FormatarTexto`):**

```
Previsão de demanda — BR-26 x Vasco
Método: média móvel (4 observações)
Quitandinha: 20 embarcados (18–22): abrir 1 van + 1 spin.
Bingen: Sem histórico de embarques para esta rota.
```

## File / Module Layout

**Novos (backend):**
- `backend/src/CaronaAlvinegra.Domain/Services/PrevisorDemanda.cs`
- `backend/src/CaronaAlvinegra.Domain/Services/SugestorVeiculos.cs`
- `backend/src/CaronaAlvinegra.Application/Dtos/PrevisaoDemandaDtos.cs`
- `backend/src/CaronaAlvinegra.Application/Services/PrevisaoDemandaService.cs`
- `backend/src/CaronaAlvinegra.Api/Controllers/PrevisaoDemandaController.cs`
- `backend/tests/CaronaAlvinegra.Domain.Tests/PrevisorDemandaTests.cs`
- `backend/tests/CaronaAlvinegra.Domain.Tests/PrevisaoDemandaServiceTests.cs`

**Modificados (backend):** `ICheckinEmbarqueRepository.cs`, `CheckinEmbarqueRepository.cs`, `CopilotoService.cs`, `Program.cs`, `TestFakes.cs` (`FakeCheckinEmbarqueRepository.GetAllAsync`, `CenarioIa` com `PrevisaoDemandaService`), `CopilotoTests.cs`.

**Frontend:** nenhum arquivo (o chat Biriba já renderiza `tipo: "resposta"`).

**Não modificados:** `Alocador.cs`, `UnidadeAlocacao.cs`, `client.ts`, `types/index.ts`, `ChatBiriba.tsx`, `package.json`, `.csproj`.

## Testing Strategy

**Fakes (`TestFakes.cs`):**
- `FakeCheckinEmbarqueRepository` ganha `public Task<List<CheckinEmbarque>> GetAllAsync() => Task.FromResult(Checkins.ToList());`.
- `CenarioIa` ganha `public FakeCheckinEmbarqueRepository Checkins { get; } = new();`, `public PrevisorDemanda Previsor { get; } = new();`, `public PrevisaoDemandaService Previsao { get; }` (construído com `Base.Jogos`, `Checkins`, `Base.Participantes`, `Previsor`) e passa `Previsao` como último argumento do `CopilotoService`.

**Testes novos e atualizados:**

| # | Arquivo | Teste | Espera |
|---|---|---|---|
| 1 | `PrevisorDemandaTests` | `Prever_SemObservacoes_RetornaSemHistorico` | `Metodo == "sem-historico"`, `Previsto == null` |
| 2 | `PrevisorDemandaTests` | `Prever_PoucasObservacoes_UsaMediaMovelDasUltimas4` | 5 obs. da rota com valores 10,12,14,16,100 → janela = 100,16,14,12 → média 35.5 → `Previsto == 36` |
| 3 | `PrevisorDemandaTests` | `Prever_RotaSemObservacao_DevolvePrevistoNull` | `Metodo == "media-movel"`, `Previsto == null` |
| 4 | `PrevisorDemandaTests` | `Prever_Com20ObservacoesLineares_RecuperaOsCoeficientes` | y = 10 + 5·rotaBingen com features variadas → `Metodo == "regressao"`, `Previsto == 15` para Bingen e `10` para Quitandinha |
| 5 | `PrevisorDemandaTests` | `Prever_MatrizSingular_CaiParaMediaMovel` | 24 obs. com dia/horário constantes → `Metodo == "media-movel"` |
| 6 | `PrevisorDemandaTests` | `Prever_FaixaRespeitaPrevistoEErroMinimo1` | `FaixaMin <= Previsto <= FaixaMax`, `FaixaMin >= 0`, `FaixaMax - Previsto == Previsto - FaixaMin` |
| 7 | `PrevisorDemandaTests` | `Sugestor_CalculaVeiculosPelasRegrasDoDominio` | 0→(0,0,0); 5→(0,1,0); 9→(0,0,9); 12→(1,0,0); 20→(1,1,0); 24→(2,0,0); 30→(2,0,0) |
| 8 | `PrevisaoDemandaServiceTests` | `PreverAsync_JogoInexistente_RetornaNull` | `null` |
| 9 | `PrevisaoDemandaServiceTests` | `PreverAsync_ContaEmbarcadosPorRotaDoParticipante` | 2 jogos observados × 2 rotas ⇒ `Observacoes == 4` e `Rotas.Count == 2` na ordem Quitandinha/Bingen |
| 10 | `PrevisaoDemandaServiceTests` | `PreverAsync_IgnoraCheckinDesembarcado` | `Embarcou == false` não soma |
| 11 | `PrevisaoDemandaServiceTests` | `PreverAsync_UsaApenasJogosAnterioresAoAlvo` | jogo futuro na base não entra em `Observacoes` |
| 12 | `PrevisaoDemandaServiceTests` | `FormatarTexto_SegueFormatoExato` | 4 linhas, com `Previsão de demanda — BR-26 x Vasco` e `Método: ...` |
| 13 | `CopilotoTests` | `InterpretarAsync_ConsultaPrevisaoDemanda_DevolveTextoDeterministico` | `Tipo == "resposta"`, `Texto` igual a `FormatarTexto(...)` |
| 14 | `CopilotoTests` | `InterpretarAsync_ConsultaDesconhecida_LancaDomainException` | mensagem `consulta desconhecida` (regressão) |

**Verificações de comando:**

| # | Comando | Espera |
|---|---|---|
| 15 | `dotnet build backend/CaronaAlvinegra.sln` | 0 erros |
| 16 | `dotnet test backend/tests/CaronaAlvinegra.Domain.Tests` | 0 falhas |
| 17 | `npx tsc --noEmit` e `npm run build` em `frontend/` | exit 0 |
| 18 | `docker compose up -d --build` + `curl -fsS http://127.0.0.1/api/jogos/<id>/previsao-demanda -H "Authorization: Bearer <token>"` | `200` com `metodo` e `rotas` |
| 19 | `curl -fsS -o /dev/null -w "%{http_code}" http://127.0.0.1/api/jogos/<guid-inexistente>/previsao-demanda -H "Authorization: Bearer <token>"` | `404` |

## Migration / Rollback

- **Sem migração de banco** (nada é persistido) e sem alteração de contrato HTTP existente.
- **Rollback:** reverter o commit — o endpoint e a consulta deixam de existir; o prompt volta a não oferecer `previsao_demanda`. Nenhum dado é perdido.
- **Compatibilidade:** depende de 211 (`CheckinEmbarque`) e 220 (`Jogo.Competicao`/`Jogo.Adversario`) já implementadas; sem elas o projeto não compila.
