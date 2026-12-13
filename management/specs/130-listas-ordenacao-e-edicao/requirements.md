---
name: listas-ordenacao-e-edicao
status: implemented
references: V1
---

# Spec 130: Ordenação das listas e edição em tela própria

## Value Delivery

> **V1: Back-office do Jones**
>
> Melhora o uso diário das telas de Grupos e Participantes: ordenar as tabelas pelas colunas que o Jones
> usa para decidir (nome, rota, grupo/quantidade), editar um registro em tela dedicada (sem voltar ao
> formulário do topo) e confirmar antes de excluir.

**Problema:** as listas ficavam na ordem crua do banco, sem forma de ordenar; clicar em "Editar" preenchia o
formulário no topo da mesma tela (exigindo rolar de volta) e "Excluir" apagava sem confirmação.

## Supersessions

| Spec | Regra substituída |
|---|---|
| 40 | `GruposPage` e `ParticipantesPage` com formulário inline de edição; a edição passa a ser rota própria |
| 90 | Listas sem ordenação; passam a ter cabeçalho ordenável |

## Functional Requirements

### FR-001: Ordenação da lista de participantes

- [ ] Colunas `Nome`, `Rota` e `Grupo` têm um botão de ordenação no cabeçalho, com seta `↕` (inativa),
      `▲` (crescente) ou `▼` (decrescente).
- [ ] Clicar em uma coluna nova ordena crescente por ela; clicar de novo na mesma coluna inverte a direção.
- [ ] Ordenação padrão: `Nome` crescente.
- [ ] `Nome` e `Grupo` comparam com `localeCompare('pt-BR', { sensitivity: 'base' })` (ignora acento/caixa).
- [ ] Ordenar por `Grupo` coloca participantes **sem grupo por último** na ordem crescente.
- [ ] Empates são desempatados por `Nome` crescente.
- [ ] A ordenação é só de apresentação (não altera nada no backend).

### FR-002: Ordenação da lista de grupos

- [ ] Colunas `Nome`, `Rota` e `Participantes` são ordenáveis com o mesmo padrão de setas.
- [ ] Ordenação padrão: `Nome` crescente.
- [ ] `Participantes` ordena pela quantidade (crescente/decrescente), desempatando por `Nome`.

### FR-003: Edição em tela própria

- [ ] `Editar` em `/participantes` navega para `/participantes/{id}`; `Editar` em `/grupos` navega para `/grupos/{id}`.
- [ ] A tela de edição carrega o registro por `GET /api/participantes/{id}` ou `GET /api/grupos/{id}` e mostra
      um formulário com os campos já preenchidos.
- [ ] Salvar faz `PUT` e navega de volta para a lista; `Cancelar` volta sem salvar.
- [ ] Registro inexistente (404) exibe `Registro não encontrado.` e um botão para voltar à lista.
- [ ] A **criação continua inline** no topo da lista (decisão de produto); somente a edição sai da lista.
- [ ] A tela de edição de participante mantém as regras atuais: rota obrigatória, grupo opcional filtrado
      pela rota, e limpeza do grupo ao trocar para uma rota incompatível.

### FR-004: Confirmação de exclusão

- [ ] Excluir participante pede confirmação: `Excluir "<nome>"? Esta ação não pode ser desfeita.`
- [ ] Excluir grupo pede confirmação com o mesmo formato.
- [ ] Cancelar a confirmação não faz requisição.
- [ ] Grupo com participantes continua retornando 409 e a mensagem
      `Não é possível excluir um grupo que possui participantes.`

## Non-Functional Requirements

- [ ] `npm run build` em `frontend/` conclui com exit 0 (tsc + vite).
- [ ] Nenhuma alteração de API, domínio ou banco: as telas usam endpoints existentes.
- [ ] Ordenação é determinística (mesmo conjunto → mesma ordem), garantida pelo desempate por `Nome`.

## Out of Scope

- Ordenação persistida entre sessões ou no backend.
- Paginação, busca/filtro textual e ordenação por WhatsApp.
- Edição em modal; a decisão é rota própria.
