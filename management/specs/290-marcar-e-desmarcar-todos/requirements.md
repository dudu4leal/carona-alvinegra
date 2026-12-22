---
name: marcar-e-desmarcar-todos
status: audited
references: V16
---

# Spec 290: Ações em lote — marcar e desmarcar todos

## Value Delivery

> **V16: Ações em lote: marcar e desmarcar todos**
>
> Nas telas de **Participantes do jogo** (`/jogos/:id/participantes`) e **Pagamentos** (`/pagamentos`)
> o Jones ganha botões de **marcar todos** e **desmarcar todos** para operar em lote sobre a **lista
> visível** (respeitando a busca): convocar/desconvocar os participantes visíveis e marcar/desmarcar
> como pago os convocados visíveis. Cada botão mostra a contagem de itens elegíveis
> (`Marcar todos (12)`), pede confirmação e executa a ação inteira em **uma única requisição**, via
> endpoints em lote novos (`POST .../participantes/remover`,
> `POST .../pagamentos/marcar-pago`, `POST .../pagamentos/desmarcar-pago`; convocar em lote já
> existia). As regras de negócio continuam no backend: quem já pagou **não** é desconvocado (fica e é
> informado no aviso: `N mantidos porque já pagaram`), o reembolso de 48 h segue calculado no servidor
> e aparece no aviso do desmarcar, e os endpoints individuais existentes permanecem intactos. É uma
> ferramenta de produtividade para testar com milhares de pessoas sem tocar no `Alocador`, no schema
> ou nas regras 12/15/6.

**Problema:** marcar/desmarcar pessoa a pessoa não escala para testes com 1000+ participantes (o
`JogoParticipantesPage` lista todos os participantes do cadastro; `PagamentosPage` lista todos os
convocados). O backend só tem endpoint em lote para **convocar**
(`POST /api/jogos/{jogoId}/participantes`); `desconvocar`, `marcar pago` e `desmarcar pago` existem
somente por pessoa, então um lote feito pelo navegador exigiria centenas/milhares de requisições.

**Escopo de código:** backend (DTOs, `ConvocacaoService`, `PagamentoService`, controllers e testes
xUnit) + frontend (`types`, `api/client`, `lib/plural`, `JogoParticipantesPage`, `PagamentosPage`).
Sem schema/migration, sem dependência nova, sem regra CSS nova.

**Decisões de produto registradas (2026-12-21):**
- Telas: `/jogos/:id/participantes` (convocar/desconvocar) e `/pagamentos` (marcar/desmarcar pago) —
  as duas telas que têm marcar/desmarcar pessoa a pessoa. `Dia do jogo` (check-in), `Alocação` e as
  demais listas ficam fora.
- O lote age sobre a **lista visível** (resultado da busca do Spec 280); com a busca vazia, age sobre
  todos os registros da tela.
- Execução via **endpoints em lote** no backend: uma única requisição HTTP por ação,
  independentemente da quantidade de registros.
- Os botões mostram a contagem de itens elegíveis e pedem confirmação (`window.confirm`) antes de
  chamar a API.

**Dependência de implementação:** **Spec 280** (busca e ordenação nas listas). Esta spec usa a lista
filtrada `visiveis` produzida por `useBusca`; o Spec 280 deve ser implementado antes do 290. Sem o
280, "lista visível" seria simplesmente a lista inteira.

## Supersessions

| Spec | O que é substituído / estendido |
|---|---|
| 140 (convocacao-jogo) | Novo endpoint em lote de desconvocação (`POST /api/jogos/{jogoId}/participantes/remover`); o `DELETE` individual, suas respostas e a regra "não remover quem já pagou" permanecem. |
| 60 (marcacao-pagamento) | Novos endpoints em lote de marcar e desmarcar pago (`POST /api/jogos/{jogoId}/pagamentos/marcar-pago` e `POST /api/jogos/{jogoId}/pagamentos/desmarcar-pago`); os endpoints individuais e a regra de 48 h permanecem. |
| 280 (busca-e-ordenacao-nas-listas) | A lista filtrada (`visiveis`) passa a ser a base das ações em lote nas telas de convocação e pagamentos; nenhuma regra do 280 muda. |

## Dependencies

| Spec | O que este spec usa | Onde aparece |
|---|---|---|
| 280 | `busca`, `visiveis` (`useBusca`), `CampoBusca`, `SeletorOrdenacao`, estados vazios | FR-005, FR-006, FR-007 |
| 140 | `ConvocacaoService`, `JogoParticipantesController`, `ConvocarParticipantesRequest`, `ConvocadoResponse`, regras de remoção (pagamento/checkin em cascata) | FR-001, FR-004, FR-005 |
| 60 / 140 | `PagamentoService`, `PagamentosController`, `DesmarcarPagamentoResponse`, regra de reembolso de 48 h (UTC-3, Lição L4) | FR-002, FR-003, FR-006 |
| 150 / 270 | Design system: `.formulario`, `.acoes`, `.aviso`, `.erro`, `TabelaRolavel`, teto de CSS | FR-005, FR-006, NFR-003 |

## Functional Requirements

### FR-001: Backend — desconvocar participantes em lote

- [ ] Em `backend/src/CaronaAlvinegra.Application/Dtos/ConvocacaoDtos.cs`, acrescentar (sem alterar os
  records existentes):
  ```csharp
  public record RemoverParticipantesRequest(List<Guid> ParticipanteIds);
  public record RemoverParticipantesResponse(int Removidos, int MantidosPorPago);
  ```
- [ ] Em `backend/src/CaronaAlvinegra.Application/Services/ConvocacaoService.cs`, acrescentar:
  ```csharp
  public async Task<RemoverParticipantesResponse?> RemoverVariosAsync(
      Guid jogoId, List<Guid> participanteIds)
  ```
  com o comportamento determinístico:
  1. Jogo inexistente → devolve `null`.
  2. `ids = (participanteIds ?? new List<Guid>()).Distinct().ToList()`; se `ids.Count == 0` →
     `throw new DomainException("Informe ao menos um participante.")`.
  3. Ids que **não são convocados** do jogo são ignorados (sem erro e sem contar).
  4. Convocado com `Pagamento.Pago == true` (do mesmo jogo) **não é removido** e incrementa
     `MantidosPorPago`.
  5. Convocado sem pagamento pago: remove a convocação (`ParticipanteJogo`), o `Pagamento` do par
     (se existir, mesmo com `Pago == false`) e o `CheckinEmbarque` do par (se existir) — a **mesma
     cascata** de `RemoverAsync` — e incrementa `Removidos`. No lote, os pagamentos e os checkins do
     jogo são lidos **uma vez** (`_pagamentos.GetByJogoAsync` e `_checkins.GetByJogoAsync`); por item
     o lote faz no máximo uma leitura (`_convocacoes.GetAsync`).
  6. Persistência: **um único** `await _convocacoes.SaveChangesAsync()` ao final da operação.
  7. Devolve `new RemoverParticipantesResponse(removidos, mantidosPorPago)`.
- [ ] O método individual `RemoverAsync` mantém exatamente o comportamento atual (jogo inexistente →
  `null`; não convocado → `false`; pago →
  `DomainException("Não é possível remover um participante que já pagou.")`) e compartilha a cascata
  de remoção com o lote por meio de um helper privado (ver `design.md`).
- [ ] Em `backend/src/CaronaAlvinegra.Api/Controllers/JogoParticipantesController.cs`, acrescentar a
  action (mantendo as três existentes):
  ```csharp
  [HttpPost("remover")]
  public async Task<ActionResult<RemoverParticipantesResponse>> RemoverVarios(
      Guid jogoId, [FromBody] RemoverParticipantesRequest request)
  ```
  → `null` vira `404 NotFound()`; caso contrário `200 Ok(resultado)`. `DomainException` vira `400`
  com `{ "message": ... }` pelo middleware existente (sem tratamento novo).
- [ ] Rota resultante: `POST /api/jogos/{jogoId}/participantes/remover`, `[Authorize]` (herdado do
  controller).

### FR-002: Backend — marcar pagos em lote

- [ ] Em `backend/src/CaronaAlvinegra.Application/Dtos/PagamentoDtos.cs`, acrescentar (sem alterar os
  records existentes):
  ```csharp
  public record MarcarPagamentosRequest(List<Guid> ParticipanteIds);
  public record MarcarPagamentosResponse(int Marcados);
  ```
- [ ] Em `backend/src/CaronaAlvinegra.Application/Services/PagamentoService.cs`, acrescentar:
  ```csharp
  public async Task<MarcarPagamentosResponse?> MarcarPagoVariosAsync(
      Guid jogoId, List<Guid> participanteIds)
  ```
  com o comportamento determinístico:
  1. Jogo inexistente → `null`.
  2. `ids = (participanteIds ?? new List<Guid>()).Distinct().ToList()`; se `ids.Count == 0` →
     `throw new DomainException("Informe ao menos um participante.")`.
  3. Validação de existência: `await _participantes.GetByIdsAsync(ids)` com
     `participantes.Count != ids.Count` → `throw new DomainException("Participante não encontrado.")`.
  4. Validação de convocação: `convocados = (await _convocacoes.GetParticipanteIdsAsync(jogoId)).ToHashSet()`;
     se algum `id` de `ids` não estiver em `convocados` →
     `throw new DomainException("Participante não está convocado para este jogo.")`.
     Todas as validações (3 e 4) acontecem **antes** de qualquer escrita.
  5. Para cada `id` de `ids`: se já existe `Pagamento` do par → `MarcarPago()` + `_pagamentos.Update`;
     se não existe → cria `new Pagamento(id, jogoId)`, `MarcarPago()` + `await _pagamentos.AddAsync`.
     Já pago continua pago (idempotente, sem duplicar registro).
  6. Persistência: **um único** `await _pagamentos.SaveChangesAsync()` ao final.
  7. Devolve `new MarcarPagamentosResponse(ids.Count)`.
- [ ] Em `backend/src/CaronaAlvinegra.Api/Controllers/PagamentosController.cs`, acrescentar (mantendo
  as três actions existentes):
  ```csharp
  [HttpPost("marcar-pago")]
  public async Task<ActionResult<MarcarPagamentosResponse>> MarcarPagoVarios(
      Guid jogoId, [FromBody] MarcarPagamentosRequest request)
  ```
  → `null` vira `404`; caso contrário `200 Ok(resultado)`.
- [ ] Rota resultante: `POST /api/jogos/{jogoId}/pagamentos/marcar-pago`, `[Authorize]` (herdado).

### FR-003: Backend — desmarcar pagos em lote

- [ ] Em `backend/src/CaronaAlvinegra.Application/Dtos/PagamentoDtos.cs`, acrescentar:
  ```csharp
  public record DesmarcarPagamentosRequest(List<Guid> ParticipanteIds);
  public record DesmarcarPagamentosResponse(int Desmarcados, bool ReembolsoDevido);
  ```
- [ ] Em `backend/src/CaronaAlvinegra.Application/Services/PagamentoService.cs`, acrescentar:
  ```csharp
  public async Task<DesmarcarPagamentosResponse?> DesmarcarPagoVariosAsync(
      Guid jogoId, List<Guid> participanteIds)
  ```
  com o comportamento determinístico:
  1. Jogo inexistente → `null`.
  2. `ids = (participanteIds ?? new List<Guid>()).Distinct().ToList()`; se `ids.Count == 0` →
     `throw new DomainException("Informe ao menos um participante.")`.
  3. Não exige convocação (mesma regra de `DesmarcarPagoAsync`). Para cada `id` de `ids`: busca
     `Pagamento` do par em `await _pagamentos.GetByJogoAsync(jogoId)`; se **não existe** ou já tem
     `Pago == false` → ignora (não cria registro, não conta); se tem `Pago == true` →
     `DesmarcarPago()` + `_pagamentos.Update` e incrementa `Desmarcados`.
  4. `await _pagamentos.SaveChangesAsync()` **somente** quando `Desmarcados > 0`.
  5. `ReembolsoDevido = Desmarcados > 0 && DateTime.UtcNow <= momentoJogoUtc.AddHours(-48)`, com a
     mesma fórmula de `DesmarcarPagoAsync`:
     `momentoJogoUtc = DateTime.SpecifyKind(jogo.Data.Date.Add(jogo.HorarioSaida.ToTimeSpan()).Subtract(TimeSpan.FromHours(-3)), DateTimeKind.Utc)`
     (Brasília = UTC-3; comparação inclusiva na borda de 48 h).
  6. Devolve `new DesmarcarPagamentosResponse(desmarcados, reembolsoDevido)`.
- [ ] Em `backend/src/CaronaAlvinegra.Api/Controllers/PagamentosController.cs`, acrescentar:
  ```csharp
  [HttpPost("desmarcar-pago")]
  public async Task<ActionResult<DesmarcarPagamentosResponse>> DesmarcarPagoVarios(
      Guid jogoId, [FromBody] DesmarcarPagamentosRequest request)
  ```
  → `null` vira `404`; caso contrário `200 Ok(resultado)`.
- [ ] Rota resultante: `POST /api/jogos/{jogoId}/pagamentos/desmarcar-pago`, `[Authorize]` (herdado).

### FR-004: Frontend — tipos, client e helper de plural

- [ ] Em `frontend/src/types/index.ts`, acrescentar (sem alterar os tipos existentes):
  ```ts
  export interface ParticipantesLoteRequest {
    participanteIds: string[];
  }

  export interface RemoverParticipantesResponse {
    removidos: number;
    mantidosPorPago: number;
  }

  export interface MarcarPagamentosResponse {
    marcados: number;
  }

  export interface DesmarcarPagamentosResponse {
    desmarcados: number;
    reembolsoDevido: boolean;
  }
  ```
- [ ] Em `frontend/src/api/client.ts`, acrescentar:
  - `removerParticipantes(jogoId: string, body: ParticipantesLoteRequest): Promise<RemoverParticipantesResponse>`
    → `POST /api/jogos/${jogoId}/participantes/remover`;
  - `marcarPagamentos(jogoId: string, body: ParticipantesLoteRequest): Promise<MarcarPagamentosResponse>`
    → `POST /api/jogos/${jogoId}/pagamentos/marcar-pago`;
  - `desmarcarPagamentos(jogoId: string, body: ParticipantesLoteRequest): Promise<DesmarcarPagamentosResponse>`
    → `POST /api/jogos/${jogoId}/pagamentos/desmarcar-pago`.
  Todos devolvem `response.data` (mesmo padrão de `convocarParticipantes`). `convocarParticipantes` e
  `desconvocarParticipante` existentes permanecem inalterados.
- [ ] Criar `frontend/src/lib/plural.ts`:
  ```ts
  /** "1 participante convocado" / "3 participantes convocados". */
  export function plural(n: number, singular: string, plural: string): string {
    return `${n} ${n === 1 ? singular : plural}`;
  }
  ```

### FR-005: Frontend — `/jogos/:id/participantes` (botões de convocação em lote)

- [ ] A página já tem, antes das alterações: `busca` e
  `visiveis = useBusca(participantes, busca, textosDoParticipante)` (Spec 280), `convocadoPorId`
  (Map de convocados) e `processando`.
- [ ] Novo estado `const [aviso, setAviso] = useState('')`.
- [ ] Listas derivadas (memoizadas com `useMemo`):
  - `aMarcar` = ids dos participantes de `visiveis` que **não** estão em `convocadoPorId`
    (`!convocadoPorId.has(p.id)`);
  - `aDesmarcar` = ids dos participantes de `visiveis` que **estão** em `convocadoPorId`;
  - `pagosVisiveis` = quantidade de participantes de `visiveis` com
    `convocadoPorId.get(p.id)?.pago === true`.
- [ ] Dentro do `<div className="formulario">` de informação do jogo (depois do botão `Voltar`),
  renderizar:
  ```tsx
  <div className="acoes">
    <button
      type="button"
      onClick={() => void marcarTodos()}
      disabled={processando || aMarcar.length === 0}
    >
      Marcar todos ({aMarcar.length})
    </button>
    <button
      type="button"
      onClick={() => void desmarcarTodos()}
      disabled={processando || aDesmarcar.length === 0}
    >
      Desmarcar todos ({aDesmarcar.length})
    </button>
  </div>
  ```
- [ ] `marcarTodos()`:
  1. Guarda: `if (!id || processando || aMarcar.length === 0) return;`.
  2. `window.confirm(\`Convocar os ${aMarcar.length} participantes visíveis?\`)`; se cancelar, retorna
     sem chamar a API.
  3. `setAviso('')` + `setProcessando(true)`.
  4. `await convocarParticipantes(id, { participanteIds: aMarcar })` (endpoint em lote existente do
     Spec 140) e depois `await carregar()`.
  5. `setAviso(\`${plural(aMarcar.length, 'participante convocado', 'participantes convocados')}.\`)`.
  6. `catch` → `setErro(apiErrorMessage(error))`; `finally` → `setProcessando(false)`.
- [ ] `desmarcarTodos()`:
  1. Guarda: `if (!id || processando || aDesmarcar.length === 0) return;`.
  2. Confirmação: `Desconvocar os ${aDesmarcar.length} participantes visíveis?`; quando
     `pagosVisiveis > 0`, acrescentar à mesma frase
     ``` ` ${plural(pagosVisiveis, 'já pagou e será mantido', 'já pagaram e serão mantidos')}.` ```;
     se cancelar, retorna sem chamar a API.
  3. `setAviso('')` + `setProcessando(true)`.
  4. `const resultado = await removerParticipantes(id, { participanteIds: aDesmarcar })` e depois
     `await carregar()`.
  5. Aviso:
     - base: `` `${plural(resultado.removidos, 'participante desconvocado', 'participantes desconvocados')}.` ``;
     - se `resultado.mantidosPorPago > 0`, acrescentar
       `` ` ${plural(resultado.mantidosPorPago, 'mantido', 'mantidos')} porque já ${resultado.mantidosPorPago === 1 ? 'pagou' : 'pagaram'}.` ``;
     - `setAviso(texto)`.
  6. `catch` → `setErro(apiErrorMessage(error))`; `finally` → `setProcessando(false)`.
- [ ] No `alternar` individual (checkbox), acrescentar `setAviso('')` logo após a guarda `if (!id)` para
  limpar aviso antigo; o restante do método não muda.
- [ ] Renderizar `{aviso && <p className="aviso">{aviso}</p>}` imediatamente **após** o
  `<div className="formulario">` de informação do jogo e **antes** do `CampoBusca` (Spec 280).
- [ ] O contador `{convocados.length} convocados`, o checkbox, os selos `Parcial (x/y)` e `Pago`/`Não`
  e o restante da tabela permanecem inalterados. Após qualquer ação em lote, `carregar()` recarrega a
  lista; o termo de busca e a ordenação do Spec 280 são preservados.

### FR-006: Frontend — `/pagamentos` (botões de pagamento em lote)

- [ ] Parte do estado entregue pelo Spec 280: `busca`, `visiveis = useBusca(convocados, busca, textosDoConvocado)`,
  `pagamentoDe(participanteId)`, `processando`, `aviso` e `jogoId`.
- [ ] Helper local `pagoDe(convocado: Convocado): boolean`:
  `return pagamentoDe(convocado.participanteId)?.pago ?? convocado.pago;` (mesma expressão já usada
  na linha da tabela).
- [ ] Listas derivadas (memoizadas com `useMemo`, deps `[visiveis, pagamentos, convocados]`):
  - `aMarcar` = `visiveis` com `!pagoDe(c)` → `c.participanteId`;
  - `aDesmarcar` = `visiveis` com `pagoDe(c)` → `c.participanteId`.
- [ ] Dentro do `<div className="formulario">` que contém o `<select>` de `Jogo` (depois do
  `</label>`), renderizar condicionalmente:
  ```tsx
  {jogoId && !carregando && convocados.length > 0 && (
    <div className="acoes">
      <button
        type="button"
        onClick={() => void marcarTodos()}
        disabled={processando || aMarcar.length === 0}
      >
        Marcar todos ({aMarcar.length})
      </button>
      <button
        type="button"
        onClick={() => void desmarcarTodos()}
        disabled={processando || aDesmarcar.length === 0}
      >
        Desmarcar todos ({aDesmarcar.length})
      </button>
    </div>
  )}
  ```
- [ ] `marcarTodos()`:
  1. Guarda: `if (!jogoId || processando || aMarcar.length === 0) return;`.
  2. `window.confirm(\`Marcar os ${aMarcar.length} pagamentos visíveis?\`)`; cancelar não chama a API.
  3. `setAviso('')` + `setProcessando(true)`.
  4. `const resultado = await marcarPagamentos(jogoId, { participanteIds: aMarcar })` e depois
     `await carregarJogo(jogoId)`.
  5. `setAviso(\`${plural(resultado.marcados, 'pagamento marcado', 'pagamentos marcados')}.\`)`.
  6. `catch` → `setErro(apiErrorMessage(error))`; `finally` → `setProcessando(false)`.
- [ ] `desmarcarTodos()`:
  1. Guarda: `if (!jogoId || processando || aDesmarcar.length === 0) return;`.
  2. `window.confirm(\`Desmarcar os ${aDesmarcar.length} pagamentos visíveis?\`)`; cancelar não chama a API.
  3. `setAviso('')` + `setProcessando(true)`.
  4. `const resultado = await desmarcarPagamentos(jogoId, { participanteIds: aDesmarcar })` e depois
     `await carregarJogo(jogoId)`.
  5. Aviso:
     `` `${plural(resultado.desmarcados, 'pagamento desmarcado', 'pagamentos desmarcados')}: ${resultado.reembolsoDevido ? 'reembolso devido' : 'sem reembolso'}.` ``.
  6. `catch` → `setErro(apiErrorMessage(error))`; `finally` → `setProcessando(false)`.
- [ ] O `{aviso && <p className="aviso">{aviso}</p>}` existente (logo após o `.formulario`) é o mesmo
  usado pelos lotes; nenhuma posição nova. Os botões individuais `Marcar pago`/`Desmarcar`, o
  `SeletorOrdenacao`, o `CampoBusca` e a troca de jogo (que limpa `busca` e `aviso`) permanecem como
  no Spec 280.

### FR-007: Regras comuns do lote no frontend

- [ ] **Lista visível**: as ações em lote usam exclusivamente `visiveis` (o array filtrado pelo
  `useBusca` do Spec 280). Sem termo de busca, `visiveis` é a lista completa da tela.
- [ ] **Confirmação obrigatória**: toda ação em lote chama `window.confirm` com o texto exato da FR
  correspondente antes da requisição; cancelar não chama a API, não altera `aviso` e não muda
  `processando`.
- [ ] **Durante o processamento** (`processando === true`): os dois botões de lote ficam desabilitados
  (a condição `disabled` inclui `processando`), os checkboxes de convocação e os botões de linha de
  pagamento continuam desabilitados pelo comportamento existente.
- [ ] **Sucesso**: exatamente 1 requisição para o lote; em seguida o reload existente
  (`carregar()`/`carregarJogo(jogoId)`), que preserva `busca` e ordenação (Spec 280), e o `aviso` com
  a mensagem exata da FR.
- [ ] **Erro da API**: `setErro(apiErrorMessage(error))`, `aviso` permanece vazio (`setAviso('')` já
  ocorreu antes da chamada), `processando` volta a `false` no `finally`, lista atual preservada.
- [ ] **Contagens dinâmicas**: o número entre parênteses do botão é sempre derivado de `visiveis` +
  estado atual de convocação/pagamento; nunca é fixo. Depois do reload, as contagens refletem o novo
  estado (`Marcar todos (0)`/`Desmarcar todos (0)` quando não há mais elegíveis).
- [ ] **Sem regra de negócio no cliente**: para desconvocar, os pagos entram no pedido e o backend
  decide mantê-los (respondendo `mantidosPorPago`); para pagamentos, a decisão de reembolso vem do
  backend (`reembolsoDevido`).

### FR-008: Contratos existentes preservados

- [ ] Endpoints individuais e de leitura permanecem com rota, método, status e mensagens atuais:
  `GET /api/jogos/{jogoId}/participantes`, `POST /api/jogos/{jogoId}/participantes`,
  `DELETE /api/jogos/{jogoId}/participantes/{participanteId}`,
  `GET /api/jogos/{jogoId}/pagamentos`, `POST /api/jogos/{jogoId}/pagamentos/{participanteId}/marcar-pago`,
  `POST /api/jogos/{jogoId}/pagamentos/{participanteId}/desmarcar-pago`.
- [ ] Mensagens de domínio existentes permanecem idênticas:
  `Informe ao menos um participante.`, `Participante não encontrado.`,
  `Participante não está convocado para este jogo.`,
  `Não é possível remover um participante que já pagou.`.
- [ ] `Alocador`, regras 12/15/6, alocação manual, lista oficial, Biriba, painel (`/inicio`) e
  previsão de demanda ficam intactos; sem mudança de schema/migration.

## Non-Functional Requirements

### NFR-001: Backend — build e testes

- [ ] `dotnet build backend/CaronaAlvinegra.sln` (com as variáveis da Lição L1 e
  `MSBUILDDISABLENODEREUSE=1`) conclui com **0 erros e 0 avisos**.
- [ ] `dotnet test backend/CaronaAlvinegra.sln` conclui com **0 falhas**, incluindo **16 testes novos**
  (4 em `ConvocacaoServiceTests`, 12 em `PagamentoServiceTests`, listados no `design.md`) e todos os
  testes existentes sem alteração de expectativa.

### NFR-002: Frontend — build

- [ ] `npm run build` em `frontend/` conclui com exit 0 (`tsc --noEmit && vite build`;
  `noUnusedLocals`/`noUnusedParameters` ligados).

### NFR-003: Sem CSS novo, sem dependências

- [ ] `frontend/src/index.css` inalterado (reusa `.formulario`, `.acoes`, `.aviso` existentes); o
  orçamento de CSS do Spec 270 continua válido (`dist/assets/*.css` ≤ 26.624 bytes minificado e
  ≤ 6.144 bytes gzip).
- [ ] `frontend/package.json` sem novas entradas em `dependencies`/`devDependencies`.
- [ ] Nenhuma alteração em `backend/src/CaronaAlvinegra.Domain/**`,
  `backend/src/CaronaAlvinegra.Infrastructure/**` (inclui migrations e snapshot) ou
  `frontend/src/components/**`.

### NFR-004: Lote em uma chamada

- [ ] Cada ação em lote no frontend executa exatamente **1 requisição HTTP** (nunca N por item),
  independentemente da quantidade de registros (inclusive 1000+).
- [ ] `RemoverVariosAsync`, `MarcarPagoVariosAsync` e `DesmarcarPagoVariosAsync` chamam
  `SaveChangesAsync` no máximo **uma vez** por operação (em `DesmarcarPagoVariosAsync`, zero vezes
  quando `Desmarcados == 0`).
- [ ] Consultas por operação de lote (medida: número de chamadas aos repositórios):
  `RemoverVariosAsync` → 1 `GetByIdAsync` (jogo) + 1 `GetParticipanteIdsAsync` + 1 `GetByJogoAsync`
  (pagamentos) + 1 `GetByJogoAsync` (checkins) + até 1 `GetAsync` por convocado não pago incluído
  no pedido (os pagos não são lidos);
  `MarcarPagoVariosAsync` → 1 `GetByIdAsync` (jogo) + 1 `GetByIdsAsync` + 1 `GetParticipanteIdsAsync`
  + 1 `GetByJogoAsync` (pagamentos); `DesmarcarPagoVariosAsync` → 1 `GetByIdAsync` (jogo) + 1
  `GetByJogoAsync` (pagamentos). Nenhuma consulta por item além da citada.

### NFR-005: Determinismo

- [ ] As mensagens exibidas são exatamente as das FRs (montadas com `plural`) e as contagens dos
  botões são função determinística de `visiveis` + estado atual.
- [ ] Os ids enviados no lote estão na ordem de `visiveis`; o backend deduplica preservando a primeira
  ocorrência (`Distinct()`).
- [ ] Nenhum relógio ou aleatoriedade no frontend novo; o cálculo de reembolso continua 100% no
  backend; o `ReembolsoDevido` de um lote vale para todos os itens do lote porque depende apenas do
  jogo e do instante (Lição L4).

## Constraints

- **KISS:** um endpoint síncrono por operação de lote; sem jobs, filas, barra de progresso ou
  paginação no pedido de lote. Uma requisição só.
- **DRY:** `plural` compartilhado pelas duas páginas; cascata de remoção da convocação extraída para
  um helper privado usado por `RemoverAsync` e `RemoverVariosAsync`.
- **Surgical:** endpoints e métodos individuais preservados; alteração mínima em
  `PagamentoServiceTests.cs` (fixture + descartes dos chamados existentes) e nos dois controllers.
- **Sem CSS novo:** layout dos botões usa `.formulario` (contêiner existente) + `.acoes` (flex/wrap);
  feedback usa `.aviso` (já usado em `PagamentosPage` e `JogoVansPage`).
- **Sem refatorar relógio:** `PagamentoService` continua usando `DateTime.UtcNow` no cálculo de 48 h,
  como no método individual existente.
- **Ordem de implementação:** Spec 280 antes do 290 (a spec usa `visiveis` e `CampoBusca` do 280).

## Out of Scope

- Marcar/desmarcar todos em `/dia-do-jogo` (embarcar/desembarcar), `/alocacao`, `/jogos/:id/vans` ou
  em qualquer outra lista.
- Seleção manual de subconjuntos (checkboxes de "selecionar") fora das telas já cobertas: o lote é
  sempre sobre a lista visível elegível.
- Alterar endpoints individuais, status HTTP, DTOs existentes ou mensagens de domínio existentes.
- Reembolso calculado no cliente ou bloqueio de desconvocação de pagos no cliente.
- Barra de progresso, cancelamento de lote em voo, jobs assíncronos, paginação ou busca no servidor.
- Testes de frontend (não há runner no `frontend/`); validação por build + roteiro manual.
- Mudança de schema, migration, deploy ou documentação de deploy.

## Edge Cases & Error States

- Lista visível vazia (busca sem resultado): os botões aparecem com `(0)` e ficam desabilitados.
- Sem busca: `aMarcar`/`aDesmarcar` cobrem todos os registros da tela (ex.: 1000+ participantes).
- Todos os visíveis já convocados → `Marcar todos (0)` desabilitado; `Desmarcar todos (N)` habilitado.
- Todos os visíveis não convocados → `Desmarcar todos (0)` desabilitado.
- Convocados visíveis com pagamento pago: entram em `Desmarcar todos (M)`; a confirmação acrescenta
  `K já pagou e será mantido.` (K = 1) ou `K já pagaram e serão mantidos.` (K ≥ 2); o backend devolve
  `mantidosPorPago = K`; o aviso mostra os dois números.
- Corrida (pagamento marcado em outra aba entre a leitura da tela e o lote): o backend mantém os
  pagos e devolve `mantidosPorPago` real; o aviso reflete o retorno do backend, ainda que
  `removidos` seja menor que M.
- `removidos === 0` com `mantidosPorPago > 0` → aviso
  `0 participantes desconvocados. K mantidos porque já pagaram.` (ou singular `1 mantido porque já
  pagou.`).
- `removidos === 1` → `1 participante desconvocado.`; `mantidosPorPago === 1` →
  `1 mantido porque já pagou.`.
- Pagamentos: sem pagos visíveis → `Desmarcar todos (0)` desabilitado; sem não pagos visíveis →
  `Marcar todos (0)` desabilitado.
- Pagamentos: `desmarcados === 0` (corrida) → backend devolve `reembolsoDevido: false`; aviso
  `0 pagamentos desmarcados: sem reembolso.`
- Pagamentos: `desmarcados === 1` → `1 pagamento desmarcado: reembolso devido.` ou
  `1 pagamento desmarcado: sem reembolso.`.
- 48 h exatas: `ReembolsoDevido = true` (regra inclusiva, igual ao endpoint individual).
- Cancelar a confirmação → nenhuma requisição, nenhum aviso novo, nenhum erro.
- Erro de rede ou 404/400 durante o lote → `erro` exibido (`apiErrorMessage`), `aviso` vazio,
  `processando` desligado, lista atual preservada.
- Falha no reload **após** o lote ter sucesso: `carregar()`/`carregarJogo()` registram `erro` e
  resolvem sem lançar; o `aviso` do lote ainda é exibido e as contagens continuam as da última
  lista carregada até uma nova recarga.
- API: `ParticipanteIds` nulo ou vazio → 400 `Informe ao menos um participante.`.
- API: ids duplicados no corpo → deduplicados; contagens não duplicam.
- API (remover): id não convocado ou inexistente → ignorado, sem erro e sem contar.
- API (marcar pago): participante inexistente → 400 `Participante não encontrado.`; não convocado →
  400 `Participante não está convocado para este jogo.`; nenhum pagamento criado nesses casos.
- API (marcar pago): todos já pagos → idempotente, `Marcados` = ids distintos, sem registro novo.
- API (desmarcar pago): id sem pagamento ou já não pago → ignorado, sem registro novo, não conta em
  `Desmarcados`.
- API: jogo inexistente em qualquer um dos três endpoints → 404, sem alteração.
- Ação em lote com termo de busca ativo: o lote atinge só os visíveis; após o reload, os itens que
  saíram do filtro/elegibilidade atualizam as contagens dos botões.
