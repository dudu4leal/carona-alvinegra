<!-- PIPELINE-CONTRACT: Task completion is determined by "**Status:** [x] done" at the end of each "### Task N" section.
     Checkboxes "- [ ]" under "**Validation:**" are human verification guides — the pipeline ignores them completely.
     To mark a task as done, add "**Status:** [x] done". To mark it as pending, use "**Status:** [ ] pending". -->
# Spec 212: PWA offline — fila local de check-ins e sincronização — Implementation Tasks

## Task Order

Tasks MUST be executed sequentially in numerical order. Each task depends on the completion of all preceding tasks.

## Tasks

### Task 1: Módulo `filaCheckins` (fila, `novoId`, `sincronizarFila`)

**Objective:** Criar o módulo puro que persiste a fila em `localStorage` e faz o flush FIFO.
**Requirements Covered:** FR-001, FR-002, NFR-004
**Design References:** "Component: `filaCheckins` — fila e sincronização", "Architecture Decisions"
**Actions:**
1. Criar a pasta `frontend/src/pwa/` e o arquivo `frontend/src/pwa/filaCheckins.ts` exatamente como no design (`CHAVE_FILA_CHECKINS`, `ItemFilaCheckin`, `ResultadoFlush`, `novoId`, `gravarFila`, `lerFila`, `enfileirar`, `removerPrimeiro`, `removerItem`, `sincronizarFila`).
2. Conferir os desfechos do flush: `2xx` remove e acumula em `confirmados`; `400` remove e acumula em `erros`; `401`/`404`/`5xx`/sem resposta param e mantêm; guarda de reentrância devolve listas vazias.
**Validation:**
- [ ] `grep -n "export function lerFila\|export function enfileirar\|export function removerItem\|export function removerPrimeiro\|export function novoId\|export async function sincronizarFila" frontend/src/pwa/filaCheckins.ts` encontra as seis funções.
- [ ] `grep -n "carona.checkins.fila" frontend/src/pwa/filaCheckins.ts` encontra a chave.
- [ ] `npx tsc --noEmit` em `frontend/` exit 0.
**Status:** [ ] pending

### Task 2: Artefatos estáticos da PWA (`manifest`, ícone, `sw.js`, `index.html`)

**Objective:** Tornar o app instalável e cachear o app shell com o service worker escrito à mão.
**Requirements Covered:** FR-006, FR-007, NFR-003
**Design References:** "Component: PWA — manifest, ícone, `index.html`", "Component: `sw.js` — service worker", "Component: `nginx.conf` — MIME do manifest"
**Actions:**
1. Criar `frontend/public/manifest.webmanifest` com o JSON exato do design.
2. Criar `frontend/public/icone.svg` com o SVG do design (512×512, fundo `#0b0b0d`, estrela `#c8a24a`).
3. Criar `frontend/public/sw.js` com o código do design (`VERSAO_CACHE = 'carona-v1'`, `install`, `activate`, `fetch`).
4. Editar `frontend/index.html`: adicionar `<meta name="theme-color" content="#0b0b0d" />` e `<link rel="manifest" href="/manifest.webmanifest" />` no `<head>`.
5. Editar `frontend/nginx.conf`: dentro do bloco `server`, antes de `location /api/`, adicionar `include /etc/nginx/mime.types;` e o bloco `types { application/manifest+json webmanifest; }` (no mesmo nível, nunca um dentro do outro).
**Validation:**
- [ ] `ls frontend/public/ | grep -E "sw.js|manifest.webmanifest|icone.svg"` encontra os três arquivos.
- [ ] `grep -n "VERSAO_CACHE" frontend/public/sw.js` e `grep -n "request.method !== 'GET'" frontend/public/sw.js` encontram o cache versionado e o filtro de método.
- [ ] `grep -c "^import \|^export " frontend/public/sw.js` retorna 0 (service worker sem módulos).
- [ ] `grep -n "manifest.webmanifest\|theme-color" frontend/index.html` encontra as duas tags.
- [ ] `grep -n "application/manifest+json webmanifest" frontend/nginx.conf` encontra o bloco `types` e `grep -n "include /etc/nginx/mime.types;" frontend/nginx.conf` o include.
**Status:** [ ] pending

### Task 3: Registro do service worker e flush no login

**Objective:** Registrar o SW apenas em produção (com degradação em origem insegura) e disparar o flush após o login.
**Requirements Covered:** FR-005, FR-008
**Design References:** "Component: `main.tsx` — registro do service worker", "Component: `AuthContext` — flush após o login"
**Actions:**
1. `frontend/src/main.tsx`: após `createRoot(...).render(...)`, adicionar o bloco de registro do design (`import.meta.env.PROD && 'serviceWorker' in navigator` + `window.addEventListener('load', …)` + `.catch(() => undefined)`).
2. `frontend/src/auth/AuthContext.tsx`: importar `sincronizarFila` de `../pwa/filaCheckins` e chamar `void sincronizarFila();` dentro de `login`, depois de `setToken(data.token); setTokenState(data.token);`.
**Validation:**
- [ ] `grep -n "serviceWorker" frontend/src/main.tsx` encontra o registro com `import.meta.env.PROD` e `.catch`.
- [ ] `grep -n "sincronizarFila" frontend/src/auth/AuthContext.tsx` encontra o import e a chamada dentro de `login`.
- [ ] `npx tsc --noEmit` em `frontend/` exit 0.
**Status:** [ ] pending

### Task 4: `DiaDoJogoPage` — estado efetivo, pendência, flush e jogo persistido

**Objective:** Derivar o estado efetivo da fila sobre o mapa do servidor, enfileirar no toque offline, rodar o flush nos gatilhos e restaurar o jogo selecionado.
**Requirements Covered:** FR-003, FR-004, FR-005, FR-009, NFR-005
**Design References:** "Component: `DiaDoJogoPage` — estado efetivo, flush e persistência da seleção"
**Actions:**
1. Substituir o bloco de imports pelo do design (acrescenta `axios`, `getToken`, `enfileirar`, `lerFila`, `novoId`, `sincronizarFila`, `ItemFilaCheckin`) e adicionar `const CHAVE_JOGO_SELECIONADO = 'carona.diaDoJogo.jogoId';`.
2. Adicionar o estado `fila` (`useState<ItemFilaCheckin[]>(() => lerFila())`) e o derivado `pendentePorParticipante`.
3. Substituir `embarcados` pelo do design, adicionar `estadoEfetivo`, `executarFlush` (com o filtro `checkin.jogoId === jogoAtualRef.current`) e substituir `alternar` (incluindo o disparo `if (navigator.onLine) void executarFlush()` depois de enfileirar) e `selecionarJogo` pelo do design.
4. Adicionar os dois `useEffect` do design (flush no mount + listener `online`; restauração do jogo persistido).
5. Substituir `renderPessoa` pelo do design (classes `embarcado`/`pendente`, rótulo `Pendente`).
**Validation:**
- [ ] `grep -n "estadoEfetivo\|executarFlush\|CHAVE_JOGO_SELECIONADO\|pendentePorParticipante" frontend/src/pages/DiaDoJogoPage.tsx` encontra os quatro identificadores.
- [ ] `grep -n "Pendente" frontend/src/pages/DiaDoJogoPage.tsx` encontra o rótulo.
- [ ] `grep -n "addEventListener('online'" frontend/src/pages/DiaDoJogoPage.tsx` encontra o gatilho.
- [ ] `grep -n "navigator.onLine" frontend/src/pages/DiaDoJogoPage.tsx` encontra o disparo após enfileirar.
- [ ] `npx tsc --noEmit` em `frontend/` exit 0.
**Status:** [ ] pending

### Task 5: Estilos da pendência

**Objective:** Dar o aspecto visual de pendência ao botão da pessoa.
**Requirements Covered:** FR-003
**Design References:** "Component: Estilos da pendência"
**Actions:**
1. Em `frontend/src/index.css`, ao final da seção `/* ---------- Dia do jogo ---------- */` (depois de `.embarque-pessoa.embarcado`), adicionar as regras `.embarque-pessoa.pendente` e `.embarque-pessoa.pendente .embarque-marca` do design.
**Validation:**
- [ ] `grep -n "embarque-pessoa.pendente" frontend/src/index.css` encontra as duas regras.
- [ ] `grep -n "border-style: dashed" frontend/src/index.css` encontra o tracejado.
**Status:** [ ] pending

### Task 6: Verificação (build, artefatos e smoke offline)

**Objective:** Provar que a PWA é construída, servida e funciona offline/online.
**Requirements Covered:** NFR-001, NFR-002, NFR-003, FR-006, FR-007, FR-008
**Design References:** "Testing Strategy" (itens 1–16)
**Actions:**
1. Rodar `npx tsc --noEmit` e `npm run build` em `frontend/` e conferir os arquivos em `frontend/dist/`.
2. Reconstruir a stack (`docker compose up -d --build`) e conferir os `Content-Type` de `/manifest.webmanifest` e `/sw.js` em `http://127.0.0.1/`.
3. Executar os itens 11–16 da tabela "Verificações manuais" (manifest, SW ativo, offline, reconexão, reload offline, origem insegura).
**Validation:**
- [ ] `npx tsc --noEmit` exit 0; `npm run build` exit 0.
- [ ] `ls frontend/dist | grep -E "sw.js|manifest.webmanifest|icone.svg"` encontra os três arquivos.
- [ ] `grep -n "vite-plugin-pwa" frontend/package.json` não retorna nada.
- [ ] `git status --short backend/` vazio (nenhum arquivo de backend alterado).
- [ ] Itens 11–16 da tabela de verificações manuais executados com o resultado esperado.
**Status:** [ ] pending
