<!-- PIPELINE-CONTRACT: Task completion is determined by "**Status:** [x] done" at the end of each "### Task N" section.
     Checkboxes "- [ ]" under "**Validation:**" are human verification guides — the pipeline ignores them completely.
     To mark a task as done, add "**Status:** [x] done". To mark it as pending, use "**Status:** [ ] pending". -->
# Spec 211: Check-in de embarque — modo dia do jogo — Implementation Tasks

## Task Order

Tasks MUST be executed sequentially in numerical order. Each task depends on the completion of all preceding tasks.

## Tasks

### Task 1: Backend — entidade, mapeamento EF, DbSet e migration

**Objective:** Criar a entidade `CheckinEmbarque`, sua configuração EF Core, o `DbSet` no contexto e a migração aditiva.
**Requirements Covered:** FR-001
**Design References:** "Component: `CheckinEmbarque`", "Component: `CheckinEmbarqueConfiguration`", "Data Structures"
**Actions:**
1. Criar `backend/src/CaronaAlvinegra.Domain/Entities/CheckinEmbarque.cs` exatamente como no design (construtor privado sem parâmetros + construtor público `(participanteId, jogoId, horarioCheckin)`, `Embarcar` idempotente, `Desembarcar`).
2. Criar `backend/src/CaronaAlvinegra.Infrastructure/Data/Configurations/CheckinEmbarqueConfiguration.cs` (tabela `CheckinsEmbarque`, FKs para `Participante` e `Jogo` em cascade, índice único `(ParticipanteId, JogoId)`).
3. Adicionar `public DbSet<CheckinEmbarque> CheckinsEmbarque => Set<CheckinEmbarque>();` em `ApplicationDbContext`.
4. Gerar a migração com o comando do design (workaround do L1):

   ```bash
   env 'PROGRAMFILES(X86)=C:\Program Files (x86)' 'PROGRAMFILES=C:\Program Files' \
       'PROGRAMDATA=C:\ProgramData' "APPDATA=$HOME/AppData/Roaming" \
       "LOCALAPPDATA=$HOME/AppData/Local" MSBUILDDISABLENODEREUSE=1 \
       dotnet ef migrations add AddCheckinEmbarque \
         --project backend/src/CaronaAlvinegra.Infrastructure \
         --startup-project backend/src/CaronaAlvinegra.Api
   ```

5. Conferir a migração gerada (tabela `CheckinsEmbarque`, `HorarioCheckin` `timestamp with time zone` nullable, índice único, duas FKs cascade, `Down` com `DropTable`).
**Validation:**
- [ ] `ls backend/src/CaronaAlvinegra.Infrastructure/Migrations/ | grep AddCheckinEmbarque` encontra os dois arquivos (`.cs` + `.Designer.cs`).
- [ ] `grep -n "CheckinsEmbarque" backend/src/CaronaAlvinegra.Infrastructure/Migrations/*AddCheckinEmbarque.cs` encontra `CreateTable`, `CreateIndex` e `AddForeignKey`.
- [ ] `dotnet build backend/CaronaAlvinegra.sln` com 0 erros.
**Status:** [ ] pending

### Task 2: Backend — repositório, DTO, serviço, controller e DI

**Objective:** Expor o check-in pela camada Application/API, espelhando o fluxo de pagamento.
**Requirements Covered:** FR-002, FR-003
**Design References:** "Component: `ICheckinEmbarqueRepository` / `CheckinEmbarqueRepository`", "Component: `CheckinResponse`", "Component: `CheckinService`", "Component: `CheckinsController`"
**Actions:**
1. Criar `backend/src/CaronaAlvinegra.Application/Interfaces/ICheckinEmbarqueRepository.cs`.
2. Criar `backend/src/CaronaAlvinegra.Infrastructure/Repositories/CheckinEmbarqueRepository.cs` (estrutura de `PagamentoRepository` sobre `_context.CheckinsEmbarque`).
3. Criar `backend/src/CaronaAlvinegra.Application/Dtos/CheckinDtos.cs` com `CheckinResponse`.
4. Criar `backend/src/CaronaAlvinegra.Application/Services/CheckinService.cs` com `ListarAsync`, `MarcarEmbarqueAsync` e `DesmarcarEmbarqueAsync` conforme o design.
5. Criar `backend/src/CaronaAlvinegra.Api/Controllers/CheckinsController.cs` (`[Authorize]`, rota `api/jogos/{jogoId}/checkins`, `GET`, `POST {participanteId}/embarcar`, `POST {participanteId}/desembarcar`).
6. Registrar em `Program.cs`: `ICheckinEmbarqueRepository → CheckinEmbarqueRepository` e `CheckinService` (Scoped).
**Validation:**
- [ ] `grep -n "CheckinService\|ICheckinEmbarqueRepository" backend/src/CaronaAlvinegra.Api/Program.cs` encontra os dois registros.
- [ ] `grep -n "Authorize\|HttpGet\|embarcar\|desembarcar" backend/src/CaronaAlvinegra.Api/Controllers/CheckinsController.cs` encontra os três endpoints.
- [ ] `grep -n "DateTime.Now" backend/src/CaronaAlvinegra.Application/Services/CheckinService.cs` não retorna nada (só `DateTime.UtcNow`).
- [ ] `dotnet build backend/CaronaAlvinegra.sln` com 0 erros.
**Status:** [ ] pending

### Task 3: Backend — remoção de convocação limpa o check-in

**Objective:** Manter a coerência quando um participante é desconvocado (o check-in do par é removido junto) e deixar a solução compilando com o novo construtor.
**Requirements Covered:** FR-004
**Design References:** "Component: `ConvocacaoService` (alteração)", "Testing Strategy" (fake)
**Actions:**
1. Em `ConvocacaoService`, adicionar `ICheckinEmbarqueRepository checkins` como último parâmetro do construtor (campo `_checkins`).
2. Em `RemoverAsync`, após remover o pagamento e antes de `await _convocacoes.SaveChangesAsync();`, buscar o check-in do par e removê-lo quando existir.
3. `TestFakes.cs`: adicionar `FakeCheckinEmbarqueRepository : ICheckinEmbarqueRepository` (lista `Checkins` + os seis métodos do design).
4. `ConvocacaoServiceTests.cs`: em `CriarServico`, criar o `FakeCheckinEmbarqueRepository`, repassá-lo ao `ConvocacaoService` e devolvê-lo como 6º item da tupla (ajustar os `deconstruct` existentes que não o usam para `_`).
**Validation:**
- [ ] `grep -n "_checkins" backend/src/CaronaAlvinegra.Application/Services/ConvocacaoService.cs` encontra o campo e a remoção dentro de `RemoverAsync`.
- [ ] `grep -n "FakeCheckinEmbarqueRepository" backend/tests/CaronaAlvinegra.Domain.Tests/TestFakes.cs` encontra a classe.
- [ ] `dotnet build backend/CaronaAlvinegra.sln` com 0 erros.
**Status:** [ ] pending

### Task 4: Backend — testes de check-in

**Objective:** Cobrir entidade, serviço e a limpeza na convocação com testes unitários.
**Requirements Covered:** FR-001, FR-002, FR-004
**Design References:** "Testing Strategy" (itens 1–15)
**Actions:**
1. `ConvocacaoServiceTests.cs`: adicionar os testes 14 e 15 do design (o fake e o `CriarServico` já vêm da Task 3).
2. Criar `CheckinEmbarqueTests.cs` com os testes 1–3 do design.
3. Criar `CheckinServiceTests.cs` com os testes 4–13 do design.
**Validation:**
- [ ] `dotnet test backend/tests/CaronaAlvinegra.Domain.Tests` com 0 falhas.
- [ ] `grep -c "\[Fact\]" backend/tests/CaronaAlvinegra.Domain.Tests/CheckinServiceTests.cs` ≥ 10.
**Status:** [ ] pending

### Task 5: Frontend — tipos, client, ícone e menu

**Objective:** Preparar o consumo da API de check-in e a entrada de navegação da nova tela.
**Requirements Covered:** FR-005
**Design References:** "Frontend" (types, client, Icone, Layout)
**Actions:**
1. `frontend/src/types/index.ts`: exportar `Checkin`.
2. `frontend/src/api/client.ts`: exportar `obterCheckins`, `embarcar` e `desembarcar` (com `import type { Checkin }`).
3. `frontend/src/components/Icone.tsx`: adicionar `'embarque'` em `NomeIcone` e o path correspondente em `CAMINHOS`.
4. `frontend/src/components/Layout.tsx`: adicionar `{ para: '/dia-do-jogo', label: 'Dia do jogo', icone: 'embarque' }` como último item de `NAVEGACAO`.
**Validation:**
- [ ] `grep -n "obterCheckins\|embarcar\|desembarcar" frontend/src/api/client.ts` encontra as três funções.
- [ ] `grep -n "dia-do-jogo" frontend/src/components/Layout.tsx` encontra o menu.
- [ ] `grep -n "embarque" frontend/src/components/Icone.tsx` encontra o ícone.
**Status:** [ ] pending

### Task 6: Frontend — tela Dia do jogo e CSS

**Objective:** Implementar a tela de check-in com cards por veículo, contagem ao vivo e marcação por toque.
**Requirements Covered:** FR-006, FR-007, FR-008, NFR-005
**Design References:** "Frontend — `frontend/src/pages/DiaDoJogoPage.tsx`", "`frontend/src/App.tsx`", "CSS — `frontend/src/index.css`"
**Actions:**
1. Criar `frontend/src/pages/DiaDoJogoPage.tsx` exatamente como no design (imports, estado, derivados, efeitos, funções e renderização).
2. Adicionar a seção `/* ---------- Dia do jogo ---------- */` em `frontend/src/index.css` antes de `/* ---------- Responsivo ---------- */` com as classes `.embarque-lista`, `.embarque-pessoa` (+ `.embarcado`, `:disabled`, `:hover`), `.embarque-nome`, `.embarque-marca`.
3. `frontend/src/App.tsx`: importar `DiaDoJogoPage` e registrar a rota `/dia-do-jogo` dentro da rota protegida com `Layout`, depois de `/lista`.
**Validation:**
- [ ] `npx tsc --noEmit` em `frontend/` com exit 0.
- [ ] `npm run build` em `frontend/` com exit 0.
- [ ] `grep -n "dia-do-jogo" frontend/src/App.tsx` encontra a rota.
- [ ] `grep -n "embarque-pessoa" frontend/src/index.css` encontra a classe com `min-height: 48px`.
- [ ] `grep -n "Nenhuma van ou spin" frontend/src/pages/DiaDoJogoPage.tsx` encontra o estado vazio.
**Status:** [ ] pending

### Task 7: Verificação final e rebuild local

**Objective:** Validar o conjunto backend + frontend e reconstruir os containers para uso.
**Requirements Covered:** NFR-001..NFR-005
**Design References:** "Testing Strategy" (itens 16–21), "Migration / Rollback"
**Actions:**
1. Rodar `dotnet build` e `dotnet test`.
2. Rodar `npx tsc --noEmit` e `npm run build` em `frontend/`.
3. Reconstruir a stack (`docker compose up -d --build`) e validar a migração aplicada no startup (`docker compose logs backend`).
4. Smoke test manual: login → menu `Dia do jogo` → escolher jogo → tocar uma pessoa (contagem e rótulo mudam) → tocar de novo → contagem volta.
**Validation:**
- [ ] `dotnet build` 0 erros; `dotnet test` 0 falhas; `npx tsc --noEmit` exit 0; `npm run build` exit 0.
- [ ] `docker compose ps` com `db` healthy e `backend`/`frontend` running.
- [ ] `curl -fsS -X GET http://127.0.0.1/api/jogos/<id>/checkins -H "Authorization: Bearer <token>"` responde 200.
**Status:** [ ] pending
