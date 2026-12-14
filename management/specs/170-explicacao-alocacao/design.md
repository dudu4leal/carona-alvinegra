# Spec 170: Explicar a alocação em linguagem natural (IA) — Design

## Design Approach

A integração é por uma abstração própria (`ILlmProvider`) implementada por um adapter HTTP que fala o formato **OpenAI-compatible**. O service de explicação apenas **lê** os dados já existentes (`AlocacaoService.ObterAsync` / `ObterResumoAsync` + repositórios), monta um snapshot determinístico **pseudonimizado**, chama o LLM e devolve o texto com os rótulos restaurados. Nada é recalculado e nada é gravado.

```
POST /api/jogos/{jogoId}/alocacao/explicacao
  -> ExplicacaoAlocacaoController -> ExplicacaoAlocacaoService
       -> AlocacaoService.ObterAsync / ObterResumoAsync (dados existentes)
       -> Pseudonimizador (P1..Pn / G1..Gk)
       -> snapshot JSON determinístico
       -> ILlmProvider.GerarAsync (OpenAiCompativelLlmProvider -> POST {BaseUrl}/chat/completions)
       -> MapaPseudonimos.Restaurar(resposta)
  -> 200 { "texto": "..." }
```

## Architecture Decisions

- **ADR-006**: provedor OpenAI-compatible, configurado por ambiente (`Llm__ApiKey`, `Llm__BaseUrl`, `Llm__Model`), sem SDK proprietário e sem NuGet novo; pseudonimização na borda; degradação graciosa sem configuração.
- **Localização das peças**: contrato/options/pseudonimização/service em `Application`; adapter HTTP em `Infrastructure`; controller em `API`; DI em `Program.cs`.
- **Determinismo**: ordenações fixas (rotas pelo enum `Rota`; pessoas e grupos por nome com `StringComparer.Ordinal` + `Id`); `temperature` fixa em `0.2`; prompt fixo.
- **Somente leitura**: o fluxo não chama `SaveChangesAsync` e não referencia `Alocador`/`AlocarJogoAsync`.

## Component / Module Breakdown

### Component: `LlmOptions`

**File:** `backend/src/CaronaAlvinegra.Application/Options/LlmOptions.cs`

```csharp
namespace CaronaAlvinegra.Application.Options;

public sealed class LlmOptions
{
    public string ApiKey { get; set; } = string.Empty;
    public string BaseUrl { get; set; } = string.Empty;
    public string Model { get; set; } = string.Empty;
    public int MaxTokens { get; set; } = 1024;
    public int TimeoutSeconds { get; set; } = 30;
}
```

**Purpose:** configuração da seção `Llm` (`Llm:ApiKey`, `Llm:BaseUrl`, `Llm:Model`, `Llm:MaxTokens`, `Llm:TimeoutSeconds`).

### Component: `ILlmProvider`

**File:** `backend/src/CaronaAlvinegra.Application/Interfaces/ILlmProvider.cs`

```csharp
namespace CaronaAlvinegra.Application.Interfaces;

public interface ILlmProvider
{
    Task<string> GerarAsync(
        string promptSistema,
        string promptUsuario,
        CancellationToken cancellationToken = default);
}
```

**Purpose:** abstrai a chamada ao LLM. Nenhum tipo de provider vaza para `Application`.

### Component: `OpenAiCompativelLlmProvider`

**File:** `backend/src/CaronaAlvinegra.Infrastructure/Services/OpenAiCompativelLlmProvider.cs`

**Constructor:** `public OpenAiCompativelLlmProvider(HttpClient http, IOptions<LlmOptions> options)`

- guarda `_http` e `_options`;
- no construtor: `_http.Timeout = TimeSpan.FromSeconds(_options.Value.TimeoutSeconds > 0 ? _options.Value.TimeoutSeconds : 30);`

**Constants:**

```csharp
private const string MensagemNaoConfigurado = "Serviço de IA não configurado.";
private const string MensagemFalha = "Não foi possível obter resposta da IA. Tente novamente.";
```

**Internal logic (`GerarAsync`):**

1. `var o = _options.Value;`
2. Se `string.IsNullOrWhiteSpace(o.ApiKey)` ou `string.IsNullOrWhiteSpace(o.BaseUrl)` ou `string.IsNullOrWhiteSpace(o.Model)` → `throw new DomainException(MensagemNaoConfigurado);` (sem HTTP).
3. `var url = $"{o.BaseUrl.TrimEnd('/')}/chat/completions";` e validação do destino: se `!Uri.TryCreate(url, UriKind.Absolute, out var uri)` ou `uri.Scheme` não for `http`/`https` → `throw new DomainException(MensagemNaoConfigurado);` (sem HTTP).
4. Corpo (serializar com `System.Text.Json`):
   ```json
   {
     "model": "<o.Model>",
     "messages": [
       { "role": "system", "content": "<promptSistema>" },
       { "role": "user", "content": "<promptUsuario>" }
     ],
     "temperature": 0.2,
     "max_tokens": <o.MaxTokens>
   }
   ```
5. `HttpRequestMessage(HttpMethod.Post, uri)` com `StringContent(json, Encoding.UTF8, "application/json")` e header `Authorization: Bearer {o.ApiKey}`.
6. `using var response = await _http.SendAsync(request, cancellationToken);`
7. Se `!response.IsSuccessStatusCode` → `throw new DomainException(MensagemFalha);`
8. Lê o corpo como string (se `response.Content` for nulo, trata como string vazia) e desserializa com `JsonSerializerOptions { PropertyNameCaseInsensitive = true }` para:
   ```csharp
   private sealed record ChatCompletionResponse(List<ChatChoice>? Choices);
   private sealed record ChatChoice(ChatMessage? Message);
   private sealed record ChatMessage(string? Content);
   ```
9. `var texto = resposta?.Choices?.FirstOrDefault()?.Message?.Content;`
10. Se `string.IsNullOrWhiteSpace(texto)` → `throw new DomainException(MensagemFalha);`
11. Retorna `texto`.

**Error handling (try/catch em volta dos passos 6–10):**

- `HttpRequestException` → `DomainException(MensagemFalha)`;
- `TaskCanceledException` quando `!cancellationToken.IsCancellationRequested` (timeout) → `DomainException(MensagemFalha)`;
- `JsonException` → `DomainException(MensagemFalha)`;
- se `cancellationToken.IsCancellationRequested`, deixar a `OperationCanceledException` propagar.

**Dependencies:** `System.Net.Http`, `System.Text.Json`, `Microsoft.Extensions.Options`, `CaronaAlvinegra.Application.Interfaces`, `CaronaAlvinegra.Application.Options`, `CaronaAlvinegra.Domain.Exceptions`.

### Component: `Pseudonimizador` e `MapaPseudonimos`

**File:** `backend/src/CaronaAlvinegra.Application/Services/Pseudonimizador.cs`

```csharp
namespace CaronaAlvinegra.Application.Services;

public sealed record EntidadePseudonimizada(Guid Id, string Nome);

public sealed class Pseudonimizador
{
    public MapaPseudonimos Criar(
        IEnumerable<EntidadePseudonimizada> pessoas,
        IEnumerable<EntidadePseudonimizada> grupos);
}

public sealed class MapaPseudonimos
{
    public string RotularPessoa(Guid id);                    // "P3" ou id.ToString() se ausente
    public string? RotularGrupo(Guid? grupoId);              // "G2"; null se grupoId for null ou não estiver no mapa
    public bool TentarResolverPessoa(string rotulo, out Guid id);
    public string Restaurar(string texto);
    public string Pseudonimizar(string texto);
}
```

**Internal logic:**

- `Criar`:
  - pessoas: `OrderBy(p => p.Nome, StringComparer.Ordinal).ThenBy(p => p.Id)`; rótulos `P1`, `P2`, … na ordem.
  - grupos: `OrderBy(g => g.Nome, StringComparer.Ordinal).ThenBy(g => g.Id)`; rótulos `G1`, `G2`, … na ordem.
  - guarda mapas bidirecionais (`Guid -> rótulo`, `rótulo -> (Guid, Nome)`).
- `TentarResolverPessoa(rotulo, out id)`: normaliza `rotulo.Trim().ToUpperInvariant()` e consulta o mapa de pessoas; `false` se desconhecido.
- `Restaurar(texto)`:
  - regex única `\b([PG])(\d+)\b` com `RegexOptions.IgnoreCase | RegexOptions.CultureInvariant`;
  - `MatchEvaluator`: normaliza o rótulo casado (`P` + número em maiúsculas); se existir no mapa de pessoas → nome real; se existir no mapa de grupos → nome real do grupo; caso contrário devolve `match.Value` inalterado;
  - uma única passada (nomes restaurados não são reinspecionados).
- `Pseudonimizar(texto)`:
  - lista de `(nome, rótulo)` de pessoas e grupos conhecidos, ordenada por `nome.Length` decrescente e depois por `nome` (`StringComparer.Ordinal`);
  - para cada par, substitui `(?<![\p{L}\p{N}]){Regex.Escape(nome)}(?![\p{L}\p{N}])` por `rótulo`, com `RegexOptions.IgnoreCase | RegexOptions.CultureInvariant`.

**Error handling:** métodos não lançam; entradas não mapeadas são mantidas.

### Component: `ExplicacaoAlocacaoService`

**File:** `backend/src/CaronaAlvinegra.Application/Services/ExplicacaoAlocacaoService.cs`

**Interface:**

```csharp
public sealed class ExplicacaoAlocacaoService
{
    public ExplicacaoAlocacaoService(
        IJogoRepository jogos,
        AlocacaoService alocacoes,
        IParticipanteRepository participantes,
        IGrupoRepository grupos,
        ILlmProvider llm,
        Pseudonimizador pseudonimizador);

    public async Task<ExplicacaoAlocacaoResponse?> ExplicarAsync(
        Guid jogoId,
        Rota? rota,
        CancellationToken cancellationToken = default);
}
```

**Internal logic (`ExplicarAsync`):**

1. `var jogo = await _jogos.GetByIdAsync(jogoId);` se `null` → `return null;`
2. `var alocacoes = await _alocacoes.ObterAsync(jogoId) ?? new List<AlocacaoResponse>();`
   `var resumo = await _alocacoes.ObterResumoAsync(jogoId) ?? new List<RotaResumoResponse>();`
3. Se `alocacoes.Count == 0` → `throw new DomainException("Nenhuma alocação encontrada para o jogo. Rode a alocação antes de pedir a explicação.");`
4. Se `rota is not null`:
   - `alocacoes = alocacoes.Where(a => a.Rota == rota.Value).ToList();`
   - `resumo = resumo.Where(r => r.Rota == rota.Value).ToList();`
   - se `alocacoes.Count == 0` → `throw new DomainException("Não há alocação para a rota informada.");`
5. Ordena `alocacoes = alocacoes.OrderBy(a => a.Rota).ToList();`
6. Coleta os ids de pessoas presentes nas alocações filtradas (vans, spin, escalados e pendentes; distintos):
   - `var ids = ...` (união de `van.ParticipanteIds` de todas as vans, `spin.ParticipanteIds`, `ParticipantesEscalados` e `ParticipantesPendentes`; `Distinct()`).
   - `var encontrados = await _participantes.GetByIdsAsync(ids);`
   - `var nomesPorId = encontrados.ToDictionary(p => p.Id, p => p.Nome);`
   - `var entradasPessoas = ids.Select(id => new EntidadePseudonimizada(id, nomesPorId.TryGetValue(id, out var nome) ? nome : "(participante removido)")).ToList();` — todo id recebe rótulo, mesmo quando o participante foi removido do cadastro.
   - `var todosGrupos = await _grupos.GetAllAsync();`
   - `var gruposIds = encontrados.Where(p => p.GrupoId is not null).Select(p => p.GrupoId!.Value).ToHashSet();`
   - `var gruposReferenciados = todosGrupos.Where(g => gruposIds.Contains(g.Id)).ToList();`
   - `var mapa = _pseudonimizador.Criar(entradasPessoas, gruposReferenciados.Select(g => new EntidadePseudonimizada(g.Id, g.Nome)));`
7. Monta o snapshot (ver "Data Structures") com:
   - `jogo`: `competicao` = `CompeticaoCodigo`, `adversario`, `data` = `Data.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)`, `horarioSaida` = `HorarioSaida.ToString("HH:mm", CultureInfo.InvariantCulture)`, `pontoEmbarque`.
   - para cada `alocacao` (já ordenada):
     - `rota` = `alocacao.Rota.ToString()`;
     - `resumo`: objeto com `confirmados`, `pendentes`, `faltamParaVan`, `vanPossivel`, `mensagem` do item de `resumo` com mesma `Rota`, ou `null` se não existir;
     - `vans`: para cada van na ordem da lista, `{ numero = indice + 1, ocupacao, capacidade = Van.Capacidade, pessoas = ParticipanteIds.Select(mapa.RotularPessoa), responsavel = ResponsavelId presente em ParticipanteIds ? mapa.RotularPessoa(ResponsavelId) : null }`;
     - `spin`: se existir, `{ ocupacao, capacidade = Spin.Capacidade, pessoas = ParticipanteIds.Select(mapa.RotularPessoa) }`, senão `null`;
     - `escalados`: `ParticipantesEscalados.Select(mapa.RotularPessoa)`;
     - `pendentes`: `ParticipantesPendentes.Select(mapa.RotularPessoa)`.
   - `grupos`: para cada grupo em `gruposReferenciados`: `{ grupo = mapa.RotularGrupo(g.Id), pessoas = encontrados.Where(p => p.GrupoId == g.Id).OrderBy(p => p.Nome, StringComparer.Ordinal).ThenBy(p => p.Id).Select(p => mapa.RotularPessoa(p.Id)) }`, ordenados pelo número do rótulo (`G1`, `G2`, ...).
8. Serializa o snapshot: `JsonSerializer.Serialize(snapshot, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping })`.
9. `var texto = await _llm.GerarAsync(PromptSistema, $"Explique a alocação abaixo.\n\n{json}", cancellationToken);`
10. `return new ExplicacaoAlocacaoResponse(mapa.Restaurar(texto));`

**Prompt de sistema (constante `PromptSistema`, texto exato):**

```
Você explica a alocação de vans de uma carona em português do Brasil.
Regras obrigatórias:
- Use exclusivamente os dados do JSON fornecido; não calcule nem recalcule nada.
- Não invente nomes, números, veículos ou rotas.
- Não proponha alterações; apenas explique o resultado atual.
- Ao citar pessoas, use exatamente os rótulos fornecidos (P1, P2, ...); eles serão substituídos pelos nomes reais depois.
- Ao citar grupos, use exatamente os rótulos fornecidos (G1, G2, ...).
- Responda em no máximo 8 linhas de texto simples, sem markdown complexo.
```

**Error handling:** erros de domínio (sem alocação / rota sem alocação) e erros do `ILlmProvider` propagam como `DomainException` (tratados pelo `DomainExceptionMiddleware` → HTTP 400).

### Component: DTOs de explicação

**File:** `backend/src/CaronaAlvinegra.Application/Dtos/ExplicacaoDtos.cs`

```csharp
using CaronaAlvinegra.Domain.Enums;

namespace CaronaAlvinegra.Application.Dtos;

public record ExplicarAlocacaoRequest(Rota? Rota);

public record ExplicacaoAlocacaoResponse(string Texto);
```

### Component: `ExplicacaoAlocacaoController`

**File:** `backend/src/CaronaAlvinegra.Api/Controllers/ExplicacaoAlocacaoController.cs`

```csharp
using CaronaAlvinegra.Application.Dtos;
using CaronaAlvinegra.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace CaronaAlvinegra.Api.Controllers;

[ApiController]
[Route("api/jogos/{jogoId}/alocacao/explicacao")]
[Authorize]
public class ExplicacaoAlocacaoController : ControllerBase
{
    private readonly ExplicacaoAlocacaoService _service;

    public ExplicacaoAlocacaoController(ExplicacaoAlocacaoService service)
    {
        _service = service;
    }

    [HttpPost]
    public async Task<ActionResult<ExplicacaoAlocacaoResponse>> Explicar(
        Guid jogoId,
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] ExplicarAlocacaoRequest? request,
        CancellationToken cancellationToken)
    {
        var resultado = await _service.ExplicarAsync(jogoId, request?.Rota, cancellationToken);
        return resultado is null ? NotFound() : Ok(resultado);
    }
}
```

### Component: Registro de DI

**File:** `backend/src/CaronaAlvinegra.Api/Program.cs`

Adicionar `using CaronaAlvinegra.Application.Options;` e, após `builder.Services.AddScoped<ListaOficialService>();`:

```csharp
builder.Services.Configure<LlmOptions>(builder.Configuration.GetSection("Llm"));
builder.Services.AddHttpClient<ILlmProvider, OpenAiCompativelLlmProvider>();
builder.Services.AddScoped<Pseudonimizador>();
builder.Services.AddScoped<ExplicacaoAlocacaoService>();
```

### Component: Frontend

**Files:** `frontend/src/types/index.ts`, `frontend/src/api/client.ts`, `frontend/src/pages/AlocacaoPage.tsx`

**`types/index.ts` — adicionar:**

```ts
export interface ExplicacaoAlocacao {
  texto: string;
}
```

**`api/client.ts` — adicionar (importar `ExplicacaoAlocacao` e `Rota` de `../types`):**

```ts
export function explicarAlocacao(jogoId: string, rota?: Rota): Promise<ExplicacaoAlocacao> {
  return api
    .post<ExplicacaoAlocacao>(`/api/jogos/${jogoId}/alocacao/explicacao`, rota ? { rota } : {})
    .then((response) => response.data);
}
```

**`AlocacaoPage.tsx`:**

- estados: `const [explicacao, setExplicacao] = useState('');` e `const [gerandoExplicacao, setGerandoExplicacao] = useState(false);`
- guarda do jogo atual + limpeza na troca (`useRef` já é importado em `AlocacaoPage.tsx`):
  ```tsx
  const jogoAtualRef = useRef(jogoId);

  useEffect(() => {
    jogoAtualRef.current = jogoId;
    setExplicacao('');
  }, [jogoId]);
  ```
- função:
  ```tsx
  async function explicar() {
    if (!jogoId) {
      return;
    }

    const alvo = jogoId;
    setGerandoExplicacao(true);
    setErro('');
    setExplicacao('');

    try {
      const resposta = await explicarAlocacao(alvo);

      if (jogoAtualRef.current !== alvo) {
        return;
      }

      setExplicacao(resposta.texto);
    } catch (error) {
      if (jogoAtualRef.current === alvo) {
        setErro(apiErrorMessage(error));
      }
    } finally {
      setGerandoExplicacao(false);
    }
  }
  ```
- botão no primeiro `div className="formulario"`, ao lado de `Alocar`:
  ```tsx
  <button
    type="button"
    onClick={() => void explicar()}
    disabled={!jogoId || processando || gerandoExplicacao}
  >
    {gerandoExplicacao ? 'Gerando explicação…' : 'Explicar alocação'}
  </button>
  ```
- exibição: renderizar logo após o segundo `div className="formulario"` (o de Rota / Nova van / Nova spin) e antes do bloco `{carregando ? ...}`, apenas quando houver texto:
  ```tsx
  {explicacao && (
    <article className="cartao">
      <h2>Explicação</h2>
      <pre className="lista">{explicacao}</pre>
    </article>
  )}
  ```

### Component: Configuração de deploy e documentação

**`docker-compose.yml`** — no `environment` do serviço `backend`, após `SeedAdmin__Password`:

```yaml
      Llm__ApiKey: ${LLM_API_KEY:-}
      Llm__BaseUrl: ${LLM_BASE_URL:-}
      Llm__Model: ${LLM_MODEL:-}
```

**`.env.example`** — append:

```dotenv
# --- IA (opcional; Specs 170/180) ---
# Sem estas chaves o sistema funciona normalmente: apenas a explicacao (170) e o
# copiloto (180) respondem "Servico de IA nao configurado.".
LLM_API_KEY=
LLM_BASE_URL=https://generativelanguage.googleapis.com/v1beta/openai
LLM_MODEL=gemini-3.1-flash-lite
```

**`deploy.md`** — append da seção:

```markdown
## IA (opcional)

A explicação da alocação (Spec 170) e o copiloto (Spec 180) usam um provedor
LLM OpenAI-compatible configurado por três variáveis opcionais no `.env`:

| Chave | Descrição |
|---|---|
| `LLM_API_KEY` | chave do provedor (ex.: Google Gemini / Groq / OpenRouter) |
| `LLM_BASE_URL` | base URL OpenAI-compatible (padrão de exemplo: `https://generativelanguage.googleapis.com/v1beta/openai`) |
| `LLM_MODEL` | id do modelo (padrão de exemplo: `gemini-3.1-flash-lite`) |

Sem essas chaves a stack sobe normalmente; os endpoints de IA respondem
HTTP 400 `Serviço de IA não configurado.` e o resto do sistema funciona igual.
```

## Data Flow

### Explicação com sucesso

1. Frontend: clique em "Explicar alocação" → `POST /api/jogos/{jogoId}/alocacao/explicacao` com corpo `{}` e `Authorization: Bearer <token>`.
2. `ExplicacaoAlocacaoController` valida o JWT (`[Authorize]`) e delega ao `ExplicacaoAlocacaoService.ExplicarAsync(jogoId, null)`.
3. Service carrega jogo, alocações (`ObterAsync`), resumo (`ObterResumoAsync`), participantes e grupos.
4. `Pseudonimizador` gera `P1..Pn` / `G1..Gk`; snapshot JSON é montado com apenas rótulos/rotas/contagens.
5. `ILlmProvider.GerarAsync` → `OpenAiCompativelLlmProvider` → `POST {BaseUrl}/chat/completions`.
6. Provider devolve o texto; `MapaPseudonimos.Restaurar` troca `P#`/`G#` pelos nomes reais.
7. Controller responde `200 { "texto": "..." }`.
8. Frontend exibe o texto em `<pre className="lista">` dentro do cartão "Explicação".

### Erros

- Jogo inexistente → `ExplicarAsync` retorna `null` → 404.
- Sem alocação → `DomainException` → `DomainExceptionMiddleware` → 400 `{ "message": "Nenhuma alocação encontrada para o jogo. Rode a alocação antes de pedir a explicação." }`.
- Rota sem alocação → 400 `{ "message": "Não há alocação para a rota informada." }`.
- IA não configurada → 400 `{ "message": "Serviço de IA não configurado." }`.
- Falha do provider → 400 `{ "message": "Não foi possível obter resposta da IA. Tente novamente." }`.
- Frontend mostra `apiErrorMessage(error)` no bloco `erro` existente.

## Data Structures

### Snapshot enviado ao LLM (exemplo)

```json
{
  "jogo": {
    "competicao": "BR-26",
    "adversario": "Vasco",
    "data": "2026-12-20",
    "horarioSaida": "17:00",
    "pontoEmbarque": "Praça 14 bis"
  },
  "rotas": [
    {
      "rota": "Quitandinha",
      "resumo": {
        "confirmados": 8,
        "pendentes": 1,
        "faltamParaVan": 4,
        "vanPossivel": false,
        "mensagem": "8 confirmados: faltam 4 para abrir van e não cabe na spin (6)."
      },
      "vans": [
        { "numero": 1, "ocupacao": 8, "capacidade": 15, "pessoas": ["P1", "P2"], "responsavel": "P2" }
      ],
      "spin": { "ocupacao": 0, "capacidade": 6, "pessoas": [] },
      "escalados": ["P12"],
      "pendentes": ["P13"]
    }
  ],
  "grupos": [
    { "grupo": "G1", "pessoas": ["P1", "P2"] }
  ]
}
```

### Requisição ao provider

```json
{
  "model": "gemini-3.1-flash-lite",
  "messages": [
    { "role": "system", "content": "Você explica a alocação de vans ..." },
    { "role": "user", "content": "Explique a alocação abaixo.\n\n{...}" }
  ],
  "temperature": 0.2,
  "max_tokens": 1024
}
```

### Resposta do provider (contrato consumido)

```json
{
  "choices": [
    { "message": { "role": "assistant", "content": "texto da explicação" } }
  ]
}
```

### Resposta da API

```json
{ "texto": "texto da explicação com nomes reais" }
```

## File / Module Layout

**Novos:**
- `backend/src/CaronaAlvinegra.Application/Options/LlmOptions.cs`
- `backend/src/CaronaAlvinegra.Application/Interfaces/ILlmProvider.cs`
- `backend/src/CaronaAlvinegra.Application/Dtos/ExplicacaoDtos.cs`
- `backend/src/CaronaAlvinegra.Application/Services/Pseudonimizador.cs`
- `backend/src/CaronaAlvinegra.Application/Services/ExplicacaoAlocacaoService.cs`
- `backend/src/CaronaAlvinegra.Infrastructure/Services/OpenAiCompativelLlmProvider.cs`
- `backend/src/CaronaAlvinegra.Api/Controllers/ExplicacaoAlocacaoController.cs`
- `backend/tests/CaronaAlvinegra.Domain.Tests/LlmProviderTests.cs`
- `backend/tests/CaronaAlvinegra.Domain.Tests/PseudonimizadorTests.cs`
- `backend/tests/CaronaAlvinegra.Domain.Tests/ExplicacaoAlocacaoTests.cs`

**Modificados:**
- `backend/src/CaronaAlvinegra.Api/Program.cs` (DI)
- `backend/tests/CaronaAlvinegra.Domain.Tests/TestFakes.cs` (`FakeLlmProvider`, `StubHttpMessageHandler`, `CenarioIa`)
- `frontend/src/types/index.ts`
- `frontend/src/api/client.ts`
- `frontend/src/pages/AlocacaoPage.tsx`
- `docker-compose.yml`
- `.env.example`
- `deploy.md`

## Testing Strategy

| # | Arquivo / teste | Comportamento esperado |
|---|---|---|
| 1 | `dotnet test backend/tests/CaronaAlvinegra.Domain.Tests` | 0 falhas; os 119 testes existentes continuam verdes |
| 2 | `LlmProviderTests.GerarAsync_SemConfiguracao_LancaDomainException` | `DomainException("Serviço de IA não configurado.")` sem HTTP |
| 3 | `LlmProviderTests.GerarAsync_RequisicaoHttpCorreta` | URL `{BaseUrl}/chat/completions`, header `Bearer`, corpo com `model`, `messages`, `temperature: 0.2`, `max_tokens`; retorna `content` |
| 4 | `LlmProviderTests.GerarAsync_HttpNao2xx_LancaDomainException` | HTTP 500 → `DomainException("Não foi possível obter resposta da IA. Tente novamente.")` |
| 5 | `LlmProviderTests.GerarAsync_ContentVazio_LancaDomainException` | `content` vazio/ausente → mesma `DomainException` |
| 6 | `LlmProviderTests.GerarAsync_JsonInvalido_LancaDomainException` | corpo inválido → mesma `DomainException` |
| 7 | `LlmProviderTests.GerarAsync_Timeout_LancaDomainException` | `TaskCanceledException` (sem cancelamento do chamador) → mesma `DomainException` |
| 8 | `PseudonimizadorTests.Criar_RotulosDeterministicosPorNome` | P1/P2 pela ordem ordinal do nome; G1/G2 idem |
| 9 | `PseudonimizadorTests.Restaurar_SubstituiRotulosConhecidos` | `"P1 (G1)"` → `"<nome> (<grupo>)"` |
| 10 | `PseudonimizadorTests.Restaurar_MantemRotuloDesconhecido` | `"P99"` permanece `"P99"` |
| 11 | `PseudonimizadorTests.Pseudonimizar_SubstituiNomesReaisPorRotulos` | nome real (inclusive com acento, case-insensitive) vira rótulo |
| 12 | `ExplicacaoAlocacaoTests.ExplicarAsync_JogoInexistente_RetornaNull` | retorna `null` |
| 13 | `ExplicacaoAlocacaoTests.ExplicarAsync_SemAlocacao_LancaDomainException` | mensagem de sem alocação |
| 14 | `ExplicacaoAlocacaoTests.ExplicarAsync_RotaSemAlocacao_LancaDomainException` | mensagem de rota sem alocação |
| 15 | `ExplicacaoAlocacaoTests.ExplicarAsync_SnapshotContemDadosDaAlocacao` | prompt do usuário contém `Quitandinha`, `Van`, contagens, rótulos `P#` e grupos `G#` |
| 16 | `ExplicacaoAlocacaoTests.ExplicarAsync_PromptNaoContemNomesReaisNemWhatsApp` | nenhum nome de participante/grupo e nenhum WhatsApp no prompt |
| 17 | `ExplicacaoAlocacaoTests.ExplicarAsync_RestauraRotulosNoTexto` | resposta do fake com `P1 (G1)` vira nomes reais |
| 18 | `ExplicacaoAlocacaoTests.ExplicarAsync_RotuloDesconhecidoPermanece` | `P99` permanece no texto |
| 19 | `ExplicacaoAlocacaoTests.ExplicarAsync_NaoAlteraRepositorios` | contagens/ids dos repositórios iguais antes e depois |
| 20 | `LlmProviderTests.GerarAsync_BaseUrlInvalida_LancaDomainException` | `BaseUrl` relativa/não-http(s) → `DomainException("Serviço de IA não configurado.")` sem HTTP |
| 21 | `LlmProviderTests.GerarAsync_ContentNulo_LancaDomainException` | `response.Content` nulo → `DomainException("Não foi possível obter resposta da IA. Tente novamente.")` |
| 22 | `ExplicacaoAlocacaoTests.ExplicarAsync_ComRota_FiltraSnapshot` | com `rota` informada, o snapshot contém só a rota pedida |
| 23 | `npm run build` em `frontend/` | exit 0 |

**Helpers em `TestFakes.cs`:**

```csharp
internal sealed class FakeLlmProvider : ILlmProvider
{
    public string Resposta { get; set; } = string.Empty;
    public List<(string Sistema, string Usuario)> Chamadas { get; } = new();

    public Task<string> GerarAsync(
        string promptSistema,
        string promptUsuario,
        CancellationToken cancellationToken = default)
    {
        Chamadas.Add((promptSistema, promptUsuario));
        return Task.FromResult(Resposta);
    }
}

internal sealed class StubHttpMessageHandler : HttpMessageHandler
{
    public Func<HttpRequestMessage, HttpResponseMessage> Responder { get; set; } = _ => new HttpResponseMessage();
    public HttpRequestMessage? UltimaRequisicao { get; private set; }
    public string? UltimoCorpo { get; private set; }
    // SendAsync assíncrono captura UltimaRequisicao/UltimoCorpo e devolve Responder(request)
}

internal sealed class CenarioIa
{
    public CenarioAlocacao Base { get; } = new();
    public FakeLlmProvider Llm { get; } = new();
    public Pseudonimizador Pseudonimizador { get; } = new();
    public ExplicacaoAlocacaoService Explicacao { get; }

    public CenarioIa()
    {
        Explicacao = new ExplicacaoAlocacaoService(
            Base.Jogos,
            Base.Service,
            Base.Participantes,
            Base.Grupos,
            Llm,
            Pseudonimizador);
    }
}
```

## Migration / Rollback

- **Sem migração de schema** e sem alteração de entidades do domínio.
- **Rollback:** reverter o commit; nenhum dado é criado ou alterado pela feature.
- **Desligamento operacional:** remover as variáveis `LLM_*` do `.env` desabilita a IA (endpoint responde 400 `Serviço de IA não configurado.`) sem afetar o restante do sistema.
