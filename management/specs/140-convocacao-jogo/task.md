<!-- PIPELINE-CONTRACT: Task completion is determined by "**Status:** [x] done" at the end of each "### Task N" section.
     Checkboxes "- [ ]" under "**Validation:**" are human verification guides — the pipeline ignores them completely.
     To mark a task as done, add "**Status:** [x] done". To mark it as pending, use "**Status:** [ ] pending". -->
# Spec 140: Convocação por jogo — Implementation Tasks

## Task Order

Tasks MUST be executed sequentially in numerical order. Each task depends on the completion of all preceding tasks.

Ordem justificada: domínio e persistência antes dos serviços que os usam; convocação antes de pagamento e
alocação (ambos passam a depender dela); backend completo antes do frontend; testes e E2E no fim.

## Tasks

### Task 1: Domínio e repositório de convocação

**Objective:** Materializar "quem vai ao jogo".
**Requirements Covered:** FR-001
**Design References:** "Domínio: `ParticipanteJogo`", "`IParticipanteJogoRepository`"
**Actions:**
1. Criar `ParticipanteJogo` (chave composta JogoId + ParticipanteId, construtor privado para EF).
2. Criar `IParticipanteJogoRepository` com `GetParticipanteIdsAsync`, `ExistsAsync`, `GetAsync`, `AddAsync`,
   `Remove`, `SaveChangesAsync`.
**Validation:**
- [ ] `grep -n "class ParticipanteJogo" backend/src/CaronaAlvinegra.Domain/Entities/ParticipanteJogo.cs` retorna 1.
- [ ] A interface contém `ExistsAsync` e `GetParticipanteIdsAsync`.
**Status:** [x] done

### Task 2: Configuração EF, repositório e migration

**Objective:** Persistir a convocação e preservar o jogo existente.
**Requirements Covered:** FR-001, FR-007
**Design References:** "Infrastructure: configuração e migration"
**Actions:**
1. Criar `ParticipanteJogoConfiguration` (tabela `ParticipantesJogo`, PK composta, FKs cascade).
2. Criar `ParticipanteJogoRepository` (`AddAsync` com `Set<ParticipanteJogo>().Add`).
3. Registrar `DbSet`? (não é necessário; usar `Set<>`) e o repositório no `Program.cs` e nas fakes de teste.
4. Gerar a migration `AddConvocacaoJogo` e substituir o corpo pelo SQL do design, incluindo o backfill
   `INSERT ... SELECT ... FROM "Pagamentos" ON CONFLICT DO NOTHING`.
**Validation:**
- [ ] A migration cria `ParticipantesJogo` e contém o `INSERT ... ON CONFLICT DO NOTHING`.
- [ ] `dotnet build backend/src/CaronaAlvinegra.Api` conclui com 0 erros.
**Status:** [x] done

### Task 3: ConvocacaoService e API

**Objective:** Listar, adicionar e remover convocados.
**Requirements Covered:** FR-001
**Design References:** "`ConvocacaoService`", "`JogoParticipantesController`"
**Actions:**
1. Criar `ConvocadoResponse` e `ConvocarParticipantesRequest`.
2. Implementar `ConvocacaoService` na ordem exata do design (bloqueio de remoção paga, remoção do pagamento não pago).
3. Criar `JogoParticipantesController` (`GET`, `POST`, `DELETE`) e registrar o serviço no DI.
**Validation:**
- [ ] `grep -n "Não é possível remover um participante que já pagou" -r backend/src` encontra a mensagem.
- [ ] `grep -n "api/jogos/{jogoId}/participantes" backend/src/CaronaAlvinegra.Api/Controllers/JogoParticipantesController.cs` encontra a rota.
**Status:** [x] done

### Task 4: Pagamento exige convocação

**Objective:** Impedir marcar pago fora da convocação.
**Requirements Covered:** FR-002
**Design References:** "`PagamentoService`"
**Actions:**
1. Injetar `IParticipanteJogoRepository` no `PagamentoService`.
2. Em `MarcarPagoAsync`, após validar jogo/participante, exigir `ExistsAsync`; senão
   `DomainException("Participante não está convocado para este jogo.")`.
**Validation:**
- [ ] A mensagem existe em `PagamentoService.cs`.
- [ ] Os testes de pagamento continuam compilando com o novo fake.
**Status:** [x] done

### Task 5: Alocação filtra convocados

**Objective:** Alocar apenas quem vai ao jogo, com grupo parcial virando unidade menor.
**Requirements Covered:** FR-003
**Design References:** "`AlocacaoService`"
**Actions:**
1. Injetar `IParticipanteJogoRepository` e mudar `ConstruirUnidadesAsync(Guid jogoId)`.
2. Passar `jogoId` em `AlocarJogoAsync`, `ObterAsync` e `ObterResumoAsync`.
3. Atualizar as fakes de `AlocacaoService` nos testes.
**Validation:**
- [ ] `grep -n "GetParticipanteIdsAsync" backend/src/CaronaAlvinegra.Application/Services/AlocacaoService.cs` retorna 1.
- [ ] Existe teste em que participante não convocado não entra na alocação.
**Status:** [x] done

### Task 6: Jogos — edição em tela própria e ações

**Objective:** Editar jogo fora da lista, confirmar exclusão e abrir convocação/vans.
**Requirements Covered:** FR-005
**Design References:** "`JogosPage`", "`JogoFormPage`"
**Actions:**
1. Remover edição inline da `JogosPage`; adicionar ações `Participantes`, `Ver vans`, `Editar` e confirmação no `Excluir`.
2. Criar `JogoFormPage` em `/jogos/:id`.
3. Registrar a rota em `App.tsx`.
**Validation:**
- [ ] `grep -n "window.confirm" frontend/src/pages/JogosPage.tsx` encontra a confirmação.
- [ ] `grep -n "jogos/:id" frontend/src/App.tsx` encontra a rota.
**Status:** [x] done

### Task 7: Telas de convocação, vans e pagamentos

**Objective:** Escolher quem vai, ver vans e pagar apenas convocados.
**Requirements Covered:** FR-002, FR-003, FR-004, FR-006
**Design References:** "`JogoParticipantesPage`", "`lib/convocacao.ts`", "`JogoVansPage`", "`AlocacaoPage`", "`PagamentosPage`"
**Actions:**
1. Adicionar `Convocado`/`ConvocarParticipantesRequest` em `types` e as chamadas de API em `client.ts`.
2. Criar `JogoParticipantesPage` (`/jogos/:id/participantes`) com checkboxes e selo `Parcial (N/M)`.
3. Criar `JogoVansPage` (`/jogos/:id/vans`) somente leitura.
4. `PagamentosPage` passa a listar convocados; vazio com a mensagem específica.
5. Registrar as rotas.
6. `AlocacaoPage` carrega `GET /api/jogos/{id}/participantes` e avisa
   `Grupo {nome} tem {N} de {M} convocados` nos grupos parcialmente convocados (FR-003).
7. Extrair `contarConvocadosPorGrupo` para `lib/convocacao.ts` (usado pela convocação e pela alocação).
**Validation:**
- [ ] `grep -n "Nenhum participante convocado" frontend/src/pages/PagamentosPage.tsx` retorna 1.
- [ ] `grep -n "Parcial" frontend/src/pages/JogoParticipantesPage.tsx` retorna 1.
- [ ] `grep -n "de .* convocados" frontend/src/pages/AlocacaoPage.tsx` encontra o aviso de grupo parcial.
- [ ] `npm run build` exit 0.
**Status:** [x] done

### Task 8: Testes, E2E e fechamento

**Objective:** Provar o fluxo completo com o banco real e fechar o spec.
**Requirements Covered:** todas
**Design References:** "Testing Strategy"
**Actions:**
1. Atualizar fakes e adicionar testes de convocação, bloqueio de remoção paga, pagamento sem convocação e
   alocação somente de convocados (incluindo grupo parcial).
2. `docker compose up -d --build`, verificar backfill (34 convocados), `marcar-pago` de não convocado (400),
   `DELETE` de pago (400), `POST /alocar` só com convocados.
3. Atualizar roadmap para `implemented` e commitar.

**E2E executado (2026-12-13, Docker local):**

- `GET /api/jogos/{id}/participantes` → **34 convocados, 34 pagos** (backfill veio dos `Pagamentos`).
- `marcar-pago` de participante não convocado → **400** `Participante não está convocado para este jogo.`
- `POST` de convocação com lista vazia → **400** `Informe ao menos um participante.`
- Convocar → **200**; marcar pago → **200**.
- `DELETE` de convocado **pago** → **400** `Não é possível remover um participante que já pagou.`
- Desmarcar → **200**; `DELETE` de não pago → **204**; registro de `Pagamento` removido junto.
- `POST /alocar` → **200**; resumo: Quitandinha 19 confirmados, Bingen 15 — só convocados.
- Migração aplicada sem `Migration attempt` nos logs; 34 linhas em `ParticipantesJogo`.
**Validation:**
- [ ] `dotnet test backend/CaronaAlvinegra.sln` 0 falhas.
- [ ] E2E registrado no corpo da task.
- [ ] `management/roadmap.md` contém `| 140 | convocacao-jogo | implemented | V1, V2 |`.
**Status:** [x] done
