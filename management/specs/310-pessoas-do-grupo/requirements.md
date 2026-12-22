---
name: pessoas-do-grupo
status: audited
references: V18
---

# Spec 310: Pessoas do grupo (ver, adicionar, remover e buscar)

## Value Delivery

> **V18: Pessoas do grupo na tela de editar**
>
> Na tela **Editar grupo** (`/grupos/:id`), além de nome e rota, o Jones passa a ver **as pessoas do
> grupo** e a **gerenciá-las ali mesmo**: remover alguém do grupo (o cadastro continua, só sai do
> grupo) e adicionar participantes da mesma rota que ainda não estão nele. Cada uma das duas listas
> ganha um **campo de busca por nome** igual ao das outras telas (sem acento/caixa). O backend não
> muda: `GET /api/grupos/{id}` já devolve `participantes` e `PUT /api/participantes/{id}` já aceita
> `grupoId` (para entrar ou sair do grupo) com as validações de rota e de capacidade (15). A tela
> reusa `CampoBusca`, `useBusca`, `TabelaRolavel` e `compararPorNome` — **sem CSS novo** e **sem
> mudança de API, schema ou backend**.

## Supersessions

Nenhuma. A tela `/grupos` (listagem, Spec 280) e o restante de `GrupoFormPage` (nome/rota/salvar)
permanecem como estão.

## Dependencies

| Spec | O que a spec usa |
|---|---|
| 20 (modelo-dominio) | `Grupo` (capacidade máxima 15), `Participante.GrupoId` |
| 40 (crud-participantes-grupos) | `GET /api/grupos/{id}`, `GET /api/participantes`, `PUT /api/participantes/{id}` |
| 150 (design-system-ui) | `TabelaRolavel`, `.formulario`, `.acoes`, `.aviso`, `.erro`, `.vazio` |
| 280 (busca-e-ordenacao-nas-listas) | `CampoBusca`, `useBusca` (`filtrarPorBusca`), `compararPorNome`, padrão visual das buscas |

## Functional Requirements

### FR-001: Carregar o grupo e todos os participantes

- [ ] `frontend/src/pages/GrupoFormPage.tsx` passa a guardar o grupo carregado em estado
      `const [grupo, setGrupo] = useState<Grupo | null>(null)` e a lista completa de participantes em
      `const [participantes, setParticipantes] = useState<Participante[]>([])`.
- [ ] No efeito de carga (o mesmo que já busca `/api/grupos/${id}`), buscar em paralelo:
      `api.get<Grupo>(\`/api/grupos/${id}\`)` e `api.get<Participante[]>('/api/participantes')`
      (via `Promise.all`), preenchendo `grupo`, `participantes`, `nome` e `rota` (como hoje).
- [ ] `404` no grupo continua levando a `naoEncontrado` (tela "Registro não encontrado.").
      Erro em qualquer uma das chamadas → `setErro(apiErrorMessage(error))`.
- [ ] Criar `const carregar = useCallback(async () => {...}, [id])` reutilizável (mesma lógica do
      efeito), para recarregar depois de adicionar/remover; o efeito passa a chamar `carregar`.
- [ ] O formulário e as duas seções **não somem** durante a recarga: o parágrafo
      `<p className="carregando">Carregando…</p>` só aparece quando `carregando && !grupo`; com
      `grupo` carregado, a tela renderiza `<form>` + as duas seções (inclusive durante um `carregar()`
      disparado por adicionar/remover).

### FR-002: Seção "Pessoas do grupo" (lista + busca + remover)

- [ ] Abaixo do formulário (`</form>`), renderizar a seção quando `grupo` não é `null`:
      1. Título `<h2>{`Pessoas do grupo (${grupo.participantes.length}/${CAPACIDADE_GRUPO})`}</h2>`
         (o `15` vem da constante de módulo `const CAPACIDADE_GRUPO = 15;`, com o comentário
         `// Grupo.CapacidadeMaxima`).
      2. `<CampoBusca valor={buscaGrupo} onChange={setBuscaGrupo} placeholder="Pesquisar por nome" />`.
      3. Lista filtrada por `useBusca(grupo.participantes, buscaGrupo, textosDoParticipante)`, onde
         `const textosDoParticipante = (p: Participante) => [p.nome];` é **de módulo** (função
         estável), e ordenada alfabeticamente com `[...filtrados].sort(compararPorNome)`.
- [ ] Renderizar a lista em `<TabelaRolavel>` com as colunas **Nome** e **Ações**; cada linha mostra
      `{p.nome}` e um botão `Remover` (classe `perigo`).
- [ ] Vazios: sem participantes no grupo → `<p className="vazio">Nenhum participante neste grupo.</p>`
      (**sem** renderizar a `TabelaRolavel`; o `CampoBusca` continua acima); com busca sem resultado →
      linha única `<td colSpan={2} className="vazio">{`Nenhum resultado para "${termo}".`}</td>`, onde
      `termo` é `buscaGrupo.trim()`.
- [ ] `Remover` (FR-003 para o efeito da chamada): pede confirmação
      `window.confirm(\`Remover "${p.nome}" do grupo?\`)`; cancelar não chama a API nem altera estado.

### FR-003: Mutação — remover do grupo e adicionar ao grupo

- [ ] **Remover do grupo** = `PUT /api/participantes/${p.id}` com o corpo
      `{ nome: p.nome, whatsApp: p.whatsApp, rota: p.rota, grupoId: null }` (o cadastro continua
      existindo, apenas sai do grupo). Em sucesso: recarregar (`await carregar()`) e
      `setAviso('Participante removido do grupo.')`.
- [ ] **Adicionar ao grupo** = `PUT /api/participantes/${p.id}` com o corpo
      `{ nome: p.nome, whatsApp: p.whatsApp, rota: p.rota, grupoId: grupo.id }`. Em sucesso:
      `await carregar()` e `setAviso('Participante adicionado ao grupo.')`.
- [ ] Enquanto a chamada está em andamento, `const [processando, setProcessando] = useState(false)`
      fica `true` e **todos** os botões `Remover`/`Adicionar` ficam `disabled={processando}`; no
      `finally` volta a `false`.
- [ ] Erro na chamada → `setErro(apiErrorMessage(error))` (o `.erro` do topo da tela) e nenhum aviso.
- [ ] Antes de cada operação, `setErro('')` e `setAviso('')`.

### FR-004: Seção "Adicionar pessoas" (candidatos + busca + adicionar)

- [ ] Candidatos = `participantes.filter(p => p.rota === grupo.rota && p.grupoId !== grupo.id)`
      (inclui quem está sem grupo e quem está em outro grupo da mesma rota), ordenados com
      `compararPorNome`. **A rota usada é a do grupo salvo (`grupo.rota`)**, não a do formulário.
- [ ] A seção decide nesta ordem: (1) `grupo.participantes.length >= CAPACIDADE_GRUPO` →
      `<p className="vazio">Grupo atingiu a capacidade máxima de 15 participantes.</p>` (sem busca e
      sem tabela); (2) `candidatos.length === 0` — sobre a lista **não filtrada** →
      `<p className="vazio">{`Nenhum participante de ${grupo.rota} fora deste grupo.`}</p>`;
      (3) caso contrário: título `<h2>Adicionar pessoas</h2>`,
      `<CampoBusca valor={buscaCandidatos} onChange={setBuscaCandidatos} placeholder="Pesquisar por nome" />`,
      lista filtrada com `useBusca(candidatos, buscaCandidatos, textosDoParticipante)` (mesma função de
      módulo do FR-002) e `<TabelaRolavel>` com colunas **Nome** e **Ações**, botão `Adicionar` por linha.
- [ ] Busca sem resultado na lista de candidatos → linha única
      `<td colSpan={2} className="vazio">{`Nenhum resultado para "${termo}".`}</td>` com
      `termo = buscaCandidatos.trim()` (mesmo formato do FR-002).

### FR-005: Aviso de sucesso e limpeza de estado

- [ ] A tela ganha `const [aviso, setAviso] = useState('')` e renderiza
      `{aviso && <p className="aviso">{aviso}</p>}` logo abaixo do `.erro` do topo.
- [ ] `aviso` é limpo (`setAviso('')`) no início de cada operação e ao salvar o formulário.

### FR-006: Nada muda no backend nem no CSS

- [ ] Nenhum arquivo em `backend/` é criado ou alterado.
- [ ] `frontend/src/index.css` **não** é alterado (reusa `.formulario`, `.acoes`, `.aviso`, `.erro`,
      `.vazio`, `TabelaRolavel`).
- [ ] Nenhuma dependência nova no `frontend/package.json`.

## Non-Functional Requirements

### NFR-001: Frontend — build e tipos

- [ ] `npm run build` em `frontend/` (= `tsc --noEmit && vite build`) com exit 0.

### NFR-002: Frontend — teto de CSS preservado

- [ ] `frontend/src/index.css` inalterado; CSS compilado continua `26.800 bytes` minificado /
      `5.969 bytes` gzip (limites do Spec 300: 28.672 / 7.168).

### NFR-003: Reuso (sem duplicação)

- [ ] A busca usa `CampoBusca` + `useBusca` (Spec 280) — nenhuma reimplementação de filtro.
- [ ] `textosDoParticipante` é declarado **uma** vez no módulo e usado nas duas listas.
- [ ] A tabela usa `TabelaRolavel` (Spec 150) — sem tabela/estilo novos.

### NFR-004: Backend intocado

- [ ] `git diff --exit-code backend` = 0 (nenhuma alteração no backend).

## Constraints

- Só `frontend/src/pages/GrupoFormPage.tsx` muda (mais os arquivos de spec/roadmap/vision).
- A língua e os textos seguem o padrão das outras telas (pt-BR, `.erro`/`.aviso`/`.vazio`).
- `grupoId` no corpo do `PUT` é `string` (id do grupo) ou `null` — o DTO do backend é
  `ParticipanteUpdateRequest(string Nome, string WhatsApp, Rota Rota, Guid? GrupoId)`.
- Todos os hooks novos (`useCallback`, `useEffect`, `useMemo` e as duas chamadas de `useBusca`) ficam
  **antes** do `if (naoEncontrado) { return ... }` que já existe na página (regra dos hooks do React).

## Out of Scope

- Arrastar-e-soltar, seleção múltipla, ações em lote.
- Criar/editar/excluir o **cadastro** do participante a partir desta tela (o botão `Remover` só
  desvincula do grupo).
- Expandir as pessoas na listagem `/grupos` (Spec 280).
- Mover o participante para outro grupo em um clique.
- Qualquer alteração de backend, API, schema ou migração.

## Edge Cases & Error States

- **Grupo inexistente** → `404` → tela "Registro não encontrado." (comportamento atual).
- **Grupo com 15 pessoas** → seção "Adicionar pessoas" mostra só a mensagem de capacidade máxima; a
  lista do grupo e o botão `Remover` continuam funcionando.
- **Grupo vazio** → "Nenhum participante neste grupo."; o botão de adicionar continua disponível.
- **Sem candidatos** (todos da rota já estão no grupo) → "Nenhum participante de {rota} fora deste grupo.".
- **Participante de outra rota** → não aparece como candidato.
- **Participante em outro grupo da mesma rota** → aparece como candidato; ao adicionar, passa a
  pertencer a este grupo (o `grupoId` é sobrescrito).
- **Busca sem resultado** (em qualquer das duas listas) → `Nenhum resultado para "termo".`.
- **Rota editada no formulário e não salva** → as listas continuam usando `grupo.rota` (rota salva).
- **Nome/rota editados no formulário e não salvos, seguidos de adicionar/remover** → a recarga
  (`carregar`) reatribui `nome` e `rota` a partir do grupo salvo, ou seja, **os campos do formulário
  voltam ao valor salvo** (edição não salva é descartada) — comportamento decorrente do FR-001.
- **Erro de API** (ex.: 400 de capacidade/rota, 401, rede) → `.erro` com `apiErrorMessage(error)`;
  nenhum `.aviso`.
- **Cancelar o `window.confirm`** → nenhuma requisição, nenhum aviso, nenhum erro.
- **Duplo clique** → `processando` desabilita os botões durante a chamada.
- **Termos de busca após adicionar/remover** → os dois campos (`buscaGrupo`, `buscaCandidatos`)
  **permanecem preenchidos** (não são limpos); as listas são recalculadas com o estado recarregado.
- **Salvar o formulário** → comportamento atual (navega para `/grupos`), sem alteração.
