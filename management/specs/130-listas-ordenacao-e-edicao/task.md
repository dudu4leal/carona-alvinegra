<!-- PIPELINE-CONTRACT: Task completion is determined by "**Status:** [x] done" at the end of each "### Task N" section.
     Checkboxes "- [ ]" under "**Validation:**" are human verification guides — the pipeline ignores them completely.
     To mark a task as done, add "**Status:** [x] done". To mark it as pending, use "**Status:** [ ] pending". -->
# Spec 130: Ordenação das listas e edição em tela própria — Implementation Tasks

## Task Order

Tasks MUST be executed sequentially in numerical order. Each task depends on the completion of all preceding tasks.

Ordem justificada: as peças reutilizáveis (hook e cabeçalho) vêm antes das listas que as consomem; as telas de
edição e as rotas vêm depois das listas que navegam para elas; o build valida tudo no fim.

## Tasks

### Task 1: Hook de ordenação e cabeçalho ordenável

**Objective:** Infraestrutura de ordenação reutilizável pelas duas listas.
**Requirements Covered:** FR-001, FR-002
**Design References:** "`useOrdenacao`", "`CabecalhoOrdenavel`"
**Actions:**
1. Criar `frontend/src/hooks/useOrdenacao.ts` com o tipo `Direcao` e o hook do design.
2. Criar `frontend/src/components/CabecalhoOrdenavel.tsx` com `aria-sort` e setas `↕`/`▲`/`▼`.
3. Adicionar `th .ordenar` ao `index.css`.
**Validation:**
- [ ] `grep -n "export function useOrdenacao" frontend/src/hooks/useOrdenacao.ts` retorna 1.
- [ ] `CabecalhoOrdenavel` renderiza `↕` quando inativo e `▲`/`▼` quando ativo.
**Status:** [x] done

### Task 2: Lista de participantes

**Objective:** Ordenar por nome/rota/grupo, editar em rota própria e confirmar exclusão.
**Requirements Covered:** FR-001, FR-003, FR-004
**Design References:** "`ParticipantesPage` (editar)"
**Actions:**
1. Remover `editandoId`, `editar()` e o `PUT` do corpo da lista; manter criação inline.
2. Adicionar `useOrdenacao` com comparador memoizado por `grupoPorId` (nome/rota/grupo, sem grupo por último, desempate por nome).
3. Cabeçalhos de `Nome`, `Rota` e `Grupo` viram `CabecalhoOrdenavel`.
4. `Editar` navega para `/participantes/{id}`.
5. `Excluir` chama `window.confirm` com o nome antes do `DELETE`.
**Validation:**
- [ ] `grep -n "useOrdenacao\|CabecalhoOrdenavel" frontend/src/pages/ParticipantesPage.tsx` encontra os dois.
- [ ] `grep -n "window.confirm" frontend/src/pages/ParticipantesPage.tsx` encontra a confirmação.
- [ ] O arquivo não contém mais `api.put`.
**Status:** [x] done

### Task 3: Lista de grupos

**Objective:** Ordenar por nome/rota/quantidade, editar em rota própria e confirmar exclusão.
**Requirements Covered:** FR-002, FR-003, FR-004
**Design References:** "`GruposPage` (editar)"
**Actions:**
1. Remover `editandoId`, `editar()` e o `PUT` do corpo da lista; manter criação inline.
2. Adicionar `useOrdenacao` (nome/rota/participantes, desempate por nome) e `CabecalhoOrdenavel` nas três colunas.
3. `Editar` navega para `/grupos/{id}`.
4. `Excluir` chama `window.confirm` com o nome antes do `DELETE`; 409 mantém a mensagem atual.
**Validation:**
- [ ] `grep -n "useOrdenacao\|CabecalhoOrdenavel" frontend/src/pages/GruposPage.tsx` encontra os dois.
- [ ] `grep -n "window.confirm" frontend/src/pages/GruposPage.tsx` encontra a confirmação.
- [ ] O arquivo não contém mais `api.put`.
**Status:** [x] done

### Task 4: Telas de edição e rotas

**Objective:** Editar participante e grupo em páginas dedicadas.
**Requirements Covered:** FR-003
**Design References:** "`ParticipanteFormPage`", "`GrupoFormPage`", "`App.tsx`"
**Actions:**
1. Criar `ParticipanteFormPage` (carrega participante + grupos, salva com `PUT`, volta para `/participantes`, trata 404).
2. Criar `GrupoFormPage` (carrega grupo, salva com `PUT`, volta para `/grupos`, trata 404 e 400).
3. Registrar `/participantes/:id` e `/grupos/:id` em `App.tsx`.
**Validation:**
- [ ] `grep -n "participantes/:id\|grupos/:id" frontend/src/App.tsx` encontra as duas rotas.
- [ ] As páginas usam `useParams` e `useNavigate`.
- [ ] `npm run build` em `frontend/` conclui com exit 0.
**Status:** [x] done
