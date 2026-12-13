# Spec 150: Design system e reestruturação visual — Design

## Design Approach

Um único `index.css` funciona como design system (tokens + componentes), sem dependência nova.
Dois componentes pequenos dão estrutura às telas: `CabecalhoPagina` e `Icone` (SVGs inline).
A identidade é **Alvinegro premium**: preto/branco dominantes, dourado discreto na marca e no foco.

## Tokens (em `:root`)

| Token | Valor | Uso |
|---|---|---|
| `--ink` | `#0b0b0d` | texto, botão primário, topo |
| `--ink-muted` | `#5c5c66` | texto secundário |
| `--gold` | `#c8a24a` | marca, foco, detalhe |
| `--gold-soft` | `#f6edd9` | selo parcial/responsável |
| `--paper` | `#f5f4f1` | fundo da aplicação |
| `--surface` | `#ffffff` | cartões, tabelas, inputs |
| `--line` / `--line-strong` | `#e5e2db` / `#d3cfc4` | bordas |
| `--success` / `--danger` | `#1e7a4c` / `#b3261e` | pago / erro |
| `--raio-g` / `--raio` / `--raio-p` | 16 / 10 / 7px | cantos |
| `--sombra-1..3` | 0 1px 2px → 0 18px 48px | elevação |
| `--anel` | `0 0 0 3px rgba(200,162,74,.28)` | foco |

## Componentes

### `frontend/src/components/Icone.tsx` (novo)

`Icone({ nome, tamanho })` com um mapa de `path` SVG 24×24, `stroke=currentColor`.
Nomes: `grupos, participantes, jogos, pagamentos, alocacao, lista, sair, estrela, voltar, editar, excluir, vans`.

### `frontend/src/components/CabecalhoPagina.tsx` (novo)

`CabecalhoPagina({ titulo, subtitulo?, children? })` → `<header class="pagina-topo">` com
`h1`, `p.subtitulo` e `.acoes` para botões.

### `frontend/src/components/Layout.tsx` (refeito)

Topo sticky preto com `.marca` (bloco da estrela + "Carona Alvinegra" + `small` "Petrópolis"),
`nav` com `NavLink` + ícone e `Sair`. No celular a `nav` vira faixa horizontal com scroll.

### `frontend/src/pages/LoginPage.tsx` (refeito)

Cartão central com `.marca-login` (estrela 52px em bloco preto), título, subtítulo
"Acesso do organizador" e formulário em coluna.

## CSS — seções

1. **Base**: reset, tipografia, foco visível, `::selection`.
2. **Estrutura**: `.app` com gradiente sutil, `.conteudo` (1180px).
3. **Topo**: `.topo`, `.marca`, `nav a` em pílula, `button` transparente.
4. **Página**: `.pagina-topo`, `.subtitulo`.
5. **Botões**: default secundário; `button[type=submit]` primário; `.perigo`; `td .acoes button` compacto.
6. **Formulários**: `.formulario`, labels em caixa alta, inputs com foco dourado.
7. **Tabelas**: `border-collapse: separate`, cabeçalho caixa alta, hover, scroll no mobile.
8. **Selos**: `.selo` + variantes.
9. **Cartões/avisos/estados**: `.cartao`, `.bloco`, `.erro`, `.aviso`, `.vazio`, `.carregando`.
10. **Login**, **lista** (mono), **quadro de alocação** (colunas e pessoas).
11. **Responsivo** (≤820px) e `prefers-reduced-motion`.

## Ajustes por tela

| Tela | Mudança |
|---|---|
| Grupos, Participantes, Jogos, Pagamentos, Alocação, Lista | `h1` → `CabecalhoPagina` com subtítulo |
| Grupos, Participantes, Jogos | rota/código com `selo-rota` |
| Pagamentos | status com `selo-pago` / `selo-nao-pago` |
| Convocação | status com selo + `selo-parcial` no grupo incompleto |
| Demais telas | herdam tipografia, tabelas, botões e cartões do CSS |

## Testing Strategy

| # | Comando | Resultado esperado |
|---|---|---|
| 1 | `npm run build` | exit 0; CSS ≤ 15 kB |
| 2 | `docker compose up -d --build frontend` | SPA serve o bundle novo |
| 3 | Abrir login | cartão central com marca e subtítulo |
| 4 | Navegar entre as 6 telas | link ativo em pílula, ícones, títulos com subtítulo |
| 5 | Tabelas | hover, cabeçalho legível, rolagem no celular |
| 6 | Pagamentos / convocação | selos pago/não pago/parcial |
