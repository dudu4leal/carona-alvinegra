# Spec 320: Check-in de embarque na ida e na volta — Design

## Design Approach

Uma linha de `CheckinEmbarque` por (participante, jogo) — como hoje — passa a carregar **dois pares**
de estado: `EmbarcouIda`/`HorarioIda` (os campos atuais, **renomeados**) e
`EmbarcouVolta`/`HorarioVolta` (novos). O serviço e a API ganham um parâmetro `SentidoEmbarque`
(`Ida`/`Volta`), a tela `/dia-do-jogo` mostra duas colunas (Ida/Volta) com um botão cada, a fila
offline grava o sentido e o cartão "Check-in" do painel Início é removido.

```
┌─ BACKEND ────────────────────────────────────────────────────────────────────────────┐
│ Domain: SentidoEmbarque { Ida, Volta }                                                │
│         CheckinEmbarque: EmbarcouIda/HorarioIda  +  EmbarcouVolta/HorarioVolta        │
│ Infra:  CheckinEmbarqueConfiguration (4 propriedades) + migration AddCheckinIdaEVolta  │
│ App:    CheckinService.Marcar/DesmarcarEmbarqueAsync(jogoId, participanteId, sentido)  │
│         PrevisaoDemandaService → EmbarcouIda                                           │
│         PainelService/Dtos → SEM o campo/record Checkin                                │
│ API:    POST api/jogos/{jogoId}/checkins/{participanteId}/embarcar/{sentido}           │
│         POST api/jogos/{jogoId}/checkins/{participanteId}/desembarcar/{sentido}        │
└──────────────────────────────────────────────────────────────────────────────────────┘
                                    │ JSON 6 campos (camelCase)
                                    ▼
┌─ FRONTEND ───────────────────────────────────────────────────────────────────────────┐
│ types: Sentido = 'ida' | 'volta'; Checkin { …, embarcouIda, horarioIda, embarcouVolta, horarioVolta }
│ client: embarcar/desembarcar(jogoId, participanteId, sentido)                          │
│ pwa/filaCheckins: ItemFilaCheckin.sentido (+ legado sem sentido → 'ida')                │
│ DiaDoJogoPage: cabeçalho Nome|Ida|Volta + linha com 2 botões + 2 contadores por veículo │
│ InicioPage: cartão Check-in REMOVIDO                                                    │
│ index.css: .embarque-linha / .embarque-cabecalho; .embarque-pessoa sem width:100%       │
└──────────────────────────────────────────────────────────────────────────────────────┘
```

## Architecture Decisions

**DA-001 — Dois pares de campos na mesma linha (não duas linhas com `Sentido`).**
Mantém o índice único `(ParticipanteId, JogoId)`, o `Record<participanteId, Checkin>` da tela e o
`GET /checkins` devolvendo uma linha por pessoa. A alternativa (coluna `Sentido` + índice único
triplo) exigiria recriar índice e agrupar por pessoa no frontend — mais peças para o mesmo
resultado (KISS).

**DA-002 — Renomear os campos atuais (`Embarcou` → `EmbarcouIda`, `HorarioCheckin` → `HorarioIda`).**
`RenameColumn` preserva os dados: todo check-in existente vira check-in de **ida** (a semântica
atual). `EmbarcouVolta` nasce `false` (default) e `HorarioVolta` `null`.

**DA-003 — Construtor antigo mantido.**
`CheckinEmbarque(participanteId, jogoId, DateTime horarioIda)` continua existindo (marca a ida) —
os testes e fixtures que já o usam (`CheckinEmbarqueTests`, `CheckinServiceTests`,
`ConvocacaoServiceTests`, `CopilotoTests`, `PainelServiceTests`, `PrevisaoDemandaServiceTests`)
seguem compilando. O construtor vazio `(participanteId, jogoId)` é novo, para o serviço criar a
linha antes de marcar o sentido pedido.

**DA-004 — `sentido` como segmento da rota.**
`.../embarcar/ida` e `.../embarcar/volta`. O model binding do ASP.NET Core converte o segmento para
`SentidoEmbarque` (case-insensitive) e devolve `400` sozinho para valor inválido — sem parsing manual.

**DA-005 — Painel sem check-in.**
A pedido do dono do produto, o cartão "Check-in" do Início não faz mais sentido com ida e volta.
Sai o campo `Checkin` de `PainelResponse`, o record `PainelCheckinResponse`, a dependência
`CheckinService` do `PainelService` e o componente `Checkin` da `InicioPage`.

**DA-006 — Previsão continua pela ida.**
`PrevisaoDemandaService` troca `c.Embarcou` por `c.EmbarcouIda` — o rótulo histórico segue sendo
"quantas pessoas foram ao jogo".

**DA-007 — Fila offline com sentido.**
`ItemFilaCheckin.sentido` é gravado em todo item novo; itens antigos (sem o campo) são sincronizados
como `'ida'` (`item.sentido ?? 'ida'`), mantendo a fila que já estiver no `localStorage` funcional.
A pendência é indexada por `` `${participanteId}|${sentido}` `` (a mesma pessoa pode ter ida e volta
pendentes).

## Component / Module Breakdown

### `backend/src/CaronaAlvinegra.Domain/Enums/SentidoEmbarque.cs` (novo)

```csharp
namespace CaronaAlvinegra.Domain.Enums;

public enum SentidoEmbarque
{
    Ida,
    Volta
}
```

### `backend/src/CaronaAlvinegra.Domain/Entities/CheckinEmbarque.cs` (modificado)

```csharp
namespace CaronaAlvinegra.Domain.Entities;

public class CheckinEmbarque
{
    public Guid Id { get; private set; }
    public Guid ParticipanteId { get; private set; }
    public Guid JogoId { get; private set; }
    public bool EmbarcouIda { get; private set; }
    public DateTime? HorarioIda { get; private set; }
    public bool EmbarcouVolta { get; private set; }
    public DateTime? HorarioVolta { get; private set; }

    private CheckinEmbarque() { }

    public CheckinEmbarque(Guid participanteId, Guid jogoId, DateTime horarioIda)
        : this(participanteId, jogoId)
    {
        EmbarcouIda = true;
        HorarioIda = horarioIda;
    }

    public CheckinEmbarque(Guid participanteId, Guid jogoId)
    {
        Id = Guid.NewGuid();
        ParticipanteId = participanteId;
        JogoId = jogoId;
    }

    public void EmbarcarIda(DateTime horario)
    {
        if (EmbarcouIda)
            return;

        EmbarcouIda = true;
        HorarioIda = horario;
    }

    public void DesembarcarIda()
    {
        EmbarcouIda = false;
        HorarioIda = null;
    }

    public void EmbarcarVolta(DateTime horario)
    {
        if (EmbarcouVolta)
            return;

        EmbarcouVolta = true;
        HorarioVolta = horario;
    }

    public void DesembarcarVolta()
    {
        EmbarcouVolta = false;
        HorarioVolta = null;
    }
}
```

### `backend/src/CaronaAlvinegra.Infrastructure/Data/Configurations/CheckinEmbarqueConfiguration.cs` (modificado)

```csharp
builder.Property(c => c.EmbarcouIda).IsRequired();
builder.Property(c => c.HorarioIda);
builder.Property(c => c.EmbarcouVolta).IsRequired();
builder.Property(c => c.HorarioVolta);
```

(o índice único `(ParticipanteId, JogoId)` e as FKs ficam como estão.)

### `backend/src/CaronaAlvinegra.Infrastructure/Migrations/<ts>_AddCheckinIdaEVolta.cs` (novo, gerado)

```bash
dotnet ef migrations add AddCheckinIdaEVolta \
  --project backend/src/CaronaAlvinegra.Infrastructure \
  --startup-project backend/src/CaronaAlvinegra.Api
```

Esperado no `Up` (nesta ordem): `RenameColumn("Embarcou" → "EmbarcouIda")`,
`RenameColumn("HorarioCheckin" → "HorarioIda")`,
`AddColumn<bool>("EmbarcouVolta", nullable: false, defaultValue: false)`,
`AddColumn<DateTime>("HorarioVolta", type: "timestamp with time zone", nullable: true)`.
`Down`: renomes inversos + `DropColumn` das duas novas. **Sem** `Sql(...)`/backfill/`AlterColumn`.
O `.Designer.cs` e o `ApplicationDbContextModelSnapshot.cs` entram no commit.

> **Se o gerador não detectar o rename:** o `MigrationsModelDiffer` decide o rename por heurística
> (coluna removida + coluna nova do mesmo tipo/nulabilidade). Se ele emitir
> `DropColumn("Embarcou")` + `AddColumn("EmbarcouIda")` (o mesmo para `Horario*`), **corrigir o
> arquivo gerado à mão** trocando o par por `migrationBuilder.RenameColumn(name: "Embarcou",
> table: "CheckinsEmbarque", newName: "EmbarcouIda")` (e o inverso no `Down`) — `Drop`+`Add`
> apagaria todos os check-ins existentes.

### `backend/src/CaronaAlvinegra.Application/Dtos/CheckinDtos.cs` (modificado)

```csharp
namespace CaronaAlvinegra.Application.Dtos;

public record CheckinResponse(
    Guid ParticipanteId,
    Guid JogoId,
    bool EmbarcouIda,
    DateTime? HorarioIda,
    bool EmbarcouVolta,
    DateTime? HorarioVolta);
```

### `backend/src/CaronaAlvinegra.Application/Services/CheckinService.cs` (modificado)

```csharp
public async Task<CheckinResponse?> MarcarEmbarqueAsync(
    Guid jogoId, Guid participanteId, SentidoEmbarque sentido)
{
    if (await _jogos.GetByIdAsync(jogoId) is null)
        return null;

    if (await _participantes.GetByIdAsync(participanteId) is null)
        return null;

    if (!await _convocacoes.ExistsAsync(jogoId, participanteId))
        throw new DomainException("Participante não está convocado para este jogo.");

    var checkin = await _checkins.GetByParticipanteJogoAsync(participanteId, jogoId);
    var agora = DateTime.UtcNow;

    if (checkin is null)
    {
        checkin = new CheckinEmbarque(participanteId, jogoId);
        await _checkins.AddAsync(checkin);
    }
    else
    {
        _checkins.Update(checkin);
    }

    if (sentido == SentidoEmbarque.Ida)
        checkin.EmbarcarIda(agora);
    else
        checkin.EmbarcarVolta(agora);

    await _checkins.SaveChangesAsync();

    return ParaResponse(checkin);
}

public async Task<CheckinResponse?> DesmarcarEmbarqueAsync(
    Guid jogoId, Guid participanteId, SentidoEmbarque sentido)
{
    if (await _jogos.GetByIdAsync(jogoId) is null)
        return null;

    if (await _participantes.GetByIdAsync(participanteId) is null)
        return null;

    var checkin = await _checkins.GetByParticipanteJogoAsync(participanteId, jogoId);

    if (checkin is null)
        return new CheckinResponse(participanteId, jogoId, false, null, false, null);

    if (sentido == SentidoEmbarque.Ida)
        checkin.DesembarcarIda();
    else
        checkin.DesembarcarVolta();

    _checkins.Update(checkin);
    await _checkins.SaveChangesAsync();

    return ParaResponse(checkin);
}

private static CheckinResponse ParaResponse(CheckinEmbarque checkin) =>
    new(
        checkin.ParticipanteId,
        checkin.JogoId,
        checkin.EmbarcouIda,
        checkin.HorarioIda,
        checkin.EmbarcouVolta,
        checkin.HorarioVolta);
```

`ListarAsync` **não muda**. Adicionar `using CaronaAlvinegra.Domain.Enums;`.

### `backend/src/CaronaAlvinegra.Api/Controllers/CheckinsController.cs` (modificado)

```csharp
[HttpPost("{participanteId}/embarcar/{sentido}")]
public async Task<ActionResult<CheckinResponse>> Embarcar(
    Guid jogoId, Guid participanteId, SentidoEmbarque sentido)
{
    var resultado = await _service.MarcarEmbarqueAsync(jogoId, participanteId, sentido);
    return resultado is null ? NotFound() : Ok(resultado);
}

[HttpPost("{participanteId}/desembarcar/{sentido}")]
public async Task<ActionResult<CheckinResponse>> Desembarcar(
    Guid jogoId, Guid participanteId, SentidoEmbarque sentido)
{
    var resultado = await _service.DesmarcarEmbarqueAsync(jogoId, participanteId, sentido);
    return resultado is null ? NotFound() : Ok(resultado);
}
```

`[HttpGet]` fica como está. Adicionar `using CaronaAlvinegra.Domain.Enums;`.

### `backend/src/CaronaAlvinegra.Application/Dtos/PainelDtos.cs` (modificado)

Remover `public record PainelCheckinResponse(int Embarcados, int Total);` e o campo
`PainelCheckinResponse Checkin` de `PainelResponse`.

### `backend/src/CaronaAlvinegra.Application/Services/PainelService.cs` (modificado)

- remover o campo `private readonly CheckinService _checkin;` e o parâmetro `CheckinService checkin`
  do construtor (e a atribuição);
- remover `var checkins = await _checkin.ListarAsync(proximo.Id) ...;`;
- remover a linha `Checkin: new PainelCheckinResponse(0, 0),` do retorno antecipado (sem próximo jogo)
  e a linha `Checkin: new PainelCheckinResponse(checkins.Count(c => c.Embarcou), convocados.Count),`
  do retorno normal.

### `backend/src/CaronaAlvinegra.Application/Services/PrevisaoDemandaService.cs` (modificado)

```csharp
var embarcados = doJogo.Count(c =>
    c.EmbarcouIda &&
    rotaPorParticipante.TryGetValue(c.ParticipanteId, out var rotaParticipante) &&
    rotaParticipante == rota);
```

### `backend/tests/CaronaAlvinegra.Domain.Tests/CheckinEmbarqueTests.cs` (modificado)

Renomear as asserções para `EmbarcouIda`/`HorarioIda` e chamar `EmbarcarIda`/`DesembarcarIda`; novos
casos: `EmbarcarVolta`/`DesembarcarVolta` (idempotência e limpeza isoladas); construtor vazio
(`EmbarcouIda == false`, `HorarioIda == null`, `EmbarcouVolta == false`, `HorarioVolta == null`);
`DesembarcarIda` não mexe na volta; `DesmarcarVolta` não mexe na ida.

### `backend/tests/CaronaAlvinegra.Domain.Tests/CheckinServiceTests.cs` (modificado)

- todas as chamadas `MarcarEmbarqueAsync(jogoId, participanteId)` → `(jogoId, participanteId,
  SentidoEmbarque.Ida)` (e o mesmo para `DesmarcarEmbarqueAsync`);
- asserções `Embarcou`/`HorarioCheckin` → `EmbarcouIda`/`HorarioIda`;
- novos casos: marcar ida e depois volta mantém `HorarioIda` e preenche `HorarioVolta`; desmarcar a
  ida mantém a volta marcada; desmarcar sem registro devolve `EmbarcouIda/Volta == false` e
  `HorarioIda/Volta == null` sem gravar.

### `backend/tests/CaronaAlvinegra.Domain.Tests/PainelServiceTests.cs` (modificado)

- `CenarioPainel.Service` deixa de passar `new CheckinService(...)` ao `PainelService`;
- remover o teste `Checkin_ContaEmbarcados` e as duas asserções
  `Assert.Equal(new { Embarcados = 0, Total = 0 }, new { painel.Checkin.Embarcados, painel.Checkin.Total });`.

### `frontend/src/types/index.ts` (modificado)

```ts
export type Sentido = 'ida' | 'volta';

export interface Checkin {
  participanteId: string;
  jogoId: string;
  embarcouIda: boolean;
  horarioIda: string | null;
  embarcouVolta: boolean;
  horarioVolta: string | null;
}
```

e remover `checkin: { embarcados: number; total: number };` de `PainelResposta`.

### `frontend/src/api/client.ts` (modificado)

```ts
export function embarcar(jogoId: string, participanteId: string, sentido: Sentido): Promise<Checkin> {
  return api
    .post<Checkin>(`/api/jogos/${jogoId}/checkins/${participanteId}/embarcar/${sentido}`)
    .then((response) => response.data);
}

export function desembarcar(jogoId: string, participanteId: string, sentido: Sentido): Promise<Checkin> {
  return api
    .post<Checkin>(`/api/jogos/${jogoId}/checkins/${participanteId}/desembarcar/${sentido}`)
    .then((response) => response.data);
}
```

(importar `Sentido` no bloco de tipos.)

### `frontend/src/pwa/filaCheckins.ts` (modificado)

- `ItemFilaCheckin` ganha `sentido: Sentido` (importar o tipo);
- em `sincronizarFila`:
  ```ts
  const sentido = item.sentido ?? 'ida';
  const resposta =
    item.acao === 'embarcar'
      ? await embarcar(item.jogoId, item.participanteId, sentido)
      : await desembarcar(item.jogoId, item.participanteId, sentido);
  ```

### `frontend/src/pages/DiaDoJogoPage.tsx` (modificado)

- import: acrescentar `Sentido` ao `import type { Alocacao, Checkin, Jogo, Participante, Rota } from '../types';`.
- `pendentePorParticipante` passa a indexar por `` `${item.participanteId}|${item.sentido ?? 'ida'}` ``
  (itens legados da fila, sem `sentido`, contam como `'ida'` também na UI);
- `estadoEfetivo(participanteId, sentido)` e `horarioDe(participanteId, sentido)` (novo) leem
  `embarcouIda/horarioIda` ou `embarcouVolta/horarioVolta` conforme o sentido, com o item de fila do
  par tendo prioridade;
- `alternar(participanteId, sentido)` (o corpo atual ganha o `sentido`; o `salvandoId`/`ocupado`
  continuam globais):

```tsx
async function alternar(participanteId: string, sentido: Sentido) {
  const alvo = jogoId;

  if (!alvo || ocupado) {
    return;
  }

  const { embarcou, pendente } = estadoEfetivo(participanteId, sentido);
  const acao: ItemFilaCheckin['acao'] = embarcou ? 'desembarcar' : 'embarcar';
  const item = {
    id: novoId(),
    jogoId: alvo,
    participanteId,
    sentido,
    acao,
    criadoEm: new Date().toISOString(),
  };

  if (pendente) {
    enfileirar(item);
    setFila(lerFila());
    setErro('');

    if (navigator.onLine) {
      void executarFlush();
    }

    return;
  }

  setSalvandoId(participanteId);

  try {
    const resposta =
      acao === 'embarcar'
        ? await embarcar(alvo, participanteId, sentido)
        : await desembarcar(alvo, participanteId, sentido);

    if (jogoAtualRef.current === alvo) {
      setCheckins((atual) => ({ ...atual, [participanteId]: resposta }));
      setErro('');
    }
  } catch (error) {
    if (axios.isAxiosError(error) && !error.response) {
      enfileirar(item);
      setFila(lerFila());

      if (navigator.onLine) {
        void executarFlush();
      }

      return;
    }

    if (jogoAtualRef.current === alvo) {
      setErro(apiErrorMessage(error));
    }
  } finally {
    setSalvandoId(null);
  }
}
```
- `embarcados(participanteIds, sentido)` para os dois contadores;
- `renderBotao(participanteId, sentido)` (substitui `renderPessoa`) devolve o `<button>` com
  `aria-label={`${nome(participanteId)} — ${sentido}`}`, `aria-pressed`, `disabled={ocupado}` e o
  texto `Embarcar` / `Pendente` / `Embarcou HH:mm`;
- cada lista (`van.participanteIds` / `spin.participanteIds`) passa a renderizar:
  ```tsx
  <ul className="embarque-lista">
    <li className="embarque-cabecalho">
      <span>Nome</span>
      <span>Ida</span>
      <span>Volta</span>
    </li>
    {ids.map((participanteId) => (
      <li key={participanteId} className="embarque-linha">
        <span className="embarque-nome">
          {nome(participanteId)}
          {responsavel ? ' (Resp)' : ''}
        </span>
        {renderBotao(participanteId, 'ida')}
        {renderBotao(participanteId, 'volta')}
      </li>
    ))}
  </ul>
  ```
  (no spin, `responsavel` é sempre `false`);
- títulos:
  - `Van {indice + 1} · {embarcados(van.participanteIds, 'ida')}/{van.ocupacao} ida · {embarcados(van.participanteIds, 'volta')}/{van.ocupacao} volta`
  - `Spin · {embarcados(spin.participanteIds, 'ida')}/{spin.ocupacao} ida · {embarcados(spin.participanteIds, 'volta')}/{spin.ocupacao} volta`

### `frontend/src/pages/InicioPage.tsx` (modificado)

remover a função `Checkin` (componente do cartão) e o seu uso `<Checkin painel={painel} />`.
`Icone`/`BarraProgresso` continuam usados pelos outros cartões.

### `frontend/src/index.css` (modificado — bloco "Dia do jogo")

```css
.embarque-linha {
  display: grid;
  grid-template-columns: minmax(0, 1fr) auto auto;
  align-items: center;
  gap: 0.5rem;
}

.embarque-cabecalho {
  display: grid;
  grid-template-columns: minmax(0, 1fr) auto auto;
  gap: 0.5rem;
  padding: 0 0.85rem;
  font-size: 0.72rem;
  font-weight: 700;
  letter-spacing: 0.04em;
  text-transform: uppercase;
  color: var(--ink-muted);
}

.embarque-cabecalho span:not(:first-child) {
  min-width: 6.5rem;
  text-align: center;
}
```

e em `.embarque-pessoa`: **remover** `width: 100%;` e **acrescentar** `justify-content: center;`.
Nenhuma outra regra é tocada.

## Data Flow

```
tela /dia-do-jogo
  GET /api/jogos/{id}/alocacao · /api/participantes · /api/jogos/{id}/checkins
      → checkins[participanteId] = { embarcouIda, horarioIda, embarcouVolta, horarioVolta }

clique no botão da coluna Ida (ou Volta)
  estadoEfetivo(id, sentido) → marca/desmarca
      ├─ online  → POST .../embarcar/{sentido} | .../desembarcar/{sentido}
      │               → substitui checkins[participanteId] pela resposta (6 campos)
      └─ offline → enfileira { jogoId, participanteId, sentido, acao }
                     → ao voltar online: sincronizarFila() → POST .../{sentido}
```

## Data Structures

| Camada | Estrutura |
|---|---|
| Enum | `SentidoEmbarque { Ida, Volta }` |
| Entidade | `CheckinEmbarque { Id, ParticipanteId, JogoId, EmbarcouIda, HorarioIda, EmbarcouVolta, HorarioVolta }` |
| DTO | `CheckinResponse(ParticipanteId, JogoId, EmbarcouIda, HorarioIda, EmbarcouVolta, HorarioVolta)` |
| TS | `Sentido = 'ida' \| 'volta'`; `Checkin { participanteId, jogoId, embarcouIda, horarioIda, embarcouVolta, horarioVolta }` |
| Fila | `ItemFilaCheckin { id, jogoId, participanteId, sentido, acao, criadoEm }` |

## File / Module Layout

**Novos:** `Domain/Enums/SentidoEmbarque.cs`, `Infrastructure/Migrations/<ts>_AddCheckinIdaEVolta.cs`
(+ `.Designer.cs`), `management/specs/320-checkin-ida-volta/{requirements,design,task}.md`.

**Modificados (backend):** `Domain/Entities/CheckinEmbarque.cs`,
`Infrastructure/Data/Configurations/CheckinEmbarqueConfiguration.cs`,
`Infrastructure/Migrations/ApplicationDbContextModelSnapshot.cs`, `Application/Dtos/CheckinDtos.cs`,
`Application/Dtos/PainelDtos.cs`, `Application/Services/CheckinService.cs`,
`Application/Services/PainelService.cs`, `Application/Services/PrevisaoDemandaService.cs`,
`Api/Controllers/CheckinsController.cs`, `Domain.Tests/CheckinEmbarqueTests.cs`,
`Domain.Tests/CheckinServiceTests.cs`, `Domain.Tests/PainelServiceTests.cs`.

**Modificados (frontend):** `src/types/index.ts`, `src/api/client.ts`, `src/pwa/filaCheckins.ts`,
`src/pages/DiaDoJogoPage.tsx`, `src/pages/InicioPage.tsx`, `src/index.css`.

**Modificados (docs):** `management/vision.md`, `management/roadmap.md`.

**Não modificados:** `predictor/**`, `ListaOficialService`, `CopilotoService` (não usa check-in),
`ConvocacaoService` (remove o `CheckinEmbarque` do par — a entidade continua sendo uma linha por
pessoa/jogo), `device`/PWA service worker.

## Error Handling

| Situação | Comportamento |
|---|---|
| jogo/participante inexistente | `404` (serviço devolve `null`) |
| não convocado | `400` `Participante não está convocado para este jogo.` |
| `{sentido}` inválido na URL | `400` (model binding do enum) |
| desmarcar sem registro | `200` com os 6 campos `false`/`null`, sem gravar |
| rede cai ao marcar | item vai para a fila offline com `sentido`; botão mostra `Pendente` |
| item de fila legado (sem `sentido`) | sincroniza como `'ida'` |
| 400 na sincronização | item removido da fila e mensagem no `.erro` (como hoje) |

## Testing Strategy

1. `dotnet build` (L1) → 0 erros / 0 avisos; `dotnet test` → 100% (novos casos de ida/volta em
   `CheckinEmbarqueTests` e `CheckinServiceTests`).
2. `npm run build` (frontend) → exit 0; medir CSS (`wc -c` e `gzip -c … | wc -c`) contra o teto
   28.672 / 7.168.
3. **Smoke local com a migração** (`docker compose up -d --build backend frontend`):
   - conferir no Postgres: `\d "CheckinsEmbarque"` com `EmbarcouIda`, `HorarioIda`, `EmbarcouVolta`,
     `HorarioVolta`; conferir que um check-in anterior à migração ficou com `EmbarcouIda = true` e
     `HorarioIda` preenchido;
   - pela API: marcar ida → `embarcouIda: true` + `horarioIda`; marcar volta → os dois pares
     preenchidos; desmarcar a ida → `embarcouIda: false`, volta intacta; `GET /api/painel` **sem** o
     campo `checkin`; `POST .../embarcar/xyz` → `400`.
   - na tela: duas colunas por pessoa (Nome | Ida | Volta), contadores `3/15 ida · 1/15 volta`,
     cartão "Check-in" ausente do Início, viewport ≤ 640px sem rolagem horizontal.

## Migration / Rollback

- **Up:** 2 `RenameColumn` + 2 `AddColumn` (um com default `false`, outro nullable) — sem perda de
  dados, sem índice novo.
- **Down:** renomes inversos + `DropColumn` (`EmbarcouVolta`, `HorarioVolta`) — a ida continua
  preservada.
- **Rollback operacional:** redeploy do build anterior do backend (o código antigo lê `Embarcou` e
  `HorarioCheckin`, que só existem se a migração for revertida com `dotnet ef database update
  <migração-anterior>`). Ordem: reverter banco e código juntos.
