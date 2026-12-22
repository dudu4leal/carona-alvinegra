<!-- PIPELINE-CONTRACT: Task completion is determined by "**Status:** [x] done" at the end of each "### Task N" section.
     Checkboxes "- [ ]" under "**Validation:**" are human verification guides — the pipeline ignores them completely.
     To mark a task as done, add "**Status:** [x] done". To mark it as pending, use "**Status:** [ ] pending". -->
# Spec 350: Estádio do jogo (cadastro de estádios) — Implementation Tasks

## Task Order

Tasks MUST be executed sequentially in numerical order. Each task depends on the completion of all preceding tasks.

Ordem justificada: o spec/roadmap primeiro (rastreabilidade); depois o backend na ordem que
mantém o build verde (domínio+`Jogo`+migração com os call sites de `new Jogo(` juntos; depois
serviço/controller/DTOs de estádio e `JogoService`; depois saídas — lista oficial, pré-lista, PDF
e painel — com seus testes); no frontend, cadastro de estádios + seleção no jogo (tipos, rotas,
navegação, telas) e depois as exibições nas telas existentes; por fim build, testes, CSS, migração
local e smoke.

## Tasks

### Task 1: SDD — V22, roadmap e docs do spec

**Objective:** Registrar o valor V22 na vision, a entrada do spec 350 (`estadios`) no roadmap com o grafo e os três documentos do spec.
**Requirements Covered:** rastreabilidade de FR-001..FR-009
**Design References:** "Design Approach"
**Actions:**
1. `management/vision.md`: bloco `V22` com `**Delivered by:** Spec 350 (estadios)`.
2. `management/roadmap.md`: linha `| 350 | estadios | verified | V22 |` e entrada no grafo (`350 (estadios) [...]`).
3. Criar `management/specs/350-estadios/{requirements.md,design.md,task.md}`.
**Validation:**
- [ ] `grep -n "V22" management/vision.md` encontra o bloco.
- [ ] `grep -n "^| 350 | estadios |" management/roadmap.md` encontra a linha com `V22`.
- [ ] `grep -n "350 (estadios)" management/roadmap.md` encontra a entrada do grafo.
- [ ] `ls management/specs/350-estadios` lista os três arquivos.
**Status:** [x] done

### Task 2: Backend — domínio `Estadio`, `Jogo` com estádio, persistência, migração e call sites

**Objective:** `Estadio` existe no domínio e no banco; `Jogo` ganha `EstadioId`/`Estadio` nullable e o construtor/`Atualizar` recebem o estádio; a migração aditiva preserva o legado; todos os `new Jogo(` compilam.
**Requirements Covered:** FR-001, FR-002, FR-009 (domínio/call sites)
**Design References:** "`Estadio.cs`", "`Jogo.cs`", "`EstadioConfiguration.cs`", "`JogoConfiguration.cs`", "`<ts>_AddEstadios.cs`"
**Actions:**
1. Criar `backend/src/CaronaAlvinegra.Domain/Entities/Estadio.cs` como no design (validações e `Atualizar` atômico).
2. `Jogo.cs`: `EstadioId`/`Estadio` (`Guid?`/`Estadio?`), construtor e `Atualizar` recebem `Estadio estadio` (depois de `Adversario`) e preenchem `Estadio`/`EstadioId`.
3. `EstadioConfiguration.cs` (nova) e `ApplicationDbContext.Estadios`.
4. `JogoConfiguration.cs`: relacionamento com `EstadioId` (`Restrict`).
5. `JogoRepository.GetByIdAsync/GetAllAsync` com `.Include(j => j.Estadio)`; `IJogoRepository` + `JogoRepository` ganham `ExistsByEstadioAsync(Guid)`.
6. Gerar a migração `AddEstadios` (Lição L1) e conferir `CreateTable Estadios` + índice único `(Nome, Cidade)` + `AddColumn EstadioId` nullable + FK/index; `Down` inverso; sem `Sql(`.
7. `TestFakes.cs`: `EstadioDeTeste.Criar()`/`RemoverDoJogo(Jogo)`; `FakeJogoRepository.ExistsByEstadioAsync`; `CenarioAlocacao.Estadio` e `CriarJogo` usando-o; atualizar os 4 fakes locais de `IJogoRepository` (`AlocacaoResponsavelTests`, `JogoServiceTests`, `ListaOficialServiceTests`, `PagamentoServiceTests`).
8. Atualizar todos os `new Jogo(` de teste passando `EstadioDeTeste.Criar()`.
**Validation:**
- [ ] `grep -n "class Estadio" backend/src/CaronaAlvinegra.Domain/Entities/Estadio.cs` encontra a classe.
- [ ] `grep -n "EstadioId\|Estadio Estadio" backend/src/CaronaAlvinegra.Domain/Entities/Jogo.cs` encontra os campos e o parâmetro.
- [ ] `grep -n "Estadios" backend/src/CaronaAlvinegra.Infrastructure/Migrations/*_AddEstadios.cs` encontra a tabela/coluna.
- [ ] `dotnet build backend/CaronaAlvinegra.sln` (Lição L1) com 0 erros e 0 avisos.
**Status:** [x] done

### Task 3: Backend — `EstadioService`, `EstadiosController`, DTOs de jogo e DI

**Objective:** CRUD de estádios pela API (com 409 em uso) e o jogo passa a exigir/retornar o estádio.
**Requirements Covered:** FR-003, FR-004
**Design References:** "`IEstadioRepository.cs`", "`EstadioRepository.cs`", "`EstadioDtos.cs`", "`EstadioService.cs`", "`EstadiosController.cs`", "`JogoDtos.cs`", "`JogoService.cs`", "`Program.cs`"
**Actions:**
1. Criar `IEstadioRepository` e `EstadioRepository` (ordenação `Nome`/`Cidade`; `ExistsByNomeCidadeAsync` case-insensitive com `ignorarId`).
2. Criar `EstadioDtos` (`EstadioRequest`, `EstadioResponse`) e `EstadioService` (mensagens exatas, `ExclusaoResult`).
3. Criar `EstadiosController` (`api/estadios`, `[Authorize]`, POST/GET/GET id/PUT/DELETE com 201/200/404/409).
4. `Program.cs`: registrar `IEstadioRepository`/`EstadioRepository` e `EstadioService`.
5. `JogoDtos`: requests ganham `Guid EstadioId`; `JogoResponse` ganha `EstadioId?/EstadioNome?/EstadioCidade?`.
6. `JogoService`: injeta `IEstadioRepository`; valida `Estádio não encontrado.` em criar/atualizar; `ParaResponse` inclui os campos do estádio.
**Validation:**
- [ ] `grep -n "class EstadioService" backend/src/CaronaAlvinegra.Application/Services/EstadioService.cs` encontra a classe.
- [ ] `grep -n "api/estadios" backend/src/CaronaAlvinegra.Api/Controllers/EstadiosController.cs` encontra a rota.
- [ ] `grep -n "Estadio" backend/src/CaronaAlvinegra.Application/Services/JogoService.cs` encontra a validação e o mapeamento.
- [ ] `dotnet build backend/CaronaAlvinegra.sln` (Lição L1) com 0 erros e 0 avisos.
**Status:** [x] done

### Task 4: Backend — lista oficial, pré-lista, PDF, painel e testes

**Objective:** O estádio aparece nos textos (lista oficial/pré-lista), no PDF das vans e no painel; os testes cobrem tudo (incluindo legado sem estádio).
**Requirements Covered:** FR-005, FR-006, FR-007 (backend), FR-009
**Design References:** "`ListaOficialService`/`PreListaService`", "`VansPdfDtos`/`VansPdfService`/`QuestPdfVansRenderer`", "`PainelDtos`/`PainelService`", "Testing Strategy"
**Actions:**
1. `ListaOficialService.MontarCabecalho` e `PreListaService.MontarCabecalho`: linha `Estádio: {Nome} ({Cidade})` entre `Embarque:` e `Botafogo x` quando `jogo.Estadio != null`.
2. `VansPdfModelo` ganha `string? Estadio` (entre `Data` e `Rotas`); `VansPdfService` preenche; `QuestPdfVansRenderer` imprime `Estádio: {Estadio}` abaixo da data quando não nulo.
3. `PainelDtos`: `JogoPainelResponse` ganha `EstadioId?/EstadioNome?/EstadioCidade?`; `PainelCadastrosResponse` ganha `Estadios`; `PainelService` injeta `IEstadioRepository`, mapeia o estádio no `ParaJogo` e conta `Estadios`.
4. Criar `EstadioTests.cs` e `EstadioServiceTests.cs` (conforme FR-009).
5. Atualizar `JogoServiceTests` (estádio no cenário, novos casos), `ListaOficialServiceTests`, `PreListaServiceTests` (cabeçalho com estádio + legado sem a linha), `VansPdfServiceTests`, `QuestPdfVansRendererTests`, `PainelServiceTests` (novo repo, `Estadios` no cadastros, `ProximoJogo_TrazEstadio`).
**Validation:**
- [ ] `grep -n "Estádio:" backend/src/CaronaAlvinegra.Application/Services/ListaOficialService.cs backend/src/CaronaAlvinegra.Application/Services/PreListaService.cs backend/src/CaronaAlvinegra.Application/Services/VansPdfService.cs backend/src/CaronaAlvinegra.Infrastructure/Pdf/QuestPdfVansRenderer.cs` encontra as quatro.
- [ ] `grep -n "Estadios" backend/src/CaronaAlvinegra.Application/Dtos/PainelDtos.cs backend/src/CaronaAlvinegra.Application/Services/PainelService.cs` encontra os dois.
- [ ] `dotnet test backend/CaronaAlvinegra.sln` (Lição L1) com 0 falhas.
**Status:** [x] done

### Task 5: Frontend — cadastro de estádios, seleção no jogo e exibições nas telas

**Objective:** Telas `/estadios` e `/estadios/:id`, navegação/ícone, select de estádio em Jogos/JogoForm e o estádio visível em Jogos, Início, Dia do jogo e Vans do jogo.
**Requirements Covered:** FR-007 (frontend), FR-008
**Design References:** "`types/index.ts`", "`navegacao.ts`/`Icone.tsx`", "`EstadiosPage.tsx`", "`EstadioFormPage.tsx`", "`JogosPage.tsx`", "`JogoFormPage.tsx`", "`InicioPage.tsx`", "`DiaDoJogoPage.tsx`", "`JogoVansPage.tsx`"
**Actions:**
1. `types/index.ts`: `Estadio`, `EstadioRequest`; `Jogo`/`JogoRequest`/`JogoPainel` com estádio; `PainelResposta.cadastros.estadios`.
2. `lib/navegacao.ts` (`CADASTROS` + `ORDEM_MAIS`) e `components/Icone.tsx` (`estadios`).
3. `App.tsx`: rotas `/estadios` e `/estadios/:id`.
4. Criar `EstadiosPage.tsx` e `EstadioFormPage.tsx` como no design (sem CSS novo).
5. `JogosPage.tsx`: carregar estádios, select `Estádio` required, `payload.estadioId`, coluna `Estádio`, busca por estádio, `limpar()`.
6. `JogoFormPage.tsx`: select `Estádio` required e `estadioId` no payload.
7. `InicioPage.tsx` (selo do estádio + card Cadastros), `DiaDoJogoPage.tsx` (linha de info) e `JogoVansPage.tsx` (cabeçalho).
**Validation:**
- [ ] `ls frontend/src/pages/EstadiosPage.tsx frontend/src/pages/EstadioFormPage.tsx` encontra os dois.
- [ ] `grep -n "estadios" frontend/src/App.tsx frontend/src/lib/navegacao.ts` encontra rota e navegação.
- [ ] `grep -n "Estádio" frontend/src/pages/JogosPage.tsx frontend/src/pages/JogoFormPage.tsx frontend/src/pages/InicioPage.tsx frontend/src/pages/DiaDoJogoPage.tsx frontend/src/pages/JogoVansPage.tsx` encontra os cinco.
- [ ] `npm run build` em `frontend/` exit 0; `frontend/src/index.css` sem alteração.
**Status:** [x] done

### Task 6: Validação final — build, testes, CSS, migração local e smoke

**Objective:** Fechar os NFRs e provar o cadastro/estádio no Docker local.
**Requirements Covered:** FR-001..FR-009, NFR-001..NFR-004
**Design References:** "Testing Strategy", "Migration / Rollback"
**Actions:**
1. `dotnet build` e `dotnet test` em `backend/CaronaAlvinegra.sln` (Lição L1): 0 erros, 0 avisos, 0 falhas.
2. `npm run build` em `frontend/` e medir o CSS (`wc -c` e `gzip -c … | wc -c`): ≤ 28.672 / ≤ 7.168.
3. **Smoke local:** `docker compose up -d --build backend frontend`; conferir `\d "Estadios"` e `\d "Jogos"` (coluna `EstadioId` NULL nos legados); `POST /api/estadios` → 201; duplicado → 400; `POST /api/jogos` com `estadioId` → 201 com `estadioNome/estadioCidade`; `estadioId` inválido → 400; `DELETE` de estádio em uso → 409; lista oficial, pré-lista e PDF com `Estádio: {Nome} ({Cidade})`; jogo legado sem a linha; `GET /api/painel` com `estadioNome` e `cadastros.estadios`; bundle servido com `Estádios`/`estadioNome`.
4. Conferir que `frontend/src/index.css`, `Alocador`, `AlocacaoService`, `CheckinService`, `PrevisaoDemandaService`, `CopilotoService` e `predictor/**` não mudaram.
5. Registrar o resultado no relatório do spec.
**Validation:**
- [ ] `dotnet build` (Lição L1) 0 erros/0 avisos; `dotnet test` (Lição L1) 0 falhas.
- [ ] `npm run build` exit 0; CSS ≤ 28.672 e ≤ 7.168; `index.css` inalterado.
- [ ] Migração `AddEstadios` aplicada no Postgres local; APIs e textos/PDF conforme o smoke.
- [ ] Bundles servidos contêm o cadastro de estádios.
**Status:** [x] done

## Registro do smoke test (2026-12-22, local)

- `dotnet build backend/CaronaAlvinegra.sln` (Lição L1): **0 erros / 0 avisos**; `dotnet test`: **383 aprovados, 0 falhas** (27 novos: 7 `EstadioTests` + 14 `EstadioServiceTests` + 2 no `JogoServiceTests` + 1 em cada um de lista oficial, pré-lista, PDF e painel).
- `npm run build` em `frontend/`: exit 0; CSS `27.172` bytes / `6.026` gzip (inalterado; `frontend/src/index.css` intocado).
- Migração `20261222025302_AddEstadios` aplicada no Docker local: tabela `Estadios` (`Id`, `Nome`, `Cidade`, `IX_Estadios_Nome_Cidade` UNIQUE) e `Jogos.EstadioId` uuid NULL com `FK_Jogos_Estadios_EstadioId` (RESTRICT) e `IX_Jogos_EstadioId`; os 4 jogos legados seguem com `EstadioId NULL`.
- Smoke da API: `POST /api/estadios` → `201`; duplicado ignorando caixa → `400 "Já existe um estádio com este nome nesta cidade."`; nome vazio → `400 "Nome do estádio é obrigatório."`; `POST /api/jogos` com `estadioId` → `201` com `estadioNome`/`estadioCidade`; `estadioId` inexistente → `400 "Estádio não encontrado."`; `DELETE` de estádio em uso → `409`; `GET /api/painel` com `cadastros.estadios` e `proximoJogo.estadioNome/estadioCidade`.
- Textos e PDF (conferidos via `pdftotext`): lista oficial e pré-lista do jogo com estádio trazem `Estádio: Estádio Smoke (Petrópolis)` entre `Embarque:` e `Botafogo x …`; jogo legado (sem estádio) mantém o formato atual sem a linha; PDF sem vans mostra `Estádio: …` e `Nenhuma van alocada.`; PDF com vans traz a linha do estádio abaixo da data.
- Bundle do frontend servido contém `/api/estadios`, `Estádios` e `estadioNome`.
- Dados de smoke removidos (jogo/estádio apagados, `EstadioId` do jogo legado revertido a NULL): banco de volta a 0 estádios, 4 jogos legados e 117 pagamentos.
- `frontend/src/index.css`, `Alocador`, `AlocacaoService`, `CheckinService`, `PrevisaoDemandaService`, `CopilotoService` e `predictor/**` intocados.
