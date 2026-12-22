<!-- PIPELINE-CONTRACT: Task completion is determined by "**Status:** [x] done" at the end of each "### Task N" section.
     Checkboxes "- [ ]" under "**Validation:**" are human verification guides — the pipeline ignores them completely.
     To mark a task as done, add "**Status:** [x] done". To mark it as pending, use "**Status:** [ ] pending". -->
# Spec 340: PDF das vans com nome e CPF — Implementation Tasks

## Task Order

Tasks MUST be executed sequentially in numerical order. Each task depends on the completion of all preceding tasks.

Ordem justificada: o spec/ADR primeiro (rastreabilidade); depois o backend (modelo + serviço +
renderer QuestPDF + controller + Dockerfile + testes) e, por fim, o frontend (client + helper +
botões nas duas telas) e a validação final com o smoke do PDF no Docker local.

## Tasks

### Task 1: SDD — V21, ADR-009, roadmap e docs do spec

**Objective:** Registrar o valor V21 na vision, o ADR-009 (QuestPDF no backend), a entrada do spec 340 no roadmap e os três documentos do spec.
**Requirements Covered:** rastreabilidade de FR-001..FR-005
**Design References:** "Design Approach", "Architecture Decisions"
**Actions:**
1. `management/vision.md`: bloco `V21` com `**Delivered by:** Spec 340 (pdf-vans-cpf)`.
2. `management/adr.md`: `ADR-009` (QuestPDF 2026.9.2 na Infrastructure, licença Community, `libfontconfig1` no Dockerfile, CPF só no PDF).
3. `management/roadmap.md`: linha `| 340 | pdf-vans-cpf | verified | V21 |` e entrada no grafo (`340 (pdf-vans-cpf) [...]`).
4. Criar `management/specs/340-pdf-vans-cpf/{requirements.md,design.md,task.md}`.
**Validation:**
- [ ] `grep -n "V21" management/vision.md` encontra o bloco.
- [ ] `grep -n "ADR-009" management/adr.md` encontra o ADR.
- [ ] `grep -n "^| 340 | pdf-vans-cpf |" management/roadmap.md` encontra a linha com `V21`.
- [ ] `ls management/specs/340-pdf-vans-cpf` lista os três arquivos.
**Status:** [x] done

### Task 2: Backend — modelo, `VansPdfService`, renderer QuestPDF e testes

**Objective:** O serviço monta o modelo determinístico (partida, data, rotas → vans → pessoas com CPF formatado) e o renderer QuestPDF devolve os bytes do PDF.
**Requirements Covered:** FR-001, FR-002, FR-005 (serviço/renderer)
**Design References:** "`VansPdfDtos.cs`", "`IVansPdfRenderer.cs`", "`VansPdfService.cs`", "`QuestPdfVansRenderer.cs`", "`VansPdfServiceTests.cs`", "`QuestPdfVansRendererTests.cs`"
**Actions:**
1. Criar `backend/src/CaronaAlvinegra.Application/Dtos/VansPdfDtos.cs` com os 5 records do design.
2. Criar `backend/src/CaronaAlvinegra.Application/Interfaces/IVansPdfRenderer.cs`.
3. Criar `backend/src/CaronaAlvinegra.Application/Services/VansPdfService.cs` exatamente como no design.
4. Criar `backend/src/CaronaAlvinegra.Infrastructure/Pdf/QuestPdfVansRenderer.cs` (QuestPDF 2026.9.2 já referenciado no csproj; `QuestPDF.Settings.License = LicenseType.Community`).
5. Criar `backend/tests/CaronaAlvinegra.Domain.Tests/VansPdfServiceTests.cs` (renderer fake) e `QuestPdfVansRendererTests.cs` (PDF inicia com `%PDF-` e > 1 KB).
**Validation:**
- [ ] `grep -n "class VansPdfService" backend/src/CaronaAlvinegra.Application/Services/VansPdfService.cs` encontra a classe.
- [ ] `grep -n "class QuestPdfVansRenderer\|LicenseType.Community" backend/src/CaronaAlvinegra.Infrastructure/Pdf/QuestPdfVansRenderer.cs` encontra os dois.
- [ ] `grep -n "QuestPDF" backend/src/CaronaAlvinegra.Infrastructure/CaronaAlvinegra.Infrastructure.csproj` encontra o `PackageReference` 2026.9.2.
- [ ] `dotnet test backend/CaronaAlvinegra.sln --filter "FullyQualifiedName~VansPdf\|FullyQualifiedName~QuestPdf"` (Lição L1) com 0 falhas.
**Status:** [x] done

### Task 3: Backend — endpoint, DI e Dockerfile

**Objective:** `GET /api/jogos/{jogoId}/vans/pdf` devolve o PDF autenticado; DI registrado; imagem runtime instala `libfontconfig1`.
**Requirements Covered:** FR-003, NFR-003
**Design References:** "`VansPdfController.cs`", "`Program.cs`", "`backend/Dockerfile`"
**Actions:**
1. Criar `backend/src/CaronaAlvinegra.Api/Controllers/VansPdfController.cs` como no design (`[Authorize]`, `NotFound`/`File`).
2. `Program.cs`: registrar `IVansPdfRenderer`/`QuestPdfVansRenderer` e `VansPdfService` (e o `using CaronaAlvinegra.Infrastructure.Pdf;`).
3. `backend/Dockerfile` (estágio runtime): `RUN apt-get update && apt-get install -y --no-install-recommends libfontconfig1 && rm -rf /var/lib/apt/lists/*`.
**Validation:**
- [ ] `grep -n "api/jogos/{jogoId}/vans/pdf" backend/src/CaronaAlvinegra.Api/Controllers/VansPdfController.cs` encontra a rota.
- [ ] `grep -n "VansPdfService\|IVansPdfRenderer" backend/src/CaronaAlvinegra.Api/Program.cs` encontra os dois registros.
- [ ] `grep -n "libfontconfig1" backend/Dockerfile` encontra o pacote.
- [ ] `dotnet build backend/CaronaAlvinegra.sln` (Lição L1) com 0 erros e 0 avisos.
**Status:** [x] done

### Task 4: Frontend — client, helper de download e botões nas duas telas

**Objective:** Baixar o PDF como blob autenticado a partir da tela `Vans do jogo` e do cartão do próximo jogo no Início.
**Requirements Covered:** FR-004
**Design References:** "`api/client.ts`", "`lib/pdfVans.ts`", "`JogoVansPage.tsx`", "`InicioPage.tsx`"
**Actions:**
1. `frontend/src/api/client.ts`: `nomeDoArquivo` + `gerarPdfVans(jogoId)` (`responseType: 'blob'`).
2. Criar `frontend/src/lib/pdfVans.ts` com `baixarPdfVans(jogoId)`.
3. `JogoVansPage.tsx`: botão `Gerar PDF` no bloco de ações (com estado `gerandoPdf` e erro via `apiErrorMessage`).
4. `InicioPage.tsx`: botão `PDF das vans` nas ações do herói (props `onPdfVans`/`gerandoPdf` no `Heroi`, handler com erro via `apiErrorMessage`).
5. Não alterar `frontend/src/index.css` nem exibir CPF em nenhuma tela.
**Validation:**
- [ ] `grep -n "gerarPdfVans" frontend/src/api/client.ts frontend/src/lib/pdfVans.ts` encontra as duas.
- [ ] `grep -n "Gerar PDF" frontend/src/pages/JogoVansPage.tsx` e `grep -n "PDF das vans" frontend/src/pages/InicioPage.tsx` encontram os botões.
- [ ] `npm run build` em `frontend/` exit 0.
**Status:** [x] done

### Task 5: Validação final — build, testes, CSS e smoke do PDF no Docker

**Objective:** Fechar os NFRs e provar o endpoint do PDF no Docker local.
**Requirements Covered:** FR-001..FR-005, NFR-001..NFR-004
**Design References:** "Testing Strategy", "Error Handling"
**Actions:**
1. `dotnet build` e `dotnet test` em `backend/CaronaAlvinegra.sln` (Lição L1): 0 erros, 0 avisos, 0 falhas.
2. `npm run build` em `frontend/` e medir o CSS (`wc -c` e `gzip -c … | wc -c`): ≤ 28.672 / ≤ 7.168 (arquivo inalterado).
3. **Smoke local:** `docker compose up -d --build backend frontend`; autenticar e chamar `GET /api/jogos/{id}/vans/pdf`: conferir `200`, `Content-Type: application/pdf`, `Content-Disposition` com `vans-*.pdf`, corpo começando em `%PDF-` e tamanho > 1 KB; jogo inexistente → `404`; sem token → `401`; conferir no bundle servido do frontend os textos `Gerar PDF` e `PDF das vans`.
4. Conferir que `frontend/src/index.css`, `ListaOficialService`, `PreListaService`, `CopilotoService` e `predictor/**` não mudaram.
5. Registrar o resultado no relatório do spec.
**Validation:**
- [ ] `dotnet build` (Lição L1) 0 erros/0 avisos; `dotnet test` (Lição L1) 0 falhas.
- [ ] `npm run build` exit 0; CSS ≤ 28.672 e ≤ 7.168; `index.css` inalterado.
- [ ] PDF real baixado no Docker local (`%PDF-`, > 1 KB), `404` para jogo inexistente e `401` sem token.
- [ ] Bundles servidos contêm os dois botões.
**Status:** [x] done

## Registro do smoke test (2026-12-22, local)

- `dotnet build backend/CaronaAlvinegra.sln` (Lição L1): **0 erros / 0 avisos**; `dotnet test`: **356 aprovados, 0 falhas** (11 novos: 9 `VansPdfServiceTests` + 2 `QuestPdfVansRendererTests`).
- `npm run build` em `frontend/`: exit 0; CSS `27.172` bytes / `6.026` gzip (inalterado; `frontend/src/index.css` intocado).
- Docker (`docker compose up -d --build backend frontend`): imagem do backend com `libfontconfig1` e QuestPDF 2026.9.2.
  `GET /api/jogos/650f57ba-.../vans/pdf` → `200`, `Content-Type: application/pdf`,
  `Content-Disposition: attachment; filename=vans-2026-12-24.pdf`, corpo `%PDF-` com **34.262 bytes**;
  jogo inexistente → `404`; sem token → `401`.
- Bundle do frontend servido contém `Gerar PDF`, `PDF das vans` e `vans/pdf`.
- `frontend/src/index.css`, `ListaOficialService`, `PreListaService`, `CopilotoService` e `predictor/**` intocados.
