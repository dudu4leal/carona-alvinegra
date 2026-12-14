<!-- PIPELINE-CONTRACT: Task completion is determined by "**Status:** [x] done" at the end of each "### Task N" section.
     Checkboxes "- [ ]" under "**Validation:**" are human verification guides — the pipeline ignores them completely.
     To mark a task as done, add "**Status:** [x] done". To mark it as pending, use "**Status:** [ ] pending". -->
# Spec 180: Copiloto de operação (IA interpreta, Jones confirma) — Implementation Tasks

## Task Order

Tasks MUST be executed sequentially in numerical order. Each task depends on the completion of all preceding tasks.

Ordem justificada: o serviço de interpretação e a validação determinística vêm primeiro (é o contrato); depois o endpoint; depois o frontend com diff/aplicação; por último a verificação final. Depende do Spec 170 (infra de LLM e pseudonimização já implementadas).

## Tasks

### Task 1: `CopilotoService`, DTOs, snapshot, prompt e validação

**Objective:** Implementar a interpretação do comando em proposta validada (sem executar nada), com pseudonimização de pessoas, grupos e comando.
**Requirements Covered:** FR-001, FR-002, FR-003
**Design References:** "Component: DTOs do copiloto", "Component: `CopilotoService`", "Data Structures"
**Actions:**
1. Criar `backend/src/CaronaAlvinegra.Application/Dtos/CopilotoDtos.cs` exatamente como no design.
2. Criar `backend/src/CaronaAlvinegra.Application/Services/CopilotoService.cs` conforme o design: dependências `IJogoRepository`, `AlocacaoService`, `IParticipanteRepository`, `IGrupoRepository`, `IParticipanteJogoRepository`, `ILlmProvider`, `Pseudonimizador`; snapshot com `veiculos` (`v#`/`s#`), `nao_alocados`, `pessoas` (`P#`/`G#`), `grupos`; sem GUIDs no prompt (extras não convocados entram no mapa; ids sem cadastro são omitidos do snapshot); comando pseudonimizado; `PromptSistema` exato; extração de JSON do primeiro `{` ao último `}`; validação estrita com as mensagens exatas; resolução de rótulos para GUIDs e de refs existentes/criadas; restauração do `resumo`; nenhum `SaveChanges`/`AddAsync`/`Update`/`Remove`.
3. Em `TestFakes.cs`: adicionar `Copiloto` ao `CenarioIa` (construtor com `Base.Convocacoes`, `Llm`, `Pseudonimizador`).
4. Criar `backend/tests/CaronaAlvinegra.Domain.Tests/CopilotoTests.cs` com os testes 2–21 do Testing Strategy (itens 20 e 21 cobrem extras e ids sem cadastro).
**Validation:**
- [ ] `grep -n "SaveChanges\|AddAsync\|\.Update(\|\.Remove(" backend/src/CaronaAlvinegra.Application/Services/CopilotoService.cs` não retorna nada.
- [ ] `grep -n "PromptSistema\|Não foi possível interpretar o comando\|Proposta de IA inválida" backend/src/CaronaAlvinegra.Application/Services/CopilotoService.cs` encontra as mensagens.
- [ ] `dotnet test backend/tests/CaronaAlvinegra.Domain.Tests` 0 falhas.
**Status:** [x] done

### Task 2: `CopilotoController` e DI

**Objective:** Expor `POST /api/jogos/{jogoId}/copiloto/interpretar` autenticado e registrar o serviço.
**Requirements Covered:** FR-001
**Design References:** "Component: `CopilotoController`", "Component: Registro de DI"
**Actions:**
1. Criar `backend/src/CaronaAlvinegra.Api/Controllers/CopilotoController.cs` exatamente como no design (`[Authorize]`, `[HttpPost("interpretar")]`, `NotFound()` quando `InterpretarAsync` retorna `null`).
2. Em `Program.cs`: adicionar `builder.Services.AddScoped<CopilotoService>();` após `ExplicacaoAlocacaoService`.
**Validation:**
- [ ] `dotnet build backend/src/CaronaAlvinegra.Api` 0 erros.
- [ ] `grep -n "copiloto" backend/src/CaronaAlvinegra.Api/Controllers/CopilotoController.cs` encontra a rota.
**Status:** [x] done

### Task 3: Frontend — cartão "Copiloto", diff e aplicação com confirmação

**Objective:** Permitir ao Jones escrever o comando, ver a proposta/diff e aplicar (ou descartar) explicitamente.
**Requirements Covered:** FR-004
**Design References:** "Component: Frontend"
**Actions:**
1. `frontend/src/types/index.ts`: adicionar `CopilotoTipoAcao`, `CopilotoAcao` e `CopilotoProposta`.
2. `frontend/src/api/client.ts`: importar `CopilotoProposta` e adicionar `interpretarComando(jogoId, comando)`.
3. `frontend/src/pages/AlocacaoPage.tsx`: reutilizar `jogoAtualRef` (Spec 170); adicionar estados `comando`, `interpretando`, `aplicando`, `proposta`; `useEffect` de limpeza de `comando`/`proposta` ao trocar de jogo; `descricaoDaAcao`; `interpretar()` (captura `alvo` e descarta resposta se `jogoAtualRef.current !== alvo`); `aplicarProposta()` (captura `alvo` e usa `alvo` nos endpoints); cartão `Copiloto` com `<input>`, botão `Interpretar`, lista de ações e botões `Aplicar`/`Descartar`; adicionar `disabled={interpretando || aplicando}` ao `<select>` de Jogo existente.
**Validation:**
- [ ] `grep -n "interpretarComando" frontend/src/api/client.ts frontend/src/pages/AlocacaoPage.tsx` encontra a função e o uso.
- [ ] `grep -n "descricaoDaAcao\|aplicarProposta\|Descartar" frontend/src/pages/AlocacaoPage.tsx` encontra os elementos.
- [ ] `grep -n "jogoAtualRef" frontend/src/pages/AlocacaoPage.tsx` encontra a guarda do jogo atual.
- [ ] `grep -n "disabled={interpretando || aplicando}" frontend/src/pages/AlocacaoPage.tsx` encontra o seletor de jogo desabilitado.
- [ ] `npm run build` em `frontend/` exit 0.
**Status:** [x] done

### Task 4: Verificação final

**Objective:** Validar o conjunto completo (backend + frontend + regressão do Spec 170).
**Requirements Covered:** NFR-001, NFR-002, NFR-003
**Design References:** "Testing Strategy", "Migration / Rollback"
**Actions:**
1. Rodar `dotnet test backend/tests/CaronaAlvinegra.Domain.Tests`.
2. Rodar `dotnet build backend/src/CaronaAlvinegra.Api`.
3. Rodar `npm run build` em `frontend/`.
4. Confirmar ausência de migração nova e de endpoint novo além de `interpretar`.
**Validation:**
- [ ] `dotnet test backend/tests/CaronaAlvinegra.Domain.Tests` 0 falhas (inclui Spec 170 e 180).
- [ ] `dotnet build backend/src/CaronaAlvinegra.Api` 0 erros.
- [ ] `npm run build` em `frontend/` exit 0.
- [ ] `ls backend/src/CaronaAlvinegra.Infrastructure/Migrations/` sem arquivo novo.
**Status:** [x] done
