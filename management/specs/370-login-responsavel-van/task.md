<!-- PIPELINE-CONTRACT: Task completion is determined by "**Status:** [x] done" at the end of each "### Task N" section.
     Checkboxes "- [ ]" under "**Validation:**" are human verification guides — the pipeline ignores them completely.
     To mark a task as done, add "**Status:** [x] done". To mark it as pending, use "**Status:** [ ] pending". -->
# Spec 370: Acessos — login de responsável de van e novos administradores — Implementation Tasks

## Task Order

Tasks MUST be executed sequentially in numerical order. Each task depends on the completion of all preceding tasks.

Ordem justificada: primeiro o spec/roadmap (rastreabilidade); depois o backend na ordem que mantém o
build verde (papéis + entidade + migração; depois JWT/login/seeder + política padrão Admin; depois a
gestão de acessos; depois os endpoints do responsável e o escopo de van dos check-ins; só então os
testes, que exercitam tudo); no frontend, primeiro a base de sessão/perfil/rotas/navegação e depois
as telas (Dia do Jogo do responsável e Acessos); por fim build, testes, CSS, migração local e smoke.

## Tasks

### Task 1: SDD — V24, roadmap e docs do spec

**Objective:** Registrar o valor V24 na vision, a entrada do spec 370 (`login-responsavel-van`) no roadmap com o grafo e os três documentos do spec.
**Requirements Covered:** rastreabilidade de FR-001..FR-011
**Design References:** "Design Approach"
**Actions:**
1. `management/vision.md`: bloco `V24` com `**Delivered by:** Spec 370 (login-responsavel-van)`.
2. `management/roadmap.md`: linha `| 370 | login-responsavel-van | created | V24 |` e entrada no grafo (`370 (login-responsavel-van) [...]`).
3. Criar `management/specs/370-login-responsavel-van/{requirements.md,design.md,task.md}`.
**Validation:**
- [x] `grep -n "V24" management/vision.md` encontra o bloco.
- [x] `grep -n "^| 370 | login-responsavel-van |" management/roadmap.md` encontra a linha com `V24`.
- [x] `grep -n "370 (login-responsavel-van)" management/roadmap.md` encontra a entrada do grafo.
- [x] `ls management/specs/370-login-responsavel-van` lista os três arquivos.
**Status:** [x] done

### Task 2: Backend — papéis, entidade `ResponsavelVan`, configuração e migração

**Objective:** Constantes de papel, entidade de vínculo, configuração EF, migração aditiva e `AddRoles<IdentityRole>()` no Program.
**Requirements Covered:** FR-001
**Design References:** "`Papeis.cs`", "`ResponsavelVan.cs`", "`ResponsavelVanConfiguration.cs`", "`AddResponsavelVan.cs`", "`ApplicationDbContext.cs`"
**Actions:**
1. Novo `Application/Papeis.cs` (`Admin`, `Responsavel`, `AdminOuResponsavel`).
2. Novo `Domain/Entities/ResponsavelVan.cs` (validações e mensagens exatas).
3. Novo `Infrastructure/Data/Configurations/ResponsavelVanConfiguration.cs` (tabela `ResponsaveisVan`, PK `UsuarioId`, FK cascade para `Participantes`, índice único em `ParticipanteId`).
4. `ApplicationDbContext` ganha `DbSet<ResponsavelVan> ResponsaveisVan`.
5. `dotnet ef migrations add AddResponsavelVan` (prefixo da **L1**): só `CreateTable`/`CreateIndex`/`DropTable`; `.Designer.cs` e snapshot no commit.
6. `Program.cs`: `.AddRoles<IdentityRole>()` no `AddIdentityCore`.
**Validation:**
- [ ] `dotnet build` (L1) 0 erros / 0 avisos.
- [ ] `grep -n "ResponsaveisVan" backend/src/CaronaAlvinegra.Infrastructure/Data/ApplicationDbContext.cs` encontra o `DbSet`.
- [ ] A migração `AddResponsavelVan` existe e não tem `Sql(...)` nem toca em `AspNetRoles`.
**Status:** [x] done

### Task 3: Backend — JWT com papéis, login com perfil, seeder e política padrão Admin

**Objective:** Login devolve `perfil`/`usuarioId`; JWT carrega papéis; usuário sem papel recebe 403; seeder garante papéis e `Admin`; `DefaultPolicy` exige `Admin`; token de usuário excluído é rejeitado.
**Requirements Covered:** FR-002, FR-003, FR-004
**Design References:** "`JwtTokenService.cs`", "`LoginResponse.cs`", "`AuthController.cs`", "`AdminSeeder.cs`", "`ClaimsPrincipalExtensions.cs`", "`Program.cs`"
**Actions:**
1. `JwtTokenService.GenerateToken(IdentityUser, IEnumerable<string> papeis)` com `sub`, `email` e `ClaimTypes.Role` por papel.
2. `LoginResponse(Token, Perfil, UsuarioId)`; `AuthController.Login` com 403 `"Usuário sem perfil de acesso."` e perfil `Admin`/`Responsavel`.
3. Novo `Api/Extensions/ClaimsPrincipalExtensions.cs` (`UsuarioId()` lendo `sub`).
4. `Program.cs`: `options.MapInboundClaims = false` + `OnTokenValidated` (usuário existe via `UserManager`) e `DefaultPolicy` = autenticado + `RequireRole(Papeis.Admin)`.
5. `AdminSeeder`: cria papéis `Admin`/`Responsavel` idempotente; cria o admin se não existir e garante o papel `Admin` para o usuário existente.
6. `JwtTokenServiceTests.cs`: atualizar as chamadas de `GenerateToken` para a nova assinatura (ex.: `GenerateToken(user, new[] { Papeis.Admin })`), mantendo os casos atuais verdes — o build do projeto de testes depende disso.
**Validation:**
- [ ] `dotnet build` (L1) 0 erros / 0 avisos.
- [ ] `grep -n "RequireRole" backend/src/CaronaAlvinegra.Api/Program.cs` encontra a política padrão.
- [ ] `grep -n "MapInboundClaims\|OnTokenValidated" backend/src/CaronaAlvinegra.Api/Program.cs`.
- [ ] `grep -n "Papeis.Admin\|RoleExistsAsync" backend/src/CaronaAlvinegra.Api/AdminSeeder.cs`.
**Status:** [x] done

### Task 4: Backend — gestão de acessos (API Admin)

**Objective:** `GET/POST/DELETE /api/usuarios` com listagem, criação (Admin/Responsável vinculado) e exclusão com todas as validações.
**Requirements Covered:** FR-005
**Design References:** "`UsuarioDtos.cs`", "`IUsuariosIdentity.cs`", "`IdentityUsuarios.cs`", "`IResponsavelVanRepository.cs`", "`ResponsavelVanRepository.cs`", "`UsuarioService.cs`", "`UsuariosController.cs`"
**Actions:**
1. `UsuarioDtos.cs` (`UsuarioResponse`, `CriarUsuarioRequest`, `UsuarioIdentity`).
2. `IUsuariosIdentity` + `IdentityUsuarios` (UserManager/RoleManager; mapeia duplicidade e erros de senha para as mensagens exatas).
3. `IResponsavelVanRepository` + `ResponsavelVanRepository`.
4. `UsuarioService`: `ListarAsync`, `CriarAsync` (validações na ordem do design + compensação), `ExcluirAsync` (auto-exclusão e último admin bloqueados; remove vínculo).
5. `UsuariosController` (`[Authorize]` — Admin pela política padrão): GET 200, POST 201, DELETE 204/404.
6. `Program.cs`: registra `IResponsavelVanRepository`, `IUsuariosIdentity`, `UsuarioService`.
**Validation:**
- [ ] `dotnet build` (L1) 0 erros / 0 avisos.
- [ ] `grep -n "api/usuarios" backend/src/CaronaAlvinegra.Api/Controllers/UsuariosController.cs`.
- [ ] `grep -n "Não é possível excluir o próprio usuário.\|Não é possível excluir o último administrador." backend/src/CaronaAlvinegra.Application/Services/UsuarioService.cs`.
**Status:** [x] done

### Task 5: Backend — endpoints do responsável

**Objective:** `GET /api/responsavel/jogos` e `GET /api/responsavel/jogos/{jogoId}` devolvem só os jogos/van do participante vinculado, sem dados de outras vans/spins nem PII.
**Requirements Covered:** FR-006
**Design References:** "`ResponsavelDtos.cs`", "`ResponsavelVanService.cs`", "`ResponsavelController.cs`", `IAlocacaoRepository`/`AlocacaoRepository`, `JogoService.ParaResponse`
**Actions:**
1. `ResponsavelDtos.cs` (`ResponsavelPessoaResponse`, `ResponsavelJogoResponse`).
2. `IAlocacaoRepository.GetJogoIdsPorResponsavelAsync` + implementação em `AlocacaoRepository`.
3. `JogoService.ParaResponse` → `internal static`.
4. `ResponsavelVanService` (`ListarJogosAsync`, `ObterJogoAsync`, `ObterParticipantesDaVanAsync`, helper `ObterVanAsync`).
5. `ResponsavelController` (`[Authorize(Roles = Papeis.Responsavel)]`, `api/responsavel`) e `AddScoped<ResponsavelVanService>()` no `Program.cs`.
6. Adicionar `GetJogoIdsPorResponsavelAsync` (retornando `new List<Guid>()`) nos 3 fakes de `IAlocacaoRepository` (`TestFakes.FakeAlocacaoRepository`, `AlocacaoResponsavelTests`, `ListaOficialServiceTests`) — o build do projeto de testes depende disso.
**Validation:**
- [ ] `dotnet build` (L1) 0 erros / 0 avisos.
- [ ] `grep -n "api/responsavel" backend/src/CaronaAlvinegra.Api/Controllers/ResponsavelController.cs`.
- [ ] `grep -n "GetJogoIdsPorResponsavelAsync" backend/src/CaronaAlvinegra.Application/Interfaces/IAlocacaoRepository.cs backend/src/CaronaAlvinegra.Infrastructure/Repositories/AlocacaoRepository.cs`.
- [ ] `ResponsavelJogoResponse` expõe apenas id+nome das pessoas (sem CPF/WhatsApp).
**Status:** [x] done

### Task 6: Backend — check-ins com escopo de van para o responsável

**Objective:** `CheckinsController` atende Admin e Responsável; o Responsável só lê e marca/desmarca a própria van; Admin inalterado.
**Requirements Covered:** FR-007
**Design References:** "`CheckinsController.cs`", "`CheckinService.cs`"
**Actions:**
1. `CheckinsController`: `[Authorize(Roles = Papeis.AdminOuResponsavel)]`; helper `SomenteResponsavel`; ramificação por perfil em `Listar`, `Embarcar`, `Desembarcar`.
2. `CheckinService`: injeta `ResponsavelVanService` (último parâmetro); extrai `MarcarEmbarqueCoreAsync`/`DesmarcarEmbarqueCoreAsync`; adiciona `ListarDoResponsavelAsync`, `MarcarEmbarqueDoResponsavelAsync`, `DesmarcarEmbarqueDoResponsavelAsync` com `"Participante não está na sua van."` e `null` → 404 quando não é responsável/jogo inexistente.
3. `TestFakes.cs`: novo `FakeResponsavelVanRepository` (vínculo por usuário, `GetAllAsync`, `ExistePorParticipanteAsync`, `AddAsync`, `Remove`, `SaveChangesAsync`); `CheckinServiceTests.CriarServico` passa a montar `ResponsavelVanService(responsaveis, jogos, alocacoes, participantes)` (usando o `FakeAlocacaoRepository` de `TestFakes`) e injetá-lo no `CheckinService` — mantém os casos atuais verdes.
**Validation:**
- [ ] `dotnet build` (L1) 0 erros / 0 avisos.
- [ ] `grep -n "AdminOuResponsavel" backend/src/CaronaAlvinegra.Api/Controllers/CheckinsController.cs`.
- [ ] `grep -n "Participante não está na sua van." backend/src/CaronaAlvinegra.Application/Services/CheckinService.cs`.
- [ ] `ListarAsync`/`MarcarEmbarqueAsync`/`DesmarcarEmbarqueAsync` do Admin delegam aos helpers sem mudar mensagens.
**Status:** [x] done

### Task 7: Backend — testes

**Objective:** Cobrir vínculo, serviço do responsável, check-in com escopo, gestão de acessos e JWT com papéis.
**Requirements Covered:** FR-011
**Design References:** "Testing Strategy"
**Actions:**
1. Novo `ResponsavelVanTests.cs`.
2. Novo `ResponsavelVanServiceTests.cs`.
3. Novo `UsuarioServiceTests.cs`.
4. `CheckinServiceTests.cs`: adicionar os casos de responsável/fora da van/jogo finalizado/leitura (a assinatura de `CriarServico` já foi atualizada na Task 6).
5. `JwtTokenServiceTests.cs`: adicionar os casos de claims de papel (`Admin`/`Responsavel`) e de "sem papéis" (a assinatura já foi atualizada na Task 3).
6. `TestFakes.cs`: novo `FakeUsuariosIdentity` (e-mail existe, criar, adicionar papel, obter/listar, contar admins, excluir) — os demais fakes foram ajustados nas Tasks 5 e 6.
**Validation:**
- [ ] `dotnet test` (L1) 0 falhas, com os arquivos novos listados na saída.
- [ ] `grep -rn "Participante não está na sua van." backend/tests | wc -l` ≥ 2.
- [ ] `grep -rn "Não é possível excluir o último administrador." backend/tests | wc -l` ≥ 1.
**Status:** [x] done

### Task 8: Frontend — sessão com perfil, roteamento, navegação e ícone

**Objective:** A sessão guarda `token`/`perfil`/`usuarioId`; login redireciona por perfil; o Responsável só enxerga `/dia-do-jogo`; `Acessos` entra em Cadastros.
**Requirements Covered:** FR-008
**Design References:** "`types/index.ts`", "`client.ts`", "`AuthContext.tsx`", "`LoginPage.tsx`", "`App.tsx`", "`Layout.tsx`", "`navegacao.ts`", "`Icone.tsx`"
**Actions:**
1. `types/index.ts`: `Perfil`, `LoginResponse` (3 campos), `Usuario`, `CriarUsuarioRequest`, `ResponsavelPessoa`, `ResponsavelJogo`.
2. `client.ts`: chaves de perfil/usuarioId, `getPerfil`, `getUsuarioId`, `salvarSessao`, `clearToken` limpando as 3 chaves, remover o `setToken` (fica sem uso) e criar as 5 funções novas (responsável + usuários).
3. `AuthContext.tsx`: estado `perfil`/`usuarioId`, descarte de sessão legada sem perfil, `login` devolvendo o perfil.
4. `LoginPage.tsx`: redirecionamento por perfil (inclusive com token já salvo) e subtítulo `Acesso ao sistema`.
5. `App.tsx`: rotas condicionais do Responsável (o bloco Admin mantém as rotas atuais; a rota `/usuarios` entra na Task 10).
6. `Layout.tsx`: sem `<nav>`, sem `BarraInferior`/`FolhaMais` para o Responsável.
7. `navegacao.ts` (`Acessos`) e `Icone.tsx` (`acessos`).
**Validation:**
- [ ] `npm run build` exit 0.
- [ ] `grep -n "perfil" frontend/src/auth/AuthContext.tsx frontend/src/api/client.ts`.
- [ ] `grep -n "/usuarios" frontend/src/lib/navegacao.ts`.
- [ ] `grep -n "acessos" frontend/src/components/Icone.tsx`.
**Status:** [x] done

### Task 9: Frontend — Dia do Jogo para o responsável

**Objective:** O responsável carrega só os jogos dele e a van dele, marca ida/volta com a página atual; sem botão `Finalizar jogo`.
**Requirements Covered:** FR-009
**Design References:** "`DiaDoJogoPage.tsx`"
**Actions:**
1. `useAuth()` na página + `ehResponsavel`.
2. Carregar jogos via `obterResponsavelJogos()` quando responsável; `api.get('/api/jogos')` para Admin.
3. No `carregarJogo`, ramo do responsável com `obterResponsavelJogo` + `obterCheckins` e as estruturas sintéticas de `Alocacao`/`Participante` conforme o design.
4. `Finalizar jogo` só quando `!ehResponsavel` (selo `Finalizado` mantido para os dois).
5. Estado vazio `Nenhum jogo em que você é responsável de van.` quando responsável sem jogos.
**Validation:**
- [ ] `npm run build` exit 0.
- [ ] `grep -n "obterResponsavelJogos\|obterResponsavelJogo\|ehResponsavel" frontend/src/pages/DiaDoJogoPage.tsx`.
- [ ] `grep -n "Nenhum jogo em que você é responsável de van." frontend/src/pages/DiaDoJogoPage.tsx`.
- [ ] Marcar/desmarcar e `filaCheckins` sem mudança de código.
**Status:** [x] done

### Task 10: Frontend — tela de Acessos

**Objective:** Tela `/usuarios` lista, cria (Admin ou Responsável com participante buscável) e exclui acessos, bloqueando exclusão do próprio usuário.
**Requirements Covered:** FR-010
**Design References:** "`UsuariosPage.tsx`"
**Actions:**
1. Novo `frontend/src/pages/UsuariosPage.tsx` conforme o design (lista, formulário, `CampoBusca`+`useBusca`+`TabelaRolavel` para o participante, `Excluir` desabilitado para o próprio usuário, estados de carregando/erro/vazio).
2. `App.tsx`: importar `UsuariosPage` e adicionar `<Route path="/usuarios" element={<UsuariosPage />} />` no bloco Admin (o bloco condicional do Responsável da Task 8 não muda).
**Validation:**
- [ ] `npm run build` exit 0.
- [ ] `grep -n "listarUsuarios\|criarUsuario\|excluirUsuario" frontend/src/pages/UsuariosPage.tsx`.
- [ ] `grep -n "UsuariosPage" frontend/src/App.tsx`.
- [ ] `grep -c "CampoBusca\|useBusca\|TabelaRolavel" frontend/src/pages/UsuariosPage.tsx` ≥ 3.
- [ ] `git diff --stat frontend/src/index.css` vazio.
**Status:** [x] done

### Task 11: Validação final — build, testes, CSS, migração local e smoke

**Objective:** Fechar os NFRs e provar o isolamento do responsável e a gestão de acessos no Docker local.
**Requirements Covered:** FR-001..FR-011, NFR-001..NFR-004
**Design References:** "Testing Strategy", "Migration / Rollback"
**Actions:**
1. `dotnet build` e `dotnet test` em `backend/CaronaAlvinegra.sln` (Lição L1): 0 erros, 0 avisos, 0 falhas.
2. `npm run build` em `frontend/` e medir o CSS (`wc -c` e `gzip -c … | wc -c`): ≤ 28.672 / ≤ 7.168.
3. **Smoke local:** `docker compose up -d --build backend frontend`; conferir `ResponsaveisVan` e os
   papéis (`AspNetRoles`/`AspNetUserRoles` do admin); criar Responsável vinculado a um participante
   que é `ResponsavelId` de uma van; logar com ele e validar as 5 rotas abertas, os `403` nas
   demais, o recorte da van (sem outras vans/spins, sem CPF/WhatsApp), o
   `400 "Participante não está na sua van."`, o `400 "Jogo finalizado. Não é possível alterar."` e o
   `404` em jogo sem van dele; criar/excluir admin, auto-exclusão e último admin bloqueados, token
   do excluído → `401`.
4. Conferir que `Alocador`, `ListaOficialService`, `PreListaService`, `VansPdfService`,
   `QuestPdfVansRenderer`, `PrevisaoDemandaService`, `CopilotoService`, `ExplicacaoAlocacaoService`,
   `Pseudonimizador`, `predictor/**`, `frontend/src/pwa/**`, `frontend/src/index.css` e os demais
   controllers não mudaram.
5. Registrar o resultado no relatório do spec e reverter os dados de smoke (acessos e vínculos
   criados).
**Validation:**
- [ ] `dotnet build` (Lição L1) 0 erros/0 avisos; `dotnet test` (Lição L1) 0 falhas.
- [ ] `npm run build` exit 0; CSS ≤ 28.672 e ≤ 7.168; `index.css` intocado.
- [ ] Migração `AddResponsavelVan` aplicada no Postgres local; APIs e telas conforme o smoke.
- [ ] Responsável não acessa nenhuma rota fora da allowlist (`403`/redirecionamento no frontend).
**Status:** [x] done

## Registro do smoke test (2026-12-22, local)

- `dotnet build backend/CaronaAlvinegra.sln` (Lição L1): **0 erros / 0 avisos**; `dotnet test`: **453 aprovados, 0 falhas** (40 novos: 4 `ResponsavelVanTests`, 8 `ResponsavelVanServiceTests`, 18 `UsuarioServiceTests`, 2 `JwtTokenServiceTests`, 8 `CheckinServiceTests`).
- `npm run build` em `frontend/`: exit 0; `npx tsc --noEmit`: exit 0; CSS `27.35 kB` / `6.04 kB` gzip; `index.css` sem diff.
- Migração `20261222144943_AddResponsavelVan` aplicada no Docker local: `\d "ResponsaveisVan"` mostra PK `UsuarioId`, índice único `IX_ResponsaveisVan_ParticipanteId` e FK cascade para `Participantes`; `AspNetRoles` tem `Admin` e `Responsavel`; o admin semeado está em `AspNetUserRoles` com `Admin`.
- **Smoke da API (35 checks, 0 falhas)** com o participante `5b6480e5…` (responsável de van nos jogos `dab21e79…` e `8cad9be7…`):
  login admin → `perfil: "Admin"`; `GET /api/usuarios` → só o admin; `POST /api/usuarios` cria Responsável → `201`; participante repetido → `400 "Este participante já possui um acesso."`; e-mail repetido → `400 "E-mail já cadastrado."`; login do responsável → `perfil: "Responsavel"`.
  Responsável: `GET /api/responsavel/jogos` → só os 2 jogos dele; `GET /api/responsavel/jogos/{jogo}` → van `aed7724a…` (Quitandinha, 15 pessoas só com `participanteId`+`nome`); jogo de outro → `404`; `GET .../checkins` → só check-ins da van dele; outro jogo → `404`; embarcar fora da van → `400 "Participante não está na sua van."`; jogo finalizado → `400 "Jogo finalizado. Não é possível alterar."`; embarcar/desembarcar na van dele → `200`.
  `403` para o responsável em `GET /api/jogos`, `/api/participantes`, `/api/painel`, `/api/usuarios`, `/api/premiacao`, `POST .../alocar` e `POST .../finalizar`.
  Admin: criar segundo admin `201`; auto-exclusão → `400 "Não é possível excluir o próprio usuário."`; excluir o segundo admin `204`; excluir o responsável `204`; token do responsável excluído → `401`.
- Bundle do nginx contém `/api/responsavel` e `/api/usuarios`.
- Dados de smoke revertidos: usuários/vinculo criados removidos e o checkin de teste apagado; banco de volta a 1 usuário (admin), 0 vínculos e os mesmos 4 check-ins do jogo `dab21e79…`.
- **Desvios do design (4):** (1) `app.MapControllers()` sem `RequireAuthorization()` — o `RequireAuthorization()` global aplicaria a política padrão `Admin` também por endpoint e anularia o `[Authorize(Roles = ...)]` do responsável; (2) `/usuarios` também entrou em `ORDEM_MAIS` para o menu "Mais" do celular alcançar Acessos; (3) `UsuarioService.ListarAsync` só preenche `ParticipanteId` quando o participante existe (alinhado ao FR-005: inexistente → ambos `null`); (4) `options.Password.RequireLowercase = false` foi adicionado ao `Program.cs` para a política ficar só em mínimo 6 caracteres (Spec 30: "sem regras complexas") e a mensagem do FR-005 ficar correta — revalidado ao vivo com a senha `123456`.

## Auditoria (2026-12-22)

- `options.Password.RequireLowercase = false` no `Program.cs` (senha `123456` aceita: criação `201`, login `200`; escopo de van e `403` em `/api/jogos` revalidados; usuário de auditoria excluído).
- `IdentityUsuarios.ListarAsync` passou a usar `await _users.Users.ToListAsync()` (sem I/O síncrono no caminho async).
- Novo teste `MarcarEDesmarcarDoResponsavelAsync_NaoResponsavel_RetornaNull` em `CheckinServiceTests`.
- `design.md` e `requirements.md` sincronizados com a implementação (`RequireLowercase`, `app.MapControllers()` sem `RequireAuthorization()`, `UsuarioService.ListarAsync`, `ORDEM_MAIS` com `/usuarios`, `ToListAsync`).
- `dotnet build` 0/0; `dotnet test` **454 aprovados** (+1); `tsc --noEmit` exit 0; `index.css` sem diff.

## Ajuste de UX — seletor de responsável (pós-auditoria)

- `UsuariosPage`: o seletor inline (`CampoBusca` + `TabelaRolavel` com todos os participantes dentro do formulário) virou um campo compacto `.campo-seletor` + **modal** `.modal*` (padrão do `ModalPreLista`) com busca (`CampoBusca autoFocus`), lista rolável `.escolher-lista` limitada a 40 itens (aviso `Mostrando 40 de N…`), rota em `.selo.selo-rota`, item selecionado com classe `ativo`, `Escape`/backdrop/`Fechar` fecham e devolvem o foco ao botão `Escolher`/`Trocar`.
- `CampoBusca`: prop opcional `autoFocus` (repassada ao input).
- `index.css`: novo bloco `Acessos: seletor de participante` (`.campo-seletor*`, `.seletor-*`, `.escolher-lista*`, `.modal .formulario`); CSS compilado **28.466 bytes / 6.218 gzip** (tetos 28.672 / 7.168).
- `tsc --noEmit` exit 0; `npm run build` exit 0; container `frontend` reconstruído e servindo o bundle novo.
- `requirements.md` (FR-010, NFR-002, Constraints) e `design.md` (DA-010, UsuariosPage, layout, testing) sincronizados.
