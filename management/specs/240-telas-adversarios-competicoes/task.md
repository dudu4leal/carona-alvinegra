<!-- PIPELINE-CONTRACT: Task completion is determined by "**Status:** [x] done" at the end of each "### Task N" section.
     Checkboxes "- [ ]" under "**Validation:**" are human verification guides — the pipeline ignores them completely.
     To mark a task as done, add "**Status:** [x] done". To mark it as pending, use "**Status:** [ ] pending". -->
# Spec 240: Telas de Adversários e Competições — Implementation Tasks

## Task Order

Tasks MUST be executed sequentially in numerical order. Each task depends on the completion of all preceding tasks.

## Tasks

### Task 1: CSS das fichas e tela Adversários

**Objective:** Criar os estilos das fichas e a página `AdversariosPage` com medalhão, contagem de uso e criação sob demanda.
**Requirements Covered:** FR-002, FR-005
**Design References:** "Component: `AdversariosPage`", "Component: CSS — Fichas de cadastro"
**Actions:**
1. Em `frontend/src/index.css`, inserir a seção `/* ---------- Fichas de cadastro ---------- */` imediatamente antes de `/* ---------- Responsivo ---------- */` com o CSS do design (`.contagem-cadastros`, `.fichas`, `.ficha`, `.ficha-topo`, `.medalhao`, `.chip-codigo`, `.ficha-nome`, `.ficha-rodape`, `.ficha-uso`).
2. Criar `frontend/src/pages/AdversariosPage.tsx` exatamente como no design (`iniciais`, `textoUso`, estados, `+ Novo`, formulário sob demanda, lista de fichas, estado vazio, exclusão com 409).
**Validation:**
- [ ] `grep -n "Fichas de cadastro" frontend/src/index.css` encontra a seção antes de `Responsivo`.
- [ ] `ls frontend/src/pages/AdversariosPage.tsx` existe.
- [ ] `npx tsc --noEmit` em `frontend/` exit 0.
**Status:** [x] done

### Task 2: Tela Competições

**Objective:** Criar a página `CompeticoesPage` com chip de código e formulário de dois campos.
**Requirements Covered:** FR-003, FR-005
**Design References:** "Component: `CompeticoesPage`"
**Actions:**
1. Criar `frontend/src/pages/CompeticoesPage.tsx` conforme a tabela de diferenças do design (título, endpoint, `.chip-codigo`, `competicaoId`, mensagens, formulário `Nome` + `Código`).
2. Reutilizar as classes de ficha criadas na Task 1 (nenhum CSS novo).
**Validation:**
- [ ] `ls frontend/src/pages/CompeticoesPage.tsx` existe.
- [ ] `grep -n "chip-codigo" frontend/src/pages/CompeticoesPage.tsx` encontra o chip.
- [ ] `npx tsc --noEmit` em `frontend/` exit 0.
**Status:** [x] done

### Task 3: Menu, ícones, rotas, redirect legado e páginas de edição

**Objective:** Ligar as duas telas na navegação, aposentar "Cadastros" e ajustar o destino das páginas de edição.
**Requirements Covered:** FR-001, FR-004
**Design References:** "Component: Navegação, ícones, rotas e páginas de edição"
**Actions:**
1. `Icone.tsx`: remover `'cadastros'` e adicionar `'adversarios'` e `'competicoes'` em `NomeIcone`/`CAMINHOS` com os paths do design.
2. `Layout.tsx`: substituir o item `/cadastros` pelos itens `/adversarios` e `/competicoes` (últimos, nessa ordem).
3. `App.tsx`: trocar imports e rotas (`/adversarios`, `/adversarios/:id`, `/competicoes`, `/competicoes/:id`) e acrescentar o redirect `/cadastros/*` → `/adversarios`.
4. `AdversarioFormPage.tsx` e `CompeticaoFormPage.tsx`: `navigate('/adversarios')` e `navigate('/competicoes')`.
5. Remover `frontend/src/pages/CadastrosPage.tsx`.
**Validation:**
- [ ] `grep -rn "CadastrosPage" frontend/src` não retorna nada.
- [ ] `grep -n "para: '/adversarios'\|para: '/competicoes'" frontend/src/components/Layout.tsx` encontra os dois itens.
- [ ] `grep -rn "cadastros" frontend/src/pages/AdversarioFormPage.tsx frontend/src/pages/CompeticaoFormPage.tsx` não retorna nada.
- [ ] `npx tsc --noEmit` em `frontend/` exit 0.
**Status:** [x] done

### Task 4: Verificação final

**Objective:** Validar build, servir a stack e registrar o smoke.
**Requirements Covered:** NFR-001, NFR-002, NFR-003
**Design References:** "Testing Strategy"
**Actions:**
1. Rodar `npx tsc --noEmit` e `npm run build` em `frontend/`.
2. Rodar `git status --short backend/` e `git diff --stat -- frontend/package.json frontend/src/api/client.ts frontend/src/types/index.ts` (devem estar vazios quanto a esta spec).
3. Reconstruir só o `frontend` (`docker compose up -d --build frontend`) e conferir `/adversarios`, `/competicoes` e `/cadastros` respondendo `200`.
**Validation:**
- [ ] `npx tsc --noEmit` exit 0; `npm run build` exit 0.
- [ ] `curl` em `/adversarios`, `/competicoes` e `/cadastros` retorna `200` (SPA).
- [ ] Nenhum arquivo novo/alterado em `backend/` por esta spec; `client.ts`, `types/index.ts` e `package.json` sem diff.
**Status:** [x] done
