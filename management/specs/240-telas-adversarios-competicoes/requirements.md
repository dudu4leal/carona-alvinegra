---
name: telas-adversarios-competicoes
status: audited
references: V11
---

# Spec 240: Telas de Adversários e Competições — fichas com identidade

## Value Delivery

> **V11: Catálogo de adversários e competições** (melhoria de UI)

Os cadastros de adversário e competição deixam de dividir a tela única **Cadastros** (formulário fixo no topo + tabela de uma coluna) e ganham **duas telas próprias no menu** — *Adversários* e *Competições* —, cada uma com uma lista de **fichas** que dão identidade ao registro (medalhão alvinegro com as iniciais para o adversário; chip dourado com o código para a competição), a contagem de uso (`usado em N jogos`) e a criação **sob demanda** atrás do botão **+ Novo**. A tela fica limpa para consultar e editar, o formulário só aparece quando é preciso, e no celular cada ficha ocupa a linha inteira.

**Escopo de código:** 100% frontend (`frontend/src`). Nenhum arquivo de backend, contrato HTTP ou dependência é alterado.

**Supersede parcial da Spec 220:** a `CadastrosPage` e o item de menu "Cadastros" são substituídos por `AdversariosPage` + `CompeticoesPage` e dois itens de menu; entidades, API, `Jogo` com FKs, formulários de jogo e lista oficial permanecem como estão.

## Functional Requirements

### FR-001: Menu, ícones, rotas e redirecionamento legado

- [ ] `frontend/src/components/Layout.tsx`: remover `{ para: '/cadastros', label: 'Cadastros', icone: 'cadastros' }` de `NAVEGACAO`; acrescentar, como **últimos dois itens e nessa ordem**, `{ para: '/adversarios', label: 'Adversários', icone: 'adversarios' }` e `{ para: '/competicoes', label: 'Competições', icone: 'competicoes' }`.
- [ ] `frontend/src/components/Icone.tsx`: remover `'cadastros'` de `NomeIcone` e de `CAMINHOS`; acrescentar `'adversarios'` (escudo) e `'competicoes'` (taça) em `NomeIcone` e `CAMINHOS`.
- [ ] `frontend/src/App.tsx`: registrar `/adversarios` (`AdversariosPage`), `/adversarios/:id` (`AdversarioFormPage`), `/competicoes` (`CompeticoesPage`) e `/competicoes/:id` (`CompeticaoFormPage`) dentro da rota protegida com `Layout`, no lugar das rotas `/cadastros*`.
- [ ] `frontend/src/App.tsx`: manter, na rota protegida, `<Route path="/cadastros/*" element={<Navigate to="/adversarios" replace />} />` para redirecionar atalhos antigos (`/cadastros`, `/cadastros/adversarios/:id`, `/cadastros/competicoes/:id`).
- [ ] `frontend/src/pages/CadastrosPage.tsx` é removido e nenhum arquivo o importa.

### FR-002: Tela Adversários (`frontend/src/pages/AdversariosPage.tsx`)

- [ ] Usa `CabecalhoPagina titulo="Adversários" subtitulo="Times que o Botafogo enfrenta nos jogos."` e, enquanto o formulário de criação está fechado, renderiza o botão `+ Novo` como `children` do cabeçalho.
- [ ] Ao montar, carrega em paralelo `GET /api/adversarios` e `GET /api/jogos` (`Promise.all`); erro de qualquer chamada aparece em `<p className="erro">{apiErrorMessage(error)}</p>`.
- [ ] Enquanto carrega, exibe `<p className="carregando">Carregando…</p>`.
- [ ] Contagem acima da lista (somente quando N > 0): `<p className="contagem-cadastros">` com `"{N} adversário"` para N = 1 e `"{N} adversários"` caso contrário.
- [ ] Lista `<ul className="fichas">` com um `<li className="ficha" key={id}>` por adversário, na ordem devolvida pela API:
  - `.ficha-topo`: `<span className="medalhao" aria-hidden="true">{iniciais(adversario.nome)}</span>` + `<strong className="ficha-nome">{adversario.nome}</strong>`;
  - `.ficha-rodape`: `<span className="ficha-uso">{textoUso(n)}</span>` + `<div className="acoes compactas">` com `Editar` (navega para `/adversarios/{id}`) e `Excluir` (`className="perigo"`).
- [ ] `textoUso(n)`: `"não usado em jogos"` para 0, `"usado em 1 jogo"` para 1 e `"usado em {n} jogos"` para n ≥ 2, onde `n` = quantidade de jogos da lista carregada com `jogo.adversarioId === adversario.id`.
- [ ] `iniciais(nome)`: duas ou mais palavras → primeira letra da primeira e da segunda palavra; uma palavra → duas primeiras letras; resultado em maiúsculas; nome vazio/só espaços → `"?"`.
- [ ] `Excluir` pede `window.confirm("Excluir \"{nome}\"? Esta ação não pode ser desfeita.")`; resposta `409` exibe `Não é possível excluir um adversário que possui jogos.`; qualquer outro erro exibe `apiErrorMessage(error)`.
- [ ] Estado vazio (N = 0, sem erro): `<article className="cartao">` com `<p className="vazio">Nenhum adversário cadastrado.</p>` e, enquanto o formulário está fechado, botão `Cadastrar o primeiro` que abre o formulário.
- [ ] Criação sob demanda: clicar em `+ Novo` (ou em `Cadastrar o primeiro`) exibe `<form className="formulario">` com label `Nome` + `<input autoFocus required>` e botões `Criar` (submit) e `Cancelar` (type button); `Criar` faz `POST /api/adversarios { nome }`, fecha o formulário e recarrega; `Cancelar` fecha sem enviar; erro do `POST` aparece em `<p className="erro">` e o formulário permanece aberto.

### FR-003: Tela Competições (`frontend/src/pages/CompeticoesPage.tsx`)

- [ ] Usa `CabecalhoPagina titulo="Competições" subtitulo="Campeonatos e torneios dos jogos."` e o mesmo padrão de `+ Novo`, carregamento em paralelo (`GET /api/competicoes` e `GET /api/jogos`), erro, estado vazio (`Nenhuma competição cadastrada.` + botão `Cadastrar a primeira`) e contagem (`"{N} competição"` / `"{N} competições"`).
- [ ] Cada `.ficha` usa `<span className="chip-codigo">{competicao.codigo}</span>` no `.ficha-topo` no lugar do medalhão; `.ficha-uso` conta jogos com `jogo.competicaoId === competicao.id` com o mesmo `textoUso`.
- [ ] `Editar` navega para `/competicoes/{id}`; `Excluir` usa o mesmo confirm e exibe `Não é possível excluir uma competição que possui jogos.` em `409` (demais erros: `apiErrorMessage(error)`).
- [ ] Formulário sob demanda com labels `Nome` e `Código` (input `Código` com `placeholder="BR-26"`), ambos `required`, e `POST /api/competicoes { nome, codigo }`; `Criar`/`Cancelar` como em FR-002.

### FR-004: Páginas de edição

- [ ] `frontend/src/pages/AdversarioFormPage.tsx`: navega para `/adversarios` (em vez de `/cadastros`) ao salvar, ao cancelar e no botão `Voltar` do estado 404.
- [ ] `frontend/src/pages/CompeticaoFormPage.tsx`: navega para `/competicoes` (em vez de `/cadastros`) ao salvar, ao cancelar e no botão `Voltar` do estado 404.

### FR-005: Estilos das fichas (`frontend/src/index.css`)

- [ ] Nova seção `/* ---------- Fichas de cadastro ---------- */` imediatamente antes de `/* ---------- Responsivo ---------- */`, com exatamente estas classes: `.contagem-cadastros`, `.fichas`, `.ficha`, `.ficha-topo`, `.ficha-nome`, `.ficha-rodape`, `.ficha-uso`, `.medalhao`, `.chip-codigo`.
- [ ] A seção usa apenas tokens existentes (`--ink`, `--ink-muted`, `--gold`, `--gold-soft`, `--dourado-texto`, `--linha-dourada`, `--surface`, `--line`, `--raio-g`, `--sombra-1`, `--mono`); nenhum token novo.
- [ ] `.fichas`: `display: grid; grid-template-columns: repeat(auto-fill, minmax(240px, 1fr)); gap: 0.8rem; list-style: none; margin: 0; padding: 0;` — no celular cada ficha ocupa a linha inteira.
- [ ] `.medalhao`: círculo 40×40 px, `background: var(--ink)`, `color: var(--gold)`, texto centralizado em negrito; `.chip-codigo`: pílula com `background: var(--gold-soft)`, `color: var(--dourado-texto)`, borda `--linha-dourada` e fonte `--mono`.
- [ ] `.ficha-nome`: trunca com reticências em nomes longos (`overflow: hidden; text-overflow: ellipsis; white-space: nowrap;`) sem estourar a ficha.

## Non-Functional Requirements

### NFR-001: Build

- [ ] `npx tsc --noEmit` em `frontend/` com exit 0.
- [ ] `npm run build` em `frontend/` com exit 0.

### NFR-002: Sem backend e sem dependências

- [ ] Nenhum arquivo em `backend/` criado ou modificado.
- [ ] `frontend/package.json` sem entradas novas em `dependencies`/`devDependencies`.
- [ ] `frontend/src/api/client.ts` e `frontend/src/types/index.ts` inalterados.

### NFR-003: Somente endpoints existentes

- [ ] A spec usa apenas `GET/POST /api/adversarios`, `GET/PUT/DELETE /api/adversarios/{id}`, `GET/POST /api/competicoes`, `GET/PUT/DELETE /api/competicoes/{id}` e `GET /api/jogos`.

## Constraints

- Design system do Spec 150: reutilizar `CabecalhoPagina`, `formulario`, `acoes`, `acoes compactas`, `cartao`, `vazio`, `carregando`, `erro`; nenhum componente novo.
- KISS/DRY: `AdversariosPage.tsx` e `CompeticoesPage.tsx` são arquivos irmãos independentes — sem abstração compartilhada nova (a pequena duplicação é explícita e preferível à abstração de uso único).
- Acessibilidade: o medalhão é decorativo (`aria-hidden="true"`); todas as ações têm texto visível.

## Edge Cases & Error States

- Adversário de uma palavra (`Vasco` → `VA`), de duas ou mais (`Vasco da Gama` → `VG`), com acentos preservados em maiúsculas.
- Registro sem jogos → `não usado em jogos`; com 1 → `usado em 1 jogo`; com N → `usado em N jogos`.
- Excluir registro em uso → `409` e mensagem específica; o registro só sai depois de excluir o jogo.
- Criar duplicado → `400` com a mensagem do serviço exibida em `<p className="erro">` e formulário aberto.
- Acessar `/cadastros`, `/cadastros/adversarios/x` ou `/cadastros/competicoes/x` → redireciona para `/adversarios`.
- Falha de rede no carregamento → `<p className="erro">`, lista não quebra.
- Lista vazia → estado vazio com CTA; ao abrir o formulário, o CTA some e o botão `+ Novo` do cabeçalho some (o `Cancelar` do formulário fecha).

## Dependencies

- Spec 220 (adversarios-competicoes) — endpoints, tipos (`Adversario`, `Competicao`, `Jogo`) e páginas de edição.
- Spec 150 (design-system-ui) — tokens e componentes.
- Spec 190 (chat-biriba) — `Layout.tsx`/nav e `Icone.tsx`.
