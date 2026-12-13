---
name: design-system-ui
status: implemented
references: V6
---

# Spec 150: Design system e reestruturação visual do frontend

## Value Delivery

> **V6: Frontend responsivo**
>
> O back-office deixa de parecer um formulário HTML cru e passa a ter identidade **Alvinegro premium**
> (preto/branco com dourado discreto), navegação com marca e ícones, cabeçalhos de página com contexto,
> botões hierarquizados, tabelas com hover e cabeçalho legível, selos de status, estados de vazio/carregamento/erro
> e comportamento responsivo no celular.

**Problema:** o frontend funcional usava estilos mínimos herdados das primeiras telas: `h1` solto, tabelas sem
hierarquia visual, status em texto puro, nav sem identidade, botões todos iguais e nenhum estado de foco/feedback.

## Supersessions

| Spec | Regra substituída |
|---|---|
| 90/130/140 | `index.css` mínimo; telas com `h1` solto e status em texto; passam a usar o design system |

## Functional Requirements

### FR-001: Tokens de identidade

- [ ] `:root` define tokens de cor (`--ink`, `--gold`, `--paper`, `--surface`, `--line`, `--success`, `--danger`),
      tipografia, raios e sombras; nenhuma cor hardcoded fora dos tokens nas regras novas.
- [ ] Fundo claro (`--paper`), superfícies brancas, texto `--ink`; dourado (`--gold`) apenas como detalhe
      (marca, foco, selos).

### FR-002: Navegação e marca

- [ ] Topo preto sticky com a marca **Carona Alvinegra** (estrela dourada + "Petrópolis") e links com ícone.
- [ ] Link ativo em pílula branca; hover com fundo translúcido; `Sair` à direita com ícone.
- [ ] No celular a navegação rola horizontalmente sem quebrar o layout.

### FR-003: Cabeçalho de página

- [ ] Componente `CabecalhoPagina` com título, subtítulo e slot de ações.
- [ ] Telas de lista usam o componente; telas de formulário mantêm título único consistente.

### FR-004: Botões e foco

- [ ] `button[type=submit]` é o botão primário (fundo preto); botões comuns são secundários;
      `.perigo` é destrutivo (vermelho).
- [ ] Botões dentro de tabela são compactos; `:disabled` reduz opacidade e remove transform.
- [ ] `:focus-visible` mostra anel dourado (`--anel`).

### FR-005: Tabelas

- [ ] Cabeçalho em caixa alta, hover de linha, bordas suaves, cantos arredondados e sombra leve.
- [ ] Ordenação (`th .ordenar`) mantém a seta e `aria-sort` do Spec 130.
- [ ] No celular a tabela rola horizontalmente sem estourar a página.

### FR-006: Selos de status

- [ ] `.selo` com variantes `selo-pago`, `selo-nao-pago`, `selo-parcial`, `selo-rota`, `selo-resp`, `selo-escalado`.
- [ ] Pagamentos usa selo pago/não pago; convocação usa pago/não pago + `Parcial (N/M)`;
      grupos/participantes/jogos usam `selo-rota`.

### FR-007: Formulários e login

- [ ] Formulários em cartão com rótulos em caixa alta, inputs com foco dourado e grid que quebra no celular.
- [ ] Login centralizado com marca (estrela em bloco preto), subtítulo "Acesso do organizador" e botão de largura total.

### FR-008: Estados

- [ ] `.erro` e `.aviso` são faixas com borda e fundo semânticos.
- [ ] `.vazio` para listas vazias e `.carregando` com spinner animado.
- [ ] `prefers-reduced-motion` desliga animações e transições.

## Non-Functional Requirements

- [ ] Sem dependência nova no `package.json` (CSS puro + componentes internos).
- [ ] CSS compilado ≤ 15 kB (gzip ≤ 5 kB); `npm run build` exit 0.
- [ ] Nenhuma mudança de API, domínio ou banco.

## Out of Scope

- Tema escuro, troca de fonte externa, biblioteca de componentes (MUI/Ant/Tailwind).
- Ilustrações/imagens; ícones são SVGs inline próprios.
