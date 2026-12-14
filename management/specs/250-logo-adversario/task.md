<!-- PIPELINE-CONTRACT: Task completion is determined by "**Status:** [x] done" at the end of each "### Task N" section.
     Checkboxes "- [ ]" under "**Validation:**" are human verification guides — the pipeline ignores them completely.
     To mark a task as done, add "**Status:** [x] done". To mark it as pending, use "**Status:** [ ] pending". -->
# Spec 250: Logo do adversário e remoção da contagem visível de uso — Implementation Tasks

## Task Order

Tasks MUST be executed sequentially in numerical order. Each task depends on the completion of all preceding tasks.

## Tasks

### Task 1: Backend — domínio, EF e migração da logo

**Objective:** Guardar a logo do adversário no banco (bytes + content type) com migração aditiva.
**Requirements Covered:** FR-001
**Design References:** "Component: `Adversario` (Domain)", "Component: `AdversarioConfiguration`"
**Actions:**
1. `Adversario.cs`: acrescentar `Logo`, `LogoContentType`, `DefinirLogo` e `RemoverLogo`.
2. `AdversarioConfiguration.cs`: `LogoContentType` com `HasMaxLength(100)`.
3. Gerar a migração `AddAdversarioLogo` com o comando do design (workaround do L1) e conferir as colunas `Logo` (`bytea`) e `LogoContentType` (`character varying(100)`), ambas nullable.
**Validation:**
- [ ] `grep -n "DefinirLogo\|RemoverLogo\|LogoContentType" backend/src/CaronaAlvinegra.Domain/Entities/Adversario.cs` encontra os membros.
- [ ] `ls backend/src/CaronaAlvinegra.Infrastructure/Migrations/ | grep AddAdversarioLogo` encontra os dois arquivos.
- [ ] `dotnet build backend/CaronaAlvinegra.sln` com 0 erros e 0 avisos.
**Status:** [x] done

### Task 2: Backend — DTOs, serviço e endpoints da logo

**Objective:** Expor `PUT/DELETE /api/adversarios/{id}/logo` com validação e devolver `logo` no `AdversarioResponse`.
**Requirements Covered:** FR-002
**Design References:** "Component: DTOs", "Component: `AdversarioService`", "Component: `AdversariosController`"
**Actions:**
1. `AdversarioDtos.cs`: `AdversarioLogoRequest`, `AdversarioResponse(Id, Nome, Logo)`.
2. `AdversarioService.cs`: `DefinirLogoAsync`, `RemoverLogoAsync`, `InterpretarLogo` (formato → tipo → base64/vazio → tamanho) e `ParaResponse` com data URL.
3. `AdversariosController.cs`: `PUT {id:guid}/logo` e `DELETE {id:guid}/logo`.
**Validation:**
- [ ] `grep -n "logo" backend/src/CaronaAlvinegra.Api/Controllers/AdversariosController.cs` encontra os dois endpoints.
- [ ] `grep -n "Tipo de logo não permitido\|no máximo 512 KB\|Logo inválida" backend/src/CaronaAlvinegra.Application/Services/AdversarioService.cs` encontra as três mensagens.
- [ ] `dotnet build backend/CaronaAlvinegra.sln` com 0 erros e 0 avisos.
**Status:** [x] done

### Task 3: Backend — testes da logo

**Objective:** Cobrir entidade e serviço com os 8 testes do design.
**Requirements Covered:** FR-001, FR-002
**Design References:** "Testing Strategy" (itens 1–8)
**Actions:**
1. `AdversarioCompeticaoTests.cs`: teste 1 (`Adversario_DefinirERemoverLogo`).
2. `AdversarioServiceTests.cs`: testes 2–8 (definir válido, inexistente, formato inválido, tipo não permitido, grande demais, remover, remover inexistente).
**Validation:**
- [ ] `dotnet test backend/tests/CaronaAlvinegra.Domain.Tests` com 0 falhas.
- [ ] `grep -c "\[Fact\]" backend/tests/CaronaAlvinegra.Domain.Tests/AdversarioServiceTests.cs` ≥ 14.
**Status:** [x] done

### Task 4: Frontend — tipos, medalhão com logo e remoção do uso

**Objective:** Mostrar a logo no medalhão e remover "usado em N jogos"/`GET /api/jogos` das listas.
**Requirements Covered:** FR-003
**Design References:** "Frontend" (`types/index.ts`, `lib/iniciais.ts`, `AdversariosPage.tsx`, `CompeticoesPage.tsx`)
**Actions:**
1. `types/index.ts`: `Adversario.logo`.
2. Criar `frontend/src/lib/iniciais.ts` e importar nas duas páginas.
3. `AdversariosPage.tsx`: medalhão com `<img>` ou iniciais; remover `jogos`, `textoUso` e `.ficha-uso`.
4. `CompeticoesPage.tsx`: remover `jogos`, `textoUso` e `.ficha-uso` (carrega só a lista).
**Validation:**
- [ ] `grep -rn "textoUso\|ficha-uso\|usado em" frontend/src/pages` não retorna nada.
- [ ] `grep -rn "/api/jogos" frontend/src/pages/AdversariosPage.tsx frontend/src/pages/CompeticoesPage.tsx` não retorna nada.
- [ ] `grep -n "logo" frontend/src/types/index.ts` encontra o campo em `Adversario`.
- [ ] `npx tsc --noEmit` em `frontend/` exit 0.
**Status:** [x] done

### Task 5: Frontend — upload/remoção no formulário de edição e CSS

**Objective:** Permitir escolher, pré-visualizar e remover a logo no `AdversarioFormPage`.
**Requirements Covered:** FR-004, FR-005
**Design References:** "`frontend/src/pages/AdversarioFormPage.tsx`", "CSS — `frontend/src/index.css`"
**Actions:**
1. `AdversarioFormPage.tsx`: estados `logoAtual`/`logoSelecionada`/`removerLogo`, `logoPreview`, `.logo-preview` com `.medalhao.grande`, botão `Remover logo`, label `Logo` com input de arquivo, `escolherLogo`/`lerComoDataUrl`, `salvar` com os dois passos (`PUT` nome e `PUT`/`DELETE` logo).
2. `index.css`: `.medalhao { overflow: hidden; }`, `.medalhao img`, `.medalhao.grande`, `.logo-preview`, `.ficha-rodape` com `justify-content: flex-end`, remover `.ficha-uso`.
**Validation:**
- [ ] `grep -n "logo-preview\|medalhao grande\|Remover logo" frontend/src/pages/AdversarioFormPage.tsx` encontra o bloco.
- [ ] `grep -n "medalhao img\|medalhao.grande\|logo-preview" frontend/src/index.css` encontra as regras.
- [ ] `grep -n "ficha-uso" frontend/src/index.css` não retorna nada.
- [ ] `npx tsc --noEmit` e `npm run build` em `frontend/` com exit 0.
**Status:** [x] done

### Task 6: Verificação final e smoke

**Objective:** Validar build, migração aplicada e o fluxo da logo por HTTP.
**Requirements Covered:** NFR-001, NFR-002, NFR-003
**Design References:** "Testing Strategy", "Migration / Rollback"
**Actions:**
1. Rodar `dotnet build`, `dotnet test`, `npx tsc --noEmit` e `npm run build`.
2. Reconstruir a stack (`docker compose up -d --build`) e conferir migração aplicada em `docker compose logs backend` + `docker compose ps`.
3. Smoke `curl`: criar adversário, `PUT .../logo` com PNG base64 (200), `GET /api/adversarios` com `logo` data URL, tipo inválido (400), `DELETE .../logo` (200 com `logo: null`), excluir adversário de teste.
**Validation:**
- [ ] `dotnet build` 0 erros/avisos; `dotnet test` 0 falhas; `npx tsc --noEmit` exit 0; `npm run build` exit 0.
- [ ] `docker compose ps` com `db` healthy e `backend`/`frontend` running; migração `AddAdversarioLogo` em `__EFMigrationsHistory`.
- [ ] Smoke da logo: `200` com data URL, `400` para tipo inválido, `DELETE` devolvendo `logo: null`.
**Status:** [x] done
