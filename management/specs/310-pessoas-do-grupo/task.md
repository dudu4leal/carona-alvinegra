<!-- PIPELINE-CONTRACT: Task completion is determined by "**Status:** [x] done" at the end of each "### Task N" section.
     Checkboxes "- [ ]" under "**Validation:**" are human verification guides — the pipeline ignores them completely.
     To mark a task as done, add "**Status:** [x] done". To mark it as pending, use "**Status:** [ ] pending". -->
# Spec 310: Pessoas do grupo (ver, adicionar, remover e buscar) — Implementation Tasks

## Task Order

Tasks MUST be executed sequentially in numerical order. Each task depends on the completion of all preceding tasks.

Ordem justificada: primeiro a carga de dados (grupo + participantes) e o novo controle de render,
depois as duas listas com busca (JSX), em seguida as mutações (remover/adicionar) e, no fim, a
validação de build/CSS/backend intocado + roteiro manual. Só um arquivo de produção muda
(`frontend/src/pages/GrupoFormPage.tsx`), então as Tasks 2–4 são incrementais no mesmo arquivo.

## Tasks

### Task 1: SDD — V18 e roadmap

**Objective:** Registrar o valor V18 na vision e a entrada do spec 310 (`pessoas-do-grupo`) no roadmap, com o grafo de dependências.
**Requirements Covered:** rastreabilidade de FR-001..FR-006
**Design References:** "Design Approach"
**Actions:**
1. `management/vision.md`: adicionar o bloco `V18` com `**Delivered by:** Spec 310 (pessoas-do-grupo)`.
2. `management/roadmap.md`: adicionar a linha `| 310 | pessoas-do-grupo | created | V18 |` e a entrada do 310 no grafo de dependências (`310 (pessoas-do-grupo) [depende de 40, 150, 280; tela de editar grupo com pessoas, adicionar/remover e busca — somente frontend]`).
3. Criar `management/specs/310-pessoas-do-grupo/{requirements.md,design.md,task.md}`.
**Validation:**
- [ ] `grep -n "V18" management/vision.md` encontra o bloco.
- [ ] `grep -n "^| 310 | pessoas-do-grupo |" management/roadmap.md` encontra a linha com `V18`.
- [ ] `grep -n "310 (pessoas-do-grupo)" management/roadmap.md` encontra a entrada do grafo.
- [ ] `ls management/specs/310-pessoas-do-grupo` lista os três arquivos.
**Status:** [x] done

### Task 2: Frontend — carga do grupo + participantes e controle de render

**Objective:** A tela passa a guardar o grupo e a lista completa de participantes, com `carregar` reutilizável e render controlado por `grupo` (sem esconder o formulário ao recarregar).
**Requirements Covered:** FR-001
**Design References:** "`GrupoFormPage.tsx` (modificado)" — estados, carga e derivados
**Actions:**
1. Em `frontend/src/pages/GrupoFormPage.tsx`, acrescentar imports: `useCallback`, `useMemo`, `CampoBusca`, `TabelaRolavel`, `useBusca`, `compararPorNome` e o tipo `Participante`; declarar no módulo `const CAPACIDADE_GRUPO = 15; // Grupo.CapacidadeMaxima` e `const textosDoParticipante = (p: Participante) => [p.nome];`.
2. Acrescentar os estados `grupo` (`Grupo | null`), `participantes` (`Participante[]`), `buscaGrupo`, `buscaCandidatos`, `processando` e `aviso` (todos `useState`).
3. Substituir o `useEffect` com flag `ativo` por `const carregar = useCallback(async () => { … }, [id])` fazendo `Promise.all([api.get<Grupo>(\`/api/grupos/${id}\`), api.get<Participante[]>('/api/participantes')])`, setando `grupo`, `participantes`, `nome`, `rota` e tratando 404 → `naoEncontrado` e outros erros → `setErro(apiErrorMessage(error))`; o efeito passa a ser `useEffect(() => { void carregar(); }, [carregar])`.
4. Acrescentar os derivados `candidatos` (`useMemo` com `filter(p => p.rota === grupo.rota && p.grupoId !== grupo.id).sort(compararPorNome)`), `doGrupoVisiveis` (`useBusca(grupo?.participantes ?? [], buscaGrupo, textosDoParticipante)`), `doGrupoOrdenados` (`useMemo(() => [...doGrupoVisiveis].sort(compararPorNome), [doGrupoVisiveis])`) e `candidatosVisiveis` (`useBusca(candidatos, buscaCandidatos, textosDoParticipante)`). **Todos os hooks novos (estados, `carregar`, `useEffect` e derivados) ficam antes do `if (naoEncontrado) { return … }` existente.**
5. Trocar o controle de render: o bloco `{carregando ? <p className="carregando">Carregando…</p> : <form>…</form>}` passa a ser `{carregando && !grupo ? <p className="carregando">Carregando…</p> : grupo && (<>…</>)}` (o `<form>` fica dentro do fragmento).
**Validation:**
- [ ] `grep -n "CAPACIDADE_GRUPO\|textosDoParticipante\|buscaGrupo\|buscaCandidatos\|processando\|aviso" frontend/src/pages/GrupoFormPage.tsx` encontra os seis.
- [ ] `grep -n "Promise.all\|/api/participantes\|useCallback" frontend/src/pages/GrupoFormPage.tsx` encontra os três.
- [ ] `grep -n "carregando && !grupo" frontend/src/pages/GrupoFormPage.tsx` encontra o novo controle de render.
- [ ] `grep -n "if (naoEncontrado)" frontend/src/pages/GrupoFormPage.tsx` devolve uma linha **maior** que as de `useBusca` e `useMemo` (todos os hooks antes do `return` condicional).
- [ ] `npm run build` em `frontend/` exit 0.
**Status:** [x] done

### Task 3: Frontend — seções "Pessoas do grupo" e "Adicionar pessoas" com busca

**Objective:** Renderizar as duas listas com busca por nome e os vazios/capacidade, reusando `CampoBusca` e `TabelaRolavel`.
**Requirements Covered:** FR-002 (JSX), FR-004 (JSX), NFR-003
**Design References:** "`GrupoFormPage.tsx` (modificado)" — JSX
**Actions:**
1. Depois do `</form>`, dentro do fragmento condicionado a `grupo`, inserir o `<h2>{`Pessoas do grupo (${grupo.participantes.length}/${CAPACIDADE_GRUPO})`}</h2>` e o `<CampoBusca valor={buscaGrupo} onChange={setBuscaGrupo} placeholder="Pesquisar por nome" />`; em seguida, se `grupo.participantes.length === 0` o `<p className="vazio">Nenhum participante neste grupo.</p>` (**sem** tabela), senão a `TabelaRolavel` com colunas **Nome** e **Ações** (botão `Remover` com `className="perigo"`, `disabled={processando}`) e o vazio de busca `Nenhum resultado para "${buscaGrupo.trim()}".` (colspan 2).
2. Inserir o `<h2>Adicionar pessoas</h2>` com a decisão nesta ordem: (1) `grupo.participantes.length >= CAPACIDADE_GRUPO` → `<p className="vazio">Grupo atingiu a capacidade máxima de 15 participantes.</p>`; (2) `candidatos.length === 0` (lista **não filtrada**) → `<p className="vazio">{`Nenhum participante de ${grupo.rota} fora deste grupo.`}</p>`; (3) senão `<CampoBusca valor={buscaCandidatos} onChange={setBuscaCandidatos} placeholder="Pesquisar por nome" />` + `TabelaRolavel` (colunas **Nome**/**Ações**, botão `Adicionar`, `disabled={processando}`, vazio `Nenhum resultado para "${buscaCandidatos.trim()}".`).
3. Renderizar `{aviso && <p className="aviso">{aviso}</p>}` logo abaixo do `{erro && <p className="erro">{erro}</p>}` do topo.
**Validation:**
- [ ] `grep -n "Pessoas do grupo (\|Adicionar pessoas\|Nenhum participante neste grupo.\|fora deste grupo.\|capacidade máxima de 15" frontend/src/pages/GrupoFormPage.tsx` encontra os cinco.
- [ ] `grep -c "CampoBusca" frontend/src/pages/GrupoFormPage.tsx` ≥ 3 (import + duas buscas).
- [ ] `grep -c "TabelaRolavel" frontend/src/pages/GrupoFormPage.tsx` ≥ 3 (import + duas tabelas).
- [ ] `grep -n "className=\"aviso\"" frontend/src/pages/GrupoFormPage.tsx` encontra o aviso.
- [ ] `grep -c "\.trim()" frontend/src/pages/GrupoFormPage.tsx` ≥ 2 (os dois vazios de busca usam `buscaGrupo.trim()` / `buscaCandidatos.trim()`).
- [ ] `npm run build` em `frontend/` exit 0.
**Status:** [x] done

### Task 4: Frontend — remover e adicionar (mutações, confirmação e estados)

**Objective:** Ligar os botões das duas listas ao `PUT /api/participantes/{id}`, com confirmação no remover, recarga e aviso.
**Requirements Covered:** FR-002 (remover), FR-003, FR-005
**Design References:** "`GrupoFormPage.tsx` (modificado)" — mutações
**Actions:**
1. Implementar `alterarGrupoDoParticipante(participante, grupoId, mensagem)`: `setErro('')`, `setAviso('')`, `setProcessando(true)`; `api.put(\`/api/participantes/${participante.id}\`, { nome, whatsApp, rota, grupoId })`; `await carregar()`; `setAviso(mensagem)`; em erro `setErro(apiErrorMessage(error))`; `finally` → `setProcessando(false)`.
2. Implementar `remover(p)` com `window.confirm(\`Remover "${p.nome}" do grupo?\`)` → `alterarGrupoDoParticipante(p, null, 'Participante removido do grupo.')` e `adicionar(p)` → `alterarGrupoDoParticipante(p, grupo.id, 'Participante adicionado ao grupo.')`.
3. Ligar `onClick={() => void remover(p)}` no botão `Remover` e `onClick={() => void adicionar(p)}` no botão `Adicionar`.
4. Em `salvar`, acrescentar `setAviso('')` no início (mantendo o resto).
**Validation:**
- [ ] `grep -n "alterarGrupoDoParticipante\|window.confirm\|Participante removido do grupo.\|Participante adicionado ao grupo." frontend/src/pages/GrupoFormPage.tsx` encontra os quatro.
- [ ] `grep -n "api.put(\`/api/participantes/" frontend/src/pages/GrupoFormPage.tsx` encontra a chamada.
- [ ] `grep -n "grupoId" frontend/src/pages/GrupoFormPage.tsx` encontra o campo no corpo do PUT.
- [ ] `npm run build` em `frontend/` exit 0.
**Status:** [x] done

### Task 5: Validação final — build, CSS, backend intocado e roteiro manual

**Objective:** Fechar os NFRs e validar a tela no Docker local.
**Requirements Covered:** FR-006, NFR-001, NFR-002, NFR-003, NFR-004
**Design References:** "Testing Strategy"
**Actions:**
1. Rodar `npm run build` em `frontend/` (inclui `tsc --noEmit`): exit 0.
2. Medir `frontend/dist/assets/*.css` (`wc -c` e `gzip -c … | wc -c`): **26.800** e **5.969** (inalterados — a spec não adiciona CSS).
3. Conferir `git diff --exit-code backend frontend/src/index.css frontend/package.json frontend/src/pages/GruposPage.tsx` → exit 0.
4. **Roteiro manual no Docker local** (`docker compose up -d --build frontend` antes): abrir `/grupos` → `Editar`; conferir o título `Pessoas do grupo (N/15)` em ordem alfabética; buscar por parte do nome (sem acento/caixa) na lista do grupo; `Remover` (confirmar) e ver o contador cair + aviso + o cadastro preservado em `/participantes`; buscar candidato e `Adicionar` (contador sobe, some dos candidatos, aviso); grupo com 15 → mensagem de capacidade máxima; viewport ≤ 640px → cartões.
5. Registrar o resultado no relatório do spec.
**Validation:**
- [ ] `npm run build` em `frontend/` exit 0.
- [ ] `wc -c frontend/dist/assets/*.css` = 26.800 e `gzip -c … | wc -c` = 5.969.
- [ ] `git diff --exit-code backend frontend/src/index.css frontend/package.json frontend/src/pages/GruposPage.tsx` exit 0.
- [ ] Roteiro manual do passo 4 aprovado.
**Status:** [x] done

## Registro do smoke test (2026-12-22, local)

- `npm run build` em `frontend/`: exit 0 (`tsc --noEmit` + `vite build`, 135 módulos).
- CSS: `dist/assets/index-BIMHJZmz.css` = **26.800 bytes** / **5.969 bytes** gzip — **inalterado** (a spec não adiciona CSS).
- Único arquivo de produção alterado: `frontend/src/pages/GrupoFormPage.tsx` (+218/−59). `backend/**`, `frontend/src/index.css`, `frontend/package.json` e `frontend/src/pages/GruposPage.tsx` sem alteração desta spec (as mudanças não commitadas neles são dos specs 290/300, anteriores).
- `docker compose up -d --build frontend`: imagem reconstruída; o bundle servido contém `Pessoas do grupo (`, `Adicionar pessoas` e `fora deste grupo`.
- API pela porta 80 (grupo e participante temporários, removidos no fim — 204/204):
  - `POST /api/grupos` → 201; `POST /api/participantes` com `grupoId` → 201; `GET /api/grupos/{id}` → 1 participante;
  - `PUT /api/participantes/{id}` com `grupoId: null` → 200 e `GET /api/grupos/{id}` → 0 participantes (remover do grupo);
  - `PUT` com `grupoId` do grupo → 200 e `GET /api/grupos/{id}` → 1 participante (adicionar);
  - `PUT` com rota diferente da do grupo → `400 {"message":"Rota do participante deve ser a mesma do grupo."}` (validação do backend, exibida em `.erro`).
- Não foi possível clicar na UI (sem navegador no ambiente): o roteiro visual (ordem alfabética, busca sem acento, contador, cartões ≤ 640px) fica para conferência manual — os dados e as chamadas que a tela faz foram validados acima.
