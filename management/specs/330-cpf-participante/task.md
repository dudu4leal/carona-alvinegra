<!-- PIPELINE-CONTRACT: Task completion is determined by "**Status:** [x] done" at the end of each "### Task N" section.
     Checkboxes "- [ ]" under "**Validation:**" are human verification guides — the pipeline ignores them completely.
     To mark a task as done, add "**Status:** [x] done". To mark it as pending, use "**Status:** [ ] pending". -->
# Spec 330: CPF do participante (obrigatório, validado e único) — Implementation Tasks

## Task Order

Tasks MUST be executed sequentially in numerical order. Each task depends on the completion of all preceding tasks.

Ordem justificada: o domínio, o DTO e a migração vêm juntos (mudar a assinatura de `Participante`
quebra o serviço, os DTOs e 15 call sites de teste — todos entram na mesma task para o build ficar
verde); a unicidade (repositório + serviço + fakes) entra depois, isolada; no frontend, tipos +
helper + as duas telas mudam juntas porque o `tsc` quebra se forem separados; a última task fecha com
build, testes, CSS inalterado, migração local e smoke.

## Tasks

### Task 1: SDD — V20 e roadmap

**Objective:** Registrar o valor V20 na vision e a entrada do spec 330 (`cpf-participante`) no roadmap, com o grafo de dependências.
**Requirements Covered:** rastreabilidade de FR-001..FR-008
**Design References:** "Design Approach"
**Actions:**
1. `management/vision.md`: adicionar o bloco `V20` com `**Delivered by:** Spec 330 (cpf-participante)`.
2. `management/roadmap.md`: adicionar a linha `| 330 | cpf-participante | created | V20 |` e a entrada do 330 no grafo de dependências (`330 (cpf-participante) [depende de 10, 20, 40, 150, 280; CPF obrigatório, validado (módulo 11) e único no participante]`).
3. Criar `management/specs/330-cpf-participante/{requirements.md,design.md,task.md}`.
**Validation:**
- [ ] `grep -n "V20" management/vision.md` encontra o bloco.
- [ ] `grep -n "^| 330 | cpf-participante |" management/roadmap.md` encontra a linha com `V20`.
- [ ] `grep -n "330 (cpf-participante)" management/roadmap.md` encontra a entrada do grafo.
- [ ] `ls management/specs/330-cpf-participante` lista os três arquivos.
**Status:** [x] done

### Task 2: Backend — domínio, DTO, migração e call sites de compilação

**Objective:** `Participante` ganha `Cpf` obrigatório com validação módulo 11, a coluna e o índice único entram por migração, o DTO ganha `cpf` e todos os call sites compilam.
**Requirements Covered:** FR-001, FR-002, FR-004, FR-008 (domínio/contrato)
**Design References:** "`Participante.cs`", "`ParticipanteConfiguration.cs`", "`<ts>_AddCpfParticipante.cs`", "`ParticipanteDtos.cs`", "`ParticipanteService.cs` (ParaResponse)", "`GrupoService.cs`", "`TestFakes.cs`"
**Actions:**
1. `backend/src/CaronaAlvinegra.Domain/Entities/Participante.cs`: acrescentar `public string? Cpf { get; private set; }`; construtor `Participante(string nome, string whatsApp, string cpf, Rota rota, Guid? grupoId = null)`; `Atualizar(string nome, string whatsApp, string cpf, Rota rota, Guid? grupoId)`; os três privados estáticos do design (`ValidarCpf`, `CpfValido`, `DigitoVerificador`) com as mensagens `"CPF é obrigatório."` e `"CPF inválido."`.
2. `ParticipanteConfiguration.cs`: `builder.Property(p => p.Cpf).HasMaxLength(11);` e `builder.HasIndex(p => p.Cpf).IsUnique();` (depois do `GrupoId`).
3. Gerar a migração `AddCpfParticipante` (prefixo da Lição L1) e conferir: `Up` = `AddColumn` de `Cpf` (`character varying(11)`, nullable, maxLength 11) + `CreateIndex` `IX_Participantes_Cpf` único; `Down` = `DropIndex` + `DropColumn`; sem `Sql(...)`/backfill.
4. `ParticipanteDtos.cs`: `ParticipanteCreateRequest`/`ParticipanteUpdateRequest` ganham `string Cpf` no fim; `ParticipanteResponse` ganha `string? Cpf` no fim.
5. `ParticipanteService.cs`: `CriarAsync` passa `request.Cpf` ao construtor; `AtualizarAsync` passa `request.Cpf` ao `Atualizar`; `ParaResponse` inclui `participante.Cpf`.
6. `GrupoService.cs`: `ParaResponse` inclui `p.Cpf` no `new ParticipanteResponse(...)`.
7. `TestFakes.cs`: acrescentar `internal static class CpfDeTeste` (conforme o design) e atualizar todos os `new Participante(...)` (`CenarioAlocacao` e afins) com `CpfDeTeste.Gerar(<sequencial>)` ou `CpfDeTeste.Valido`; atualizar os demais call sites de `new Participante(` em `AlocacaoResponsavelTests.cs`, `CheckinServiceTests.cs`, `ConvocacaoServiceTests.cs`, `GrupoTests.cs`, `ListaOficialServiceTests.cs`, `PagamentoServiceTests.cs`, `ParticipanteServiceTests.cs`, `PreListaServiceTests.cs`, `PrevisaoDemandaServiceTests.cs`; em `ParticipanteServiceTests.PreencherGrupo`, usar `CpfDeTeste.Gerar(i)`.
8. Criar `backend/tests/CaronaAlvinegra.Domain.Tests/ParticipanteCpfTests.cs` com os casos de FR-008 (vetores válidos/inválidos, máscara, obrigatório, `Atualizar` inválido não altera `Cpf`).
9. `ParticipanteContratoTests.cs`: novo `[Fact]` garantindo que `"cpf"` no JSON é lido no `ParticipanteCreateRequest`.
**Validation:**
- [ ] `grep -n "ValidarCpf\|CpfValido\|DigitoVerificador" backend/src/CaronaAlvinegra.Domain/Entities/Participante.cs` encontra os três.
- [ ] `grep -n "HasIndex(p => p.Cpf).IsUnique()" backend/src/CaronaAlvinegra.Infrastructure/Data/Configurations/ParticipanteConfiguration.cs` encontra o índice.
- [ ] A migração gerada tem `AddColumn` de `Cpf` (nullable) + `CreateIndex` único e nenhum `Sql(`.
- [ ] `grep -rn "new Participante(" backend --include=*.cs | grep -v "/bin/\|/obj/"` — em todos os call sites o 3º argumento é o CPF e o 4º é a `Rota` (4 ou 5 argumentos, conforme o `grupoId`).
- [ ] `dotnet build backend/CaronaAlvinegra.sln` (Lição L1) com 0 erros e 0 avisos.
**Status:** [x] done

### Task 3: Backend — unicidade do CPF

**Objective:** CPF não se repete entre participantes: checagem no serviço + índice único + fakes atualizados + testes.
**Requirements Covered:** FR-003, FR-008 (unicidade)
**Design References:** "`IParticipanteRepository.cs`", "`ParticipanteRepository.cs`", "`ParticipanteService.cs`"
**Actions:**
1. `IParticipanteRepository.cs`: `Task<bool> ExistsByCpfAsync(string cpf, Guid? ignorarId);`.
2. `ParticipanteRepository.cs`: implementar com `_context.Participantes.AnyAsync(p => p.Cpf == cpf && (ignorarId == null || p.Id != ignorarId))`.
3. `ParticipanteService.cs`: em `CriarAsync`, depois de construir a entidade, `if (await _participantes.ExistsByCpfAsync(participante.Cpf!, ignorarId: null)) throw new DomainException("CPF já cadastrado.");`; em `AtualizarAsync`, depois do `participante.Atualizar(...)`, `if (await _participantes.ExistsByCpfAsync(participante.Cpf!, ignorarId: participante.Id)) throw new DomainException("CPF já cadastrado.");`.
4. Implementar `ExistsByCpfAsync` nos 5 fakes: `TestFakes.cs`, `AlocacaoResponsavelTests.cs`, `ListaOficialServiceTests.cs`, `PagamentoServiceTests.cs`, `ParticipanteServiceTests.cs`.
5. `ParticipanteServiceTests.cs`: casos novos — criar com CPF já existente (`"CPF já cadastrado."`); atualizar mantendo o próprio CPF (sucesso); atualizar com o CPF de outro (`"CPF já cadastrado."`); `CriarAsync`/`AtualizarAsync` devolvem `Cpf` com 11 dígitos; CPF inválido propaga `DomainException` antes da checagem de duplicidade.
**Validation:**
- [ ] `grep -n "ExistsByCpfAsync" backend/src/CaronaAlvinegra.Application/Interfaces/IParticipanteRepository.cs backend/src/CaronaAlvinegra.Infrastructure/Repositories/ParticipanteRepository.cs backend/src/CaronaAlvinegra.Application/Services/ParticipanteService.cs` encontra a declaração na interface, a implementação no repositório e as **duas** chamadas no serviço (`CriarAsync` e `AtualizarAsync`).
- [ ] `grep -rn "CPF já cadastrado." backend/src backend/tests --include=*.cs | grep -v "/bin/\|/obj/"` encontra o serviço e os testes.
- [ ] `dotnet test backend/CaronaAlvinegra.sln` (Lição L1) com 0 falhas.
**Status:** [x] done

### Task 4: Frontend — tipos, helper de máscara e campo CPF nas duas telas

**Objective:** O campo CPF aparece no cadastro (`ParticipantesPage`) e na edição (`ParticipanteFormPage`), mascarado, sem validação de dígito no cliente e sem aparecer em nenhuma outra tela.
**Requirements Covered:** FR-005, FR-006
**Design References:** "`types/index.ts`", "`lib/cpf.ts` (novo)", "`ParticipanteFormPage.tsx`", "`ParticipantesPage.tsx`"
**Actions:**
1. `frontend/src/types/index.ts`: `Participante` ganha `cpf: string | null;`; `ParticipanteRequest` ganha `cpf: string;`.
2. Criar `frontend/src/lib/cpf.ts` com `somenteDigitos` e `formatarCpf` exatamente como no design.
3. `frontend/src/pages/ParticipanteFormPage.tsx`: importar o helper, estado `cpf` (dígitos), `setCpf(participanteRes.data.cpf ?? '')` no carregamento, `cpf` no payload e o `<label>CPF</label>` do design **entre** `WhatsApp` e `Rota`.
4. `frontend/src/pages/ParticipantesPage.tsx`: importar o helper, estado `cpf`, `setCpf('')` no `limpar()`, `cpf` no payload do `POST` e o mesmo `<label>CPF</label>` **entre** `WhatsApp` e `Rota`.
5. Não alterar a tabela nem a busca de `ParticipantesPage` (sem coluna/filtro de CPF) e nenhuma outra tela.
**Validation:**
- [ ] `grep -n "export function somenteDigitos\|export function formatarCpf" frontend/src/lib/cpf.ts` encontra as duas.
- [ ] `grep -c "formatarCpf" frontend/src/pages/ParticipanteFormPage.tsx` ≥ 2 e `grep -c "formatarCpf" frontend/src/pages/ParticipantesPage.tsx` ≥ 2 (import + uso no input); `grep -n "CPF"` encontra o rótulo nas duas páginas.
- [ ] `grep -rn "cpf" frontend/src/pages/AlocacaoPage.tsx frontend/src/pages/DiaDoJogoPage.tsx frontend/src/pages/ListaPage.tsx frontend/src/pages/JogoParticipantesPage.tsx frontend/src/pages/PagamentosPage.tsx` não encontra ocorrências.
- [ ] `npm run build` em `frontend/` exit 0.
**Status:** [x] done

### Task 5: Validação final — build, testes, CSS inalterado, migração local e smoke

**Objective:** Fechar os NFRs e provar a migração + o CPF no Docker local.
**Requirements Covered:** FR-001..FR-008, NFR-001..NFR-005
**Design References:** "Testing Strategy", "Migration / Rollback"
**Actions:**
1. `dotnet build` e `dotnet test` em `backend/CaronaAlvinegra.sln` (Lição L1): 0 erros, 0 avisos, 0 falhas.
2. `npm run build` em `frontend/`; medir o CSS (`wc -c` e `gzip -c … | wc -c`): precisa ficar **≤ 28.672** e **≤ 7.168** e **esta spec não altera** `frontend/src/index.css` (base de referência antes da spec: 26.800 / 5.969 — se a Spec 320 já estiver implementada a base é outra).
3. **Smoke local (obrigatório antes do push):** `docker compose up -d --build backend frontend`; conferir `\d "Participantes"` (`Cpf character varying(11)` + `IX_Participantes_Cpf` unique) e que os participantes existentes seguem com `Cpf = NULL`; pela API: `POST` com `cpf` inválido → `400 {"message":"CPF inválido."}`; `POST` com `cpf` vazio → `400 {"message":"CPF é obrigatório."}`; `POST` com `cpf` válido (ex.: `52998224725`) → `201` com `cpf` de 11 dígitos; repetir o mesmo CPF → `400 {"message":"CPF já cadastrado."}`; `PUT` do mesmo participante com o próprio CPF → `200`; `PUT` com o CPF de outro → `400`; `GET /api/participantes` traz `cpf`; na UI, o campo mascarado aparece só no cadastro e na edição.
4. Conferir que `predictor/**`, `ListaOficialService`, `CopilotoService`, `Pseudonimizador`, `PrevisaoDemandaService` e `frontend/src/index.css` não mudaram por esta spec.
5. Registrar o resultado no relatório do spec.
**Validation:**
- [ ] `dotnet build` (Lição L1) 0 erros/0 avisos; `dotnet test` (Lição L1) 0 falhas.
- [ ] `npm run build` exit 0; CSS ≤ 28.672 bytes e ≤ 7.168 gzip; nenhuma regra nova em `frontend/src/index.css` por esta spec.
- [ ] Migração `AddCpfParticipante` aplicada no Postgres local, com o índice único e o legado em `NULL`.
- [ ] Os `400` das três mensagens (`CPF é obrigatório.`, `CPF inválido.`, `CPF já cadastrado.`) e o `201`/`200` com `cpf` de 11 dígitos conferidos pela API.
- [ ] Roteiro visual (campo mascarado só no cadastro e na edição; nenhuma lista com CPF) aprovado.
**Status:** [x] done

## Registro do smoke test (2026-12-22, local)

- `dotnet build backend/CaronaAlvinegra.sln` (Lição L1): **0 erros / 0 avisos**; `dotnet test`: **337 aprovados, 0 falhas**
  (incluindo os 2 casos novos da correção do smoke: CPF nulo no domínio e `cpf` ausente no contrato).
- `npm run build` em `frontend/`: exit 0; `npx tsc --noEmit`: exit 0; CSS `26.800` / `5.969` gzip (inalterado; `frontend/src/index.css` intocado).
- **Smoke no Docker local executado** (`docker compose up -d --build backend frontend`):
  - migração `20261222014450_AddCpfParticipante` aplicada (`Cpf character varying(11) NULL` + `IX_Participantes_Cpf` UNIQUE);
    36 participantes legados seguem com `Cpf = NULL` e `GET /api/participantes`, `/api/grupos`, `/api/jogos` → `200`;
  - `POST` sem `cpf`, com `cpf: null` ou `cpf: ""` → `400 {"message":"CPF é obrigatório."}`;
  - `POST` com `cpf` inválido → `400 {"message":"CPF inválido."}`;
  - `POST` com `cpf` mascarado válido (`529.982.247-25`) → `201` com `cpf` de 11 dígitos;
  - `POST` repetindo o CPF → `400 {"message":"CPF já cadastrado."}`;
  - `PUT` mantendo o próprio CPF → `200`; `PUT` com o CPF de outro → `400 {"message":"CPF já cadastrado."}`;
  - `GET /api/participantes` devolve `cpf` (e `null` nos legados).
- Correções feitas após o smoke/auditoria: (1) `Atualizar` valida todos os campos antes de atribuir (atômico);
  (2) `Cpf` é `string?` nos requests e no domínio, para `null`/ausente chegar a `"CPF é obrigatório."` em vez da
  validação implícita do MVC; (3) construtor privado sem parâmetros em `Participante` para o EF Core materializar
  linhas legadas (`Cpf = NULL`) sem passar pela validação.
- Arquivos alterados: só os da seção "File / Module Layout" do design. `predictor/**`, `ListaOficialService`,
  `CopilotoService`, `Pseudonimizador`, `PrevisaoDemandaService` e `frontend/src/index.css` **intocados**.
