<!-- PIPELINE-CONTRACT: Task completion is determined by "**Status:** [x] done" at the end of each "### Task N" section.
     Checkboxes "- [ ]" under "**Validation:**" are human verification guides — the pipeline ignores them completely.
     To mark a task as done, add "**Status:** [x] done". To mark it as pending, use "**Status:** [ ] pending". -->
# Spec 230: Previsão de demanda — passageiros e vans por rota (Python + C#) — Implementation Tasks

## Task Order

Tasks MUST be executed sequentially in numerical order. Each task depends on the completion of all preceding tasks.

## Tasks

### Task 1: Confirmar as specs 211 e 220 implementadas

**Objective:** Garantir que `CheckinEmbarque` (rótulo) e `Jogo.Competicao`/`Jogo.Adversario` (features e texto) existem antes de começar.
**Requirements Covered:** FR-001, FR-006
**Design References:** "Design Approach", "Migration / Rollback" (dependências)
**Actions:**
1. Conferir `management/roadmap.md`: `| 211 | checkin-embarque |` e `| 220 | adversarios-competicoes |` devem estar em `audited`. Se não estiverem, executar `/spec-implement` e `/spec-audit` de cada uma antes de seguir.
2. Conferir os arquivos: `backend/src/CaronaAlvinegra.Domain/Entities/CheckinEmbarque.cs`, `backend/src/CaronaAlvinegra.Application/Interfaces/ICheckinEmbarqueRepository.cs`, `backend/src/CaronaAlvinegra.Domain/Entities/Jogo.cs` (com `Competicao`/`Adversario`).
**Validation:**
- [ ] `grep -n "^| 211 | checkin-embarque | audited |" management/roadmap.md` e `grep -n "^| 220 | adversarios-competicoes | audited |" management/roadmap.md` encontram as linhas.
- [ ] `grep -n "public Competicao Competicao" backend/src/CaronaAlvinegra.Domain/Entities/Jogo.cs` encontra a navegação.
- [ ] `dotnet build backend/CaronaAlvinegra.sln` com 0 erros.
**Status:** [x] done

### Task 2: Serviço Python `predictor/` e testes (pytest)

**Objective:** Criar o sidecar Python (FastAPI + scikit-learn) com o modelo determinístico e os testes do modelo/API.
**Requirements Covered:** FR-002
**Design References:** "Component: serviço Python `predictor/`" (requirements, Dockerfile, `modelo.py`, `main.py`, testes)
**Actions:**
1. Criar `predictor/requirements.txt` (versões do design), `predictor/pytest.ini` (`pythonpath = .`, `testpaths = tests`) e `predictor/Dockerfile` (build context = raiz, copiando `app/`, `tests/` e `pytest.ini`).
2. Criar `predictor/app/__init__.py` (vazio), `predictor/app/modelo.py` e `predictor/app/main.py` exatamente como no design.
3. Criar `predictor/tests/test_modelo.py` (P1–P8) e `predictor/tests/test_api.py` (P9–P10).
4. Construir a imagem (`docker compose build predictor` — o serviço entra no Compose na Task 6; se ainda não existir, `docker build -f predictor/Dockerfile -t predictor-tmp .`) e rodar `docker run --rm predictor-tmp pytest -q`.
**Validation:**
- [ ] `ls predictor/pytest.ini predictor/app/modelo.py predictor/app/main.py predictor/tests/test_modelo.py predictor/tests/test_api.py` encontra os cinco arquivos.
- [ ] `grep -n "pythonpath = \\." predictor/pytest.ini` encontra a configuração; `grep -n "COPY predictor/tests\\|COPY predictor/pytest.ini" predictor/Dockerfile` encontra as duas cópias.
- [ ] `grep -n "MINIMO_OBSERVACOES = 20\\|JANELA_MEDIA_MOVEL = 4\\|SUAVIZACAO = 5.0" predictor/app/modelo.py` encontra as três constantes.
- [ ] `grep -n "@app.post(\\"/prever\\"" predictor/app/main.py` encontra o endpoint.
- [ ] `docker run --rm predictor-tmp pytest -q` (ou `docker compose run --rm --no-deps predictor pytest -q` após a Task 6) com 0 falhas.
**Status:** [x] done

### Task 3: Backend C# — tipos de domínio, `SugestorVeiculos`, contrato e options

**Objective:** Criar os records do domínio, a regra de veículos, o port `IPrevisorDemanda`, os DTOs, a options e `GetAllAsync` no repositório de check-in.
**Requirements Covered:** FR-001, FR-003, FR-004
**Design References:** "Backend C# — Domain", "Backend C# — Application" (interface, options, DTOs), "Component: `ICheckinEmbarqueRepository.GetAllAsync`"
**Actions:**
1. Criar `Domain/Services/PrevisaoDemanda.cs` (records `ObservacaoDemanda`, `DadosJogoAlvo`, `ResultadoPrevisaoRota`, `ResultadoPrevisao`).
2. Criar `Domain/Services/SugestorVeiculos.cs` (`SugestaoVeiculos`, `Calcular`, `OcupacaoMinimaVan = 12`).
3. Acrescentar `GetAllAsync` em `ICheckinEmbarqueRepository` e em `CheckinEmbarqueRepository`; acrescentar `GetAllAsync` em `FakeCheckinEmbarqueRepository` (`TestFakes.cs`).
4. Criar `Application/Interfaces/IPrevisorDemanda.cs`, `Application/Options/PrevisaoOptions.cs` e `Application/Dtos/PrevisaoDemandaDtos.cs`.
**Validation:**
- [ ] `grep -n "OcupacaoMinimaVan = 12" backend/src/CaronaAlvinegra.Domain/Services/SugestorVeiculos.cs` encontra a constante.
- [ ] `grep -n "GetAllAsync" backend/src/CaronaAlvinegra.Application/Interfaces/ICheckinEmbarqueRepository.cs backend/src/CaronaAlvinegra.Infrastructure/Repositories/CheckinEmbarqueRepository.cs backend/tests/CaronaAlvinegra.Domain.Tests/TestFakes.cs` encontra as três ocorrências.
- [ ] `dotnet build backend/CaronaAlvinegra.sln` com 0 erros e 0 avisos.
**Status:** [x] done

### Task 4: Backend C# — cliente HTTP, `PrevisaoDemandaService`, controller e DI

**Objective:** Implementar o adapter do predictor, o serviço de aplicação (dataset + texto) e o endpoint.
**Requirements Covered:** FR-001, FR-004, FR-005, NFR-004
**Design References:** "Backend C# — Infrastructure", "Backend C# — API e DI", "Component: `PrevisaoDemandaService`"
**Actions:**
1. Criar `Infrastructure/Services/PrevisorDemandaPythonClient.cs` (mensagens `Serviço de previsão não configurado.` / `Não foi possível obter a previsão de demanda. Tente novamente.`, contrato camelCase, validações de método/rotas).
2. Criar `Application/Services/PrevisaoDemandaService.cs` (`PreverAsync` com dataset/ordenação/`SugestorVeiculos`/`MontarMensagem`, `FormatarTexto`).
3. Criar `Api/Controllers/PrevisaoDemandaController.cs` (`[Authorize]`, `api/jogos/{jogoId}/previsao-demanda`).
4. Em `Program.cs`: `Configure<PrevisaoOptions>`, `AddHttpClient<IPrevisorDemanda, PrevisorDemandaPythonClient>()` e `AddScoped<PrevisaoDemandaService>()`.
**Validation:**
- [ ] `grep -n "Serviço de previsão não configurado.\\|Não foi possível obter a previsão de demanda" backend/src/CaronaAlvinegra.Infrastructure/Services/PrevisorDemandaPythonClient.cs` encontra as duas mensagens.
- [ ] `grep -n "Previsão de demanda —" backend/src/CaronaAlvinegra.Application/Services/PrevisaoDemandaService.cs` encontra o cabeçalho do texto.
- [ ] `grep -n "AddHttpClient<IPrevisorDemanda, PrevisorDemandaPythonClient>\\|AddScoped<PrevisaoDemandaService>" backend/src/CaronaAlvinegra.Api/Program.cs` encontra os dois registros.
- [ ] `dotnet build backend/CaronaAlvinegra.sln` com 0 erros e 0 avisos.
**Status:** [x] done

### Task 5: Biriba — consulta `previsao_demanda`

**Objective:** Permitir que o Biriba responda à pergunta com o texto determinístico do backend.
**Requirements Covered:** FR-006
**Design References:** "Component: `CopilotoService` — consulta `previsao_demanda`", "Testing Strategy" (fakes e `CenarioIa`)
**Actions:**
1. Em `CopilotoService`: adicionar `PrevisaoDemandaService previsaoDemanda` como último parâmetro do construtor (campo `_previsaoDemanda`); substituir o bloco "Escolha UMA das respostas" do `PromptSistema` pelo do design (previsão vira a opção **3**, ação passa a **4**) e acrescentar a regra `- Para previsão de demanda, responda somente {"consulta":"previsao_demanda"}; nunca calcule nem estime números.`; substituir o bloco `if (temConsulta)` pelo do design, usando o `jogo` já carregado no início de `InterpretarAsync` (**sem** redeclarar `var jogo`).
2. Em `TestFakes.cs`: criar `FakePrevisorDemanda : IPrevisorDemanda`; em `CenarioAlocacao` acrescentar `Checkins`; em `CenarioIa` acrescentar `Previsor` e `Previsao` (construído com `Base.Jogos`, `Base.Checkins`, `Base.Participantes`, `Previsor`) e passá-lo ao `CopilotoService`.
3. Ajustar `CopilotoTests.cs` onde o `CopilotoService` é construído e no texto do prompt, se assertado.
**Validation:**
- [ ] `grep -n "previsao_demanda" backend/src/CaronaAlvinegra.Application/Services/CopilotoService.cs` encontra a opção do prompt (linha numerada `3.`) e o ramo de roteamento.
- [ ] `grep -c "var jogo = " backend/src/CaronaAlvinegra.Application/Services/CopilotoService.cs` continua **1** (nenhuma redeclaração de `jogo`).
- [ ] `grep -n "PrevisaoDemandaService" backend/src/CaronaAlvinegra.Application/Services/CopilotoService.cs backend/tests/CaronaAlvinegra.Domain.Tests/TestFakes.cs` encontra a dependência e a construção.
- [ ] `dotnet build backend/CaronaAlvinegra.sln` com 0 erros; `dotnet test backend/tests/CaronaAlvinegra.Domain.Tests` com 0 falhas (testes existentes do copiloto seguem verdes).
**Status:** [x] done

### Task 6: Compose e `deploy.md`

**Objective:** Subir o `predictor` na stack e documentar o serviço.
**Requirements Covered:** FR-007, NFR-001, NFR-004
**Design References:** "Component: Docker Compose (`docker-compose.yml`)", "Migration / Rollback"
**Actions:**
1. `docker-compose.yml`: adicionar o serviço `predictor` (build `predictor/Dockerfile`, `restart`, `healthcheck` do design, sem `ports`); em `backend` acrescentar `Previsao__BaseUrl: http://predictor:8000` e `depends_on: predictor: condition: service_healthy`.
2. `deploy.md`: acrescentar, ao final (depois de `## IA (opcional)`), exatamente a seção do design ("## Previsão de demanda (Spec 230)").
3. `management/arch.md`: acrescentar a linha `- **Serviço auxiliar:** ...` do design na seção `## 1. Technical Architecture`.
**Validation:**
- [ ] `grep -n "predictor" docker-compose.yml` encontra o serviço, o `Previsao__BaseUrl` e o `depends_on`.
- [ ] `grep -n "Spec 230" deploy.md` encontra a seção, e `grep -n "Serviço auxiliar" management/arch.md` encontra a linha.
- [ ] `docker compose config` exit 0.
**Status:** [x] done

### Task 7: Testes C# (sugestor, serviço, cliente HTTP, texto e copiloto)

**Objective:** Cobrir os itens C1–C16 do design sem depender de Python.
**Requirements Covered:** FR-003, FR-004, FR-005, FR-006
**Design References:** "Testing Strategy" (C1–C16)
**Actions:**
1. Criar `SugestorVeiculosTests.cs` (C1).
2. Criar `PrevisaoDemandaServiceTests.cs` (C2–C11) usando `FakePrevisorDemanda`.
3. Criar `PrevisorDemandaPythonClientTests.cs` (C12–C14) usando `StubHttpMessageHandler`.
4. Acrescentar em `CopilotoTests.cs` os testes C15 e C16.
**Validation:**
- [ ] `dotnet test backend/tests/CaronaAlvinegra.Domain.Tests` com 0 falhas.
- [ ] `grep -c "\[Fact\]" backend/tests/CaronaAlvinegra.Domain.Tests/PrevisaoDemandaServiceTests.cs` ≥ 10, `grep -c "\[Fact\]" backend/tests/CaronaAlvinegra.Domain.Tests/PrevisorDemandaPythonClientTests.cs` ≥ 3 e `grep -cE "\[(Fact|Theory)\]" backend/tests/CaronaAlvinegra.Domain.Tests/SugestorVeiculosTests.cs` ≥ 1.
- [ ] `grep -n "FakePrevisorDemanda" backend/tests/CaronaAlvinegra.Domain.Tests/TestFakes.cs` encontra o fake.
**Status:** [x] done

### Task 8: Verificação final e smoke

**Objective:** Validar o conjunto (C#, Python, frontend) e provar o endpoint ponta a ponta com o `predictor` na stack.
**Requirements Covered:** NFR-001, NFR-002, NFR-003, NFR-004, NFR-005, FR-008
**Design References:** "Testing Strategy" (V1–V10), "Migration / Rollback"
**Actions:**
1. Rodar `dotnet build`, `dotnet test`, `npx tsc --noEmit` e `npm run build`.
2. Reconstruir a stack (`docker compose up -d --build`) e conferir `docker compose ps` (`predictor` healthy); rodar `docker compose run --rm --no-deps predictor pytest -q`.
3. Smoke: `GET /api/jogos/{id}/previsao-demanda` com Bearer (200, rotas Quitandinha antes de Bingen), jogo inexistente (404), sem token (401); opcionalmente `POST /api/jogos/{id}/copiloto/interpretar` com `previsao_demanda` (com LLM configurado).
4. Conferir que `Alocador.cs`/`UnidadeAlocacao.cs` não foram tocados e que nenhum pacote NuGet/npm novo entrou.
**Validation:**
- [ ] `dotnet build` 0 erros/avisos; `dotnet test` 0 falhas; `npx tsc --noEmit` exit 0; `npm run build` exit 0.
- [ ] `docker compose ps` com `db` healthy, `predictor` healthy e `backend`/`frontend` running; `pytest -q` 0 falhas.
- [ ] `git diff --name-only -- backend/src/CaronaAlvinegra.Domain/Services/Alocador.cs backend/src/CaronaAlvinegra.Domain/Services/UnidadeAlocacao.cs` vazio.
- [ ] Resposta `200` contém `metodo` (`regressao`/`media-movel`/`sem-historico`) e `rotas` com `Quitandinha` antes de `Bingen`; `404`/`401` conforme V8/V9.
**Status:** [x] done
