<!-- PIPELINE-CONTRACT: Task completion is determined by "**Status:** [x] done" at the end of each "### Task N" section.
     Checkboxes "- [ ]" under "**Validation:**" are human verification guides — the pipeline ignores them completely.
     To mark a task as done, add "**Status:** [x] done". To mark it as pending, use "**Status:** [ ] pending". -->
# Spec 170: Explicar a alocação em linguagem natural (IA) — Implementation Tasks

## Task Order

Tasks MUST be executed sequentially in numerical order. Each task depends on the completion of all preceding tasks.

Ordem justificada: a infraestrutura de LLM vem primeiro (é compartilhada com o Spec 180); depois a pseudonimização (base do prompt e do contrato); depois o serviço e o endpoint; depois o frontend; por último a configuração de deploy.

## Tasks

### Task 1: Infraestrutura de LLM (`LlmOptions`, `ILlmProvider`, adapter e DI)

**Objective:** Criar a abstração de LLM, as opções e o adapter OpenAI-compatible via `HttpClient`, com testes determinísticos do adapter.
**Requirements Covered:** FR-001
**Design References:** "Component: `LlmOptions`", "Component: `ILlmProvider`", "Component: `OpenAiCompativelLlmProvider`", "Component: Registro de DI"
**Actions:**
1. Criar `backend/src/CaronaAlvinegra.Application/Options/LlmOptions.cs` exatamente como no design.
2. Criar `backend/src/CaronaAlvinegra.Application/Interfaces/ILlmProvider.cs` exatamente como no design.
3. Criar `backend/src/CaronaAlvinegra.Infrastructure/Services/OpenAiCompativelLlmProvider.cs` implementando `ILlmProvider` com: checagem de configuração (`DomainException("Serviço de IA não configurado.")`), `POST {BaseUrl.TrimEnd('/')}/chat/completions` com `Authorization: Bearer`, corpo `{ model, messages, temperature: 0.2, max_tokens }`, parsing de `choices[0].message.content`, e mapeamento de falhas para `DomainException("Não foi possível obter resposta da IA. Tente novamente.")`.
4. Em `Program.cs`: `using CaronaAlvinegra.Application.Options;` + `builder.Services.Configure<LlmOptions>(builder.Configuration.GetSection("Llm"));` + `builder.Services.AddHttpClient<ILlmProvider, OpenAiCompativelLlmProvider>();`.
5. Em `TestFakes.cs`: adicionar `StubHttpMessageHandler` (captura `UltimaRequisicao`/`UltimoCorpo`, responde via `Responder`).
6. Criar `backend/tests/CaronaAlvinegra.Domain.Tests/LlmProviderTests.cs` com os 6 testes do Testing Strategy (itens 2–7), usando `Options.Create(new LlmOptions { ... })`.
**Validation:**
- [ ] `grep -n "ILlmProvider" backend/src/CaronaAlvinegra.Application/Interfaces/ILlmProvider.cs` encontra a interface.
- [ ] `dotnet test backend/tests/CaronaAlvinegra.Domain.Tests` 0 falhas.
- [ ] Nenhum `PackageReference` novo em `backend/src/**/*.csproj`.
**Status:** [x] done

### Task 2: Pseudonimização (`Pseudonimizador` e `MapaPseudonimos`)

**Objective:** Implementar a rotulação determinística `P#`/`G#`, a restauração no texto e a substituição de nomes reais em comandos.
**Requirements Covered:** FR-002
**Design References:** "Component: `Pseudonimizador` e `MapaPseudonimos`"
**Actions:**
1. Criar `backend/src/CaronaAlvinegra.Application/Services/Pseudonimizador.cs` com `EntidadePseudonimizada`, `Pseudonimizador` e `MapaPseudonimos` conforme o design (ordenação ordinal por nome + id; `RotularPessoa`, `RotularGrupo`, `TentarResolverPessoa`, `Restaurar`, `Pseudonimizar`).
2. Criar `backend/tests/CaronaAlvinegra.Domain.Tests/PseudonimizadorTests.cs` com os testes 8–11 do Testing Strategy.
3. Em `Program.cs`: `builder.Services.AddScoped<Pseudonimizador>();`.
**Validation:**
- [ ] `grep -n "class Pseudonimizador" backend/src/CaronaAlvinegra.Application/Services/Pseudonimizador.cs` encontra a classe.
- [ ] `dotnet test backend/tests/CaronaAlvinegra.Domain.Tests` 0 falhas.
**Status:** [x] done

### Task 3: Serviço de explicação, snapshot e DTOs

**Objective:** Montar o snapshot determinístico a partir dos dados existentes, chamar o `ILlmProvider` e devolver o texto restaurado.
**Requirements Covered:** FR-002, FR-003
**Design References:** "Component: `ExplicacaoAlocacaoService`", "Component: DTOs de explicação", "Data Structures"
**Actions:**
1. Criar `backend/src/CaronaAlvinegra.Application/Dtos/ExplicacaoDtos.cs` com `ExplicarAlocacaoRequest` e `ExplicacaoAlocacaoResponse`.
2. Criar `backend/src/CaronaAlvinegra.Application/Services/ExplicacaoAlocacaoService.cs` conforme o design: dependências `IJogoRepository`, `AlocacaoService`, `IParticipanteRepository`, `IGrupoRepository`, `ILlmProvider`, `Pseudonimizador`; todo id presente na alocação recebe rótulo (participante fora do cadastro usa `(participante removido)`); snapshot em JSON determinístico; `PromptSistema` exato; erros `Nenhuma alocação encontrada para o jogo. Rode a alocação antes de pedir a explicação.` e `Não há alocação para a rota informada.`; nenhum `SaveChanges`, nenhum uso de `Alocador`/`AlocarJogoAsync`.
3. Em `TestFakes.cs`: adicionar `FakeLlmProvider` (captura chamadas, devolve `Resposta`) e `CenarioIa` (constrói `ExplicacaoAlocacaoService` sobre `CenarioAlocacao`).
4. Criar `backend/tests/CaronaAlvinegra.Domain.Tests/ExplicacaoAlocacaoTests.cs` com os testes 12–19 do Testing Strategy (usando `CenarioIa`).
5. Em `Program.cs`: `builder.Services.AddScoped<ExplicacaoAlocacaoService>();`.
**Validation:**
- [ ] `grep -n "Alocador\|AlocarJogoAsync\|SaveChanges" backend/src/CaronaAlvinegra.Application/Services/ExplicacaoAlocacaoService.cs` não retorna nada.
- [ ] `dotnet test backend/tests/CaronaAlvinegra.Domain.Tests` 0 falhas.
**Status:** [x] done

### Task 4: Controller `ExplicacaoAlocacaoController`

**Objective:** Expor o endpoint `POST /api/jogos/{jogoId}/alocacao/explicacao` autenticado.
**Requirements Covered:** FR-004
**Design References:** "Component: `ExplicacaoAlocacaoController`"
**Actions:**
1. Criar `backend/src/CaronaAlvinegra.Api/Controllers/ExplicacaoAlocacaoController.cs` exatamente como no design (`[Authorize]`, `[HttpPost]`, `[FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] ExplicarAlocacaoRequest? request`, `NotFound()` quando `ExplicarAsync` retorna `null`).
2. Verificar que `DomainExceptionMiddleware` já cobre os 400 e que `app.MapControllers().RequireAuthorization()` já protege a rota.
**Validation:**
- [ ] `dotnet build backend/src/CaronaAlvinegra.Api` 0 erros.
- [ ] `grep -n "api/jogos/{jogoId}/alocacao/explicacao" backend/src/CaronaAlvinegra.Api/Controllers/ExplicacaoAlocacaoController.cs` encontra a rota.
**Status:** [x] done

### Task 5: Frontend — botão "Explicar alocação" e exibição

**Objective:** Permitir ao Jones pedir a explicação e ver o texto na tela de alocação.
**Requirements Covered:** FR-005
**Design References:** "Component: Frontend"
**Actions:**
1. `frontend/src/types/index.ts`: adicionar `ExplicacaoAlocacao { texto: string }`.
2. `frontend/src/api/client.ts`: importar `ExplicacaoAlocacao` e `Rota`; adicionar `explicarAlocacao(jogoId, rota?)`.
3. `frontend/src/pages/AlocacaoPage.tsx`: adicionar estados `explicacao` e `gerandoExplicacao`, `jogoAtualRef` (`useRef`) atualizado no `useEffect` de `jogoId` junto com `setExplicacao('')`, função `explicar()` (limpa a explicação ao iniciar e descarta resposta de jogo anterior quando `jogoAtualRef.current !== alvo`), botão `Explicar alocação`/`Gerando explicação…` no primeiro formulário e o cartão `Explicação` com `<pre className="lista">` logo após o segundo `div className="formulario"` e antes do bloco `{carregando ? ...}`.
**Validation:**
- [ ] `grep -n "explicarAlocacao" frontend/src/api/client.ts frontend/src/pages/AlocacaoPage.tsx` encontra a função e o uso.
- [ ] `grep -n "Explicar alocação" frontend/src/pages/AlocacaoPage.tsx` encontra o botão.
- [ ] `grep -n "jogoAtualRef" frontend/src/pages/AlocacaoPage.tsx` encontra a guarda do jogo atual.
- [ ] `npm run build` em `frontend/` exit 0.
**Status:** [x] done

### Task 6: Deploy, documentação e verificação final

**Objective:** Configurar as variáveis opcionais de LLM no deploy e validar o conjunto.
**Requirements Covered:** FR-006, NFR-001, NFR-002, NFR-003
**Design References:** "Component: Configuração de deploy e documentação"
**Actions:**
1. `docker-compose.yml`: adicionar `Llm__ApiKey: ${LLM_API_KEY:-}`, `Llm__BaseUrl: ${LLM_BASE_URL:-}` e `Llm__Model: ${LLM_MODEL:-}` ao `environment` do `backend`.
2. `.env.example`: adicionar o bloco `# --- IA (opcional; Specs 170/180) ---` com `LLM_API_KEY=`, `LLM_BASE_URL` e `LLM_MODEL` de exemplo.
3. `deploy.md`: adicionar a seção `## IA (opcional)` com a tabela das três variáveis e o comportamento sem elas.
4. Rodar as verificações finais.
**Validation:**
- [ ] `grep -n "Llm__ApiKey" docker-compose.yml` encontra a variável.
- [ ] `grep -n "LLM_BASE_URL" .env.example` encontra a variável.
- [ ] `grep -n "## IA (opcional)" deploy.md` encontra a seção.
- [ ] `dotnet test backend/tests/CaronaAlvinegra.Domain.Tests` 0 falhas.
- [ ] `dotnet build backend/src/CaronaAlvinegra.Api` 0 erros.
- [ ] `npm run build` em `frontend/` exit 0.
- [ ] Nenhuma migração nova em `backend/src/CaronaAlvinegra.Infrastructure/Migrations/`.
**Status:** [x] done
