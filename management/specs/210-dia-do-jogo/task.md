<!-- PIPELINE-CONTRACT: Task completion is determined by "**Status:** [x] done" at the end of each "### Task N" section.
     Checkboxes "- [ ]" under "**Validation:**" are human verification guides — the pipeline ignores them completely.
     To mark a task as done, add "**Status:** [x] done". To mark it as pending, use "**Status:** [ ] pending". -->
# Spec 210: Modo dia do jogo — guarda-chuva (contrato e integração) — Implementation Tasks

## Task Order

Tasks MUST be executed sequentially in numerical order. Each task depends on the completion of all preceding tasks.

## Tasks

### Task 1: Confirmar a entrega da Spec 211

**Objective:** Garantir que a metade online da V10 está implementada e auditada antes de qualquer trabalho da 212.
**Requirements Covered:** FR-001, FR-002
**Design References:** "Component: Contrato HTTP de check-in (propriedade: 211)"
**Actions:**
1. Conferir `management/roadmap.md`: a linha `| 211 | checkin-embarque |` deve estar em `audited`. Se estiver em `verified` ou `created`, executar `/spec-implement 211` e depois `/spec-audit 211` antes de seguir.
2. Conferir os arquivos da 211: `backend/src/CaronaAlvinegra.Domain/Entities/CheckinEmbarque.cs`, `backend/src/CaronaAlvinegra.Application/Services/CheckinService.cs`, `backend/src/CaronaAlvinegra.Api/Controllers/CheckinsController.cs`, `frontend/src/pages/DiaDoJogoPage.tsx`.
3. Rodar `dotnet test backend/tests/CaronaAlvinegra.Domain.Tests` e confirmar os testes de idempotência (`MarcarEmbarqueAsync_Repetido_MantemHorarioOriginal`, `DesmarcarEmbarqueAsync_SemRegistro_RetornaEmbarcouFalseSemGravar`).
**Validation:**
- [ ] `grep -n "^| 211 | checkin-embarque | audited |" management/roadmap.md` encontra a linha.
- [ ] `dotnet test backend/tests/CaronaAlvinegra.Domain.Tests` com 0 falhas.
- [ ] `git log --name-only -- backend/src/CaronaAlvinegra.Domain/Services/` não lista commits de 211/212.
**Status:** [ ] pending

### Task 2: Especificar a Spec 212 a partir do contrato deste spec

**Objective:** Criar `requirements.md`, `design.md` e `task.md` da 212 respeitando o contrato de fila, estado efetivo, PWA e seletor persistido definidos no 210.
**Requirements Covered:** FR-001, FR-003, FR-004, FR-005
**Design References:** "Component: Fila offline — `filaCheckins`", "Component: Estado efetivo do check-in", "Component: PWA — manifest, ícone e service worker", "Component: Seletor de jogo persistido"
**Actions:**
1. Executar `/spec-new 212` (`management/specs/212-pwa-offline/`).
2. Garantir que a 212 cubra, no mínimo: `carona.checkins.fila` e `ItemFilaCheckin` com `novoId()` de fallback (FR-003), o flush FIFO com `ResultadoFlush { confirmados, erros }` e os desfechos `2xx`/`400`/`401`/`404`/`5xx`/rede, o estado efetivo com `pendente` e a ligação com `DiaDoJogoPage`/`AuthContext` (FR-004), `manifest.webmanifest` + `icone.svg` + `sw.js` + registro em `main.tsx` com `.catch` (FR-005), a chave `carona.diaDoJogo.jogoId` e a degradação em origem insegura.
3. Executar `/spec-verify 212`.
**Validation:**
- [ ] `ls management/specs/212-pwa-offline/ | grep -E "requirements.md|design.md|task.md"` encontra os três documentos.
- [ ] `grep -rn "carona.checkins.fila\|carona.diaDoJogo.jogoId\|ItemFilaCheckin" management/specs/212-pwa-offline/` encontra os três identificadores.
**Status:** [ ] pending

### Task 3: Implementar e auditar a Spec 212

**Objective:** Implementar a PWA offline e a sincronização da fila, sem alterar backend nem adicionar dependências.
**Requirements Covered:** FR-003, FR-004, FR-005, NFR-002
**Design References:** "Component: Fila offline — `filaCheckins`", "Component: Estado efetivo do check-in", "Component: PWA — manifest, ícone e service worker"
**Actions:**
1. Executar `/spec-implement 212` (segue o `task.md` da 212).
2. Executar `/spec-audit 212`.
**Validation:**
- [ ] `ls frontend/public/ | grep -E "sw.js|manifest.webmanifest|icone.svg"` encontra os três arquivos.
- [ ] `grep -n "serviceWorker" frontend/src/main.tsx` encontra o registro com `import.meta.env.PROD` e `.catch`.
- [ ] `grep -n "vite-plugin-pwa" frontend/package.json` não retorna nada (NFR-002).
- [ ] `npx tsc --noEmit` em `frontend/` exit 0; `npm run build` em `frontend/` exit 0.
- [ ] `grep -n "^| 212 | pwa-offline | audited |" management/roadmap.md` encontra a linha.
**Status:** [ ] pending

### Task 4: Verificação integrada online + offline

**Objective:** Executar o roteiro de integração do guarda-chuva com 211 e 212 no mesmo build.
**Requirements Covered:** FR-002, FR-003, FR-004, FR-005, FR-006, NFR-001
**Design References:** "Component: Verificação integrada (propriedade: 210)", "Data Flow"
**Actions:**
1. Rodar os itens 1–4 da tabela "Verificação integrada" (build, testes, tsc/build do frontend, `docker compose up -d --build` + `docker compose ps`).
2. Executar os itens 5–8 no navegador (online → offline → reconexão → reload offline), anotando as saídas.
3. Confirmar que nenhum arquivo de `backend/src/CaronaAlvinegra.Domain/Services/` foi alterado no intervalo.
**Validation:**
- [ ] Itens 1–8 da tabela "Verificação integrada" executados com o resultado esperado.
- [ ] `git log --name-only -- backend/src/CaronaAlvinegra.Domain/Services/` não lista commits de 211/212.
- [ ] `docker compose ps` com `db` healthy e `backend`/`frontend` running.
- [ ] Abertura por `http://<ip-da-lan>` (origem insegura): o app funciona online, nenhum service worker é registrado e o console não mostra exceção não tratada.
**Status:** [ ] pending

### Task 5: Registro do smoke e fechamento do guarda-chuva

**Objective:** Registrar a evidência do smoke integrado em `deploy.md` e fechar o spec 210.
**Requirements Covered:** FR-006, FR-007, NFR-005
**Design References:** "Migration / Rollback", "Component: Verificação integrada"
**Actions:**
1. Acrescentar em `deploy.md` uma seção "Registro do smoke integrado — Spec 210 (dia do jogo)" com data, itens 1–8, comandos e saídas, no mesmo formato do registro do Spec 100.
2. Conferir `management/vision.md`: V10 presente e `**Delivered by:** Spec 211 (checkin-embarque), Spec 212 (pwa-offline)`.
3. Conferir `management/roadmap.md`: `211` e `212` em `audited` e a linha `210` passando a `audited` (efeito do `/spec-audit 210`).
**Validation:**
- [ ] `grep -n "Spec 210" deploy.md` encontra o registro do smoke.
- [ ] `grep -n "^| 211 | checkin-embarque | audited |" management/roadmap.md` e `grep -n "^| 212 | pwa-offline | audited |" management/roadmap.md` encontram as linhas.
- [ ] `grep -n "Delivered by:\*\* Spec 211 (checkin-embarque), Spec 212 (pwa-offline)" management/vision.md` encontra a linha da V10.
**Status:** [ ] pending
