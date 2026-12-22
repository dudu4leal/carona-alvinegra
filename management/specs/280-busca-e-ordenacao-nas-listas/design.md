# Spec 280: Busca por nome e ordenação alfabética nas listas — Design

## Design Approach

Quatro peças novas no frontend (e **zero** mudança de backend):

1. **`lib/busca.ts`** — normalização e casamento puros (`normalizar`, `termosDaBusca`, `corresponde`,
   `filtrarPorBusca`).
2. **`hooks/useBusca.ts`** — `useMemo` que aplica `filtrarPorBusca` ao array da página.
3. **`components/CampoBusca.tsx`** — input `type="search"` controlado, rótulo `Pesquisar` e botão
   `Limpar`, montado sobre a classe `.formulario` já existente (nenhuma regra CSS nova).
4. **`lib/ordenacaoParticipante.ts`** — comparador de participante extraído de `ParticipantesPage` e
   reusado em `JogoParticipantesPage` (`nome`/`rota`/`grupo`, `nome` crescente por padrão).

Toda tela segue o mesmo pipeline: **array base da API → `useBusca` (filtra) → `useOrdenacao` (ordena,
quando a lista é tabela) → render**. O filtro roda **antes** da ordenação.

```
API (inalterada: GET devolve a lista completa)
        │
        ▼
  estado da página (participantes | grupos | jogos | adversarios | competicoes | convocados)
        │   termo (CampoBusca: 1 tecla = 1 setState = 1 render)
        ▼
  useBusca(itens, termo, textosDe) ──► lib/busca: normalizar / termosDaBusca / corresponde
        │   visiveis  (sem termo: o próprio array; com termo: filtrado)
        ▼
  useOrdenacao(visiveis, comparar, campoInicial, desempatar)   [tabelas e listas ordenáveis]
        │   ordenados
        ▼
  TabelaRolavel / fichas  ──►  sem resultado? `Nenhum resultado para "<termo>".`
```

Telas cobertas e configuração (resumo executável):

| Rota | Página | Texto(s) alvo da busca | Ordenação (campo inicial) |
|---|---|---|---|
| `/participantes` | `ParticipantesPage` | `nome` | existente do 130 (`nome` asc; `nome`/`rota`/`grupo`) |
| `/grupos` | `GruposPage` | `nome` | existente do 130 (`nome` asc; `nome`/`rota`/`participantes`) |
| `/jogos/:id/participantes` | `JogoParticipantesPage` | `nome` | **nova**: `nome` asc (padrão), `rota`, `grupo` |
| `/pagamentos` | `PagamentosPage` | `nome` | **nova**: `participante` asc |
| `/jogos` | `JogosPage` | `adversarioNome`, `competicaoNome`, `competicaoCodigo` | **nova**: `data` asc (padrão), `adversario` |
| `/adversarios` | `AdversariosPage` | `nome` | **nova**: A–Z fixo por `compararPorNome` |
| `/competicoes` | `CompeticoesPage` | `nome`, `codigo` | **nova**: A–Z fixo por `compararPorNome` |

Forma de onda da busca: filtragem local a cada tecla; **não há debounce, botão de buscar, submit nem
requisição de rede**.

## Architecture Decisions

- **Busca no cliente, não no servidor.** Todos os endpoints de lista já devolvem o conjunto completo
  (`GET /api/participantes`, `/api/grupos`, `/api/jogos`, `/api/adversarios`, `/api/competicoes`,
  `/api/jogos/{id}/participantes`, `/api/jogos/{id}/pagamentos`) — não há paginação no backend. Filtrar
  o array já carregado dá resposta instantânea sem contrato novo, sem DTO, sem migration. Busca/paginação
  no servidor ficam como evolução futura (Out of Scope).
- **Normalização em um só lugar.** `normalizar` (`NFD` + remoção de `\u0300–\u036f` + `toLowerCase` +
  colapso de espaços + `trim`) garante que `jose` ↔ `José` e `ANDRE` ↔ `André` casem em todas as telas.
  Não há regex sobre a entrada do usuário (caracteres como `(`, `*`, `?` são literais).
- **Múltiplos termos = AND.** `termosDaBusca` quebra a consulta normalizada em palavras; `corresponde`
  exige que **todos** os termos existam no texto alvo (concatenado com espaço). `jos sil` encontra
  `José Silva`; `silva ana` também. Termo vazio/só espaços → sem filtro.
- **Filtro antes da ordenação.** `useOrdenacao` recebe `visiveis` (o array filtrado). Ordenar e depois
  filtrar daria o mesmo conjunto, mas o hook é memoizado por identidade do array — filtrar antes é o
  fluxo direto e mantém o desempate estável do Spec 130.
- **Zero CSS novo.** O `CampoBusca` usa `className="formulario campo-busca"`: `.formulario` (e
  `.formulario label` + estilo global de `input`) já dá cartão, espaçamento, rótulo em caixa alta e
  foco visível; no celular (≤ 820px) o `.formulario` empilha e a regra global de alvos de toque dá
  `min-height: 44px` ao input e ao botão `Limpar`. O teto de CSS do Spec 270 (≤ 26.624 bytes
  minificado / ≤ 6.144 gzip; base medida na auditoria do 270: 26.227 / 5.870) permanece intacto —
  `campo-busca` é só um gancho de teste, **sem regra em `index.css`**.
- **Reuso da infraestrutura de ordenação do 130.** `useOrdenacao`, `compararPorNome`,
  `CabecalhoOrdenavel` e `SeletorOrdenacao` já existem e são usados sem alteração. O `SeletorOrdenacao`
  continua visível só em ≤ 640px (CSS atual).
- **Comparador de participante compartilhado.** `ParticipantesPage` e `JogoParticipantesPage` têm
  exatamente as mesmas colunas ordenáveis (`nome`, `rota`, `grupo`, com "sem grupo por último" e
  desempate por nome). O comparador sai de `ParticipantesPage` para
  `lib/ordenacaoParticipante.ts` e é consumido pelas duas — comportamento idêntico ao FR-001 do 130.
- **`compararPorNome` como comparador de Pagamentos.** `useOrdenacao<Convocado, CampoPagamento>` aceita
  `compararPorNome` direto (o terceiro parâmetro `campo` é ignorado; `Convocado` tem `nome`), e por ser
  função de módulo o memo não recalcula.
- **Fichas (Adversários/Competições): A–Z fixo no cliente.** `[...filtrados].sort(compararPorNome)`
  elimina qualquer dependência da collation do PostgreSQL na ordem exibida e não muta o array de
  estado. A contagem `contagem-cadastros` passa a refletir `visiveis.length` (o desenho do Spec 240
  dizia "na ordem devolvida pela API" e contagem do total — esta spec supersede esses dois pontos).
- **Termo não persiste.** Vive em `useState('')` de cada página; não vai para a URL nem para
  `localStorage`. Recarregar a lista (criar/excluir/convocar/marcar pago) preserva o termo; trocar de
  jogo em Pagamentos limpa o termo.
- **Mensagem de vazio de busca única.** `Nenhum resultado para "<termo>".` com `<termo> =
  busca.trim()` exibido como digitado. A mensagem de cadastro vazio existente tem precedência quando a
  base está vazia.
- **Ficha de `CampoBusca` sem `<form>`.** É um `<div>` com `<label>` + `<input>` + botão `Limpar`
  (`type="button"`), para que `Enter` não dispare submit em nenhuma página.

## Component / Module Breakdown

### `frontend/src/lib/busca.ts` (novo)

```ts
/** Remove acentos, normaliza caixa, colapsa espaços e apara as pontas: "  José   Silva " → "jose silva". */
export function normalizar(texto: string): string {
  return texto
    .normalize('NFD')
    .replace(/[\u0300-\u036f]/g, '')
    .toLowerCase()
    .replace(/\s+/g, ' ')
    .trim();
}

/** Termos da busca (separados por espaço), já normalizados; busca vazia → []. */
export function termosDaBusca(termo: string): string[] {
  const normalizado = normalizar(termo);
  return normalizado ? normalizado.split(' ') : [];
}

/**
 * Verdadeiro quando todos os termos da busca são substring de algum dos textos (concatenados por espaço).
 * Sem termos (busca vazia/só espaços) → sempre verdadeiro.
 */
export function corresponde(termo: string, textos: string[]): boolean {
  const termos = termosDaBusca(termo);

  if (termos.length === 0) {
    return true;
  }

  const alvo = textos.map(normalizar).join(' ');
  return termos.every((t) => alvo.includes(t));
}

/** Filtra `itens` pelo termo. Sem termos devolve o próprio array (mesma referência; sem cópia). */
export function filtrarPorBusca<T>(
  itens: T[],
  termo: string,
  textosDe: (item: T) => string[],
): T[] {
  if (termosDaBusca(termo).length === 0) {
    return itens;
  }

  return itens.filter((item) => corresponde(termo, textosDe(item)));
}
```

Casos de referência (todos devem valer):

```
normalizar('  José   Silva ')  === 'jose silva'
termosDaBusca('   ')           → []
corresponde('', ['x'])         === true
corresponde('jos sil', ['José Silva'])   === true
corresponde('silva ana', ['Ana Silva'])  === true
corresponde('maria', ['José Silva'])     === false
corresponde('jo', ['José'])              === true
corresponde('br-26', ['BR-26'])          === true
```

### `frontend/src/hooks/useBusca.ts` (novo)

```ts
import { useMemo } from 'react';
import { filtrarPorBusca } from '../lib/busca';

/**
 * Filtra `itens` pelo `termo` (busca por nome, sem acento/caixa).
 * `textosDe` deve ser uma função estável (de módulo ou `useCallback`) para o memo valer.
 */
export function useBusca<T>(
  itens: T[],
  termo: string,
  textosDe: (item: T) => string[],
): T[] {
  return useMemo(() => filtrarPorBusca(itens, termo, textosDe), [itens, termo, textosDe]);
}
```

### `frontend/src/components/CampoBusca.tsx` (novo)

```tsx
interface Props {
  valor: string;
  onChange: (valor: string) => void;
  placeholder?: string;
}

export default function CampoBusca({ valor, onChange, placeholder }: Props) {
  return (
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
  );
}
```

Notas:

- Input controlado; cada tecla chama `onChange(event.target.value)` imediatamente (sem debounce).
- `type="search"` para teclado de busca no celular; o botão `Limpar` garante limpeza determinística em
  qualquer navegador (não se depende do controle nativo).
- Nenhuma classe nova de CSS; `campo-busca` não tem regra em `index.css`.

### `frontend/src/lib/ordenacaoParticipante.ts` (novo)

```ts
import { compararPorNome } from '../hooks/useOrdenacao';
import type { Grupo, Rota } from '../types';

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

/**
 * Comparador das tabelas de participante (Participantes e Participantes do jogo).
 * Devolve só o critério principal: o desempate (`compararPorNome`) é o 4º argumento do `useOrdenacao`.
 */
export function criarComparadorParticipante(
  grupoPorId: Map<string, Grupo>,
): (a: ParticipanteOrdenavel, b: ParticipanteOrdenavel, campo: CampoParticipante) => number {
  return (a, b, campo) => {
    switch (campo) {
      case 'rota':
        return a.rota.localeCompare(b.rota, 'pt-BR');

      case 'grupo': {
        const nomeA = a.grupoId ? grupoPorId.get(a.grupoId)?.nome ?? '' : '';
        const nomeB = b.grupoId ? grupoPorId.get(b.grupoId)?.nome ?? '' : '';

        // Participantes sem grupo vão para o fim na ordem crescente.
        if (!nomeA && !nomeB) {
          return 0;
        }

        if (!nomeA) {
          return 1;
        }

        if (!nomeB) {
          return -1;
        }

        return nomeA.localeCompare(nomeB, 'pt-BR', { sensitivity: 'base' });
      }

      case 'nome':
      default:
        return compararPorNome(a, b);
    }
  };
}
```

### `frontend/src/pages/ParticipantesPage.tsx` (modificado)

- Imports: acrescentar `CampoBusca`, `useBusca` e
  `import { CAMPOS_ORDENACAO_PARTICIPANTE, criarComparadorParticipante } from '../lib/ordenacaoParticipante';`
  e `import type { CampoParticipante } from '../lib/ordenacaoParticipante';`.
- Remover o `type CampoParticipante` e a constante `CAMPOS_ORDENACAO` locais; o `SeletorOrdenacao` passa
  a receber `campos={CAMPOS_ORDENACAO_PARTICIPANTE}`.
- Remover o `useCallback` do comparador; entra o comparador da fábrica:

```tsx
const [busca, setBusca] = useState('');

const visiveis = useBusca(participantes, busca, textosDoParticipante);
const comparar = useMemo(() => criarComparadorParticipante(grupoPorId), [grupoPorId]);

const { ordenados, campo, direcao, ordenarPor } = useOrdenacao<Participante, CampoParticipante>(
  visiveis,
  comparar,
  'nome',
  compararPorNome,
);

const termo = busca.trim();
```

- Função de módulo (fora do componente, depois de `ROTAS`):

```tsx
const textosDoParticipante = (p: Participante) => [p.nome];
```

- Render, no ramo `!carregando`, antes do `SeletorOrdenacao`:

```tsx
<CampoBusca valor={busca} onChange={setBusca} placeholder="Pesquisar por nome" />
```

- Linha de vazio (`colSpan={5}`), substituindo a atual:

```tsx
{ordenados.length === 0 && (
  <tr>
    <td colSpan={5} className="vazio">
      {participantes.length === 0
        ? 'Nenhum participante cadastrado.'
        : `Nenhum resultado para "${termo}".`}
    </td>
  </tr>
)}
```

### `frontend/src/pages/GruposPage.tsx` (modificado)

- Imports: `CampoBusca`, `useBusca`.
- Função de módulo: `const textosDoGrupo = (g: Grupo) => [g.nome];`.
- Dentro do componente:

```tsx
const [busca, setBusca] = useState('');
const visiveis = useBusca(grupos, busca, textosDoGrupo);
const termo = busca.trim();

const { ordenados, campo, direcao, ordenarPor } = useOrdenacao<Grupo, CampoGrupo>(
  visiveis,
  comparar,
  'nome',
  compararPorNome,
);
```

- Render, no ramo `!carregando`, antes do `SeletorOrdenacao`:

```tsx
<CampoBusca valor={busca} onChange={setBusca} placeholder="Pesquisar por nome" />
```

- Linha de vazio (`colSpan={4}`):

```tsx
{ordenados.length === 0 && (
  <tr>
    <td colSpan={4} className="vazio">
      {grupos.length === 0 ? 'Nenhum grupo cadastrado.' : `Nenhum resultado para "${termo}".`}
    </td>
  </tr>
)}
```

### `frontend/src/pages/JogoParticipantesPage.tsx` (modificado)

- Imports novos: `CampoBusca` (`../components/CampoBusca`), `CabecalhoOrdenavel`
  (`../components/CabecalhoOrdenavel`), `SeletorOrdenacao` (`../components/SeletorOrdenacao`), `useBusca`
  (`../hooks/useBusca`), `{ compararPorNome, useOrdenacao }` (`../hooks/useOrdenacao`),
  `{ CAMPOS_ORDENACAO_PARTICIPANTE, criarComparadorParticipante }` (`../lib/ordenacaoParticipante`) e
  `import type { CampoParticipante } from '../lib/ordenacaoParticipante';`. `useState` e `useMemo` já são
  importados hoje.
- Função de módulo: `const textosDoParticipante = (p: Participante) => [p.nome];`.
- Depois do `grupoPorId` (já existente):

```tsx
const [busca, setBusca] = useState('');

const visiveis = useBusca(participantes, busca, textosDoParticipante);
const comparar = useMemo(() => criarComparadorParticipante(grupoPorId), [grupoPorId]);

const { ordenados, campo, direcao, ordenarPor } = useOrdenacao<Participante, CampoParticipante>(
  visiveis,
  comparar,
  'nome',
  compararPorNome,
);

const termo = busca.trim();
```

- Render, entre o bloco `.formulario` (título do jogo / convocados / `Voltar`) e a `TabelaRolavel`:

```tsx
<CampoBusca valor={busca} onChange={setBusca} placeholder="Pesquisar por nome" />

<SeletorOrdenacao
  campos={CAMPOS_ORDENACAO_PARTICIPANTE}
  campoAtivo={campo}
  direcao={direcao}
  onOrdenar={ordenarPor}
/>
```

- Cabeçalho da tabela:

```tsx
<thead>
  <tr>
    <th>Vai</th>
    <CabecalhoOrdenavel
      label="Nome"
      campo="nome"
      campoAtivo={campo}
      direcao={direcao}
      onOrdenar={ordenarPor}
    />
    <CabecalhoOrdenavel
      label="Rota"
      campo="rota"
      campoAtivo={campo}
      direcao={direcao}
      onOrdenar={ordenarPor}
    />
    <CabecalhoOrdenavel
      label="Grupo"
      campo="grupo"
      campoAtivo={campo}
      direcao={direcao}
      onOrdenar={ordenarPor}
    />
    <th>Pago</th>
  </tr>
</thead>
```

- Corpo: `ordenados.map((participante) => { ... })` (o conteúdo da linha — checkbox `alternar`, selos
  `Parcial (x/y)` e `Pago`/`Não` — não muda) e a linha de vazio:

```tsx
<tbody>
  {ordenados.length === 0 && (
    <tr>
      <td colSpan={5} className="vazio">
        {participantes.length === 0
          ? 'Nenhum participante cadastrado.'
          : `Nenhum resultado para "${termo}".`}
      </td>
    </tr>
  )}

  {ordenados.map((participante) => {
    // ... corpo atual, inalterado
  })}
</tbody>
```

- O contador `{convocados.length} convocados` continua usando `convocados` (total do jogo).

### `frontend/src/pages/PagamentosPage.tsx` (modificado)

- Imports: `CampoBusca`, `CabecalhoOrdenavel`, `SeletorOrdenacao`, `useBusca` e
  `{ compararPorNome, useOrdenacao }`.
- Constantes de módulo:

```tsx
type CampoPagamento = 'participante';

const CAMPOS_ORDENACAO: { valor: CampoPagamento; label: string }[] = [
  { valor: 'participante', label: 'Participante' },
];

const textosDoConvocado = (c: Convocado) => [c.nome];
```

- Estado: `const [busca, setBusca] = useState('');`.
- No `useEffect` que reage à troca de jogo, acrescentar `setBusca('')`:

```tsx
useEffect(() => {
  setAviso('');
  setBusca('');
  void carregarJogo(jogoId);
}, [jogoId, carregarJogo]);
```

- Antes do `return`:

```tsx
const visiveis = useBusca(convocados, busca, textosDoConvocado);

const { ordenados, campo, direcao, ordenarPor } = useOrdenacao<Convocado, CampoPagamento>(
  visiveis,
  compararPorNome,
  'participante',
  compararPorNome,
);

const termo = busca.trim();
```

- Render: o ramo `convocados.length === 0` fica igual; o ramo da tabela passa a ser:

```tsx
<>
  <CampoBusca valor={busca} onChange={setBusca} placeholder="Pesquisar por participante" />

  <SeletorOrdenacao
    campos={CAMPOS_ORDENACAO}
    campoAtivo={campo}
    direcao={direcao}
    onOrdenar={ordenarPor}
  />

  <TabelaRolavel>
    <thead>
      <tr>
        <CabecalhoOrdenavel
          label="Participante"
          campo="participante"
          campoAtivo={campo}
          direcao={direcao}
          onOrdenar={ordenarPor}
        />
        <th>Rota</th>
        <th>Grupo</th>
        <th>Status</th>
        <th>Ações</th>
      </tr>
    </thead>
    <tbody>
      {ordenados.length === 0 && (
        <tr>
          <td colSpan={5} className="vazio">{`Nenhum resultado para "${termo}".`}</td>
        </tr>
      )}

      {ordenados.map((convocado) => {
        // ... corpo atual da linha, inalterado (marcar/desmarcar por convocado.participanteId)
      })}
    </tbody>
  </TabelaRolavel>
</>
```

> Verificação de tipos: `compararPorNome` é `(a: { nome: string }, b: { nome: string }) => number`,
> atribuível a `(a: Convocado, b: Convocado, campo: CampoPagamento) => number` (parâmetro extra é
> ignorado; `Convocado` tem `nome`). Por isso o comparador pode ser passado direto.

### `frontend/src/pages/JogosPage.tsx` (modificado)

- Imports novos: `CampoBusca` (`../components/CampoBusca`), `CabecalhoOrdenavel`
  (`../components/CabecalhoOrdenavel`), `SeletorOrdenacao` (`../components/SeletorOrdenacao`), `useBusca`
  (`../hooks/useBusca`) e `useOrdenacao` (`../hooks/useOrdenacao`). **Não** importar `compararPorNome`
  nesta página (não é usado; `noUnusedLocals` está ligado). `useCallback` já é importado hoje.
- Constantes e funções de módulo:

```tsx
type CampoJogo = 'data' | 'adversario';

const CAMPOS_ORDENACAO: { valor: CampoJogo; label: string }[] = [
  { valor: 'data', label: 'Data' },
  { valor: 'adversario', label: 'Adversário' },
];

const textosDoJogo = (jogo: Jogo) => [
  jogo.adversarioNome,
  jogo.competicaoNome,
  jogo.competicaoCodigo,
];

function compararAdversario(a: Jogo, b: Jogo): number {
  return a.adversarioNome.localeCompare(b.adversarioNome, 'pt-BR', { sensitivity: 'base' });
}

function desempatarJogo(a: Jogo, b: Jogo): number {
  return a.data.localeCompare(b.data) || compararAdversario(a, b);
}
```

- Dentro do componente:

```tsx
const [busca, setBusca] = useState('');

const comparar = useCallback((a: Jogo, b: Jogo, campo: CampoJogo) => {
  switch (campo) {
    case 'adversario':
      return compararAdversario(a, b);

    case 'data':
    default:
      return a.data.localeCompare(b.data);
  }
}, []);

const visiveis = useBusca(jogos, busca, textosDoJogo);
const { ordenados, campo, direcao, ordenarPor } = useOrdenacao<Jogo, CampoJogo>(
  visiveis,
  comparar,
  'data',
  desempatarJogo,
);

const termo = busca.trim();
```

- Render, no ramo `!carregando` (substituindo o `TabelaRolavel` direto):

```tsx
<>
  <CampoBusca
    valor={busca}
    onChange={setBusca}
    placeholder="Pesquisar por adversário ou competição"
  />

  <SeletorOrdenacao
    campos={CAMPOS_ORDENACAO}
    campoAtivo={campo}
    direcao={direcao}
    onOrdenar={ordenarPor}
  />

  <TabelaRolavel>
    <thead>
      <tr>
        <th>Código</th>
        <CabecalhoOrdenavel
          label="Adversário"
          campo="adversario"
          campoAtivo={campo}
          direcao={direcao}
          onOrdenar={ordenarPor}
        />
        <CabecalhoOrdenavel
          label="Data"
          campo="data"
          campoAtivo={campo}
          direcao={direcao}
          onOrdenar={ordenarPor}
        />
        <th>Saída</th>
        <th>Embarque</th>
        <th>Ações</th>
      </tr>
    </thead>
    <tbody>
      {ordenados.length === 0 && (
        <tr>
          <td colSpan={6} className="vazio">
            {jogos.length === 0 ? 'Nenhum jogo cadastrado.' : `Nenhum resultado para "${termo}".`}
          </td>
        </tr>
      )}

      {ordenados.map((jogo) => (
        // ... linha atual, inalterada
      ))}
    </tbody>
  </TabelaRolavel>
</>
```

### `frontend/src/pages/AdversariosPage.tsx` (modificado)

- Imports: `useMemo` (react), `CampoBusca`, `useBusca`, `compararPorNome` de `../hooks/useOrdenacao`.
- Função de módulo: `const textosDoAdversario = (a: Adversario) => [a.nome];`.
- Dentro do componente:

```tsx
const [busca, setBusca] = useState('');

const filtrados = useBusca(adversarios, busca, textosDoAdversario);
const visiveis = useMemo(() => [...filtrados].sort(compararPorNome), [filtrados]);
```

- Render: `carregando` e o estado vazio de cadastro (`adversarios.length === 0`) ficam iguais. No ramo
  `adversarios.length > 0`, substituir o `<>…</>` atual por:

```tsx
<>
  <CampoBusca valor={busca} onChange={setBusca} placeholder="Pesquisar por nome" />

  {visiveis.length > 0 ? (
    <>
      <p className="contagem-cadastros">
        {visiveis.length} {visiveis.length === 1 ? 'adversário' : 'adversários'}
      </p>

      <ul className="fichas">
        {visiveis.map((adversario) => (
          // ... ficha atual, inalterada
        ))}
      </ul>
    </>
  ) : (
    <p className="vazio">{`Nenhum resultado para "${busca.trim()}".`}</p>
  )}
</>
```

### `frontend/src/pages/CompeticoesPage.tsx` (modificado)

Mesmo padrão do FR-007. Imports novos: `useMemo` (react), `CampoBusca` (`../components/CampoBusca`),
`useBusca` (`../hooks/useBusca`) e `compararPorNome` (`../hooks/useOrdenacao`). Constantes e derivados:

```tsx
const textosDaCompeticao = (c: Competicao) => [c.nome, c.codigo];
```

```tsx
const [busca, setBusca] = useState('');

const filtrados = useBusca(competicoes, busca, textosDaCompeticao);
const visiveis = useMemo(() => [...filtrados].sort(compararPorNome), [filtrados]);
```

```tsx
<CampoBusca valor={busca} onChange={setBusca} placeholder="Pesquisar por nome ou código" />

{visiveis.length > 0 ? (
  <>
    <p className="contagem-cadastros">
      {visiveis.length} {visiveis.length === 1 ? 'competição' : 'competições'}
    </p>

    <ul className="fichas">
      {visiveis.map((competicao) => (
        // ... ficha atual, inalterada
      ))}
    </ul>
  </>
) : (
  <p className="vazio">{`Nenhum resultado para "${busca.trim()}".`}</p>
)}
```

### `frontend/src/index.css` — NÃO modificado

Nenhuma regra nova. O `CampoBusca` reusa `.formulario`. O teto do Spec 270 permanece:
`dist/assets/*.css` ≤ 26.624 bytes minificado e ≤ 6.144 bytes gzip.

## Data Flow

**Participantes (`/participantes`)**
1. Monta → `GET /api/participantes` + `GET /api/grupos` → estado `participantes`, `grupos`.
2. `useBusca(participantes, busca, textosDoParticipante)` → `visiveis` (sem termo, o próprio array).
3. `useOrdenacao(visiveis, comparar, 'nome', compararPorNome)` → `ordenados` (reordena a cada tecla ou clique de coluna).
4. Tabela renderiza `ordenados`. Sem resultados: `participantes.length === 0` → `Nenhum participante cadastrado.`; senão → `Nenhum resultado para "<termo>".`.
5. Criar (`POST`) ou excluir (`DELETE` após `window.confirm`) → `carregar()` → novo `GET`; `busca`, `campo` e `direcao` são preservados.

**Grupos (`/grupos`)**
1. Monta → `GET /api/grupos` → estado `grupos`.
2. `useBusca(grupos, busca, textosDoGrupo)` → `visiveis` → `useOrdenacao(visiveis, comparar, 'nome', compararPorNome)` → `ordenados`.
3. Sem resultados: `grupos.length === 0` → `Nenhum grupo cadastrado.`; senão → `Nenhum resultado para "<termo>".`.
4. Criar/excluir → `carregar()`; `busca` e ordenação preservados.

**Participantes do jogo (`/jogos/:id/participantes`)**
1. Monta → `GET /api/jogos/{id}` + `GET /api/participantes` + `GET /api/grupos` + `GET /api/jogos/{id}/participantes` → estado `participantes`, `grupos`, `convocados`.
2. `useBusca(participantes, busca, textosDoParticipante)` → `visiveis` → `useOrdenacao(visiveis, comparar, 'nome', compararPorNome)` → `ordenados`.
3. Tabela renderiza `ordenados`; o checkbox chama `alternar(participante)` → `POST`/`DELETE` de convocação → `carregar()` (termo e ordenação preservados). O contador do topo usa `convocados.length` (total do jogo).
4. Sem resultados: `participantes.length === 0` → `Nenhum participante cadastrado.`; senão → `Nenhum resultado para "<termo>".`.
5. 404 do jogo → tela `Registro não encontrado.` (como hoje), sem campo de busca.

**Pagamentos (`/pagamentos`)**
1. Monta → `GET /api/jogos` + `GET /api/grupos`; ao escolher jogo → `GET /api/jogos/{id}/participantes` + `GET /api/jogos/{id}/pagamentos` → estado `convocados`, `pagamentos`.
2. `useBusca(convocados, busca, textosDoConvocado)` → `visiveis` → `useOrdenacao(visiveis, compararPorNome, 'participante', compararPorNome)` → `ordenados`.
3. Marcar/desmarcar → `POST` → `carregarJogo(jogoId)` (termo e ordenação preservados).
4. Trocar `jogoId` → `setAviso('')` + `setBusca('')` + `carregarJogo(jogoId)`.
5. Sem resultados: zero convocados → `Nenhum participante convocado para este jogo.` (sem `CampoBusca`); com convocados e busca sem correspondência → `Nenhum resultado para "<termo>".`.

**Jogos (`/jogos`)**
1. Monta → `GET /api/jogos` + `GET /api/competicoes` + `GET /api/adversarios` → estado `jogos`.
2. `useBusca(jogos, busca, textosDoJogo)` → `visiveis` → `useOrdenacao(visiveis, comparar, 'data', desempatarJogo)` → `ordenados`.
3. Criar (`POST`) ou excluir (`DELETE` após `window.confirm`) → `carregar()`; `busca` e ordenação preservados.
4. Sem resultados: `jogos.length === 0` → `Nenhum jogo cadastrado.`; senão → `Nenhum resultado para "<termo>".`.

**Adversários (`/adversarios`)**
1. Monta → `GET /api/adversarios` → estado `adversarios`.
2. `useBusca(adversarios, busca, textosDoAdversario)` → `filtrados` → `[...filtrados].sort(compararPorNome)` → `visiveis` (A–Z fixo).
3. `visiveis.length > 0` → contagem (singular/plural) + `<ul className="fichas">`; `visiveis.length === 0` com `adversarios.length > 0` → `Nenhum resultado para "<termo>".`.
4. Criar (`+ Novo`/`Cadastrar o primeiro` → `POST`) ou excluir (`window.confirm` → `DELETE`, `409` com mensagem específica) → `carregar()`; `busca` preservada.
5. Estado vazio de cadastro (`adversarios.length === 0`) → cartão `Nenhum adversário cadastrado.` + `Cadastrar o primeiro`, sem `CampoBusca`.

**Competições (`/competicoes`)**
1. Monta → `GET /api/competicoes` → estado `competicoes`.
2. `useBusca(competicoes, busca, textosDaCompeticao)` → `filtrados` → `[...filtrados].sort(compararPorNome)` → `visiveis` (A–Z fixo).
3. `visiveis.length > 0` → contagem `competição`/`competições` + fichas; `visiveis.length === 0` com `competicoes.length > 0` → `Nenhum resultado para "<termo>".`.
4. Criar/excluir → `carregar()`; `busca` preservada. Estado vazio de cadastro (`competicoes.length === 0`) → `Nenhuma competição cadastrada.` + `Cadastrar a primeira`, sem `CampoBusca`.

**Erro de rede (todas as telas):** o tratamento existente (`<p className="erro">{apiErrorMessage(error)}</p>`) não muda; `CampoBusca` e a lista só aparecem depois de `carregando === false`, portanto nunca durante o carregamento.

## Data Structures

Nenhum tipo em `frontend/src/types/index.ts` é criado ou alterado. Os únicos tipos novos são locais:

| Tipo | Arquivo | Definição | Uso |
|---|---|---|---|
| `Props` (não exportado) | `frontend/src/components/CampoBusca.tsx` | `{ valor: string; onChange: (valor: string) => void; placeholder?: string }` | Props do `CampoBusca` |
| `CampoParticipante` (exportado) | `frontend/src/lib/ordenacaoParticipante.ts` | `'nome' \| 'rota' \| 'grupo'` | Ordenação de `ParticipantesPage` e `JogoParticipantesPage` |
| `CAMPOS_ORDENACAO_PARTICIPANTE` (exportado) | `frontend/src/lib/ordenacaoParticipante.ts` | `{ valor: CampoParticipante; label: string }[]` = `nome/Nome`, `rota/Rota`, `grupo/Grupo` | Opções do `SeletorOrdenacao` nas duas tabelas de participante |
| `ParticipanteOrdenavel` (exportado) | `frontend/src/lib/ordenacaoParticipante.ts` | `{ nome: string; rota: Rota; grupoId: string \| null }` | Parâmetro do comparador (satisfeito por `Participante` e `Convocado`) |
| `CampoPagamento` (local) | `frontend/src/pages/PagamentosPage.tsx` | `'participante'` | Ordenação da tabela de Pagamentos |
| `CAMPOS_ORDENACAO` (Pagamentos, local) | `frontend/src/pages/PagamentosPage.tsx` | `{ valor: CampoPagamento; label: string }[]` = `participante/Participante` | Opções do `SeletorOrdenacao` |
| `CampoJogo` (local) | `frontend/src/pages/JogosPage.tsx` | `'data' \| 'adversario'` | Ordenação da tabela de Jogos |
| `CAMPOS_ORDENACAO` (Jogos, local) | `frontend/src/pages/JogosPage.tsx` | `{ valor: CampoJogo; label: string }[]` = `data/Data`, `adversario/Adversário` | Opções do `SeletorOrdenacao` |

Regras de dados: `normalizar`, `termosDaBusca`, `corresponde` e `filtrarPorBusca` operam só sobre `string`, `string[]` e arrays genéricos, sem estado; `busca` é `string` (`useState('')`) e `termo` é `busca.trim()`.

## File / Module Layout

**Novos (frontend):**
`frontend/src/lib/busca.ts`,
`frontend/src/lib/ordenacaoParticipante.ts`,
`frontend/src/hooks/useBusca.ts`,
`frontend/src/components/CampoBusca.tsx`.

**Modificados (frontend):**
`frontend/src/pages/ParticipantesPage.tsx` (FR-002, FR-010),
`frontend/src/pages/GruposPage.tsx` (FR-003),
`frontend/src/pages/JogoParticipantesPage.tsx` (FR-004, FR-010),
`frontend/src/pages/PagamentosPage.tsx` (FR-005),
`frontend/src/pages/JogosPage.tsx` (FR-006),
`frontend/src/pages/AdversariosPage.tsx` (FR-007),
`frontend/src/pages/CompeticoesPage.tsx` (FR-008).

**Documentação:** `management/vision.md` (V15), `management/roadmap.md` (linha 280 + grafo),
`management/specs/280-busca-e-ordenacao-nas-listas/{requirements.md,design.md,task.md}`.

**Não modificados:** `backend/**` (inclusive Domain, Infrastructure e migrations), `frontend/package.json`,
`frontend/src/api/client.ts`, `frontend/src/types/index.ts`, `frontend/src/index.css`,
`frontend/src/components/Layout.tsx`, `frontend/src/components/CabecalhoOrdenavel.tsx`,
`frontend/src/components/SeletorOrdenacao.tsx`, `frontend/src/components/TabelaRolavel.tsx`,
`frontend/src/hooks/useOrdenacao.ts`, `frontend/src/App.tsx`, `frontend/public/sw.js`.

## Testing Strategy

O `frontend/` não tem runner de testes (só `tsc --noEmit` + `vite build`); a validação é build,
medições e roteiro manual.

| # | Comando / Ação | Resultado esperado |
|---|---|---|
| 1 | `npm run build` em `frontend/` | exit 0 (`tsc --noEmit` sem erro; `noUnusedLocals`/`noUnusedParameters` ligados) |
| 2 | `wc -c frontend/dist/assets/*.css` e `gzip -c frontend/dist/assets/*.css \| wc -c` | ≤ 26.624 e ≤ 6.144 (CSS sem regras novas) |
| 3 | `git diff --stat -- backend/` | vazio |
| 4 | `git diff -- frontend/package.json frontend/src/api/client.ts frontend/src/types/index.ts frontend/src/index.css` | vazio |
| 5 | `grep -rn "CampoBusca" frontend/src/pages` | encontra em `ParticipantesPage`, `GruposPage`, `JogoParticipantesPage`, `PagamentosPage`, `JogosPage`, `AdversariosPage`, `CompeticoesPage` |
| 6 | `grep -rn "Nenhum resultado para" frontend/src/pages` | encontra nas **7** páginas cobertas (Participantes, Grupos, JogoParticipantes, Pagamentos, Jogos, Adversarios, Competicoes) |
| 7 | Abrir `/participantes`, digitar `jos`, apagar, clicar em `Limpar` | lista filtra a cada tecla sem acento/caixa; `Nenhum resultado para "jos".` quando vazio; `Limpar` zera e reexibe tudo; ordenar por Rota/Grupo age sobre o filtrado |
| 8 | Abrir `/grupos`, digitar parte de um nome | filtra ao vivo; ordenar por Nome/Rota/Participantes opera sobre o filtrado |
| 9 | Abrir `/jogos/:id/participantes` (base com 1000+ nomes) | tabela abre em ordem alfabética por Nome; ordenar por Nome/Rota/Grupo (desktop no cabeçalho, celular no seletor); digitar filtra ao vivo; contador `N convocados` não muda |
| 10 | Com termo ativo em `/jogos/:id/participantes`, marcar/desmarcar um checkbox | convoca/desconvoca o participante certo; termo e ordenação preservados; linha continua se casar com o termo |
| 11 | Em `/pagamentos` com jogo selecionado: digitar nome; ordenar; trocar o jogo | filtra; coluna `Participante` ordena A–Z/Z–A; trocar de jogo limpa o termo |
| 12 | Em `/jogos`: digitar `br-26`, `sao`, `brasileirao`; ordenar por Adversário e por Data | casa código/nome da competição e adversário; padrão Data crescente; alterna A–Z/Z–A por adversário |
| 13 | Em `/adversarios` e `/competicoes`: digitar, limpar | filtra; ordem A–Z fixa; contagem reflete visíveis; `Nenhum resultado para "<termo>".` sem botão de cadastrar; estados vazios de cadastro preservados |
| 14 | Viewport ≤ 640px (DevTools) em Participantes, Convocar, Pagamentos e Jogos | `CampoBusca` em largura total, alvos ≥ 44px, `SeletorOrdenacao` visível e funcional |
| 15 | Base vazia + termo digitado (ex.: zero participantes) | mensagem de cadastro vazio existente, não a de busca |

## Migration / Rollback

- Sem banco, sem migration, sem API, sem dependência e sem regra de negócio: a spec é 100% frontend.
- Rollback = reverter o commit do frontend: as 4 peças novas (`lib/busca.ts`, `hooks/useBusca.ts`,
  `components/CampoBusca.tsx`, `lib/ordenacaoParticipante.ts`) saem e as 7 páginas voltam ao estado
  anterior (sem busca; `ParticipantesPage` volta a declarar o comparador local). Nenhum dado persistido
  é afetado.
