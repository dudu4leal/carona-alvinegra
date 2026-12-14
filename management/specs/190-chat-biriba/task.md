<!-- PIPELINE-CONTRACT: Task completion is determined by "**Status:** [x] done" at the end of each "### Task N" section.
     Checkboxes "- [ ]" under "**Validation:**" are human verification guides — the pipeline ignores them completely.
     To mark a task as done, add "**Status:** [x] done". To mark it as pending, use "**Status:** [ ] pending". -->
# Spec 190: Chat Biriba — painel lateral de IA — Implementation Tasks

## Task Order

Tasks MUST be executed sequentially in numerical order. Each task depends on the completion of all preceding tasks.

## Tasks

### Task 1: Componente `ChatBiriba` e estilos

**Objective:** Criar o painel de chat com histórico, botão "Situação" e aplicação de propostas, com estilos no design system.
**Requirements Covered:** FR-001, FR-002, FR-003, FR-004
**Design References:** "Component: `ChatBiriba`", "CSS"
**Actions:**
1. Criar `frontend/src/components/ChatBiriba.tsx` conforme o design (props, estado, tipos de mensagem, `situacao`, `enviar`, `aplicar`, `marcarStatus`, `descricaoDaAcao`, JSX do `aside` + botão flutuante).
2. Adicionar a seção `/* ---------- Chat Biriba ---------- */` em `frontend/src/index.css` (layout, FAB, painel, mensagens, composer e gaveta em ≤1020px).
**Validation:**
- [ ] `grep -n "export default function ChatBiriba" frontend/src/components/ChatBiriba.tsx` encontra o componente.
- [ ] `grep -n "chat-biriba" frontend/src/index.css` encontra os estilos.
**Status:** [x] done

### Task 2: Integrar na `AlocacaoPage` e remover a UI antiga

**Objective:** Exibir o `ChatBiriba` ao lado do conteúdo e remover botão/cartões antigos.
**Requirements Covered:** FR-001, FR-005
**Design References:** "Component: `AlocacaoPage`"
**Actions:**
1. Remover estados/funções/efeitos/imports de explicação e copiloto antigos, o botão `Explicar alocação`, o `disabled={interpretando || aplicando}` do seletor de Jogo e os cartões `Explicação`/`Copiloto`.
2. Envolver o retorno em `div.alocacao-layout` + `section.alocacao-conteudo` e renderizar `<ChatBiriba jogoId={jogoId} alocacoes={alocacoes} participantes={participantes} onRecarregar={recarregar} />`.
**Validation:**
- [ ] `grep -n "ChatBiriba" frontend/src/pages/AlocacaoPage.tsx` encontra import e uso.
- [ ] `grep -n "Explicar alocação\|Copiloto" frontend/src/pages/AlocacaoPage.tsx` não encontra nada.
**Status:** [x] done

### Task 3: Verificação final

**Objective:** Garantir que o frontend compila e o backend permanece verde.
**Requirements Covered:** NFR
**Design References:** "Testing Strategy"
**Actions:**
1. Rodar `npx tsc --noEmit` e `npm run build` em `frontend/`.
2. Rodar `dotnet test backend/tests/CaronaAlvinegra.Domain.Tests`.
**Validation:**
- [ ] `npx tsc --noEmit` exit 0.
- [ ] `npm run build` exit 0.
- [ ] `dotnet test` 0 falhas.
**Status:** [x] done
