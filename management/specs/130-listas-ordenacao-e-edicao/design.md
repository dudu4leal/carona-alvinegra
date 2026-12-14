# Spec 130: Ordenação das listas e edição em tela própria — Design

## Design Approach

Três peças reutilizáveis no frontend, sem tocar no backend:

1. **`useOrdenacao`** — hook que guarda `campo` + `direcao` e devolve a lista ordenada; clicar na mesma
   coluna inverte, clicar em outra reinicia em crescente.
2. **`CabecalhoOrdenavel`** — `<th>` com `<button>` e seta (`↕`/`▲`/`▼`), `aria-sort` para acessibilidade.
3. **`ParticipanteFormPage` / `GrupoFormPage`** — rotas de edição que carregam o registro e voltam para a lista.

Nenhum endpoint novo. Criação continua inline nas listas.

## Component / Module Breakdown

### `frontend/src/hooks/useOrdenacao.ts` (novo)

```ts
export type Direcao = 'asc' | 'desc';

// Desempate padrão das duas listas: nome crescente, ignorando acento e caixa.
export function compararPorNome(a: { nome: string }, b: { nome: string }): number;

export function useOrdenacao<T, C extends string>(
  itens: T[],
  comparar: (a: T, b: T, campo: C) => number,
  campoInicial: C,
  desempatar?: (a: T, b: T) => number,
): {
  ordenados: T[];
  campo: C;
  direcao: Direcao;
  ordenarPor: (campo: C) => void;
};
```

**Internal Logic:**

- `ordenados = [...itens].sort((a, b) => comparar(a, b, campo) * fator || desempatar?.(a, b) || 0)`, em
  `useMemo` com deps `[itens, comparar, campo, direcao, desempatar]`, onde `fator = direcao === 'asc' ? 1 : -1`;
- a direção multiplica **apenas o critério principal**: o `desempatar` roda depois e é sempre crescente
  (FR-001: "empates desempatados por `Nome` crescente");
- `ordenarPor(novo)`: se `novo === campo` alterna `direcao`; senão `setCampo(novo)` + `setDirecao('asc')`;
- não muta o array recebido.

### `frontend/src/components/CabecalhoOrdenavel.tsx` (novo)

```tsx
function CabecalhoOrdenavel<C extends string>(props: {
  label: string;
  campo: C;
  campoAtivo: C;
  direcao: Direcao;
  onOrdenar: (campo: C) => void;
}): JSX.Element;
```

Renderiza `<th aria-sort="ascending"|"descending"|"none"><button type="button" className="ordenar">{label}
<span aria-hidden="true">{seta}</span></button></th>`, com `seta = ativo ? (asc ? '▲' : '▼') : '↕'`.
A seta fica em `aria-hidden` porque o estado já é comunicado por `aria-sort`.

### `frontend/src/pages/ParticipantesPage.tsx` (editar)

- Remove `editandoId`, `editar()` e o `PUT`; mantém o formulário inline apenas para **criação**
  (`POST /api/participantes`).
- `Editar` → `navigate(`/participantes/${participante.id}`)`.
- `Excluir` → `window.confirm('Excluir "<nome>"? Esta ação não pode ser desfeita.')` antes do `DELETE`.
- Colunas: `Nome` (C1), `WhatsApp`, `Rota` (C2), `Grupo` (C3), `Ações`.
- Comparador (memoizado com `grupoPorId`):

```
nome:        compararPorNome(a, b)
rota:        a.rota.localeCompare(b.rota, 'pt-BR')
grupo:       nomeDoGrupo(a) vs nomeDoGrupo(b) (localeCompare pt-BR base),
             'sem grupo' por último na ordem crescente, 0 quando ambos sem grupo
```

Desempate (4º argumento do hook): `compararPorNome`. Os comparadores devolvem **só** o critério principal;
quem desempata é o hook, sempre crescente.

### `frontend/src/pages/GruposPage.tsx` (editar)

- Remove `editandoId`/`editar()`/`PUT`; mantém criação inline (`POST /api/grupos`).
- `Editar` → `navigate(`/grupos/${grupo.id}`)`.
- `Excluir` → `window.confirm('Excluir "<nome>"? Esta ação não pode ser desfeita.')`; 409 mantém a mensagem atual.
- Colunas: `Nome` (C1), `Rota` (C2), `Participantes` (C3), `Ações`.
- Comparador:

```
nome:          compararPorNome(a, b)
rota:          a.rota.localeCompare(b.rota, 'pt-BR')
participantes: a.participantes.length - b.participantes.length
```

Desempate (4º argumento do hook): `compararPorNome`.

### `frontend/src/pages/ParticipanteFormPage.tsx` (novo)

- `useParams<{ id: string }>()`; carrega em paralelo `GET /api/participantes/{id}` e `GET /api/grupos`.
- Estado igual ao formulário de criação; grupos filtrados por rota; trocar de rota limpa grupo incompatível.
- `Salvar` → `PUT /api/participantes/{id}` → `navigate('/participantes')`.
- `Cancelar` → `navigate('/participantes')`.
- 404 → `Registro não encontrado.` + botão `Voltar`.
- Título `Editar participante`.

### `frontend/src/pages/GrupoFormPage.tsx` (novo)

- Carrega `GET /api/grupos/{id}`; campos `Nome` e `Rota`.
- `Salvar` → `PUT /api/grupos/{id}` → `navigate('/grupos')`; erro 400 (rota com participantes divergentes)
  exibido no aviso da página.
- 404 e `Cancelar` com o mesmo comportamento do formulário de participante.
- Título `Editar grupo`.

### `frontend/src/App.tsx` (editar)

Adicionar, dentro do `Layout` protegido:

```
<Route path="/participantes/:id" element={<ParticipanteFormPage />} />
<Route path="/grupos/:id" element={<GrupoFormPage />} />
```

`NavLink` existente continua ativo em rotas filhas (sem `end`).

### `frontend/src/index.css` (editar)

```css
th .ordenar { all: unset; cursor: pointer; display: inline-flex; gap: .25rem; align-items: center; font-weight: 600; }
th .ordenar:hover { text-decoration: underline; }
/* `all: unset` zera o anel global de :focus-visible; o botão precisa de foco visível. */
th .ordenar:focus-visible { box-shadow: var(--anel); }
```

> O Spec 150 substitui os valores visuais acima (tokens, caixa alta, hover por cor). O que o Spec 130 fixa é:
> seta, `aria-sort`, `cursor: pointer` e foco visível no botão de ordenação.

## Data Flow

```
Lista: GET /api/participantes -> useOrdenacao -> tabela
Editar: click -> navigate('/participantes/{id}') -> GET por id + GET grupos -> PUT -> navigate('/participantes')
Excluir: confirm -> DELETE -> GET lista
```

## Testing Strategy

| # | Comando | Resultado esperado |
|---|---|---|
| 1 | `npm run build` em `frontend/` | exit 0 (tsc + vite) |
| 2 | `docker compose up -d --build frontend` | SPA serve o bundle novo |
| 3 | Abrir `/participantes` e `/grupos` | setas no cabeçalho, clique ordena e inverte |
| 4 | Editar um participante | navega para `/participantes/{id}`, salva e volta |
| 5 | Editar um grupo | navega para `/grupos/{id}`, salva e volta |
| 6 | Excluir | abre confirmação; cancelar não remove |
