---
name: busca-e-ordenacao-nas-listas
status: audited
references: V15
---

# Spec 280: Busca por nome e ordenação alfabética nas listas

## Value Delivery

> **V15: Busca e ordenação nas listas**
>
> Nas listas de cadastro e seleção do back-office, o Jones pode **digitar parte do nome e ver a lista
> filtrando enquanto digita** — ignorando acento e caixa (`jose` encontra `José`, `sil` encontra `Silva`)
> e aceitando várias palavras em qualquer ordem (`jos sil` encontra `José Silva`) — e **organizar as
> tabelas em ordem alfabética** pelo cabeçalho no desktop ou pelo seletor no celular. A tela de
> **Participantes do jogo** (convocação), que passa de mil nomes, sai da ordem crua do banco e abre em
> ordem alfabética com busca ao vivo; **Pagamentos** ganha busca por participante e coluna ordenável;
> **Jogos** passa a ser pesquisável por adversário/competição e ordenável por adversário ou data;
> **Adversários** e **Competições** ganham busca por nome (e código) sobre as fichas. O filtro é **no
> cliente** (cada tela já recebe a lista completa do backend): nenhum endpoint, contrato, schema ou
> regra de negócio muda, e os quadros operacionais (Alocação, Dia do Jogo, Vans do jogo) ficam como
> estão.

**Problema:** nenhuma lista do sistema tem busca textual (o Spec 130 deixou explicitamente
"busca/filtro textual" fora de escopo). A tabela de **Participantes do jogo**
(`/jogos/:id/participantes`) — a que lida com mais de mil participantes quando o Jones monta a
convocação — mostra a ordem crua do banco (`ParticipanteRepository.GetAllAsync` não ordena), então
achar um nome vira rolagem. Jogos, Pagamentos, Adversários e Competições também não têm filtro, e
Jogos e Pagamentos não têm ordenação nenhuma.

**Escopo de código:** 100% frontend (`frontend/src`). Nenhum arquivo de `backend/`, nenhuma
migration, nenhum contrato HTTP, nenhuma dependência nova, nenhuma regra CSS nova.

**Decisões de produto registradas (2026-12-21):**
- A busca é **no cliente**, sobre o array que a API já devolve inteiro (não há paginação no backend).
- A **ordem alfabética** é `compararPorNome` (`localeCompare('pt-BR', { sensitivity: 'base' })` — o
  mesmo desempate do Spec 130).
- Em **Jogos** (que não tem "nome") a busca casa **adversário, nome da competição e código da
  competição**; a ordenação alfabética é por adversário, e a ordem cronológica por data continua
  disponível.
- Em **Competições** a busca casa **nome e código**.
- Alocação, Dia do Jogo e Vans do jogo (quadros operacionais) **não** entram nesta spec.

## Supersessions

| Spec | Regra substituída |
|---|---|
| 130 (listas-ordenacao-e-edicao) | "Out of Scope: ... busca/filtro textual ..." — a busca textual por nome passa a existir nas listas. FR-001/FR-002 (ordenação de Participantes e Grupos) permanecem, agora ordenando a **lista filtrada**; ordenação por WhatsApp continua fora. |
| 140 (convocacao-jogo) | FR-002: a tabela de Pagamentos ganha busca por participante e ordenação alfabética por participante; o resto do FR-002 (lista só de convocados, mensagem de jogo sem convocados, marcar/desmarcar) permanece. |
| 240 (telas-adversarios-competicoes) | A lista de fichas de Adversários e Competições passa a ser filtrada pela busca e reordenada no cliente por `compararPorNome`; a contagem (`contagem-cadastros`) passa a refletir a lista **visível**, e o estado vazio ganha a mensagem de busca sem resultado. |

## Dependencies

| Spec | O que este spec usa | Onde aparece |
|---|---|---|
| 130 | `useOrdenacao`, `compararPorNome`, `CabecalhoOrdenavel`, `SeletorOrdenacao` | FR-002, FR-004, FR-005, FR-006, FR-010 |
| 140 | `JogoParticipantesPage` (convocação), `PagamentosPage` (convocados) | FR-004, FR-005 |
| 150 / 270 | Design system: `.formulario`, `.acoes`, `.vazio`, `.contagem-cadastros`, `.fichas`, `.cartao`, `TabelaRolavel`, breakpoints 820/640, teto de CSS (NFR-002 do 270) | FR-001, FR-009, NFR-003 |
| 240 | Fichas de Adversários e Competições | FR-007, FR-008 |

## Functional Requirements

### FR-001: Infraestrutura de busca (novo)

- [ ] Criar `frontend/src/lib/busca.ts` com exatamente estas funções puras exportadas:
  - `normalizar(texto: string): string` —
    `texto.normalize('NFD').replace(/[\u0300-\u036f]/g, '').toLowerCase().replace(/\s+/g, ' ').trim()`
    (remove acentos, normaliza caixa, colapsa espaços, apara as pontas).
  - `termosDaBusca(termo: string): string[]` — `normalizar(termo)`; se vazio devolve `[]`; senão
    `split(' ')`.
  - `corresponde(termo: string, textos: string[]): boolean` — se `termosDaBusca(termo)` for vazio
    devolve `true`; caso contrário devolve `true` **somente se todos** os termos forem substring de
    `textos.map(normalizar).join(' ')`.
  - `filtrarPorBusca<T>(itens: T[], termo: string, textosDe: (item: T) => string[]): T[]` — sem termos
    (busca vazia ou só espaços) devolve o próprio array `itens` (mesma referência, sem cópia); com
    termos devolve `itens.filter((item) => corresponde(termo, textosDe(item)))`.
- [ ] Criar `frontend/src/hooks/useBusca.ts` com:
  ```ts
  export function useBusca<T>(itens: T[], termo: string, textosDe: (item: T) => string[]): T[]
  ```
  implementado como `useMemo(() => filtrarPorBusca(itens, termo, textosDe), [itens, termo, textosDe])`.
  Comentário no arquivo: `textosDe` deve ser estável (função de módulo ou `useCallback`).
- [ ] Criar `frontend/src/components/CampoBusca.tsx` (default export) com props
  `{ valor: string; onChange: (valor: string) => void; placeholder?: string }`, renderizando:
  ```tsx
  <div className="formulario campo-busca">
    <label>
      Pesquisar
      <input
        type="search"
        value={valor}
        placeholder={placeholder ?? 'Pesquisar por nome'}
        autoComplete="off"
        onChange={(event) => onChange(event.target.value)}
      />
    </label>

    {valor !== '' && (
      <button type="button" onClick={() => onChange('')}>
        Limpar
      </button>
    )}
  </div>
  ```
- [ ] O campo é **controlado** e filtra a cada tecla: não há debounce, não há botão "Buscar" nem
  submit; `Enter` não recarrega a página (não existe `<form>`).
- [ ] `CampoBusca` não cria classes CSS novas: reusa `.formulario` (o rótulo e o input já são
  estilizados por `.formulario label` e pelo estilo global de `input`); `campo-busca` é apenas um
  gancho de teste/identificação, sem regra em `index.css`.
- [ ] O botão `Limpar` só aparece quando `valor !== ''`; clicá-lo chama `onChange('')`.

### FR-002: Participantes (`frontend/src/pages/ParticipantesPage.tsx`)

- [ ] Estado novo `const [busca, setBusca] = useState('')`.
- [ ] Função de módulo `const textosDoParticipante = (p: Participante) => [p.nome];`.
- [ ] `const visiveis = useBusca(participantes, busca, textosDoParticipante);` e `useOrdenacao` passa
  a receber `visiveis` (a ordenação do Spec 130 — `nome`/`rota`/`grupo`, padrão `nome` crescente,
  desempate `compararPorNome` — incide sobre a lista filtrada).
- [ ] `const termo = busca.trim();` (usado só na mensagem de vazio).
- [ ] No ramo carregado (`!carregando`), renderizar
  `<CampoBusca valor={busca} onChange={setBusca} placeholder="Pesquisar por nome" />` imediatamente
  **acima** do `SeletorOrdenacao` e da `TabelaRolavel`.
- [ ] Linha de vazio da tabela (`colSpan={5}`): se `participantes.length === 0` →
  `Nenhum participante cadastrado.`; senão (busca sem resultado) →
  `` `Nenhum resultado para "${termo}".` ``.
- [ ] Criar/excluir participante recarrega a lista e **preserva** o termo de busca e a ordenação
  atuais.

### FR-003: Grupos (`frontend/src/pages/GruposPage.tsx`)

- [ ] Estado `busca`, `textosDoGrupo = (g: Grupo) => [g.nome]`,
  `visiveis = useBusca(grupos, busca, textosDoGrupo)`; `useOrdenacao` recebe `visiveis` (ordenação do
  130 preservada: `nome`/`rota`/`participantes`, padrão `nome`).
- [ ] No ramo carregado, `<CampoBusca valor={busca} onChange={setBusca} placeholder="Pesquisar por nome" />`
  acima do `SeletorOrdenacao`.
- [ ] `const termo = busca.trim();` (usado só na mensagem de vazio).
- [ ] Linha de vazio (`colSpan={4}`): `grupos.length === 0` → `Nenhum grupo cadastrado.`; senão →
  `` `Nenhum resultado para "${termo}".` ``.
- [ ] Criar/excluir grupo preserva o termo e a ordenação.

### FR-004: Participantes do jogo (`frontend/src/pages/JogoParticipantesPage.tsx`)

- [ ] Busca: estado `busca`, `textosDoParticipante = (p: Participante) => [p.nome]`,
  `visiveis = useBusca(participantes, busca, textosDoParticipante)`.
- [ ] Ordenação nova na tabela (antes: ordem crua da API): campo
  `CampoParticipante = 'nome' | 'rota' | 'grupo'` (do FR-010), padrão **`nome` crescente**,
  desempate `compararPorNome`; comparador criado com `criarComparadorParticipante(grupoPorId)`
  memoizado por `grupoPorId`.
  `useOrdenacao<Participante, CampoParticipante>(visiveis, comparar, 'nome', compararPorNome)`.
- [ ] Cabeçalhos `Nome`, `Rota` e `Grupo` viram `CabecalhoOrdenavel`; `Vai` e `Pago` continuam `<th>`
  simples.
- [ ] Renderizar, entre o bloco de título/convocados/`Voltar` e a tabela (nesta ordem):
  `<CampoBusca valor={busca} onChange={setBusca} placeholder="Pesquisar por nome" />` e
  `<SeletorOrdenacao campos={CAMPOS_ORDENACAO_PARTICIPANTE} campoAtivo={campo} direcao={direcao} onOrdenar={ordenarPor} />`.
- [ ] O corpo da tabela itera `ordenados`.
- [ ] `const termo = busca.trim();` (usado só na mensagem de vazio).
- [ ] Linha de vazio (`colSpan={5}`): `participantes.length === 0` →
  `Nenhum participante cadastrado.`; senão → `` `Nenhum resultado para "${termo}".` ``.
- [ ] O checkbox de convocar/desconvocar (`alternar`), o selo `Parcial (x/y)`, o selo `Pago`/`Não` e
  o contador `{convocados.length} convocados` permanecem inalterados — inclusive o contador, que
  continua sendo o total do jogo (não o da lista filtrada).
- [ ] Convocar/desconvocar (que recarrega via `carregar()`) **preserva** o termo de busca e a
  ordenação; a linha recém-alterada continua visível se casar com o termo.

### FR-005: Pagamentos (`frontend/src/pages/PagamentosPage.tsx`)

- [ ] Estado `busca`, `textosDoConvocado = (c: Convocado) => [c.nome]`,
  `visiveis = useBusca(convocados, busca, textosDoConvocado)`.
- [ ] Ordenação nova: campo único `CampoPagamento = 'participante'`, comparador `compararPorNome`,
  padrão `participante` crescente.
  `useOrdenacao<Convocado, CampoPagamento>(visiveis, compararPorNome, 'participante', compararPorNome)`.
- [ ] Coluna `Participante` vira `CabecalhoOrdenavel` (`label="Participante"`,
  `campo="participante"`); `Rota`, `Grupo`, `Status` e `Ações` continuam `<th>` simples.
- [ ] Quando há convocados (`convocados.length > 0`), renderizar
  `<CampoBusca valor={busca} onChange={setBusca} placeholder="Pesquisar por participante" />` e
  `<SeletorOrdenacao campos={CAMPOS_ORDENACAO} campoAtivo={campo} direcao={direcao} onOrdenar={ordenarPor} />`
  (com `CAMPOS_ORDENACAO = [{ valor: 'participante', label: 'Participante' }]`) acima da
  `TabelaRolavel`. O ramo `convocados.length === 0` continua mostrando
  `Nenhum participante convocado para este jogo.` sem campo de busca.
- [ ] Corpo da tabela itera `ordenados`; linha de vazio única (`colSpan={5}`):
  `` `Nenhum resultado para "${termo}".` `` (o caso de zero convocados é tratado fora da tabela).
- [ ] Marcar/desmarcar pagamento continua funcionando sobre a linha filtrada (`carregarJogo` recarrega
  e o termo/ordenação são preservados).
- [ ] Ao **trocar de jogo** (mudança de `jogoId`), o termo de busca é limpo: acrescentar
  `setBusca('')` no `useEffect` que depende de `[jogoId, carregarJogo]` (junto de `setAviso('')`).

### FR-006: Jogos (`frontend/src/pages/JogosPage.tsx`)

- [ ] Busca: estado `busca`; função de módulo
  `textosDoJogo = (j: Jogo) => [j.adversarioNome, j.competicaoNome, j.competicaoCodigo]`;
  `visiveis = useBusca(jogos, busca, textosDoJogo)`.
- [ ] Ordenação nova: campos `CampoJogo = 'data' | 'adversario'`; padrão **`data` crescente**
  (preserva a ordem atual da API, `OrderBy(j.Data)`); comparadores:
  - `data`: `a.data.localeCompare(b.data)` (datas ISO `YYYY-MM-DD…` comparam cronologicamente);
  - `adversario`: `compararAdversario(a, b)` = `a.adversarioNome.localeCompare(b.adversarioNome, 'pt-BR', { sensitivity: 'base' })`
    (função de módulo);
  - desempate: `desempatarJogo(a, b)` = `a.data.localeCompare(b.data) || compararAdversario(a, b)`
    (função de módulo).
  `useOrdenacao<Jogo, CampoJogo>(visiveis, comparar, 'data', desempatarJogo)`.
- [ ] Cabeçalhos `Adversário` e `Data` viram `CabecalhoOrdenavel`; `Código`, `Saída`, `Embarque` e
  `Ações` continuam `<th>` simples.
- [ ] Renderizar, no ramo carregado (depois do formulário de criação e antes da tabela):
  `<CampoBusca valor={busca} onChange={setBusca} placeholder="Pesquisar por adversário ou competição" />`
  e
  `<SeletorOrdenacao campos={CAMPOS_ORDENACAO} campoAtivo={campo} direcao={direcao} onOrdenar={ordenarPor} />`
  (com `CAMPOS_ORDENACAO = [{ valor: 'data', label: 'Data' }, { valor: 'adversario', label: 'Adversário' }]`).
- [ ] `const termo = busca.trim();` (usado só na mensagem de vazio).
- [ ] Corpo da tabela itera `ordenados`; linha de vazio (`colSpan={6}`): `jogos.length === 0` →
  `Nenhum jogo cadastrado.`; senão → `` `Nenhum resultado para "${termo}".` ``.
- [ ] Criar/excluir jogo preserva o termo e a ordenação.

### FR-007: Adversários (`frontend/src/pages/AdversariosPage.tsx`)

- [ ] Estado `busca`; `textosDoAdversario = (a: Adversario) => [a.nome]`.
- [ ] `const filtrados = useBusca(adversarios, busca, textosDoAdversario);` e
  `const visiveis = useMemo(() => [...filtrados].sort(compararPorNome), [filtrados]);` (ordem
  alfabética A–Z no cliente, independente da collation do banco; a cópia evita mutar o array de
  estado).
- [ ] No ramo em que `adversarios.length > 0` (depois de `carregando` e do estado vazio de cadastro),
  renderizar na ordem:
  1. `<CampoBusca valor={busca} onChange={setBusca} placeholder="Pesquisar por nome" />`;
  2. quando `visiveis.length > 0`: linha `contagem-cadastros` com `visiveis.length` (regra
     singular/plural: `adversário`/`adversários`) e então `<ul className="fichas">` iterando
     `visiveis`;
  3. quando `visiveis.length === 0`: `<p className="vazio">{`Nenhum resultado para "${busca.trim()}".`}</p>`
     (sem linha de contagem e sem botão de cadastrar).
- [ ] O estado vazio de cadastro (`adversarios.length === 0`) permanece exatamente como está:
  `Nenhum adversário cadastrado.` + botão `Cadastrar o primeiro`.
- [ ] Criação (`+ Novo` / `Cadastrar o primeiro`, `POST`) e exclusão (`window.confirm`, `409` com
  mensagem específica) inalteradas; após criar/excluir, o termo é preservado.

### FR-008: Competições (`frontend/src/pages/CompeticoesPage.tsx`)

- [ ] Mesmo padrão do FR-007, com `textosDaCompeticao = (c: Competicao) => [c.nome, c.codigo]`,
  placeholder `Pesquisar por nome ou código`, contagem com `competição`/`competições` sobre
  `visiveis.length`, e estado vazio de cadastro `Nenhuma competição cadastrada.` + botão
  `Cadastrar a primeira` preservado.
- [ ] Mensagem de busca sem resultado: `` `Nenhum resultado para "${busca.trim()}".` ``.

### FR-009: Regras comuns de busca e estados vazios

- [ ] Toda busca casa por **substring** dos termos normalizados (sem regex, sem acento, sem caixa);
  múltiplos termos separados por espaço exigem que **todos** apareçam (em qualquer ordem, em qualquer
  um dos textos alvo do item).
- [ ] Termo vazio ou só espaços = **sem filtro** (lista completa, sem mensagem de busca).
- [ ] Mensagem de busca sem resultado (texto exato): `Nenhum resultado para "<termo>".` com `<termo>`
  = `busca.trim()` como o usuário digitou (não normalizado). Em tabelas, é uma linha
  `<td colSpan={N} className="vazio">`; em fichas, um `<p className="vazio">`.
- [ ] A mensagem de cadastro vazio existente (`Nenhum participante cadastrado.`,
  `Nenhum grupo cadastrado.`, `Nenhum jogo cadastrado.`, `Nenhum adversário cadastrado.`,
  `Nenhuma competição cadastrada.`, `Nenhum participante convocado para este jogo.`) continua tendo
  precedência quando a base está vazia.
- [ ] Contagens descritivas do jogo no cabeçalho (`{convocados.length} convocados`) não mudam; apenas
  a contagem das fichas de cadastro (FR-007/FR-008) reflete a lista visível.
- [ ] Nenhuma busca altera dados, chamadas de API, alocação, pagamento, convocação ou a lista oficial.

### FR-010: Comparador de participante compartilhado (`frontend/src/lib/ordenacaoParticipante.ts`, novo)

- [ ] Extrair de `ParticipantesPage` o comparador de participante para um módulo compartilhado (DRY
  entre Participantes e Participantes do jogo), **sem mudar o comportamento** do FR-001 do Spec 130:
  ```ts
  export type CampoParticipante = 'nome' | 'rota' | 'grupo';

  export const CAMPOS_ORDENACAO_PARTICIPANTE: { valor: CampoParticipante; label: string }[] = [
    { valor: 'nome', label: 'Nome' },
    { valor: 'rota', label: 'Rota' },
    { valor: 'grupo', label: 'Grupo' },
  ];

  export interface ParticipanteOrdenavel {
    nome: string;
    rota: Rota;
    grupoId: string | null;
  }

  export function criarComparadorParticipante(
    grupoPorId: Map<string, Grupo>,
  ): (a: ParticipanteOrdenavel, b: ParticipanteOrdenavel, campo: CampoParticipante) => number;
  ```
- [ ] Regras do comparador (idênticas às atuais): `nome` → `compararPorNome`; `rota` →
  `a.rota.localeCompare(b.rota, 'pt-BR')`; `grupo` → nome do grupo via `grupoPorId`,
  `localeCompare('pt-BR', { sensitivity: 'base' })`, com participante **sem grupo por último** na
  ordem crescente (`0` quando ambos sem grupo, `1` quando só `a` sem grupo, `-1` quando só `b` sem
  grupo); `grupoId` nulo **ou ausente do mapa** é tratado como sem grupo (`''`). Devolve só o critério
  principal (o desempate é o quarto argumento do `useOrdenacao`).
- [ ] `ParticipantesPage` passa a importar `CampoParticipante`, `CAMPOS_ORDENACAO_PARTICIPANTE` e
  `criarComparadorParticipante` (comparador memoizado por `grupoPorId`); nenhum outro comportamento da
  página muda além do FR-002.

## Non-Functional Requirements

### NFR-001: Build

- [ ] `npm run build` em `frontend/` conclui com exit 0 (`tsc --noEmit && vite build`).

### NFR-002: Sem backend, sem contrato, sem dependências

- [ ] Nenhum arquivo em `backend/` criado ou modificado (`git diff --stat -- backend/` vazio).
- [ ] `frontend/package.json` sem novas entradas em `dependencies`/`devDependencies`.
- [ ] `frontend/src/api/client.ts` e `frontend/src/types/index.ts` inalterados.
- [ ] Nenhuma chamada de API nova; os endpoints usados são os mesmos de hoje.

### NFR-003: Orçamento de CSS (mantém o teto do Spec 270)

- [ ] Nenhuma regra CSS nova em `frontend/src/index.css` (o `CampoBusca` reusa `.formulario`); a
  classe `campo-busca` não tem regra.
- [ ] CSS compilado após o build: `frontend/dist/assets/*.css` ≤ 26.624 bytes minificado e ≤ 6.144
  bytes gzip (medição do NFR-002 do Spec 270: `wc -c` e `gzip -c … | wc -c`).

### NFR-004: Filtragem determinística e local

- [ ] A filtragem acontece por tecla, em memória, sem requisição de rede (a lista base é a já
  carregada pela página).
- [ ] A mesma lista e o mesmo termo produzem sempre a mesma ordem (critério principal + desempate do
  FR-010 / comparadores dos FR-005 e FR-006).
- [ ] As funções de `lib/busca.ts` são puras e determinísticas (mesma entrada → mesma saída; sem
  relógio, sem estado).

## Constraints

- **Cliente, não servidor:** todas as listas já chegam completas da API (não há paginação no backend).
  Filtrar no cliente dá a resposta instantânea pedida pelo cliente ("digitar e ele ir procurando") sem
  tocar no backend. Se o volume crescer a ponto de pesar no payload/UI, busca e paginação no servidor
  serão outra spec.
- **Sem debounce:** a filtragem é O(n) em memória e a tabela é chaveada por `id`; para 1–2 mil linhas
  o custo por tecla é desprezível. Não introduzir `setTimeout`, `useDeferredValue` ou similares.
- **Sem biblioteca nova:** `normalizar` usa `String.prototype.normalize` nativo.
- **Design system (150/270):** reusar `formulario`, `acoes`, `vazio`, `contagem-cadastros`, `fichas`,
  `TabelaRolavel`, `CabecalhoOrdenavel`, `SeletorOrdenacao`; sem componente visual novo além do
  `CampoBusca`.
- **Sem tocar em regras:** `Alocador`, regras 12/15/6, alocação manual, lista oficial, Biriba,
  previsão de demanda e painel (`/inicio`) ficam intactos.

## Out of Scope

- Busca ou paginação no servidor (backend, endpoints, banco, DTOs).
- Busca nos quadros operacionais: `/alocacao` (Alocação), `/dia-do-jogo` (Dia do Jogo) e
  `/jogos/:id/vans` (Vans do jogo) — decisão de escopo de 2026-12-21.
- Busca na lista oficial (`/lista`, saída em texto), no painel (`/inicio`) e no chat Biriba.
- Busca por WhatsApp, rota, grupo, ponto de embarque ou data (a busca é por nome; exceções explícitas:
  Jogos casa adversário/competição e Competições casa nome/código).
- Busca/filtro dentro dos `<select>` nativos dos formulários (ex.: escolher competição/adversário no
  formulário de jogo).
- Ordenação persistida entre sessões, na URL ou no backend; ordenação por WhatsApp; alternância
  A–Z/Z–A nas fichas de Adversários/Competições.
- Testes unitários de frontend (o `frontend/` não tem runner de testes); a validação é build +
  roteiro manual do `design.md`.

## Edge Cases & Error States

- Termo vazio ou só espaços → lista completa, sem mensagem de busca.
- Acento e caixa: `jose` encontra `José`; `ANDRE` encontra `André`; `sil` encontra `Silva`.
- Várias palavras em qualquer ordem: `silva ana` encontra `Ana Silva`; `jos sil` encontra `José Silva`.
- Caracteres especiais (`(`, `*`, `?`, `"`) são texto literal — não há regex, então não quebram nem
  causam ReDoS.
- Termo sem correspondência → `Nenhum resultado para "<termo>".` (com o termo aparado), sem quebrar
  a tela nem as ações.
- Base vazia (nenhum registro cadastrado) → mensagem de cadastro vazio existente (não a de busca),
  mesmo que haja termo digitado.
- Criar/excluir com termo ativo → recarrega e mantém o termo; o novo registro aparece se casar com o
  termo.
- Ordenar com filtro ativo → ordena a lista filtrada e mantém o termo.
- Pagamentos: trocar o jogo limpa o termo de busca.
- Jogos: `br-26` encontra `BR-26`; `sao` encontra `São Paulo`; `brasileirao` encontra `Brasileirão`.
- Competições: `br` encontra `BR-26` e também um nome que contenha "br".
- Nomes com espaços internos extras (`  Maria   Silva `) → normaliza e casa.
- Falha de rede/carregamento → o comportamento atual (`<p className="erro">`) não muda; o campo de
  busca não aparece enquanto `carregando`.
