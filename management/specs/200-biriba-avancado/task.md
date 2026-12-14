<!-- PIPELINE-CONTRACT: Task completion is determined by "**Status:** [x] done" at the end of each "### Task N" section.
     Checkboxes "- [ ]" under "**Validation:**" are human verification guides — the pipeline ignores them completely.
     To mark a task as done, add "**Status:** [x] done". To mark it as pending, use "**Status:** [ ] pending". -->
# Spec 200: Biriba avançado — perguntas, memória, atalhos e mais ações — Implementation Tasks

## Task Order

Tasks MUST be executed sequentially in numerical order. Each task depends on the completion of all preceding tasks.

## Tasks

### Task 1: Backend — DTOs, snapshot ampliado, perguntas, consulta e histórico

**Objective:** Evoluir o contrato e o `CopilotoService` para responder perguntas/consulta e usar histórico, com pseudonimização global.
**Requirements Covered:** FR-001, FR-002, FR-004
**Design References:** "DTOs", "`CopilotoService`" (fluxo, prompt, parsing, roteamento)
**Actions:**
1. Atualizar `CopilotoDtos.cs` (`HistoricoChatRequest`, `InterpretarComandoRequest` com `Historico`, `CopilotoRespostaResponse`, `CopilotoAcao.Motorista`).
2. Reescrever `CopilotoService` com dependências `IPagamentoRepository`/`ListaOficialService`, mapa global, snapshot ampliado, `MontarHistorico`, prompt v2 e roteamento resposta/consulta/proposta; `ValidarAcao` com as ações novas.
3. Atualizar `CopilotoController` (repassar histórico; `ActionResult<CopilotoRespostaResponse>`).
**Validation:**
- [ ] `grep -n "SaveChanges\|AddAsync\|\.Update(\|\.Remove(" backend/src/CaronaAlvinegra.Application/Services/CopilotoService.cs` não retorna nada.
- [ ] `dotnet build backend/src/CaronaAlvinegra.Api` 0 erros.
**Status:** [x] done

### Task 2: Fakes e testes do backend

**Objective:** Atualizar `CenarioIa` e cobrir perguntas, consulta, histórico, snapshot e novas ações.
**Requirements Covered:** FR-001..FR-004
**Design References:** "Testing Strategy" (itens 1–19)
**Actions:**
1. `TestFakes.cs`: adicionar `Lista` ao `CenarioIa` e passar `Base.Pagamentos`/`Lista` ao `CopilotoService`.
2. `CopilotoTests.cs`: ajustar o teste de tipo desconhecido para `arquivarJogo` e adicionar os 27 casos novos (perguntas, consulta, histórico, snapshot, convocar/desconvocar/pagamentos/remover/definir responsável).
**Validation:**
- [ ] `dotnet test backend/tests/CaronaAlvinegra.Domain.Tests` 0 falhas.
**Status:** [x] done

### Task 3: Frontend — tipos, client, ChatBiriba e chips

**Objective:** Consumir o novo contrato, aplicar as novas ações e oferecer chips/atalhos.
**Requirements Covered:** FR-005
**Design References:** "Frontend"
**Actions:**
1. `types/index.ts`: novas ações, `motorista`, `CopilotoResposta`, `HistoricoChatItem`.
2. `api/client.ts`: `interpretarComando` com histórico; `marcarPago`, `desmarcarPago`, `gerarListaOficial`.
3. `ChatBiriba.tsx`: histórico, descrições, `situacao(rota?)`, `listaOficial`, tratamento de `resposta`/`proposta`, novas ramificações de `aplicar`, chips.
4. `index.css`: `.chat-biriba-chips`.
**Validation:**
- [ ] `grep -n "chat-biriba-chips" frontend/src/index.css frontend/src/components/ChatBiriba.tsx` encontra os chips.
- [ ] `grep -n "marcarPago\|desmarcarPago\|gerarListaOficial" frontend/src/api/client.ts frontend/src/components/ChatBiriba.tsx` encontra as funções.
- [ ] `npx tsc --noEmit` exit 0; `npm run build` exit 0.
**Status:** [x] done

### Task 4: Verificação final e deploy local

**Objective:** Validar o conjunto (backend + frontend) e reconstruir o container para uso.
**Requirements Covered:** NFR
**Design References:** "Testing Strategy" (itens 20–23)
**Actions:**
1. Rodar `dotnet test`, `dotnet build`, `npx tsc --noEmit` e `npm run build`.
2. Reconstruir os containers (`docker compose up -d --build`) e validar o bundle servido + smoke test dos endpoints de IA.
**Validation:**
- [ ] `dotnet test` 0 falhas (199 testes).
- [ ] `dotnet build` 0 erros/avisos; `npx tsc --noEmit` exit 0; `npm run build` exit 0.
- [ ] Sem migração nova e sem endpoint novo.
**Status:** [x] done
