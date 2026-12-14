<!-- PIPELINE-CONTRACT: Task completion is determined by "**Status:** [x] done" at the end of each "### Task N" section.
     Checkboxes "- [ ]" under "**Validation:**" are human verification guides — the pipeline ignores them completely.
     To mark a task as done, add "**Status:** [x] done". To mark it as pending, use "**Status:** [ ] pending". -->
# Spec 230: Previsão de demanda — passageiros e vans por rota — Implementation Tasks

## Task Order

Tasks MUST be executed sequentially in numerical order. Each task depends on the completion of all preceding tasks.

## Tasks

### Task 1: Confirmar as specs 211 e 220 implementadas

**Objective:** Garantir que `CheckinEmbarque` (rótulo) e `Jogo.Competicao`/`Jogo.Adversario` (features e texto) existem antes de começar.
**Requirements Covered:** FR-001, FR-007
**Design References:** "Design Approach", "Migration / Rollback" (dependências)
**Actions:**
1. Conferir `management/roadmap.md`: `| 211 | checkin-embarque |` e `| 220 | adversarios-competicoes |` devem estar em `audited`. Se não estiverem, executar `/spec-implement` e `/spec-audit` de cada uma antes de seguir.
2. Conferir os arquivos: `backend/src/CaronaAlvinegra.Domain/Entities/CheckinEmbarque.cs`, `backend/src/CaronaAlvinegra.Application/Interfaces/ICheckinEmbarqueRepository.cs`, `backend/src/CaronaAlvinegra.Domain/Entities/Jogo.cs` (com `Competicao`/`Adversario`).
**Validation:**
- [ ] `grep -n "^| 211 | checkin-embarque | audited |" management/roadmap.md` e `grep -n "^| 220 | adversarios-competicoes | audited |" management/roadmap.md` encontram as linhas.
- [ ] `grep -n "public Competicao Competicao" backend/src/CaronaAlvinegra.Domain/Entities/Jogo.cs` encontra a navegação.
- [ ] `dotnet build backend/CaronaAlvinegra.sln` com 0 erros.
**Status:** [ ] pending

### Task 2: Domain — `PrevisorDemanda` e `SugestorVeiculos`

**Objective:** Implementar a matemática pura (OLS + média móvel + fallbacks) e a derivação de veículos.
**Requirements Covered:** FR-002, FR-003
**Design References:** "Component: `PrevisorDemanda` (Domain)", "Component: `SugestorVeiculos` (Domain)"
**Actions:**
1. Criar `backend/src/CaronaAlvinegra.Domain/Services/PrevisorDemanda.cs` com os records `ObservacaoDemanda`, `DadosJogoAlvo`, `ResultadoPrevisao` e o código do design.
2. Criar `backend/src/CaronaAlvinegra.Domain/Services/SugestorVeiculos.cs` com `SugestaoVeiculos` e `Calcular`.
**Validation:**
- [ ] `grep -n "MinimoObservacoes = 20\|JanelaMediaMovel = 4\|Suavizacao = 5.0" backend/src/CaronaAlvinegra.Domain/Services/PrevisorDemanda.cs` encontra as três constantes.
- [ ] `grep -n "OcupacaoMinimaVan = 12" backend/src/CaronaAlvinegra.Domain/Services/SugestorVeiculos.cs` encontra a constante.
- [ ] `dotnet build backend/CaronaAlvinegra.sln` com 0 erros.
**Status:** [ ] pending

### Task 3: Dataset, DTOs e `PrevisaoDemandaService`

**Objective:** Expor a previsão como serviço de aplicação, lendo check-ins, jogos e participantes.
**Requirements Covered:** FR-001, FR-004, FR-005, FR-007
**Design References:** "Component: `ICheckinEmbarqueRepository.GetAllAsync`", "Component: DTOs", "Component: `PrevisaoDemandaService`"
**Actions:**
1. Acrescentar `Task<List<CheckinEmbarque>> GetAllAsync();` em `ICheckinEmbarqueRepository` e a implementação em `CheckinEmbarqueRepository`.
2. Atualizar `FakeCheckinEmbarqueRepository` em `TestFakes.cs` com `GetAllAsync`.
3. Criar `backend/src/CaronaAlvinegra.Application/Dtos/PrevisaoDemandaDtos.cs`.
4. Criar `backend/src/CaronaAlvinegra.Application/Services/PrevisaoDemandaService.cs` (construtor, `PreverAsync`, `FormatarTexto`, `MontarMensagem`).
**Validation:**
- [ ] `grep -n "GetAllAsync" backend/src/CaronaAlvinegra.Application/Interfaces/ICheckinEmbarqueRepository.cs backend/src/CaronaAlvinegra.Infrastructure/Repositories/CheckinEmbarqueRepository.cs backend/tests/CaronaAlvinegra.Domain.Tests/TestFakes.cs` encontra as três ocorrências.
- [ ] `grep -n "Previsão de demanda —" backend/src/CaronaAlvinegra.Application/Services/PrevisaoDemandaService.cs` encontra o cabeçalho do texto.
- [ ] `dotnet build backend/CaronaAlvinegra.sln` com 0 erros.
**Status:** [ ] pending

### Task 4: Controller e DI

**Objective:** Publicar `GET /api/jogos/{jogoId}/previsao-demanda` e registrar os serviços.
**Requirements Covered:** FR-004, NFR-004
**Design References:** "Component: `PrevisaoDemandaController` (API)"
**Actions:**
1. Criar `backend/src/CaronaAlvinegra.Api/Controllers/PrevisaoDemandaController.cs` (`[Authorize]`, rota `api/jogos/{jogoId}/previsao-demanda`, `GET` → `200`/`404`).
2. Registrar `PrevisorDemanda` e `PrevisaoDemandaService` como `Scoped` em `Program.cs`.
**Validation:**
- [ ] `grep -n "api/jogos/{jogoId}/previsao-demanda" backend/src/CaronaAlvinegra.Api/Controllers/PrevisaoDemandaController.cs` encontra a rota.
- [ ] `grep -n "AddScoped<PrevisorDemanda>\|AddScoped<PrevisaoDemandaService>" backend/src/CaronaAlvinegra.Api/Program.cs` encontra os dois registros.
- [ ] `dotnet build backend/CaronaAlvinegra.sln` com 0 erros.
**Status:** [ ] pending

### Task 5: Biriba — consulta `previsao_demanda`

**Objective:** Permitir que o Biriba responda à pergunta com o texto determinístico do backend.
**Requirements Covered:** FR-006
**Design References:** "Component: `CopilotoService` — consulta `previsao_demanda`", "Testing Strategy" (fakes e `CenarioIa`)
**Actions:**
1. Em `CopilotoService`: adicionar `PrevisaoDemandaService previsaoDemanda` como último parâmetro do construtor (campo `_previsaoDemanda`); substituir o bloco "Escolha UMA das respostas" do `PromptSistema` pelo do design (previsão vira a opção **3**, ação passa a **4**) e acrescentar a regra `- Para previsão de demanda, responda somente {"consulta":"previsao_demanda"}; nunca calcule nem estime números.`; substituir o bloco `if (temConsulta)` pelo do design, usando o `jogo` já carregado no início de `InterpretarAsync` (**sem** redeclarar `var jogo`).
2. Em `TestFakes.cs` (`CenarioIa`): adicionar `Checkins`, `Previsor` e `Previsao` (construído com `Base.Jogos`, `Checkins`, `Base.Participantes`, `Previsor`) e passá-lo ao `CopilotoService`.
3. Ajustar `CopilotoTests.cs` onde o `CopilotoService` é construído (via `CenarioIa`) e no texto do prompt, se assertado.
**Validation:**
- [ ] `grep -n "previsao_demanda" backend/src/CaronaAlvinegra.Application/Services/CopilotoService.cs` encontra a opção do prompt (linha numerada `3.`) e o ramo de roteamento.
- [ ] `grep -c "var jogo = " backend/src/CaronaAlvinegra.Application/Services/CopilotoService.cs` continua **1** (nenhuma redeclaração de `jogo`).
- [ ] `grep -n "PrevisaoDemandaService" backend/src/CaronaAlvinegra.Application/Services/CopilotoService.cs backend/tests/CaronaAlvinegra.Domain.Tests/TestFakes.cs` encontra a dependência e a construção.
- [ ] `dotnet build backend/CaronaAlvinegra.sln` com 0 erros; `dotnet test backend/tests/CaronaAlvinegra.Domain.Tests` com 0 falhas (testes existentes do copiloto seguem verdes).
**Status:** [ ] pending

### Task 6: Testes de previsão

**Objective:** Cobrir o domínio, o serviço, o texto e o roteamento do copiloto.
**Requirements Covered:** FR-002, FR-003, FR-005, FR-006
**Design References:** "Testing Strategy" (itens 1–14)
**Actions:**
1. Criar `PrevisorDemandaTests.cs` com os testes 1–7 do design.
2. Criar `PrevisaoDemandaServiceTests.cs` com os testes 8–12.
3. Acrescentar em `CopilotoTests.cs` os testes 13 e 14.
**Validation:**
- [ ] `dotnet test backend/tests/CaronaAlvinegra.Domain.Tests` com 0 falhas.
- [ ] `grep -c "\[Fact\]" backend/tests/CaronaAlvinegra.Domain.Tests/PrevisorDemandaTests.cs` ≥ 7 e `grep -c "\[Fact\]" backend/tests/CaronaAlvinegra.Domain.Tests/PrevisaoDemandaServiceTests.cs` ≥ 5.
**Status:** [ ] pending

### Task 7: Verificação final e smoke

**Objective:** Validar o conjunto e provar o endpoint ponta a ponta.
**Requirements Covered:** NFR-001, NFR-002, NFR-003, NFR-004, NFR-005
**Design References:** "Testing Strategy" (itens 15–19), "Migration / Rollback"
**Actions:**
1. Rodar `dotnet build`, `dotnet test`, `npx tsc --noEmit` e `npm run build`.
2. Reconstruir a stack (`docker compose up -d --build`) e chamar `GET /api/jogos/{id}/previsao-demanda` com Bearer (200) e com um jogo inexistente (404).
3. Conferir que `Alocador.cs`/`UnidadeAlocacao.cs` não foram tocados e que nenhum pacote novo entrou.
**Validation:**
- [ ] `dotnet build` 0 erros; `dotnet test` 0 falhas; `npx tsc --noEmit` exit 0; `npm run build` exit 0.
- [ ] `docker compose ps` com `db` healthy e `backend`/`frontend` running.
- [ ] `git status --short backend/src/CaronaAlvinegra.Domain/Services/Alocador.cs backend/src/CaronaAlvinegra.Domain/Services/UnidadeAlocacao.cs` vazio.
- [ ] Resposta `200` contém `metodo` (`regressao`/`media-movel`/`sem-historico`) e `rotas` com `Quitandinha` antes de `Bingen`.
**Status:** [ ] pending
