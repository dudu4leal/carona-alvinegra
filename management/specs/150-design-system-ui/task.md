<!-- PIPELINE-CONTRACT: Task completion is determined by "**Status:** [x] done" at the end of each "### Task N" section.
     Checkboxes "- [ ]" under "**Validation:**" are human verification guides — the pipeline ignores them completely.
     To mark a task as done, add "**Status:** [x] done". To mark it as pending, use "**Status:** [ ] pending". -->
# Spec 150: Design system e reestruturação visual — Implementation Tasks

## Task Order

Tasks MUST be executed sequentially in numerical order. Each task depends on the completion of all preceding tasks.

Ordem justificada: tokens/componentes antes das telas; telas antes da validação de build e deploy.

## Tasks

### Task 1: Design system em CSS

**Objective:** Tokens e estilos globais da identidade Alvinegro premium.
**Requirements Covered:** FR-001, FR-004, FR-005, FR-007, FR-008
**Design References:** "Tokens", "CSS — seções"
**Actions:**
1. Reescrever `frontend/src/index.css` com tokens, base, botões, formulários, tabelas, selos, cartões,
   avisos, estados, login, lista e quadro de alocação.
2. Adicionar responsivo (≤820px) e `prefers-reduced-motion`.
3. Manter **toda** cor em token: nenhuma cor crua fora do `:root` (tokens derivados para hover, bordas
   semânticas, realces e halos).
**Validation:**
- [ ] `grep -n "\-\-gold" frontend/src/index.css` encontra o token.
- [ ] `.selo-pago`, `.pagina-topo` e `.carregando` existem.
- [ ] `awk '/^:root/,/^}/' frontend/src/index.css` contém todas as cores; nenhum `#hex`/`rgba()` fora dele.
**Status:** [x] done

### Task 2: Componentes e navegação

**Objective:** Marca, ícones e cabeçalho reutilizável.
**Requirements Covered:** FR-002, FR-003
**Design References:** "`Icone`", "`CabecalhoPagina`", "`Layout`", "`LoginPage`"
**Actions:**
1. Criar `Icone` (SVGs inline) e `CabecalhoPagina`.
2. Refazer `Layout` com marca, nav com ícones e `Sair`.
3. Refazer `LoginPage` com cartão central e marca.
**Validation:**
- [ ] `grep -n "CabecalhoPagina" frontend/src/components/CabecalhoPagina.tsx` retorna o componente.
- [ ] `Layout` usa `Icone` na navegação e na marca.
**Status:** [x] done

### Task 3: Aplicar nas telas

**Objective:** Cabeçalhos com contexto e selos de status.
**Requirements Covered:** FR-003, FR-004, FR-005, FR-006, FR-008
**Design References:** "Ajustes por tela", "`TabelaRolavel`"
**Actions:**
1. Trocar `h1` por `CabecalhoPagina` nas telas de Grupos, Participantes, Jogos, Pagamentos, Alocação e Lista.
2. Selo de rota/código em Grupos, Participantes e Jogos.
3. Selos pago/não pago em Pagamentos e convocação; `selo-parcial` no grupo incompleto.
4. Tabelas dentro de `TabelaRolavel` (rolagem no contêiner, colunas alinhadas no celular) e ações da
   tabela dentro de `<div class="acoes">` para o botão compacto de `td .acoes button` (FR-004).
5. Estados: `.carregando` em todo carregamento e `.vazio` em todo estado vazio (FR-008).
**Validation:**
- [ ] `grep -rn "CabecalhoPagina" frontend/src/pages | wc -l` ≥ 6.
- [ ] `grep -rn "selo-pago" frontend/src/pages | wc -l` ≥ 2.
- [ ] `grep -rln "className=\"carregando\"" frontend/src/pages | wc -l` = 11.
- [ ] `grep -rln "className=\"vazio\"" frontend/src/pages | wc -l` ≥ 6.
**Status:** [x] done

### Task 4: Build e deploy local

**Objective:** Provar que o novo visual compila e é servido.
**Requirements Covered:** NFR
**Design References:** "Testing Strategy"
**Actions:**
1. `npm run build` e verificar tamanho do CSS.
2. `docker compose up -d --build frontend` e validar o bundle servido.
**Validation:**
- [x] CSS compilado ≤ 15 kB (11,05 kB).
- [x] SPA responde 200 e o CSS servido contém `--gold` e `selo-pago`.
**Status:** [x] done
