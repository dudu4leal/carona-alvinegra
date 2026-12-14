<!-- PIPELINE-CONTRACT: Task completion is determined by "**Status:** [x] done" at the end of each "### Task N" section.
     Checkboxes "- [ ]" under "**Validation:**" are human verification guides — the pipeline ignores them completely.
     To mark a task as done, add "**Status:** [x] done". To mark it as pending, use "**Status:** [ ] pending". -->
# Spec 220: Adversários e competições — catálogo próprio — Implementation Tasks

## Task Order

Tasks MUST be executed sequentially in numerical order. Each task depends on the completion of all preceding tasks.

## Tasks

### Task 1: Domain `Adversario` e `Competicao` + configurações EF + interfaces

**Objective:** Criar as duas entidades, o mapeamento EF (com índices únicos) e as interfaces de repositório.
**Requirements Covered:** FR-001, FR-002
**Design References:** "Component: `Adversario` (Domain)", "Component: `Competicao` (Domain)", "Component: Configurações EF", "Component: Repositórios" (interfaces)
**Actions:**
1. Criar `backend/src/CaronaAlvinegra.Domain/Entities/Adversario.cs` e `backend/src/CaronaAlvinegra.Domain/Entities/Competicao.cs` com o código do design.
2. Criar `backend/src/CaronaAlvinegra.Infrastructure/Data/Configurations/AdversarioConfiguration.cs` e `CompeticaoConfiguration.cs` (tabelas `Adversarios`/`Competicoes`, `HasMaxLength(100)`/`(20)`, índices únicos).
3. Adicionar `DbSet<Adversario> Adversarios` e `DbSet<Competicao> Competicoes` em `ApplicationDbContext`.
4. Criar `backend/src/CaronaAlvinegra.Application/Interfaces/IAdversarioRepository.cs` e `ICompeticaoRepository.cs` com as assinaturas do design.
**Validation:**
- [ ] `ls backend/src/CaronaAlvinegra.Domain/Entities/ | grep -E "Adversario.cs|Competicao.cs"` encontra os dois arquivos.
- [ ] `grep -n "IX_\|HasIndex" backend/src/CaronaAlvinegra.Infrastructure/Data/Configurations/AdversarioConfiguration.cs backend/src/CaronaAlvinegra.Infrastructure/Data/Configurations/CompeticaoConfiguration.cs` encontra os três `HasIndex(...).IsUnique()`.
- [ ] `dotnet build backend/CaronaAlvinegra.sln` com 0 erros.
**Status:** [ ] pending

### Task 2: `Jogo` com FKs e navegações + propagação + solução compilando

**Objective:** Trocar as strings de `Jogo` por `CompeticaoId`/`AdversarioId` com navegações e manter backend e testes compilando.
**Requirements Covered:** FR-003, FR-007, FR-008
**Design References:** "Component: `Jogo` (Domain) — alteração", "Component: Configurações EF" (`JogoConfiguration`), "Component: Repositórios" (`JogoRepository`, `IJogoRepository`), "Component: DTOs" (`JogoDtos`), "Component: `JogoService`", "Component: Leitores das navegações"
**Actions:**
1. Substituir `backend/src/CaronaAlvinegra.Domain/Entities/Jogo.cs` pelo código do design (ids + navegações + `private Jogo() { }`).
2. Substituir `JogoConfiguration.cs` (FKs `Restrict`) e `JogoDtos.cs` (ids + nomes).
3. Alterar `IJogoRepository` (acrescentar `ExistsByAdversarioAsync`/`ExistsByCompeticaoAsync`) e `JogoRepository` (`Include` das navegações + as duas implementações).
4. Substituir `JogoService.cs` pelo código do design (construtor com `ICompeticaoRepository`/`IAdversarioRepository`, validação de existência, `ParaResponse` com nomes).
5. Ajustar os leitores: `ListaOficialService.MontarCabecalho` (`jogo.Competicao.Codigo`, `jogo.Adversario.Nome`), `ExplicacaoAlocacaoService` e `CopilotoService` (`competicao = jogo.Competicao.Codigo`, `adversario = jogo.Adversario.Nome`).
6. Manter a solução (backend + testes) compilando: (a) `TestFakes.cs` — `FakeJogoRepository` ganha `ExistsByAdversarioAsync`/`ExistsByCompeticaoAsync`, criar `FakeAdversarioRepository`/`FakeCompeticaoRepository` e `CenarioAlocacao.Competicao`/`CenarioAlocacao.Adversario` fixos usados por `CriarJogo()`; (b) `JogoServiceTests.cs` — o `FakeJogoRepository` privado do arquivo ganha os dois `Exists*`, `CriarRequest()` passa a usar os ids de instâncias fixas registradas nos fakes e as construções viram `new JogoService(repo, competicoes, adversarios)`; (c) `ConvocacaoServiceTests.cs`, `PagamentoServiceTests.cs`, `ListaOficialServiceTests.cs` — `new Jogo(competicao, adversario, …)`; (d) `GrupoTests.cs` — **remover** o teste `Jogo_RejeitaAdversarioVazio` (substituído pelo teste 4 de `AdversarioCompeticaoTests`, criado na Task 5).
**Validation:**
- [ ] `grep -rn "CompeticaoCodigo\|\.Adversario\b" backend/src/CaronaAlvinegra.Domain/Entities/Jogo.cs` não retorna nada.
- [ ] `grep -n "Include(j => j.Competicao)" backend/src/CaronaAlvinegra.Infrastructure/Repositories/JogoRepository.cs` encontra o include.
- [ ] `grep -rn "Jogo_RejeitaAdversarioVazio" backend/tests` não retorna nada (teste removido).
- [ ] `grep -rn "ExistsByAdversarioAsync" backend/tests/CaronaAlvinegra.Domain.Tests` encontra as duas implementações de `FakeJogoRepository` (a de `TestFakes.cs` e a de `JogoServiceTests.cs`).
- [ ] `dotnet build backend/CaronaAlvinegra.sln` com 0 erros.
- [ ] `dotnet test backend/tests/CaronaAlvinegra.Domain.Tests` com 0 falhas (os testes existentes de lista oficial continuam com `BR-26` e `Botafogo x Vasco`).
**Status:** [ ] pending

### Task 3: Repositórios, DTOs, serviços, controllers e DI de adversários/competições

**Objective:** Expor o CRUD completo das duas entidades.
**Requirements Covered:** FR-005, FR-006
**Design References:** "Component: Repositórios", "Component: DTOs", "Component: `AdversarioService`", "Component: `CompeticaoService`", "Component: Controllers"
**Actions:**
1. Criar `AdversarioRepository.cs` e `CompeticaoRepository.cs`.
2. Criar `AdversarioDtos.cs` e `CompeticaoDtos.cs`.
3. Criar `AdversarioService.cs` e `CompeticaoService.cs` (unicidade case-insensitive, `ExclusaoResult` com conflito via `IJogoRepository`).
4. Criar `AdversariosController.cs` e `CompeticoesController.cs` (`[Authorize]`, `CreatedAtAction`, `204/404/409`).
5. Registrar repositórios e serviços em `Program.cs`.
**Validation:**
- [ ] `grep -n "api/adversarios" backend/src/CaronaAlvinegra.Api/Controllers/AdversariosController.cs` e `grep -n "api/competicoes" backend/src/CaronaAlvinegra.Api/Controllers/CompeticoesController.cs` encontram as rotas.
- [ ] `grep -n "AdversarioService\|CompeticaoService" backend/src/CaronaAlvinegra.Api/Program.cs` encontra os dois registros de DI.
- [ ] `dotnet build backend/CaronaAlvinegra.sln` com 0 erros.
**Status:** [ ] pending

### Task 4: Migração `AddAdversariosECompeticoes`

**Objective:** Criar as tabelas e converter `Jogos` para FKs com backfill dos jogos existentes.
**Requirements Covered:** FR-004
**Design References:** "Component: Migração `AddAdversariosECompeticoes`"
**Actions:**
1. Gerar a migração com o comando do design (workaround do L1) e substituir os corpos de `Up` e `Down` pelo código do design.
2. Conferir que o `ApplicationDbContextModelSnapshot.cs` foi atualizado (sem `CompeticaoCodigo`/`Adversario` em `Jogo`).
**Validation:**
- [ ] `ls backend/src/CaronaAlvinegra.Infrastructure/Migrations/ | grep AddAdversariosECompeticoes` encontra os dois arquivos.
- [ ] `grep -n "gen_random_uuid" backend/src/CaronaAlvinegra.Infrastructure/Migrations/*AddAdversariosECompeticoes.cs` encontra o backfill.
- [ ] `grep -n "DropColumn" backend/src/CaronaAlvinegra.Infrastructure/Migrations/*AddAdversariosECompeticoes.cs` encontra as duas colunas antigas.
- [ ] `dotnet build backend/CaronaAlvinegra.sln` com 0 erros.
**Status:** [ ] pending

### Task 5: Testes de adversário e competição

**Objective:** Cobrir domínio, serviços e o novo contrato de `JogoService`.
**Requirements Covered:** FR-001, FR-002, FR-005, FR-006, FR-007
**Design References:** "Testing Strategy" (itens 1–16)
**Actions:**
1. Criar `AdversarioCompeticaoTests.cs` com os testes 1–4 do design.
2. Criar `AdversarioServiceTests.cs` com os testes 5–9.
3. Criar `CompeticaoServiceTests.cs` com os testes 10–12.
4. Acrescentar em `JogoServiceTests.cs` os testes 13–16 (competição/adversário inexistente, `CriarAsync` com nomes, `AtualizarAsync` com nomes).
**Validation:**
- [ ] `dotnet test backend/tests/CaronaAlvinegra.Domain.Tests` com 0 falhas.
- [ ] `grep -c "\[Fact\]" backend/tests/CaronaAlvinegra.Domain.Tests/AdversarioServiceTests.cs` ≥ 5 e `grep -c "\[Fact\]" backend/tests/CaronaAlvinegra.Domain.Tests/CompeticaoServiceTests.cs` ≥ 4.
**Status:** [ ] pending

### Task 6: Frontend — tipos e tela Cadastros

**Objective:** Criar a tela de CRUD de adversários e competições com rotas, menu e ícone.
**Requirements Covered:** FR-009
**Design References:** "Frontend" (`types/index.ts`, `CadastrosPage.tsx`, `AdversarioFormPage.tsx`, `CompeticaoFormPage.tsx`, "Rotas, menu e ícone")
**Actions:**
1. Atualizar `frontend/src/types/index.ts` (novos tipos e `Jogo`/`JogoRequest`).
2. Criar `frontend/src/pages/CadastrosPage.tsx`, `AdversarioFormPage.tsx` e `CompeticaoFormPage.tsx` conforme o design.
3. Registrar as três rotas em `App.tsx`; adicionar `{ para: '/cadastros', label: 'Cadastros', icone: 'cadastros' }` em `Layout.tsx`; adicionar o ícone `cadastros` em `Icone.tsx`.
**Validation:**
- [ ] `ls frontend/src/pages/ | grep -E "CadastrosPage|AdversarioFormPage|CompeticaoFormPage"` encontra os três arquivos.
- [ ] `grep -n "cadastros" frontend/src/App.tsx frontend/src/components/Layout.tsx frontend/src/components/Icone.tsx` encontra rota, menu e ícone.
- [ ] `npx tsc --noEmit` em `frontend/` exit 0.
**Status:** [ ] pending

### Task 7: Frontend — formulários de jogo e rótulos

**Objective:** Trocar os inputs por selects nos formulários de jogo e propagar `adversarioNome` para os rótulos.
**Requirements Covered:** FR-010
**Design References:** "Frontend" (`JogosPage.tsx`, `JogoFormPage.tsx`, "Rótulos de jogo nas outras telas")
**Actions:**
1. Alterar `JogosPage.tsx`: carregar competições/adversários em paralelo, dois `<select>` obrigatórios com `Selecione…`, `JogoRequest` com ids, tabela com `jogo.adversarioNome` e confirm com `{competicaoCodigo} — {adversarioNome}`.
2. Alterar `JogoFormPage.tsx`: dois `<select>` alimentados por `GET /api/competicoes` e `GET /api/adversarios`, valores iniciais `competicaoId`/`adversarioId`, `PUT` com ids.
3. Trocar `— {jogo.adversario}` / `— {jogo?.adversario}` por `— {jogo.adversarioNome}` / `— {jogo?.adversarioNome}` em `AlocacaoPage.tsx`, `ListaPage.tsx`, `PagamentosPage.tsx`, `JogoParticipantesPage.tsx` e `JogoVansPage.tsx`.
**Validation:**
- [ ] `grep -rn "adversario\b" frontend/src/pages | grep -v "adversarioId\|adversarioNome\|adversarios\|Adversario"` não retorna nada (campo antigo eliminado).
- [ ] `grep -n "Selecione…" frontend/src/pages/JogosPage.tsx frontend/src/pages/JogoFormPage.tsx` encontra os selects.
- [ ] `npx tsc --noEmit` em `frontend/` exit 0; `npm run build` em `frontend/` exit 0.
**Status:** [ ] pending

### Task 8: Verificação final, migração aplicada e smoke

**Objective:** Validar o conjunto e subir a stack com a migração aplicada.
**Requirements Covered:** NFR-001, NFR-002, NFR-003, NFR-004, NFR-005
**Design References:** "Testing Strategy" (itens 19–25), "Migration / Rollback"
**Actions:**
1. Rodar `dotnet build`, `dotnet test`, `npx tsc --noEmit` e `npm run build`.
2. Reconstruir a stack (`docker compose up -d --build`) e conferir `docker compose ps` + `docker compose logs backend` (migração aplicada).
3. Smoke com `curl`: criar adversário (`201`), criar competição (`201`), criar jogo com os ids (`201`), excluir adversário com jogo (`409`), `GET /api/jogos` com nomes preenchidos.
**Validation:**
- [ ] `dotnet build` 0 erros; `dotnet test` 0 falhas; `npx tsc --noEmit` exit 0; `npm run build` exit 0.
- [ ] `docker compose ps` com `db` healthy e `backend`/`frontend` running.
- [ ] `curl -fsS http://127.0.0.1/api/jogos -H "Authorization: Bearer <token>"` devolve `competicaoCodigo`, `competicaoNome` e `adversarioNome` preenchidos.
- [ ] `grep -n "vite-plugin-pwa\|new PackageReference" frontend/package.json backend/src/*/*.csproj` não introduz dependência nova (NFR-002).
**Status:** [ ] pending
