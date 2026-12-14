<!-- PIPELINE-CONTRACT: Task completion is determined by "**Status:** [x] done" at the end of each "### Task N" section.
     Checkboxes "- [ ]" under "**Validation:**" are human verification guides — the pipeline ignores them completely.
     To mark a task as done, add "**Status:** [x] done". To mark it as pending, use "**Status:** [ ] pending". -->
# Spec 160: Mover pessoa manualmente para van/spin de outra rota — Implementation Tasks

## Task Order

Tasks MUST be executed sequentially in numerical order. Each task depends on the completion of all preceding tasks.

Ordem justificada: a regra do serviço/domínio vem antes da tela que a consome; os testes provam a exceção e
preservam as regras antigas (capacidade, fora, responsável).

## Tasks

### Task 1: Regra do serviço e limpeza de escalados

**Objective:** Permitir van/spin de outra rota no ajuste manual, sem mexer no automático.
**Requirements Covered:** FR-001, FR-002, FR-003
**Design References:** "Backend"
**Actions:**
1. `Alocacao.RemoverParticipantes` também remove os ids de `ParticipantesEscalados`; remover
   `RemoverEscalado` (sem uso).
2. `AlocacaoService.MoverAsync`: remover a validação `Participante de outra rota.`; manter validações de
   destino e capacidade; adicionar `Participantes de rotas diferentes.` quando `fora` recebe rotas distintas.
3. Não alterar `ConstruirUnidadesAsync`, `Alocador` nem a assinatura/contrato de `MoverParticipantesRequest`.
**Validation:**
- [ ] `grep -rn "Participante de outra rota" backend/src` não retorna nada.
- [ ] `grep -n "rotas diferentes" backend/src/CaronaAlvinegra.Application/Services/AlocacaoService.cs` encontra a mensagem.
- [ ] `dotnet build backend/src/CaronaAlvinegra.Api` 0 erros.
**Status:** [x] done

### Task 2: Testes da exceção manual

**Objective:** Provar a regra nova e manter as antigas cobertas.
**Requirements Covered:** FR-001, FR-002
**Design References:** "Testing Strategy"
**Actions:**
1. Substituir `MoverAsync_ParticipanteDeOutraRota_LancaDomainException` por
   `MoverAsync_ParticipanteDeOutraRota_EntraNaVanDeDestino` (inclui saída de `ParticipantesEscalados`).
2. Adicionar `MoverAsync_ParticipanteDeOutraRota_EntraNaSpinDeDestino`.
3. Adicionar `MoverAsync_ParticipantesDeRotasDiferentesParaFora_LancaDomainException`.
**Validation:**
- [ ] `dotnet test backend/tests/CaronaAlvinegra.Domain.Tests` 0 falhas.
- [ ] Teste de van lotada continua verde.
**Status:** [x] done

### Task 3: Tela de alocação e ver vans

**Objective:** Deixar o Jones arrastar entre rotas e enxergar a rota de origem.
**Requirements Covered:** FR-004
**Design References:** "Frontend"
**Actions:**
1. `AlocacaoPage`: `Coluna.valido` libera van/spin de qualquer rota (só capacidade limita) e mantém
   `fora` na rota da pessoa.
2. `AlocacaoPage`: `aoTerminarArrasto` bloqueia apenas `fora` de outra rota com
   `Não alocados é apenas da rota do participante.`
3. `AlocacaoPage`: `destinos(rota)` inclui vans/spins das outras rotas com a rota no rótulo.
4. `AlocacaoPage` e `JogoVansPage`: selo `selo-rota` com a rota de origem quando a pessoa está em veículo
   de outra rota.
**Validation:**
- [ ] `grep -n "Não alocados é apenas da rota do participante." frontend/src/pages/AlocacaoPage.tsx` encontra a mensagem.
- [ ] `grep -n "rotaDoParticipante" frontend/src/pages/AlocacaoPage.tsx` e `rotaDeOrigem` em `JogoVansPage` existem.
- [ ] `npm run build` em `frontend/` exit 0.
**Status:** [x] done

### Task 4: Fechamento

**Objective:** Registrar o spec e o valor entregue.
**Requirements Covered:** NFR
**Design References:** "Testing Strategy"
**Actions:**
1. Criar `management/specs/160-alocacao-manual-outra-rota/{requirements,design,task}.md`.
2. `management/roadmap.md`: linha `| 160 | alocacao-manual-outra-rota | implemented | V8 |` e nó no grafo.
3. `management/vision.md`: V8 passa a ser entregue também pelo Spec 160.
**Validation:**
- [ ] `grep -n "| 160 |" management/roadmap.md` encontra a linha.
- [ ] `grep -n "Spec 160" management/vision.md` encontra a referência em V8.
**Status:** [x] done
