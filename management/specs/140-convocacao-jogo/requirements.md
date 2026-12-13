---
name: convocacao-jogo
status: implemented
references: V1, V2
---

# Spec 140: Convocação por jogo, pagamentos filtrados e vans do jogo

## Value Delivery

> **V1: Back-office do Jones / V2: Alocação automática**
>
> O Jones escolhe **quem vai** a cada jogo (convocação) e só depois trabalha pagamentos e alocação.
> Pagamentos passa a listar **apenas os convocados**; a alocação automática considera **apenas os convocados**.
> A lista de jogos ganha edição em tela própria, confirmação de exclusão, ação **Participantes** (convocação)
> e **Ver vans** (leitura das vans/spin daquele jogo).

**Problema:** hoje a tela de Pagamentos mostra **todos** os participantes cadastrados, porque não existe o
conceito de "quem vai a este jogo". A alocação também considera todos os grupos/participantes do sistema,
mesmo quem não vai. E a edição de jogo é inline, sem confirmação de exclusão nem visão das vans.

## Supersessions

| Spec | Regra substituída |
|---|---|
| 40/50 | Edição de jogo inline e exclusão sem confirmação; passam a rota própria e confirmação |
| 60 | Pagamentos lista todos os participantes; passa a listar apenas os convocados do jogo |
| 70 | Alocação considera todos os grupos/participantes; passa a considerar apenas os convocados |
| 90 | `PagamentosPage` e `JogosPage` sem convocação/vans; ganham as novas telas |

## Functional Requirements

### FR-001: Convocação por jogo

- [ ] Nova entidade `ParticipanteJogo(JogoId, ParticipanteId)`, chave composta, tabela `ParticipantesJogo`.
- [ ] `GET /api/jogos/{id}/participantes` retorna os convocados:
      `ConvocadoResponse(Guid ParticipanteId, string Nome, Rota Rota, Guid? GrupoId, bool Pago)`.
      Jogo inexistente → 404.
- [ ] `POST /api/jogos/{id}/participantes` com `{ "participanteIds": [...] }` adiciona (idempotente:
      repetir não duplica, ausente não quebra) e devolve a lista atualizada. Lista vazia → 400
      `Informe ao menos um participante.`; participante inexistente → 400 `Participante não encontrado.`.
- [ ] `DELETE /api/jogos/{id}/participantes/{participanteId}` remove; não convocado → 404.
- [ ] Remover quem tem pagamento **pago** retorna 400
      `Não é possível remover um participante que já pagou.` e **não apaga nada**.
- [ ] Remover quem tem pagamento **não pago** apaga também o registro de `Pagamento` daquele jogo/pessoa.
- [ ] Convocar só parte de um grupo é permitido; a resposta e a UI informam o grupo parcial.

### FR-002: Pagamentos restrito aos convocados

- [ ] A tela de Pagamentos carrega `GET /api/jogos/{id}/participantes` e lista **somente** os convocados.
- [ ] Jogo sem convocados mostra `Nenhum participante convocado para este jogo.` e não lista ninguém.
- [ ] `POST /api/jogos/{jogoId}/pagamentos/{participanteId}/marcar-pago` exige convocação; fora da convocação
      retorna 400 `Participante não está convocado para este jogo.`
- [ ] Marcar/desmarcar continua usando os endpoints atuais e atualiza a lista após a chamada.
- [ ] O aviso de reembolso (48h) permanece inalterado.

### FR-003: Alocação considera apenas os convocados

- [ ] `AlocacaoService` filtra grupos e participantes pela convocação do jogo antes de montar as unidades.
- [ ] Grupo com parte dos membros convocados gera uma unidade com **apenas** os convocados (unidade menor);
      grupo sem nenhum convocado é ignorado.
- [ ] Participante sem grupo só entra se estiver convocado.
- [ ] `GET /api/jogos/{id}/alocacao` e `/alocacao/resumo` refletem apenas convocados.
- [ ] Pendentes = convocados não pagos; confirmados = convocados pagos.
- [ ] A tela de Alocação exibe aviso `Grupo X tem N de M convocados` quando o grupo está parcialmente convocado.

### FR-004: Tela de convocação (`/jogos/{id}/participantes`)

- [ ] Lista todos os participantes cadastrados com checkbox; marcado = convocado.
- [ ] Mostra `Nome`, `Rota`, `Grupo`, `Pago` (`Sim`/`Não`) e um selo `Parcial (N/M)` no grupo incompleto.
- [ ] Marcar/desmarcar chama `POST`/`DELETE` e recarrega; desmarcar alguém pago exibe o erro do backend.
- [ ] Cabeçalho mostra o jogo (`BOTFLA26 — Flamengo`) e contagem `N convocados`.
- [ ] Link `Voltar` para `/jogos`.

### FR-005: Tela de jogos

- [ ] Criação continua inline; `Editar` navega para `/jogos/{id}`; `Excluir` pede confirmação
      `Excluir "<código> — <adversário>"? Esta ação não pode ser desfeita.`
- [ ] Cada linha ganha `Participantes` (→ `/jogos/{id}/participantes`) e `Ver vans` (→ `/jogos/{id}/vans`).
- [ ] `JogoFormPage` carrega por `GET /api/jogos/{id}`, salva por `PUT`, trata 404 e volta para `/jogos`.

### FR-006: Ver vans do jogo (`/jogos/{id}/vans`)

- [ ] Página somente leitura: cabeçalho do jogo, por rota a `mensagem` do resumo, e as colunas de
      van/spin com nomes numerados e `ocupação/capacidade`.
- [ ] Bloco `Não alocados` com convocados sem vaga e pendentes de pagamento.
- [ ] Se não houver alocação, mostra `Nenhuma van ou spin. Rode a alocação.` e um link para `/alocacao`.
- [ ] Link `Editar alocação` para `/alocacao`; nenhum controle de mutação nesta tela.

### FR-007: Migração preserva o jogo existente

- [ ] Migration cria `ParticipantesJogo` e faz backfill a partir de `Pagamentos` existentes
      (`INSERT INTO "ParticipantesJogo" ("JogoId","ParticipanteId") SELECT "JogoId","ParticipanteId" FROM "Pagamentos"`),
      de forma idempotente (`ON CONFLICT DO NOTHING`).
- [ ] Jogo, participantes, grupos e pagamentos existentes permanecem intactos.
- [ ] `Down` remove apenas a tabela `ParticipantesJogo`.

## Non-Functional Requirements

- [ ] `dotnet build` e `dotnet test` verdes; `npm run build` exit 0.
- [ ] `docker compose up -d --build` aplica a migration no startup e mantém `/health` 200.
- [ ] Nenhum endpoint existente tem o contrato quebrado, exceto `marcar-pago` que passa a exigir convocação.

## Out of Scope

- Convocar por grupo em um clique (a convocação é por pessoa; o grupo parcial é permitido com aviso).
- Lista de espera por jogo e notificações.
- Alterar a regra 7–11 do Spec 70.
