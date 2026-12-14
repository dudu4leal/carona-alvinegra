# Spec 180: Copiloto de operação (IA interpreta, Jones confirma) — Design

## Design Approach

O copiloto é **interpretação + validação no backend** e **diff + execução no frontend**:

```
POST /api/jogos/{jogoId}/copiloto/interpretar { comando }
  -> CopilotoController -> CopilotoService
       -> convocados/participantes/grupos/alocação (leitura)
       -> Pseudonimizador (P#/G#) + refs de veículo (v#/s#)
       -> ILlmProvider.GerarAsync (infra do Spec 170)
       -> extração de JSON + validação estrita + resolução de rótulos/refs
  -> 200 { "resumo": "...", "acoes": [ ... ] }     (nada executado)

AlocacaoPage (frontend):
  interpretar -> mostra resumo + diff (descrições legíveis)
  Jones clica "Aplicar" -> loop sequencial chamando endpoints existentes
```

O LLM nunca recebe GUIDs nem nomes reais e nunca escreve no banco (ADR-006). A execução é sempre dos endpoints existentes (`alocar`, criar van/spin, `mover`) e só depois do clique em "Aplicar".

## Architecture Decisions

- **Reutiliza o Spec 170**: `ILlmProvider`, `LlmOptions`, `OpenAiCompativelLlmProvider`, `Pseudonimizador`, `MapaPseudonimos`, `EntidadePseudonimizada`, mensagens `Serviço de IA não configurado.` e `Não foi possível obter resposta da IA. Tente novamente.`. Nenhum adapter novo, nenhuma variável de ambiente nova.
- **Validação estrita e determinística** no backend (schema fechado, mensagens exatas, ordem preservada).
- **Refs em vez de GUIDs no prompt**: veículos existentes `v1..`/`s1..`; veículos criados usam `ref` indicada pelo modelo (`^[a-z0-9]{1,8}$`), resolvida no frontend após `criarVan`/`criarSpin`.
- **Aplicação sequencial pelos endpoints existentes** (não atômica; falha no meio para a sequência e recarrega o estado).
- **Somente leitura no interpretar**: `CopilotoService` não chama `SaveChanges`, `AddAsync`, `Update` nem `Remove`.
- **Sem GUIDs no prompt**: veículos usam refs `v#`/`s#`; pessoas/grupos usam `P#`/`G#`; ids presentes nas alocações sem cadastro são omitidos do snapshot.

## Component / Module Breakdown

### Component: DTOs do copiloto

**File:** `backend/src/CaronaAlvinegra.Application/Dtos/CopilotoDtos.cs`

```csharp
using CaronaAlvinegra.Domain.Enums;

namespace CaronaAlvinegra.Application.Dtos;

public record InterpretarComandoRequest(string? Comando);

public record CopilotoPropostaResponse(string Resumo, List<CopilotoAcao> Acoes);

public record CopilotoAcao(
    string Tipo,
    Rota? Rota = null,
    string? Ref = null,
    List<Guid>? ParticipanteIds = null,
    DestinoAlocacao? Destino = null,
    Guid? DestinoId = null,
    string? DestinoRef = null);
```

**JSON de resposta** (enums como string pelo `JsonStringEnumConverter` já configurado em `Program.cs`):

```json
{
  "resumo": "Move P3 para a Van 1 de Quitandinha.",
  "acoes": [
    { "tipo": "alocar", "rota": null, "ref": null, "participanteIds": null, "destino": null, "destinoId": null, "destinoRef": null },
    { "tipo": "criarVan", "rota": "Quitandinha", "ref": "n1", "participanteIds": null, "destino": null, "destinoId": null, "destinoRef": null },
    { "tipo": "mover", "rota": null, "ref": null, "participanteIds": ["<guid>"], "destino": "Van", "destinoId": "<guid>", "destinoRef": null }
  ]
}
```

### Component: `CopilotoService`

**File:** `backend/src/CaronaAlvinegra.Application/Services/CopilotoService.cs`

**Interface:**

```csharp
public sealed class CopilotoService
{
    public CopilotoService(
        IJogoRepository jogos,
        AlocacaoService alocacoes,
        IParticipanteRepository participantes,
        IGrupoRepository grupos,
        IParticipanteJogoRepository convocacoes,
        ILlmProvider llm,
        Pseudonimizador pseudonimizador);

    public async Task<CopilotoPropostaResponse?> InterpretarAsync(
        Guid jogoId,
        string? comando,
        CancellationToken cancellationToken = default);
}
```

**Records internos:**

```csharp
private sealed record PropostaBruta(string? Resumo, List<AcaoBruta>? Acoes);
private sealed record AcaoBruta(
    string? Tipo,
    string? Rota,
    string? Ref,
    List<string>? Pessoas,
    string? Destino,
    string? DestinoRef);
private sealed record VeiculoReferenciado(
    string Ref,
    DestinoAlocacao Tipo,
    Rota Rota,
    int? Numero,
    int Ocupacao,
    int Capacidade,
    Guid Id);
```

**Constantes:**

```csharp
private const string MensagemJsonInvalido = "Não foi possível interpretar o comando. Tente reformular.";
private const string MensagemSemAcoes = "A IA não propôs nenhuma ação.";
```

**Internal logic (`InterpretarAsync`):**

1. `var jogo = await _jogos.GetByIdAsync(jogoId);` se `null` → `return null;`
2. Se `string.IsNullOrWhiteSpace(comando)` → `throw new DomainException("Informe um comando.");`
3. `var convocadoIds = await _convocacoes.GetParticipanteIdsAsync(jogoId);`
   `var convocados = await _participantes.GetByIdsAsync(convocadoIds);`
   Se `convocados.Count == 0` → `throw new DomainException("Nenhum participante convocado para este jogo.");`
4. `var alocacoes = await _alocacoes.ObterAsync(jogoId) ?? new List<AlocacaoResponse>();`
5. Monta o conjunto de pessoas do mapa:
   - `var idsAlocacoes = alocacoes.SelectMany(a => a.ParticipantesEscalados.Concat(a.ParticipantesPendentes)).ToHashSet();`
   - `var convocadosIdsConjunto = convocados.Select(p => p.Id).ToHashSet();`
   - `var idsExtras = idsAlocacoes.Where(id => !convocadosIdsConjunto.Contains(id)).ToList();`
   - `var extras = idsExtras.Count == 0 ? new List<Participante>() : await _participantes.GetByIdsAsync(idsExtras);`
   - `var pessoasDoMapa = convocados.Concat(extras).GroupBy(p => p.Id).Select(g => g.First()).OrderBy(p => p.Nome, StringComparer.Ordinal).ThenBy(p => p.Id).ToList();`
   - `var idsSemCadastro = idsAlocacoes.Where(id => pessoasDoMapa.All(p => p.Id != id)).ToHashSet();` (ids que serão omitidos das listas do snapshot)
   - `var todosGrupos = await _grupos.GetAllAsync();`
   - `var gruposIds = pessoasDoMapa.Where(p => p.GrupoId is not null).Select(p => p.GrupoId!.Value).ToHashSet();`
   - `var gruposReferenciados = todosGrupos.Where(g => gruposIds.Contains(g.Id)).ToList();`
6. `var mapa = _pseudonimizador.Criar(pessoasDoMapa.Select(p => new EntidadePseudonimizada(p.Id, p.Nome)), gruposReferenciados.Select(g => new EntidadePseudonimizada(g.Id, g.Nome)));`
7. Monta os veículos referenciados e o dicionário `veiculosPorRef` (`StringComparer.Ordinal`):
   - `var numeroVan = 0; var numeroSpin = 0;`
   - para cada `alocacao` em `alocacoes.OrderBy(a => a.Rota)`:
     - `for (var i = 0; i < alocacao.Vans.Count; i++)`: `numeroVan++; referencia = $"v{numeroVan}";` `VeiculoReferenciado(referencia, DestinoAlocacao.Van, alocacao.Rota, i + 1, van.Ocupacao, Van.Capacidade, van.Id)`;
     - se `alocacao.Spin is not null`: `numeroSpin++; referencia = $"s{numeroSpin}";` `VeiculoReferenciado(referencia, DestinoAlocacao.Spin, alocacao.Rota, null, spin.Ocupacao, Spin.Capacidade, spin.Id)`.
8. Monta o snapshot (ver "Data Structures"), com:
   - `jogo`: `competicao`, `adversario`, `data` (`yyyy-MM-dd`, `CultureInfo.InvariantCulture`), `horarioSaida` (`HH:mm`, `CultureInfo.InvariantCulture`);
   - `veiculos`: lista na ordem de inserção (`ref`, `tipo` = `"Van"`/`"Spin"`, `rota`, `numero`, `ocupacao`, `capacidade`);
   - `nao_alocados`: para cada `alocacao` em `alocacoes.OrderBy(a => a.Rota)`: `{ rota, escalados: ParticipantesEscalados.Where(id => !idsSemCadastro.Contains(id)).Select(mapa.RotularPessoa), pendentes: ParticipantesPendentes.Where(id => !idsSemCadastro.Contains(id)).Select(mapa.RotularPessoa) }`;
   - `pessoas`: `pessoasDoMapa` (já ordenadas por `Nome` ordinal + `Id`): `{ rotulo: mapa.RotularPessoa(p.Id), rota = p.Rota.ToString(), grupo = mapa.RotularGrupo(p.GrupoId) }`;
   - `grupos`: `Dictionary<string,int>` com `{ "<label G#>": <quantidade de pessoasDoMapa com esse GrupoId> }`, com chaves inseridas na ordem numérica dos rótulos (`G1`, `G2`, ..., `G10`).
9. `var comandoEnviado = mapa.Pseudonimizar(comando.Trim());`
10. `var json = JsonSerializer.Serialize(snapshot, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping });`
11. `var promptUsuario = $"Estado atual do jogo:\n{json}\n\nComando do Jones:\n{comandoEnviado}";`
12. `var resposta = await _llm.GerarAsync(PromptSistema, promptUsuario, cancellationToken);`
13. Parsing: `inicio = resposta.IndexOf('{')`, `fim = resposta.LastIndexOf('}')`. Se `inicio < 0 || fim <= inicio` → `DomainException(MensagemJsonInvalido)`. `jsonResposta = resposta[inicio..(fim + 1)]`. Desserializa com `PropertyNameCaseInsensitive = true`; `JsonException` → `DomainException(MensagemJsonInvalido)`. Se `proposta?.Acoes is null` → `DomainException(MensagemJsonInvalido)`. Se `proposta.Acoes.Count == 0` → `DomainException(MensagemSemAcoes)`.
14. Validação e mapeamento (ver abaixo) → `List<CopilotoAcao> acoes`.
15. `return new CopilotoPropostaResponse(mapa.Restaurar(proposta.Resumo ?? string.Empty), acoes);`

**Validação e mapeamento das ações** (em ordem; `criadas` = `Dictionary<string, DestinoAlocacao>(StringComparer.Ordinal)`):

Para cada `acao` bruta (a ordem das validações abaixo é a ordem que define qual mensagem sai quando há mais de uma falha):

Helper `TentarParsearNome<TEnum>(string? valor, out TEnum resultado)` (`where TEnum : struct, Enum`): rejeita nulo/vazio; exige `Enum.TryParse(texto, ignoreCase: true, out resultado)` **e** `Enum.IsDefined(resultado)` **e** o texto igual ao nome do enum (`Enum.GetName(typeof(TEnum), resultado)` comparado com `OrdinalIgnoreCase`). Valores numéricos como `"0"`/`"1"` são rejeitados.

- `var tipo = acao.Tipo?.Trim().ToLowerInvariant();`
- `alocar` → `new CopilotoAcao("alocar")`.
- `criarvan` / `criarspin`:
  - rota: `TentarParsearNome<Rota>(acao.Rota, out var rotaEnum)`; senão `DomainException("Proposta de IA inválida: rota desconhecida.")` (apenas `Quitandinha`/`Bingen`, case-insensitive; numéricos rejeitados).
  - ref: `var referencia = acao.Ref?.Trim();` válida se: não vazia, `Regex.IsMatch(referencia, "^[a-z0-9]{1,8}$")`, `!veiculosPorRef.ContainsKey(referencia)` e `!criadas.ContainsKey(referencia)`; senão `DomainException("Proposta de IA inválida: referência de veículo inválida.")`.
  - `criadas[referencia] = DestinoAlocacao.Van` (ou `Spin`).
  - resposta: `new CopilotoAcao(tipo == "criarvan" ? "criarVan" : "criarSpin", Rota: rotaEnum, Ref: referencia)`.
- `mover`:
  - `if (acao.Pessoas is null || acao.Pessoas.Count == 0)` → `DomainException("Proposta de IA inválida: nenhuma pessoa informada.")`.
  - para cada `rotulo` em `acao.Pessoas`: se `!mapa.TentarResolverPessoa(rotulo ?? string.Empty, out var idParticipante)` → `DomainException("Proposta de IA inválida: participante desconhecido.")`; adiciona `idParticipante` à lista `participanteIds` somente se ainda não estiver nela (dedupe preservando ordem).
  - destino: `TentarParsearNome<DestinoAlocacao>(acao.Destino, out var destinoEnum)`; senão `DomainException("Proposta de IA inválida: destino desconhecido.")` (apenas `Van`/`Spin`/`Fora`, case-insensitive; numéricos rejeitados).
  - `var referenciaDestino = string.IsNullOrWhiteSpace(acao.DestinoRef) ? null : acao.DestinoRef.Trim();`
  - se `destinoEnum == DestinoAlocacao.Fora`:
    - se `referenciaDestino is not null` → `DomainException("Proposta de IA inválida: destino incompatível.")`;
    - resposta: `new CopilotoAcao("mover", ParticipanteIds: participanteIds, Destino: DestinoAlocacao.Fora)` (`destinoId`/`destinoRef` nulos).
  - senão (`Van`/`Spin`):
    - se `referenciaDestino is null` → `DomainException("Proposta de IA inválida: destino incompatível.")`;
    - se `veiculosPorRef.TryGetValue(referenciaDestino, out var veiculo)`:
      - se `veiculo.Tipo != destinoEnum` → `DomainException("Proposta de IA inválida: destino incompatível.")`;
      - resposta: `new CopilotoAcao("mover", ParticipanteIds: participanteIds, Destino: destinoEnum, DestinoId: veiculo.Id)`.
    - senão se `criadas.TryGetValue(referenciaDestino, out var tipoCriado)`:
      - se `tipoCriado != destinoEnum` → `DomainException("Proposta de IA inválida: destino incompatível.")`;
      - resposta: `new CopilotoAcao("mover", ParticipanteIds: participanteIds, Destino: destinoEnum, DestinoRef: referenciaDestino)`.
    - senão → `DomainException("Proposta de IA inválida: destino desconhecido.")`.
- qualquer outro `tipo` → `DomainException("Proposta de IA inválida: tipo de ação desconhecido.")`.

**Prompt de sistema (constante `PromptSistema`, texto exato):**

```
Você interpreta comandos em português do Brasil para o sistema de caronas "Carona Alvinegra".
Responda APENAS com um objeto JSON válido, sem texto fora do JSON, no formato:
{"resumo":"<frase curta em pt-BR>","acoes":[ ... ]}
Ações permitidas (campo "tipo"):
- {"tipo":"alocar"}
- {"tipo":"criarVan","rota":"Quitandinha"|"Bingen","ref":"<ref>"}
- {"tipo":"criarSpin","rota":"Quitandinha"|"Bingen","ref":"<ref>"}
- {"tipo":"mover","pessoas":["P1"],"destino":"Van"|"Spin"|"Fora","destinoRef":"<ref>"|null}
Regras obrigatórias:
- Use somente rótulos de pessoas (P1, P2, ...) e referências de veículo (v1, v2, ..., s1, s2, ...) fornecidos no JSON; nunca invente pessoas, grupos, veículos ou ids.
- Para criar um veículo, escolha uma "ref" nova (letras minúsculas e dígitos, até 8 caracteres) diferente das referências existentes; ações posteriores podem usar essa ref em "destinoRef".
- "mover" para "Fora" exige "destinoRef": null. "mover" para "Van" ou "Spin" exige "destinoRef" apontando para um veículo existente ou criado antes nesta mesma proposta.
- "alocar" recalcula a alocação e descarta ajustes manuais; use somente se o comando pedir para alocar ou recalcular.
- No "resumo", use os rótulos (P1, G1) ao citar pessoas e grupos; eles serão substituídos pelos nomes reais.
- Não execute nada; apenas proponha as ações.
```

**Error handling:** todas as violações lançam `DomainException` com as mensagens exatas (HTTP 400 via `DomainExceptionMiddleware`). Erros do `ILlmProvider` propagam como `DomainException`.

### Component: `CopilotoController`

**File:** `backend/src/CaronaAlvinegra.Api/Controllers/CopilotoController.cs`

```csharp
using CaronaAlvinegra.Application.Dtos;
using CaronaAlvinegra.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace CaronaAlvinegra.Api.Controllers;

[ApiController]
[Route("api/jogos/{jogoId}/copiloto")]
[Authorize]
public class CopilotoController : ControllerBase
{
    private readonly CopilotoService _service;

    public CopilotoController(CopilotoService service)
    {
        _service = service;
    }

    [HttpPost("interpretar")]
    public async Task<ActionResult<CopilotoPropostaResponse>> Interpretar(
        Guid jogoId,
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] InterpretarComandoRequest? request,
        CancellationToken cancellationToken)
    {
        var resultado = await _service.InterpretarAsync(jogoId, request?.Comando, cancellationToken);
        return resultado is null ? NotFound() : Ok(resultado);
    }
}
```

Corpo vazio é aceito (`EmptyBodyBehavior.Allow`) e tratado como `comando` ausente → 400 `Informe um comando.`.

### Component: Registro de DI

**File:** `backend/src/CaronaAlvinegra.Api/Program.cs`

Após `builder.Services.AddScoped<ExplicacaoAlocacaoService>();` (Spec 170):

```csharp
builder.Services.AddScoped<CopilotoService>();
```

### Component: Frontend

**Files:** `frontend/src/types/index.ts`, `frontend/src/api/client.ts`, `frontend/src/pages/AlocacaoPage.tsx`

**`types/index.ts` — adicionar:**

```ts
export type CopilotoTipoAcao = 'alocar' | 'criarVan' | 'criarSpin' | 'mover';

export interface CopilotoAcao {
  tipo: CopilotoTipoAcao;
  rota?: Rota | null;
  ref?: string | null;
  participanteIds?: string[] | null;
  destino?: DestinoAlocacao | null;
  destinoId?: string | null;
  destinoRef?: string | null;
}

export interface CopilotoProposta {
  resumo: string;
  acoes: CopilotoAcao[];
}
```

**`api/client.ts` — adicionar (importar `CopilotoProposta` de `../types`):**

```ts
export function interpretarComando(jogoId: string, comando: string): Promise<CopilotoProposta> {
  return api
    .post<CopilotoProposta>(`/api/jogos/${jogoId}/copiloto/interpretar`, { comando })
    .then((response) => response.data);
}
```

**`AlocacaoPage.tsx`:**

Estados adicionais:

```tsx
const [comando, setComando] = useState('');
const [interpretando, setInterpretando] = useState(false);
const [aplicando, setAplicando] = useState(false);
const [proposta, setProposta] = useState<CopilotoProposta | null>(null);
```

Limpeza ao trocar de jogo (o `jogoAtualRef` já é declarado e atualizado no `useEffect` de `jogoId` criado no Spec 170; não recriar):

```tsx
useEffect(() => {
  setComando('');
  setProposta(null);
}, [jogoId]);
```

Função de descrição do diff (determinística):

```tsx
function descricaoDaAcao(acao: CopilotoAcao): string {
  if (acao.tipo === 'alocar') {
    return 'Alocar: recalcula a alocação e descarta os ajustes manuais.';
  }

  if (acao.tipo === 'criarVan') {
    return `Criar Van na rota ${acao.rota}.`;
  }

  if (acao.tipo === 'criarSpin') {
    return `Criar Spin na rota ${acao.rota}.`;
  }

  const nomes = (acao.participanteIds ?? [])
    .map((id) => participantePorId.get(id)?.nome ?? '(participante removido)')
    .join(', ');

  let destino = 'veículo';

  if (acao.destino === 'Fora') {
    destino = 'Não alocados';
  } else if (acao.destinoId) {
    for (const alocacao of alocacoes) {
      const indiceVan = alocacao.vans.findIndex((van) => van.id === acao.destinoId);

      if (indiceVan >= 0) {
        destino = `Van ${indiceVan + 1} (${alocacao.rota})`;
        break;
      }

      if (alocacao.spin?.id === acao.destinoId) {
        destino = `Spin (${alocacao.rota})`;
        break;
      }
    }
  } else if (acao.destinoRef) {
    destino = `veículo criado nesta proposta (${acao.destinoRef})`;
  }

  return `Mover ${nomes} para ${destino}.`;
}
```

Interpretar (somente no clique):

```tsx
async function interpretar() {
  if (!jogoId || comando.trim() === '') {
    return;
  }

  const alvo = jogoId;
  setInterpretando(true);
  setErro('');
  setProposta(null);

  try {
    const propostaData = await interpretarComando(alvo, comando.trim());

    if (jogoAtualRef.current !== alvo) {
      return;
    }

    setProposta(propostaData);
  } catch (error) {
    if (jogoAtualRef.current === alvo) {
      setErro(apiErrorMessage(error));
    }
  } finally {
    setInterpretando(false);
  }
}
```

Aplicar (sequencial, endpoints existentes):

```tsx
async function aplicarProposta() {
  if (!jogoId || !proposta) {
    return;
  }

  const alvo = jogoId;
  setAplicando(true);
  setErro('');
  const refs: Record<string, string> = {};

  try {
    for (const acao of proposta.acoes) {
      if (acao.tipo === 'alocar') {
        await alocarJogo(alvo);
      } else if (acao.tipo === 'criarVan') {
        const van = await criarVan(alvo, { rota: acao.rota as Rota });
        if (acao.ref) {
          refs[acao.ref] = van.id;
        }
      } else if (acao.tipo === 'criarSpin') {
        const spin = await criarSpin(alvo, { rota: acao.rota as Rota });
        if (acao.ref) {
          refs[acao.ref] = spin.id;
        }
      } else if (acao.tipo === 'mover') {
        const destinoId = acao.destinoId ?? (acao.destinoRef ? (refs[acao.destinoRef] ?? null) : null);
        await moverParticipantes(alvo, {
          participanteIds: acao.participanteIds ?? [],
          destino: acao.destino ?? 'Fora',
          destinoId: acao.destino === 'Fora' ? null : destinoId,
        });
      }
    }

    setProposta(null);
    await recarregar();
  } catch (error) {
    const mensagem = apiErrorMessage(error);
    setProposta(null);
    await recarregar().catch(() => undefined);
    setErro(mensagem);
  } finally {
    setAplicando(false);
  }
}
```

JSX do cartão (renderizado quando `jogoId` não está vazio, após o segundo `div className="formulario"`):

```tsx
{jogoId && (
  <article className="cartao">
    <h2>Copiloto</h2>

    <div className="formulario">
      <label>
        Comando
        <input
          value={comando}
          onChange={(event) => setComando(event.target.value)}
          maxLength={500}
          placeholder="Ex.: coloca o pessoal de Bingen em 2 vans"
        />
      </label>

      <button
        type="button"
        onClick={() => void interpretar()}
        disabled={interpretando || aplicando || processando || comando.trim() === ''}
      >
        {interpretando ? 'Interpretando…' : 'Interpretar'}
      </button>
    </div>

    {proposta && (
      <div className="bloco">
        <p>{proposta.resumo}</p>
        <ol>
          {proposta.acoes.map((acao, indice) => (
            <li key={indice}>{descricaoDaAcao(acao)}</li>
          ))}
        </ol>
        <div className="acoes">
          <button
            type="button"
            onClick={() => void aplicarProposta()}
            disabled={interpretando || aplicando || processando}
          >
            {aplicando ? 'Aplicando…' : 'Aplicar'}
          </button>
          <button
            type="button"
            className="perigo"
            onClick={() => setProposta(null)}
            disabled={interpretando || aplicando || processando}
          >
            Descartar
          </button>
        </div>
      </div>
    )}
  </article>
)}
```

Nota: `alocarJogo`, `criarVan`, `criarSpin` e `moverParticipantes` já são importados em `AlocacaoPage.tsx`; adicionar apenas `interpretarComando` e os tipos `CopilotoAcao`/`CopilotoProposta`/`Rota` (este último já importado).

Nota: no `<select>` de Jogo já existente (primeiro `label` do primeiro `formulario`), adicionar `disabled={interpretando || aplicando}` para impedir troca de jogo durante a interpretação/aplicação.

## Data Flow

### Interpretar (sem escrita)

1. Frontend `Interpretar` → `POST /api/jogos/{jogoId}/copiloto/interpretar` com `{ comando }`.
2. `CopilotoController` autentica (`[Authorize]`) e chama `CopilotoService.InterpretarAsync`.
3. Service lê jogo, convocados/participantes, grupos e alocação; pseudonimiza pessoas/grupos (`P#`/`G#`) e veículos (`v#`/`s#`); pseudonimiza o comando.
4. `ILlmProvider.GerarAsync` → `OpenAiCompativelLlmProvider` → `POST {BaseUrl}/chat/completions` (Spec 170).
5. Service extrai o JSON, valida ações e resolve rótulos/refs para GUIDs/refs.
6. Resposta `200 { resumo, acoes }`; nada é gravado.
7. Frontend exibe `resumo` + descrições das ações + botões `Aplicar`/`Descartar`.

### Aplicar (somente após clique em "Aplicar")

1. Frontend percorre `acoes` na ordem:
   - `alocar` → `POST /api/jogos/{id}/alocar`
   - `criarVan` → `POST /api/jogos/{id}/alocacao/vans` (guarda `ref → van.id`)
   - `criarSpin` → `POST /api/jogos/{id}/alocacao/spins` (guarda `ref → spin.id`)
   - `mover` → `POST /api/jogos/{id}/alocacao/mover` com `destinoId` resolvido (GUID existente ou `refs[destinoRef]`)
2. Em sucesso: limpa proposta e chama `recarregar()` (alocação + resumo).
3. Em falha: captura mensagem, limpa proposta, recarrega estado (ignorando falha de reload) e exibe a mensagem no bloco `erro`.

### Erros de interpretação

- Jogo inexistente → 404.
- Comando vazio/ausente (inclusive corpo vazio ou `{}`) → 400 `Informe um comando.`.
- Sem convocados → 400 `Nenhum participante convocado para este jogo.`.
- IA não configurada / falha do provider → 400 (mensagens do Spec 170).
- JSON inválido/sem `acoes` → 400 `Não foi possível interpretar o comando. Tente reformular.`.
- `acoes` vazia → 400 `A IA não propôs nenhuma ação.`.
- Violações de schema → 400 `Proposta de IA inválida: ...` (mensagens de FR-003).

## Data Structures

### Snapshot enviado ao LLM (exemplo)

```json
{
  "jogo": {
    "competicao": "BR-26",
    "adversario": "Vasco",
    "data": "2026-12-20",
    "horarioSaida": "17:00"
  },
  "veiculos": [
    { "ref": "v1", "tipo": "Van", "rota": "Quitandinha", "numero": 1, "ocupacao": 8, "capacidade": 15 },
    { "ref": "s1", "tipo": "Spin", "rota": "Quitandinha", "numero": null, "ocupacao": 2, "capacidade": 6 },
    { "ref": "v2", "tipo": "Van", "rota": "Bingen", "numero": 1, "ocupacao": 5, "capacidade": 15 }
  ],
  "nao_alocados": [
    { "rota": "Quitandinha", "escalados": ["P12"], "pendentes": ["P13"] },
    { "rota": "Bingen", "escalados": [], "pendentes": [] }
  ],
  "pessoas": [
    { "rotulo": "P1", "rota": "Quitandinha", "grupo": "G1" },
    { "rotulo": "P2", "rota": "Bingen", "grupo": null }
  ],
  "grupos": { "G1": 4 }
}
```

### Resposta do LLM (contrato esperado, tolerante)

```json
{
  "resumo": "Move P2 para a Van 1 de Quitandinha.",
  "acoes": [
    { "tipo": "mover", "pessoas": ["P2"], "destino": "Van", "destinoRef": "v1" }
  ]
}
```

### Resposta da API

```json
{
  "resumo": "Move João para a Van 1 de Quitandinha.",
  "acoes": [
    {
      "tipo": "mover",
      "rota": null,
      "ref": null,
      "participanteIds": ["<guid>"],
      "destino": "Van",
      "destinoId": "<guid>",
      "destinoRef": null
    }
  ]
}
```

## File / Module Layout

**Novos:**
- `backend/src/CaronaAlvinegra.Application/Dtos/CopilotoDtos.cs`
- `backend/src/CaronaAlvinegra.Application/Services/CopilotoService.cs`
- `backend/src/CaronaAlvinegra.Api/Controllers/CopilotoController.cs`
- `backend/tests/CaronaAlvinegra.Domain.Tests/CopilotoTests.cs`

**Modificados:**
- `backend/src/CaronaAlvinegra.Api/Program.cs` (`AddScoped<CopilotoService>()`)
- `backend/tests/CaronaAlvinegra.Domain.Tests/TestFakes.cs` (adicionar `Copiloto` ao `CenarioIa` do Spec 170)
- `frontend/src/types/index.ts`
- `frontend/src/api/client.ts`
- `frontend/src/pages/AlocacaoPage.tsx`

## Testing Strategy

| # | Arquivo / teste | Comportamento esperado |
|---|---|---|
| 1 | `dotnet test backend/tests/CaronaAlvinegra.Domain.Tests` | 0 falhas; todos os testes do Spec 170 continuam verdes |
| 2 | `CopilotoTests.InterpretarAsync_JogoInexistente_RetornaNull` | `null` |
| 3 | `CopilotoTests.InterpretarAsync_ComandoVazio_LancaDomainException` | `Informe um comando.` |
| 4 | `CopilotoTests.InterpretarAsync_SemConvocados_LancaDomainException` | `Nenhum participante convocado para este jogo.` |
| 5 | `CopilotoTests.InterpretarAsync_PromptNaoContemNomesReaisNemWhatsApp` | comando com nome real vira `P#` no prompt; nenhum nome/WhatsApp real no prompt |
| 6 | `CopilotoTests.InterpretarAsync_MoverParaVanExistente_ResolveDestinoId` | ação `mover` com `destinoId` da van e `destinoRef` nulo |
| 7 | `CopilotoTests.InterpretarAsync_MoverParaSpinExistente_ResolveDestinoId` | ação `mover` com `destinoId` da spin |
| 8 | `CopilotoTests.InterpretarAsync_CriarVanEMoverViaRef_PropostaValida` | `criarVan` com `ref` seguida de `mover` com `destinoRef` e `destinoId` nulo; ordem preservada |
| 9 | `CopilotoTests.InterpretarAsync_JsonInvalido_LancaDomainException` | `Não foi possível interpretar o comando. Tente reformular.` |
| 10 | `CopilotoTests.InterpretarAsync_AcoesVazias_LancaDomainException` | `A IA não propôs nenhuma ação.` |
| 11 | `CopilotoTests.InterpretarAsync_MarkdownFenceAceito` | JSON entre ```` ```json ```` é aceito |
| 12 | `CopilotoTests.InterpretarAsync_TipoDesconhecido_LancaDomainException` | `Proposta de IA inválida: tipo de ação desconhecido.` |
| 13 | `CopilotoTests.InterpretarAsync_RotaInvalida_LancaDomainException` | rota desconhecida (inclui valor numérico como `"0"`) → `Proposta de IA inválida: rota desconhecida.` |
| 14 | `CopilotoTests.InterpretarAsync_RefInvalida_LancaDomainException` | ref fora do padrão/duplicada/colidente → `Proposta de IA inválida: referência de veículo inválida.` |
| 15 | `CopilotoTests.InterpretarAsync_ParticipanteDesconhecido_LancaDomainException` | `Proposta de IA inválida: participante desconhecido.` |
| 16 | `CopilotoTests.InterpretarAsync_DestinoDesconhecido_LancaDomainException` | destino desconhecido (valor inválido/numérico, ref inexistente, ref criada depois na ordem) → `Proposta de IA inválida: destino desconhecido.` |
| 17 | `CopilotoTests.InterpretarAsync_DestinoIncompativel_LancaDomainException` | ref de tipo errado / `Fora` com `destinoRef` / `Van` sem `destinoRef` → `Proposta de IA inválida: destino incompatível.` |
| 18 | `CopilotoTests.InterpretarAsync_ResumoRestauraRotulos` | `resumo` com `P1`/`G1` sai com nomes reais |
| 19 | `CopilotoTests.InterpretarAsync_NaoAlteraRepositorios` | estado dos repositórios igual antes/depois |
| 20 | `CopilotoTests.InterpretarAsync_EscaladoNaoConvocado_EntraNoMapa` | pessoa não convocada presente em `escalados` entra na seção `pessoas` e no mapa; ação `mover` com o rótulo dela resolve para o GUID |
| 21 | `CopilotoTests.InterpretarAsync_IdSemCadastroNasAlocacoes_OmitidoDoSnapshot` | GUID em `escalados` sem participante no cadastro não aparece no prompt; listas do snapshot só com rótulos |
| 22 | `CopilotoTests.InterpretarAsync_SemResumoECamposExtras_IgnoraExtrasEResumoVazio` | `resumo` ausente vira `""`; campo extra na ação é ignorado |
| 23 | `npm run build` em `frontend/` | exit 0 |

**Helper em `TestFakes.cs`:** adicionar `CopilotoService` ao `CenarioIa`:

```csharp
public CopilotoService Copiloto { get; }

// no construtor:
Copiloto = new CopilotoService(
    Base.Jogos,
    Base.Service,
    Base.Participantes,
    Base.Grupos,
    Base.Convocacoes,
    Llm,
    Pseudonimizador);
```

## Migration / Rollback

- **Sem migração de schema** e sem alteração de entidades do domínio.
- **Rollback:** reverter o commit; nenhum dado é criado pela interpretação. Aplicações já confirmadas pelo Jones permanecem no banco (foram feitas pelos endpoints existentes).
- **Desligamento operacional:** remover `LLM_*` do `.env` desabilita a interpretação (400 `Serviço de IA não configurado.`) sem afetar o restante do sistema.
