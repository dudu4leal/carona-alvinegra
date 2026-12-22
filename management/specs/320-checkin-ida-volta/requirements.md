---
name: checkin-ida-volta
status: verified
references: V19
---

# Spec 320: Check-in de embarque na ida e na volta

## Value Delivery

> **V19: Check-in de ida e de volta**
>
> No **dia do jogo**, o embarque tem dois momentos: a **ida** e a **volta**. A tela `/dia-do-jogo`
> passa a mostrar, para cada pessoa de cada van/spin, **duas colunas — `Ida` e `Volta`** — cada uma
> com o seu botão que marca o embarque **com o horário** (e alterna para desmarcar), exatamente como
> o botão único de hoje. As duas marcações são **independentes** (dá para marcar a volta sem a ida) e
> o título de cada veículo passa a mostrar os **dois contadores** (`Van 1 · 3/15 ida · 1/15 volta`).
> Para isso, `CheckinEmbarque` deixa de ter um único par `Embarcou`/`HorarioCheckin` e passa a ter
> `EmbarcouIda`/`HorarioIda` (renomeados, preservando os dados) e `EmbarcouVolta`/`HorarioVolta`
> (novos) — migração com `RenameColumn` + `AddColumn`, aditiva e reversível. A API de check-in ganha
> o sentido na rota (`.../embarcar/ida|volta`), a fila offline do PWA passa a gravar o sentido, a
> previsão de demanda continua usando a **ida** como rótulo e o **cartão "Check-in" do painel
> Início é removido** (não faz mais sentido).

## Supersessions

| Spec | O que muda |
|---|---|
| 211 (checkin-embarque) | O check-in passa a ser **por sentido (ida/volta)**: `CheckinEmbarque` ganha os campos de volta (os de ida são os atuais renomeados), `CheckinResponse` passa a ter 6 campos, as rotas de marcar/desmarcar ganham `/{sentido}` e a tela `/dia-do-jogo` mostra duas colunas em vez de um botão único. |
| 270 (painel-inicial-e-mobile) | O **cartão "Check-in" do painel Início** (`GET /api/painel` → `checkin`) é **removido** (FR-005). |
| 212 (pwa-offline) | A fila offline de check-ins passa a carregar o `sentido` do item. |
| 230 (previsao-demanda) | O rótulo histórico passa a ser `EmbarcouIda` (mesma semântica de "embarcados" de hoje). |

## Dependencies

| Spec | O que a spec usa |
|---|---|
| 20 (modelo-dominio) | `CheckinEmbarque`, `Jogo`, `Participante` |
| 211 (checkin-embarque) | Entidade, serviço, controller e tela que são estendidos |
| 212 (pwa-offline) | `filaCheckins.ts` (fila local + sincronização) |
| 230 (previsao-demanda) | `PrevisaoDemandaService` (rótulo `EmbarcouIda`) |
| 270 (painel-inicial-e-mobile) | `PainelService`/`PainelDtos`/`InicioPage` (remoção do cartão de check-in) |

## Functional Requirements

### FR-001: Domínio — `CheckinEmbarque` com ida e volta

- [ ] Novo `backend/src/CaronaAlvinegra.Domain/Enums/SentidoEmbarque.cs`:
      `public enum SentidoEmbarque { Ida, Volta }`.
- [ ] `backend/src/CaronaAlvinegra.Domain/Entities/CheckinEmbarque.cs` passa a ter:
      `bool EmbarcouIda`, `DateTime? HorarioIda`, `bool EmbarcouVolta`, `DateTime? HorarioVolta`
      (as duas primeiras **substituem** `Embarcou` e `HorarioCheckin`).
- [ ] Construtores: `CheckinEmbarque(Guid participanteId, Guid jogoId, DateTime horarioIda)` **mantido**
      (cria com `EmbarcouIda = true`, `HorarioIda = horarioIda`, volta `false`/`null`) e **novo**
      `CheckinEmbarque(Guid participanteId, Guid jogoId)` (cria com os dois sentidos `false`/`null`).
- [ ] Métodos: `EmbarcarIda(DateTime horario)`, `DesembarcarIda()`, `EmbarcarVolta(DateTime horario)`,
      `DesembarcarVolta()` — cada `Embarcar*` é **idempotente** (se o sentido já está marcado, **não**
      altera o horário original); cada `Desembarcar*` zera o booleano e o horário do seu sentido,
      sem tocar no outro sentido.
- [ ] `CheckinEmbarqueConfiguration`: `EmbarcouIda` e `EmbarcouVolta` `IsRequired()`; `HorarioIda` e
      `HorarioVolta` opcionais (`timestamp with time zone` por convenção — **L3**). O índice único
      `(ParticipanteId, JogoId)` **permanece** (uma linha por pessoa/jogo).
- [ ] Migração EF `AddCheckinIdaEVolta` (gerada com `dotnet ef migrations add`, prefixo da **L1**):
      - `Up`: `RenameColumn("Embarcou" → "EmbarcouIda")`, `RenameColumn("HorarioCheckin" → "HorarioIda")`,
        `AddColumn<bool>("EmbarcouVolta", nullable: false, defaultValue: false)`,
        `AddColumn<DateTime>("HorarioVolta", type: "timestamp with time zone", nullable: true)`;
      - `Down`: os dois renomes inversos + `DropColumn` de `EmbarcouVolta` e `HorarioVolta`;
      - **nenhum** `Sql(...)`, backfill ou `AlterColumn` de tipo. Os check-ins existentes viram check-ins
        de **ida** (os dados são preservados pelos renomes).
      - Se o gerador emitir `DropColumn` + `AddColumn` em vez de `RenameColumn`, **editar a migração à mão**
        para usar `RenameColumn` (e o `Down` com o rename inverso) — nunca aceitar `Drop`+`Add`, que
        apagaria os check-ins existentes.

### FR-002: Aplicação — `CheckinService` com sentido

- [ ] `MarcarEmbarqueAsync(Guid jogoId, Guid participanteId, SentidoEmbarque sentido)`:
      1. jogo inexistente → `null`; participante inexistente → `null`;
      2. não convocado → `DomainException("Participante não está convocado para este jogo.")` (como hoje);
      3. carrega o check-in do par; se não existir, cria com `new CheckinEmbarque(participanteId, jogoId)` +
         `AddAsync`; se existir, `Update`;
      4. marca **só** o sentido pedido com `DateTime.UtcNow` (`EmbarcarIda(agora)` ou `EmbarcarVolta(agora)`);
      5. `SaveChangesAsync` e devolve `ParaResponse(checkin)`.
- [ ] `DesmarcarEmbarqueAsync(Guid jogoId, Guid participanteId, SentidoEmbarque sentido)`:
      jogo/participante inexistente → `null`; sem registro → `new CheckinResponse(participanteId, jogoId,
      false, null, false, null)` **sem gravar**; com registro → desmarca **só** o sentido pedido +
      `Update` + `SaveChangesAsync`.
- [ ] `ListarAsync(Guid jogoId)` **não muda** (mesma ordenação por `ParticipanteId`).
- [ ] `ParaResponse` devolve os 6 campos (FR-003).

### FR-003: API — rotas com sentido e `CheckinResponse` de 6 campos

- [ ] `backend/src/CaronaAlvinegra.Application/Dtos/CheckinDtos.cs`:
      ```csharp
      public record CheckinResponse(
          Guid ParticipanteId,
          Guid JogoId,
          bool EmbarcouIda,
          DateTime? HorarioIda,
          bool EmbarcouVolta,
          DateTime? HorarioVolta);
      ```
- [ ] `CheckinsController`:
      - `[HttpPost("{participanteId}/embarcar/{sentido}")]`
        `Embarcar(Guid jogoId, Guid participanteId, SentidoEmbarque sentido)`;
      - `[HttpPost("{participanteId}/desembarcar/{sentido}")]`
        `Desembarcar(Guid jogoId, Guid participanteId, SentidoEmbarque sentido)`;
      - as duas continuam devolvendo `NotFound()` para `null` e `Ok(resultado)` caso contrário;
      - `[HttpGet]` continua em `api/jogos/{jogoId}/checkins`.
      - O `sentido` vem da rota e o model binding converte `ida`/`volta` (case-insensitive) para o enum;
        valor inválido → `400` automático.
- [ ] Contrato HTTP: `200` → JSON camelCase `{ participanteId, jogoId, embarcouIda, horarioIda,
      embarcouVolta, horarioVolta }`; `404` (jogo/participante inexistente); `400` (não convocado ou
      sentido inválido); `401` sem token.

### FR-004: Previsão de demanda — rótulo pela ida

- [ ] `PrevisaoDemandaService.MontarObservacoesAsync`: `c.Embarcou` → `c.EmbarcouIda` (o rótulo
      continua sendo "quantas pessoas foram ao jogo").

### FR-005: Painel — remover o cartão "Check-in"

- [ ] `backend/src/CaronaAlvinegra.Application/Dtos/PainelDtos.cs`: remover
      `public record PainelCheckinResponse(...)` e o campo `PainelCheckinResponse Checkin` de
      `PainelResponse`.
- [ ] `PainelService`: remover o campo/parâmetro `CheckinService checkin`, a leitura
      `_checkin.ListarAsync(...)` e o argumento `Checkin:` nos dois `new PainelResponse(...)`.
- [ ] `frontend/src/types/index.ts`: remover `checkin: { embarcados: number; total: number };` de
      `PainelResposta`.
- [ ] `frontend/src/pages/InicioPage.tsx`: remover o componente `Checkin` (função) e o seu uso
      `<Checkin painel={painel} />`; os demais cartões ficam intactos.

### FR-006: Frontend — tipos, client e fila offline

- [ ] `frontend/src/types/index.ts`:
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
- [ ] `frontend/src/api/client.ts`:
      - `export function embarcar(jogoId: string, participanteId: string, sentido: Sentido): Promise<Checkin>`
        → `POST /api/jogos/${jogoId}/checkins/${participanteId}/embarcar/${sentido}`;
      - `export function desembarcar(jogoId: string, participanteId: string, sentido: Sentido): Promise<Checkin>`
        → `POST /api/jogos/${jogoId}/checkins/${participanteId}/desembarcar/${sentido}`.
- [ ] `frontend/src/pwa/filaCheckins.ts`:
      - `ItemFilaCheckin` ganha `sentido: Sentido`;
      - `sincronizarFila` chama `embarcar/desembarcar(jogoId, participanteId, item.sentido ?? 'ida')`
        (itens antigos da fila, gravados antes desta spec, **sem** `sentido`, são tratados como `'ida'`).

### FR-007: Frontend — `/dia-do-jogo` com duas colunas (Ida e Volta)

- [ ] Cada van/spin ganha um **cabeçalho de colunas** antes da lista de pessoas:
      `<li className="embarque-cabecalho"><span>Nome</span><span>Ida</span><span>Volta</span></li>`
      (sem `aria-hidden` — são os rótulos reais das colunas).
- [ ] Cada pessoa vira uma linha `<li className="embarque-linha">` com três células:
      1. `<span className="embarque-nome">{nome}{responsavel ? ' (Resp)' : ''}</span>`;
      2. botão da **ida** (`sentido = 'ida'`);
      3. botão da **volta** (`sentido = 'volta'`).
      Cada botão tem `type="button"`, `aria-pressed={embarcou}`,
      `aria-label={`${nome(participanteId)} — ${sentido}`}`, `disabled={ocupado}`,
      `className` com `embarque-pessoa` + `embarcado` quando marcado + `pendente` quando há item na
      fila; o conteúdo é `<span className="embarque-marca">` com `'Embarcar'` (livre), `'Pendente'`
      (na fila) ou `<Icone nome="embarque" tamanho={16} /> Embarcou HH:mm` (marcado), com o horário do
      respectivo sentido (`horarioIda` / `horarioVolta`) em `pt-BR` `HH:mm`.
- [ ] Estado efetivo por **(participante, sentido)**:
      - `pendentePorParticipante` passa a ser indexado por `` `${participanteId}|${sentido}` `` (item da
        fila do jogo atual com aquele sentido);
      - `estadoEfetivo(participanteId, sentido)` devolve `{ embarcou, pendente }` olhando o item da
        fila primeiro (se existir) e, senão, `checkins[participanteId]?.embarcouIda` /
        `embarcouVolta`;
      - `alternar(participanteId, sentido)` usa e grava o **sentido** na fila (`enfileirar`/`embarcar`/
        `desembarcar`) e atualiza `checkins[participanteId]` com a resposta.
- [ ] Contadores do título de cada veículo (os dois, com o mesmo denominador `ocupacao`):
      - van: `Van {indice + 1} · {ida}/{ocupacao} ida · {volta}/{ocupacao} volta`;
      - spin: `Spin · {ida}/{ocupacao} ida · {volta}/{ocupacao} volta`;
      - `embarcados(participanteIds, sentido)` conta pelo `estadoEfetivo(..., sentido)`.
- [ ] As duas marcações são **independentes**: o botão da volta nunca fica desabilitado por falta da ida.

### FR-008: CSS do embarque

- [ ] `frontend/src/index.css`, só no bloco `/* ---------- Dia do jogo ---------- */`:
      - `.embarque-linha { display: grid; grid-template-columns: minmax(0, 1fr) auto auto; align-items: center; gap: 0.5rem; }`
      - `.embarque-cabecalho { display: grid; grid-template-columns: minmax(0, 1fr) auto auto; gap: 0.5rem; padding: 0 0.85rem; font-size: 0.72rem; font-weight: 700; letter-spacing: 0.04em; text-transform: uppercase; color: var(--ink-muted); }`
      - `.embarque-cabecalho span:not(:first-child) { min-width: 6.5rem; text-align: center; }`
      - `.embarque-pessoa`: **remover** `width: 100%`, **acrescentar** `justify-content: center;`
        (o botão passa a ser uma célula da grade, não a linha inteira).
      - Nenhuma outra regra existente é alterada.
- [ ] Teto de CSS mantido (**28.672 bytes** minificado / **7.168 bytes** gzip).

### FR-009: Testes

- [ ] `CheckinEmbarqueTests` (atualizado): construtor com horário marca a **ida**; `EmbarcarIda`
      idempotente (mantém o horário); `DesembarcarIda` zera só a ida; `EmbarcarVolta`/`DesembarcarVolta`
      idempotentes/zeram só a volta; o construtor vazio deixa os dois sentidos `false`/`null`;
      marcar a volta **não** altera a ida (e vice-versa).
- [ ] `CheckinServiceTests` (atualizado): as chamadas passam a informar o sentido (`SentidoEmbarque.Ida`
      onde era o comportamento antigo); asserções nos campos novos (`EmbarcouIda`/`HorarioIda`);
      novos casos: marcar ida e depois volta mantém os dois horários; desmarcar a ida mantém a volta;
      desmarcar sem registro devolve os 6 campos falsos/nulos sem gravar.
- [ ] `PainelServiceTests`: remover o teste `Checkin_ContaEmbarcados`, as asserções sobre
      `painel.Checkin` e o argumento `new CheckinService(...)` do `CenarioPainel`.

## Non-Functional Requirements

### NFR-001: Backend — build e testes

- [ ] `dotnet build backend/CaronaAlvinegra.sln` (prefixo da **L1**) com **0 erros e 0 avisos**.
- [ ] `dotnet test` com **100%** dos testes passando (incluindo os novos de FR-009).

### NFR-002: Frontend — build e tipos

- [ ] `npm run build` (= `tsc --noEmit && vite build`) com exit 0.

### NFR-003: CSS dentro do teto

- [ ] CSS compilado `≤ 28.672 bytes` minificado e `≤ 7.168 bytes` gzip (base atual: 26.800 / 5.969).

### NFR-004: Migração aditiva e reversível

- [ ] A migração só renomeia duas colunas e adiciona duas (`EmbarcouVolta` com default `false`,
      `HorarioVolta` nullable) — **sem perda de dados**; `Down` reverte renomes e remove as colunas novas.
- [ ] Teste local obrigatório antes de qualquer push: `docker compose up -d --build backend` aplica a
      migração no Postgres local; conferir `\d "CheckinsEmbarque"` (colunas novas/renomeadas) e que um
      check-in antigo continua com `EmbarcouIda = true` e `HorarioIda` preenchido.

## Constraints

- DDD tático: domínio sem dependências externas; regra de ida/volta vive na entidade.
- Nenhuma dependência nova (backend ou frontend); nenhuma alteração no predictor.
- Nomes JSON em camelCase (`embarcouIda`, `horarioIda`, `embarcouVolta`, `horarioVolta`).
- A rota do ASP.NET liga `{sentido}` ao enum `SentidoEmbarque` (aceita `ida`/`volta`, case-insensitive).

## Out of Scope

- Terceiro momento de embarque ou embarque por trecho/rota.
- Bloquear a volta enquanto a ida não foi marcada (as duas são independentes).
- Relatórios/listas oficiais com os horários de ida/volta.
- Alterar a lista oficial (Spec 80) ou o Biriba/copiloto (Specs 180/190/200).
- Coluna nova no banco para representar o sentido (a modelagem é uma linha por pessoa/jogo com dois pares).
- Recriar o cartão de check-in no painel Início.

## Edge Cases & Error States

- **Check-in legado** (linha anterior à migração) → vira `EmbarcouIda = true` com o `HorarioIda`
  preservado e `EmbarcouVolta = false`; aparece como "Embarcou HH:mm" na coluna Ida.
- **Marcar a volta sem a ida** → permitido; a linha fica `EmbarcouVolta = true` / `EmbarcouIda = false`.
- **Marcar de novo o mesmo sentido** → idempotente: mantém o horário original.
- **Desmarcar um sentido** → zera só aquele sentido (o outro permanece).
- **Desmarcar sem registro** → `200` com os seis campos falsos/nulos, sem criar linha.
- **Item antigo na fila offline** (sem `sentido`) → tratado como `'ida'` na sincronização.
- **Dois sentidos pendentes para a mesma pessoa** → a fila guarda dois itens (`ida` e `volta`) e cada
  botão mostra `Pendente` de forma independente.
- **`sentido` inválido na URL** → `400` (model binding do enum).
- **Jogo/participante inexistente** → `404`.
- **Não convocado** → `400` `Participante não está convocado para este jogo.`.
- **Sem token / token expirado** → `401` (interceptor do client limpa o token e vai para `/login`).
- **Painel sem o campo `checkin`** → `GET /api/painel` não devolve mais `checkin`; a tela Início não
  referencia mais o campo.
