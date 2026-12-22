<!-- PIPELINE-CONTRACT: Task completion is determined by "**Status:** [x] done" at the end of each "### Task N" section.
     Checkboxes "- [ ]" under "**Validation:**" are human verification guides — the pipeline ignores them completely.
     To mark a task as done, add "**Status:** [x] done". To mark it as pending, use "**Status:** [ ] pending". -->
# Spec 280: Busca por nome e ordenação alfabética nas listas — Implementation Tasks

## Task Order

Tasks MUST be executed sequentially in numerical order. Each task depends on the completion of all preceding tasks.

Ordem justificada: a infraestrutura de busca (`lib/busca.ts`, `hooks/useBusca.ts`, `CampoBusca.tsx`) e o
comparador compartilhado (`lib/ordenacaoParticipante.ts`) vêm antes das páginas que os consomem; as
páginas são independentes entre si e vêm em ordem de importância para o cliente (Participantes, Grupos,
Participantes do jogo, Pagamentos, Jogos, Adversários, Competições); o build, o orçamento de CSS e o
diff de backend fecham no fim.

## Tasks

### Task 1: SDD — V15 e roadmap

**Objective:** Registrar o valor V15 na vision e a entrada do spec 280 (`busca-e-ordenacao-nas-listas`) no roadmap, com o grafo de dependências.
**Requirements Covered:** rastreabilidade de FR-001..FR-010
**Design References:** "Design Approach"
**Actions:**
1. `management/vision.md`: adicionar o bloco `V15` com `**Delivered by:** Spec 280 (busca-e-ordenacao-nas-listas)`.
2. `management/roadmap.md`: adicionar a linha `| 280 | busca-e-ordenacao-nas-listas | created | V15 |` e a entrada do 280 no grafo de dependências.
3. Criar `management/specs/280-busca-e-ordenacao-nas-listas/{requirements.md,design.md,task.md}`.
**Validation:**
- [ ] `grep -n "V15" management/vision.md` encontra o bloco.
- [ ] `grep -n "^| 280 | busca-e-ordenacao-nas-listas |" management/roadmap.md` encontra a linha com `V15`.
- [ ] `grep -n "280 (busca-e-ordenacao-nas-listas)" management/roadmap.md` encontra a entrada do grafo.
- [ ] `ls management/specs/280-busca-e-ordenacao-nas-listas` lista os três arquivos.
**Status:** [x] done

### Task 2: Frontend — infraestrutura de busca e comparador compartilhado

**Objective:** Criar as peças reutilizáveis de busca (`lib/busca.ts`, `hooks/useBusca.ts`, `components/CampoBusca.tsx`) e o comparador de participante compartilhado (`lib/ordenacaoParticipante.ts`), sem nenhuma regra CSS nova.
**Requirements Covered:** FR-001, FR-009, FR-010
**Design References:** "`lib/busca.ts`", "`hooks/useBusca.ts`", "`components/CampoBusca.tsx`", "`lib/ordenacaoParticipante.ts`"
**Actions:**
1. Criar `frontend/src/lib/busca.ts` com `normalizar`, `termosDaBusca`, `corresponde` e `filtrarPorBusca` exatamente como no design.
2. Criar `frontend/src/hooks/useBusca.ts` com o `useMemo` sobre `filtrarPorBusca`.
3. Criar `frontend/src/components/CampoBusca.tsx` com `className="formulario campo-busca"`, `<input type="search">` controlado e botão `Limpar` condicional.
4. Criar `frontend/src/lib/ordenacaoParticipante.ts` com `CampoParticipante`, `CAMPOS_ORDENACAO_PARTICIPANTE`, `ParticipanteOrdenavel` e `criarComparadorParticipante`.
**Validation:**
- [ ] `grep -n "export function normalizar\|export function termosDaBusca\|export function corresponde\|export function filtrarPorBusca" frontend/src/lib/busca.ts` retorna as 4 linhas.
- [ ] `grep -n "export function useBusca" frontend/src/hooks/useBusca.ts` retorna 1 linha.
- [ ] `grep -n "formulario campo-busca\|type=\"search\"\|Limpar" frontend/src/components/CampoBusca.tsx` encontra os três.
- [ ] `grep -n "export function criarComparadorParticipante" frontend/src/lib/ordenacaoParticipante.ts` retorna 1 linha.
- [ ] `git diff --exit-code frontend/src/index.css` exit 0 (nenhuma regra CSS nova).
**Status:** [x] done

### Task 3: Participantes — busca por nome e ordenação sobre o filtro

**Objective:** Aplicar a busca por nome em `/participantes` e passar a usar o comparador compartilhado, mantendo a ordenação do Spec 130 sobre a lista filtrada.
**Requirements Covered:** FR-002, FR-009, FR-010
**Design References:** "`ParticipantesPage.tsx` (modificado)"
**Actions:**
1. Remover o `type CampoParticipante`, a constante `CAMPOS_ORDENACAO` e o `useCallback` do comparador; importar `CampoParticipante`, `CAMPOS_ORDENACAO_PARTICIPANTE` e `criarComparadorParticipante` de `../lib/ordenacaoParticipante`, além de `CampoBusca` e `useBusca`.
2. Adicionar `textosDoParticipante` de módulo, estado `busca`, `visiveis = useBusca(participantes, busca, textosDoParticipante)`, `comparar = useMemo(() => criarComparadorParticipante(grupoPorId), [grupoPorId])`, `useOrdenacao(visiveis, comparar, 'nome', compararPorNome)` e `termo = busca.trim()`.
3. Renderizar `<CampoBusca valor={busca} onChange={setBusca} placeholder="Pesquisar por nome" />` no ramo carregado, acima do `SeletorOrdenacao` (que passa a receber `campos={CAMPOS_ORDENACAO_PARTICIPANTE}`).
4. Trocar a linha de vazio (`colSpan={5}`) pela regra base-vazia × busca-sem-resultado do design.
**Validation:**
- [ ] `grep -n "CampoBusca\|useBusca\|criarComparadorParticipante\|CAMPOS_ORDENACAO_PARTICIPANTE" frontend/src/pages/ParticipantesPage.tsx` encontra os quatro.
- [ ] `grep -n "Nenhum resultado para" frontend/src/pages/ParticipantesPage.tsx` encontra 1 ocorrência.
- [ ] `grep -n "type CampoParticipante" frontend/src/pages/ParticipantesPage.tsx` não encontra nada.
- [ ] `npm run build` em `frontend/` conclui com exit 0.
**Status:** [x] done

### Task 4: Grupos — busca por nome

**Objective:** Aplicar a busca por nome em `/grupos`, mantendo a ordenação do Spec 130 sobre a lista filtrada.
**Requirements Covered:** FR-003, FR-009
**Design References:** "`GruposPage.tsx` (modificado)"
**Actions:**
1. Importar `CampoBusca` e `useBusca`; adicionar `textosDoGrupo` de módulo.
2. Adicionar estado `busca`, `visiveis = useBusca(grupos, busca, textosDoGrupo)`, passar `visiveis` ao `useOrdenacao` e `termo = busca.trim()`.
3. Renderizar `<CampoBusca valor={busca} onChange={setBusca} placeholder="Pesquisar por nome" />` no ramo carregado, acima do `SeletorOrdenacao`.
4. Trocar a linha de vazio (`colSpan={4}`) pela regra base-vazia × busca-sem-resultado.
**Validation:**
- [ ] `grep -n "CampoBusca\|useBusca" frontend/src/pages/GruposPage.tsx` encontra os dois.
- [ ] `grep -n "Nenhum resultado para" frontend/src/pages/GruposPage.tsx` encontra 1 ocorrência.
- [ ] `npm run build` em `frontend/` conclui com exit 0.
**Status:** [x] done

### Task 5: Participantes do jogo — busca por nome e ordenação alfabética

**Objective:** Dar à tela de convocação (`/jogos/:id/participantes`) busca por nome e ordenação por Nome/Rota/Grupo, com `Nome` crescente por padrão — resolve a dor dos 1000+ registros na ordem crua do banco.
**Requirements Covered:** FR-004, FR-009, FR-010
**Design References:** "`JogoParticipantesPage.tsx` (modificado)"
**Actions:**
1. Importar `CampoBusca`, `CabecalhoOrdenavel`, `SeletorOrdenacao`, `useBusca`, `{ compararPorNome, useOrdenacao }` (de `../hooks/useOrdenacao`) e `{ CAMPOS_ORDENACAO_PARTICIPANTE, criarComparadorParticipante }` + `type { CampoParticipante }` (de `../lib/ordenacaoParticipante`).
2. Adicionar `textosDoParticipante` de módulo, estado `busca`, `visiveis`, `comparar = useMemo(...)`, `useOrdenacao(visiveis, comparar, 'nome', compararPorNome)` e `termo = busca.trim()`.
3. Renderizar `CampoBusca` + `SeletorOrdenacao` entre o bloco do jogo e a `TabelaRolavel`.
4. Trocar os `<th>` de `Nome`, `Rota` e `Grupo` por `CabecalhoOrdenavel`; iterar `ordenados`; trocar a linha de vazio (`colSpan={5}`) pela regra base-vazia × busca-sem-resultado.
**Validation:**
- [ ] `grep -n "CampoBusca\|SeletorOrdenacao\|CabecalhoOrdenavel\|useOrdenacao\|useBusca" frontend/src/pages/JogoParticipantesPage.tsx` encontra os cinco.
- [ ] `grep -c "CabecalhoOrdenavel" frontend/src/pages/JogoParticipantesPage.tsx` retorna 4 (import + 3 colunas).
- [ ] `grep -n "Nenhum resultado para" frontend/src/pages/JogoParticipantesPage.tsx` encontra 1 ocorrência.
- [ ] `npm run build` em `frontend/` conclui com exit 0.
**Status:** [x] done

### Task 6: Pagamentos — busca por participante e ordenação alfabética

**Objective:** Aplicar a busca por participante e a coluna `Participante` ordenável em `/pagamentos`, limpando o termo ao trocar de jogo.
**Requirements Covered:** FR-005, FR-009
**Design References:** "`PagamentosPage.tsx` (modificado)"
**Actions:**
1. Importar `CampoBusca`, `CabecalhoOrdenavel`, `SeletorOrdenacao`, `useBusca`, `{ compararPorNome, useOrdenacao }`; adicionar `CampoPagamento`, `CAMPOS_ORDENACAO` e `textosDoConvocado` de módulo.
2. Adicionar estado `busca` e `setBusca('')` no `useEffect` que depende de `[jogoId, carregarJogo]`.
3. Derivar `visiveis = useBusca(convocados, busca, textosDoConvocado)`, `useOrdenacao(visiveis, compararPorNome, 'participante', compararPorNome)` e `termo = busca.trim()`.
4. No ramo `convocados.length > 0`, renderizar `CampoBusca` (placeholder `Pesquisar por participante`) + `SeletorOrdenacao`; coluna `Participante` vira `CabecalhoOrdenavel`; iterar `ordenados`; linha de vazio (`colSpan={5}`) com `Nenhum resultado para "<termo>".`.
**Validation:**
- [ ] `grep -n "CampoBusca\|SeletorOrdenacao\|CabecalhoOrdenavel\|useBusca\|useOrdenacao" frontend/src/pages/PagamentosPage.tsx` encontra os cinco.
- [ ] `grep -n "setBusca('')" frontend/src/pages/PagamentosPage.tsx` encontra 1 ocorrência.
- [ ] `grep -n "Nenhum resultado para" frontend/src/pages/PagamentosPage.tsx` encontra 1 ocorrência.
- [ ] `npm run build` em `frontend/` conclui com exit 0.
**Status:** [x] done

### Task 7: Jogos — busca por adversário/competição e ordenação por adversário ou data

**Objective:** Aplicar busca e ordenação em `/jogos` (padrão Data crescente; Adversário em ordem alfabética).
**Requirements Covered:** FR-006, FR-009
**Design References:** "`JogosPage.tsx` (modificado)"
**Actions:**
1. Importar `CampoBusca`, `CabecalhoOrdenavel`, `SeletorOrdenacao`, `useBusca` e `useOrdenacao`; adicionar `CampoJogo`, `CAMPOS_ORDENACAO`, `textosDoJogo`, `compararAdversario` e `desempatarJogo` de módulo.
2. Adicionar estado `busca`, `comparar` memoizado, `visiveis`, `useOrdenacao(visiveis, comparar, 'data', desempatarJogo)` e `termo = busca.trim()`.
3. No ramo `!carregando`, renderizar `CampoBusca` (placeholder `Pesquisar por adversário ou competição`) + `SeletorOrdenacao` acima da tabela; `Adversário` e `Data` viram `CabecalhoOrdenavel`; iterar `ordenados`; linha de vazio (`colSpan={6}`) pela regra base-vazia × busca-sem-resultado.
**Validation:**
- [ ] `grep -n "CampoBusca\|SeletorOrdenacao\|CabecalhoOrdenavel\|useBusca\|useOrdenacao" frontend/src/pages/JogosPage.tsx` encontra os cinco.
- [ ] `grep -n "Nenhum resultado para" frontend/src/pages/JogosPage.tsx` encontra 1 ocorrência.
- [ ] `npm run build` em `frontend/` conclui com exit 0.
**Status:** [x] done

### Task 8: Adversários — busca por nome nas fichas

**Objective:** Aplicar busca por nome, ordem A–Z no cliente e contagem sobre a lista visível em `/adversarios`.
**Requirements Covered:** FR-007, FR-009
**Design References:** "`AdversariosPage.tsx` (modificado)"
**Actions:**
1. Importar `useMemo`, `CampoBusca`, `useBusca` e `compararPorNome`; adicionar `textosDoAdversario` de módulo.
2. Adicionar estado `busca`, `filtrados = useBusca(adversarios, busca, textosDoAdversario)` e `visiveis = useMemo(() => [...filtrados].sort(compararPorNome), [filtrados])`.
3. No ramo `adversarios.length > 0`, renderizar `CampoBusca` (placeholder `Pesquisar por nome`), contagem com `visiveis.length` (só quando `visiveis.length > 0`), `<ul className="fichas">` com `visiveis` ou `<p className="vazio">` com `Nenhum resultado para "<termo>".`.
4. Preservar o estado vazio de cadastro (`Nenhum adversário cadastrado.` + `Cadastrar o primeiro`) e os fluxos de criar/excluir.
**Validation:**
- [ ] `grep -n "CampoBusca\|useBusca\|compararPorNome" frontend/src/pages/AdversariosPage.tsx` encontra os três.
- [ ] `grep -n "Nenhum resultado para" frontend/src/pages/AdversariosPage.tsx` encontra 1 ocorrência.
- [ ] `grep -n "Nenhum adversário cadastrado." frontend/src/pages/AdversariosPage.tsx` continua encontrando o estado vazio de cadastro.
- [ ] `npm run build` em `frontend/` conclui com exit 0.
**Status:** [x] done

### Task 9: Competições — busca por nome ou código nas fichas

**Objective:** Aplicar busca por nome/código, ordem A–Z no cliente e contagem sobre a lista visível em `/competicoes`.
**Requirements Covered:** FR-008, FR-009
**Design References:** "`CompeticoesPage.tsx` (modificado)"
**Actions:**
1. Importar `useMemo`, `CampoBusca`, `useBusca` e `compararPorNome`; adicionar `textosDaCompeticao` de módulo (`[c.nome, c.codigo]`).
2. Adicionar estado `busca`, `filtrados` e `visiveis` (ordenados por `compararPorNome`).
3. No ramo `competicoes.length > 0`, renderizar `CampoBusca` (placeholder `Pesquisar por nome ou código`), contagem com `visiveis.length` (`competição`/`competições`, só quando `visiveis.length > 0`), fichas com `visiveis` ou `<p className="vazio">` com `Nenhum resultado para "<termo>".`.
4. Preservar o estado vazio de cadastro (`Nenhuma competição cadastrada.` + `Cadastrar a primeira`) e os fluxos de criar/excluir.
**Validation:**
- [ ] `grep -n "CampoBusca\|useBusca\|compararPorNome" frontend/src/pages/CompeticoesPage.tsx` encontra os três.
- [ ] `grep -n "Nenhum resultado para" frontend/src/pages/CompeticoesPage.tsx` encontra 1 ocorrência.
- [ ] `grep -n "Nenhuma competição cadastrada." frontend/src/pages/CompeticoesPage.tsx` continua encontrando o estado vazio de cadastro.
- [ ] `npm run build` em `frontend/` conclui com exit 0.
**Status:** [x] done

### Task 10: Validação final — build, orçamento de CSS, diffs e roteiro manual

**Objective:** Fechar os NFRs e o roteiro manual da spec: build, teto de CSS do Spec 270, ausência de mudança em backend/contrato/dependências e verificação funcional das 7 telas.
**Requirements Covered:** FR-009, NFR-001, NFR-002, NFR-003, NFR-004
**Design References:** "Testing Strategy"
**Actions:**
1. Rodar `npm run build` em `frontend/` e conferir exit 0.
2. Medir `frontend/dist/assets/*.css` (`wc -c` e `gzip -c … | wc -c`) e confirmar ≤ 26.624 / ≤ 6.144.
3. Conferir `git diff --stat -- backend/` vazio e `git diff -- frontend/package.json frontend/src/api/client.ts frontend/src/types/index.ts frontend/src/index.css` vazio.
4. Executar o roteiro manual da "Testing Strategy" (itens 7 a 15): busca ao vivo, acentos, múltiplos termos, `Limpar`, ordenação sobre o filtrado, convocar/desconvocar com termo ativo, troca de jogo em Pagamentos, estados vazios e viewport ≤ 640px.
5. Conferir os `grep`s dos itens 5 e 6 da "Testing Strategy" (as 7 páginas com `CampoBusca`/`useBusca` e as 7 páginas com a mensagem de busca).
**Validation:**
- [ ] `npm run build` em `frontend/` exit 0.
- [ ] `wc -c frontend/dist/assets/*.css` ≤ 26.624 e `gzip -c frontend/dist/assets/*.css | wc -c` ≤ 6.144.
- [ ] `git diff --stat -- backend/` vazio; `git diff -- frontend/package.json frontend/src/api/client.ts frontend/src/types/index.ts frontend/src/index.css` vazio.
- [ ] `grep -rln "CampoBusca" frontend/src/pages` lista as 7 páginas.
- [ ] `grep -rln "Nenhum resultado para" frontend/src/pages` lista as 7 páginas cobertas (as mesmas do grep de `CampoBusca`).
**Status:** [x] done
