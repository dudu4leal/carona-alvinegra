<!-- PIPELINE-CONTRACT: Task completion is determined by "**Status:** [x] done" at the end of each "### Task N" section.
     Checkboxes "- [ ]" under "**Validation:**" are human verification guides — the pipeline ignores them completely.
     To mark a task as done, add "**Status:** [x] done". To mark it as pending, use "**Status:** [ ] pending". -->
# Spec 300: Pré-listas para o grupo do WhatsApp — Implementation Tasks

## Task Order

Tasks MUST be executed sequentially in numerical order. Each task depends on the completion of all preceding tasks.

Ordem justificada: o domínio e a migração (`PagoEm`) vêm antes do `PagamentoService` (que passa a gravar
a coluna); o `PreListaService` depende de `PagoEm` para ordenar; o controller e o DI fecham o backend;
os testes antes do frontend (contrato verificável); no frontend, tipos/client e o modal antes dos dois
pontos de entrada; a validação final inclui o **smoke local com a migração aplicada** — pré-requisito
obrigatório antes de qualquer push para produção.

## Tasks

### Task 1: SDD — V17 e roadmap

**Objective:** Registrar o valor V17 na vision e a entrada do spec 300 (`pre-listas`) no roadmap, com o grafo de dependências.
**Requirements Covered:** rastreabilidade de FR-001..FR-009
**Design References:** "Design Approach"
**Actions:**
1. `management/vision.md`: adicionar o bloco `V17` com `**Delivered by:** Spec 300 (pre-listas)`.
2. `management/roadmap.md`: adicionar a linha `| 300 | pre-listas | created | V17 |` e a entrada do 300 no grafo de dependências (`300 (pre-listas) [depende de 20, 60, 80, 140, 220, 270, 280, 290; pré-lista de pagos na ordem de pagamento, blocos de 15 + nova coluna Pagamentos.PagoEm (migração aditiva)]`).
3. Criar `management/specs/300-pre-listas/{requirements.md,design.md,task.md}`.
**Validation:**
- [ ] `grep -n "V17" management/vision.md` encontra o bloco.
- [ ] `grep -n "^| 300 | pre-listas |" management/roadmap.md` encontra a linha com `V17`.
- [ ] `grep -n "300 (pre-listas)" management/roadmap.md` encontra a entrada do grafo.
- [ ] `ls management/specs/300-pre-listas` lista os três arquivos.
**Status:** [x] done

### Task 2: Backend — `Pagamento.PagoEm` (domínio, configuração e migração aditiva)

**Objective:** Dar ao `Pagamento` o carimbo de quando foi marcado pago, com migração puramente aditiva.
**Requirements Covered:** FR-001
**Design References:** "`Pagamento.cs` (modificado)", "`PagamentoConfiguration.cs` (modificado)", "`<ts>_AddPagamentoPagoEm.cs` (novo)"
**Actions:**
1. Em `backend/src/CaronaAlvinegra.Domain/Entities/Pagamento.cs`: acrescentar `public DateTime? PagoEm { get; private set; }`; trocar `MarcarPago()` por `MarcarPago(DateTime pagoEmUtc)` (lança `DomainException("A data do pagamento deve ser UTC.")` se `Kind != Utc`; se `Pago` já é `true`, retorna sem alterar `PagoEm`; senão `Pago = true; PagoEm = pagoEmUtc;`); `DesmarcarPago()` passa a zerar `PagoEm = null`.
2. Em `backend/src/CaronaAlvinegra.Infrastructure/Data/Configurations/PagamentoConfiguration.cs`: acrescentar `builder.Property(p => p.PagoEm);` após a linha de `Pago`.
3. Gerar a migração: `dotnet ef migrations add AddPagamentoPagoEm --project backend/src/CaronaAlvinegra.Infrastructure --startup-project backend/src/CaronaAlvinegra.Api` (prefixo da Lição L1). Conferir que o `Up` tem **apenas** `AddColumn<DateTime>(name: "PagoEm", table: "Pagamentos", type: "timestamp with time zone", nullable: true)` e o `Down` apenas `DropColumn` — sem `AlterColumn`, `Sql(...)` ou backfill. O `.Designer.cs` gerado e o `ApplicationDbContextModelSnapshot.cs` atualizado entram no commit.
4. Atualizar **todos** os call sites de `MarcarPago()` (sem parâmetro) para `MarcarPago(new DateTime(2026, 12, 20, 15, 0, 0, DateTimeKind.Utc))` — senão o projeto de testes não compila: `TestFakes.cs` (`CenarioAlocacao.Pagar`), `AlocacaoServiceTests.cs` (~232), `ConvocacaoServiceTests.cs` (~72, ~156, ~246), `GrupoTests.cs` (~109), `PagamentoServiceTests.cs` (~364, ~407, ~409, ~430, ~432, ~454).
**Validation:**
- [ ] `grep -n "PagoEm" backend/src/CaronaAlvinegra.Domain/Entities/Pagamento.cs` encontra a propriedade e as atribuições em `MarcarPago`/`DesmarcarPago`.
- [ ] `grep -n "A data do pagamento deve ser UTC." backend/src/CaronaAlvinegra.Domain/Entities/Pagamento.cs` encontra a validação.
- [ ] `grep -n "PagoEm" backend/src/CaronaAlvinegra.Infrastructure/Data/Configurations/PagamentoConfiguration.cs` encontra o `Property`.
- [ ] A migração gerada contém `AddColumn` de `PagoEm` nullable e nenhum `AlterColumn`/`DropColumn`/`Sql(` no `Up`.
- [ ] `grep -rn "MarcarPago()" backend --include=*.cs` não encontra ocorrências (nenhuma chamada sem argumento).
- [ ] `dotnet build backend/CaronaAlvinegra.sln` (Lição L1) com 0 erros.
**Status:** [x] done

### Task 3: Backend — `PagamentoService` grava e limpa `PagoEm`

**Objective:** Passar o instante UTC do relógio injetado em todos os pontos que marcam pago, preservando o comportamento do Spec 60 e do Spec 290.
**Requirements Covered:** FR-001
**Design References:** "`PagamentoService.cs` (modificado)"
**Actions:**
1. Injetar `TimeProvider relogio` no construtor do `PagamentoService` (último parâmetro, campo `_relogio`), no mesmo padrão do `PainelService`.
2. Em `MarcarPagoAsync`: substituir `pagamento.MarcarPago()` por `pagamento.MarcarPago(_relogio.GetUtcNow().UtcDateTime)` nos dois ramos (novo e existente).
3. Em `MarcarPagoVariosAsync`: calcular `var agora = _relogio.GetUtcNow().UtcDateTime;` antes do `foreach` e usar `pagamento.MarcarPago(agora)` nos dois ramos (todo o lote compartilha o mesmo `PagoEm`).
4. Não alterar `DesmarcarPagoAsync` nem `DesmarcarPagoVariosAsync` (o domínio limpa `PagoEm`).
5. Em `backend/tests/CaronaAlvinegra.Domain.Tests/PagamentoServiceTests.cs`, atualizar `CriarServico` (buscar por `new PagamentoService(`) para passar o relógio como 5º argumento — `new RelogioFixo(new DateTime(2026, 12, 20, 15, 0, 0, DateTimeKind.Utc))` (helper `internal` já existente em `PainelServiceTests.cs`). Sem isso o projeto de testes não compila; as asserções novas de `PagoEm` ficam na Task 6.
**Validation:**
- [ ] `grep -n "MarcarPago(" backend/src/CaronaAlvinegra.Application/Services/PagamentoService.cs` só encontra chamadas com argumento (nenhuma sem parâmetro).
- [ ] `grep -n "TimeProvider relogio" backend/src/CaronaAlvinegra.Application/Services/PagamentoService.cs` encontra o parâmetro.
- [ ] `grep -n "GetUtcNow" backend/src/CaronaAlvinegra.Application/Services/PagamentoService.cs` encontra os dois usos.
- [ ] `dotnet build backend/CaronaAlvinegra.sln` (Lição L1) com 0 erros e 0 avisos.
**Status:** [x] done

### Task 4: Backend — DTO e `PreListaService`

**Objective:** Gerar o texto determinístico da pré-lista (cabeçalho, resumo e blocos `Van k`).
**Requirements Covered:** FR-002
**Design References:** "`PreListaDtos.cs` (novo)", "`PreListaService.cs` (novo)"
**Actions:**
1. Criar `backend/src/CaronaAlvinegra.Application/Dtos/PreListaDtos.cs` com `public record PreListaResponse(string Texto);`.
2. Criar `backend/src/CaronaAlvinegra.Application/Services/PreListaService.cs` exatamente como no design: `GerarAsync(jogoId)` (jogo inexistente → `null`; `P = 0` → `DomainException("Nenhum pagamento marcado neste jogo ainda.")`), ordenação `PagoEm ?? DateTime.MinValue` → `Nome` (pt-BR, `ignoreCase`) → `ParticipanteId`, `V = (P + Van.Capacidade - 1) / Van.Capacidade`, `R = V * Van.Capacidade - P`, cabeçalho de 6 linhas (`PRÉ-LISTA`, `{Codigo} · {Nome}`, `Data:`, `Saída,`, `Embarque: … ✈️`, `Botafogo x …`), resumo com plurais (`1 pago`/`N pagos`, `1 van`/`N vans`, `1 vaga restante`/`N vagas restantes`), blocos `Van {k}` com numeração reiniciando em 1, blocos unidos por `"\n\n"`, **sem rodapé**.
3. Não tocar em `ListaOficialService`.
**Validation:**
- [ ] `grep -n "record PreListaResponse" backend/src/CaronaAlvinegra.Application/Dtos/PreListaDtos.cs` encontra o record.
- [ ] `grep -n "GerarAsync\|PRÉ-LISTA\|vaga restante\|CapacidadeVan = Van.Capacidade" backend/src/CaronaAlvinegra.Application/Services/PreListaService.cs` encontra os quatro.
- [ ] `grep -n "Nenhum pagamento marcado neste jogo ainda." backend/src/CaronaAlvinegra.Application/Services/PreListaService.cs` encontra a mensagem.
- [ ] `git diff --exit-code backend/src/CaronaAlvinegra.Application/Services/ListaOficialService.cs` exit 0.
- [ ] `dotnet build backend/CaronaAlvinegra.sln` (Lição L1) com 0 erros e 0 avisos.
**Status:** [x] done

### Task 5: Backend — controller, rota e injeção

**Objective:** Expor `GET /api/jogos/{jogoId}/pre-lista` autenticado, espelhando o `ListaController`.
**Requirements Covered:** FR-003
**Design References:** "`PreListaController.cs` (novo)", "`Program.cs` (modificado)"
**Actions:**
1. Criar `backend/src/CaronaAlvinegra.Api/Controllers/PreListaController.cs` com `[ApiController]`, `[Authorize]`, `[Route("api/jogos/{jogoId}/pre-lista")]`, `[HttpGet]` retornando `NotFound()` para `null` e `Ok(lista)` caso contrário.
2. Em `backend/src/CaronaAlvinegra.Api/Program.cs`: `builder.Services.AddScoped<PreListaService>();` (depois de `ListaOficialService`).
**Validation:**
- [ ] `grep -n "api/jogos/{jogoId}/pre-lista\|Authorize\|HttpGet" backend/src/CaronaAlvinegra.Api/Controllers/PreListaController.cs` encontra os três.
- [ ] `grep -n "AddScoped<PreListaService>" backend/src/CaronaAlvinegra.Api/Program.cs` encontra o registro.
- [ ] `dotnet build backend/CaronaAlvinegra.sln` (Lição L1) com 0 erros e 0 avisos.
**Status:** [x] done

### Task 6: Backend — testes (`PagoEm`, `PreListaService`, `PagamentoService`)

**Objective:** Cobrir o domínio de `PagoEm`, o texto da pré-lista e a gravação no `PagamentoService` com `TimeProvider` falso.
**Requirements Covered:** FR-009, NFR-001, NFR-004
**Design References:** "`PagamentoTests.cs`", "`PreListaServiceTests.cs`", "`PagamentoServiceTests.cs` (modificado)"
**Actions:**
1. `PagamentoTests` (novo, em `backend/tests/CaronaAlvinegra.Domain.Tests/`): `MarcarPago(utc)` grava `Pago`/`PagoEm`; remarcar mantém o `PagoEm` original; `DesmarcarPago()` zera; remarcar depois grava o novo instante; `Kind != Utc` lança `DomainException`.
2. `PreListaServiceTests` (novo): fakes no padrão do `ListaOficialServiceTests`; casos de FR-009.2 (cabeçalho exato, resumo `P=1/15/16`, blocos `Van 1`/`Van 2` com numeração reiniciando, ordem por `PagoEm`, legado `null` primeiro, empate por nome pt-BR, não pagos fora, `P=0` → `DomainException`, jogo inexistente → `null`). Comparar o texto completo com `@"…"` (verbatim) para travar o template.
3. `PagamentoServiceTests`: usar o `RelogioFixo` (helper já existente em `PainelServiceTests.cs`, construtor `RelogioFixo(DateTime agoraUtc)`) no `CriarServico`; assertar `PagoEm == relogio.GetUtcNow().UtcDateTime` no individual e no lote (todo o lote com o mesmo `PagoEm`) e `PagoEm == null` após desmarcar em lote; preservar os testes existentes.
**Validation:**
- [ ] `dotnet test backend/CaronaAlvinegra.sln` (Lição L1) com 0 falhas e todos os testes novos presentes (`grep -c "\[Fact\]"`).
- [ ] `grep -n "PagoEm" backend/tests/CaronaAlvinegra.Domain.Tests/PagamentoServiceTests.cs` encontra as asserções.
- [ ] `grep -n "Van 2\|vaga restante\|PRÉ-LISTA" backend/tests/CaronaAlvinegra.Domain.Tests/PreListaServiceTests.cs` encontra os cenários.
**Status:** [x] done

### Task 7: Frontend — tipos e client

**Objective:** Tipar a resposta e expor a chamada `gerarPreLista`.
**Requirements Covered:** FR-004
**Design References:** "`types/index.ts` (modificado)", "`api/client.ts` (modificado)"
**Actions:**
1. `frontend/src/types/index.ts`: `export interface PreLista { texto: string; }`.
2. `frontend/src/api/client.ts`: `gerarPreLista(jogoId: string): Promise<PreLista>` via `api.get<PreLista>(\`/api/jogos/${jogoId}/pre-lista\`)`.
**Validation:**
- [ ] `grep -n "interface PreLista" frontend/src/types/index.ts` encontra a interface.
- [ ] `grep -n "gerarPreLista" frontend/src/api/client.ts` encontra a função com a rota `/pre-lista`.
**Status:** [x] done

### Task 8: Frontend — `ModalPreLista` e CSS do modal

**Objective:** Entregar o modal com o texto gerado, estados de carregamento/erro e o botão Copiar.
**Requirements Covered:** FR-005, FR-008
**Design References:** "`ModalPreLista.tsx` (novo)", "`index.css` (modificado)"
**Actions:**
1. Criar `frontend/src/components/ModalPreLista.tsx` com props `{ jogoId: string | null; onFechar: () => void }`, busca ao abrir (com guarda de sequência — `sequencia.current` incrementado no cleanup do efeito), `Escape` + foco no `Fechar` (padrão do `FolhaMais`), `role="dialog"`/`aria-modal`, `<pre className="lista">{texto}</pre>`, `Copiar` (com a mensagem de falha idêntica à da `ListaPage`) e `.aviso` "Pré-lista copiada.". Botões `Fechar`/`Copiar` **sem ícone** (não usar `Icone`).
2. Em `frontend/src/index.css`, acrescentar o bloco `/* ---------- Modal da pré-lista ---------- */` com `.modal-fundo`, `.modal`, `.modal-topo`, `.modal .lista` e `.modal .acoes` exatamente como no design — **sem** alterar regras existentes.
**Validation:**
- [ ] `grep -n "modal-fundo\|role=\"dialog\"\|gerarPreLista\|Pré-lista copiada." frontend/src/components/ModalPreLista.tsx` encontra os quatro.
- [ ] `grep -n "Modal da pré-lista\|\.modal-fundo\|\.modal-topo" frontend/src/index.css` encontra o bloco novo.
- [ ] `git diff --stat frontend/src/index.css` mostra apenas adições no bloco novo.
- [ ] `npm run build` em `frontend/` exit 0.
**Status:** [x] done

### Task 9: Frontend — botão no Início (próximo jogo) e nas ações de Jogos

**Objective:** Abrir o modal a partir das duas telas pedidas.
**Requirements Covered:** FR-006, FR-007
**Design References:** "`InicioPage.tsx` (modificado)", "`JogosPage.tsx` (modificado)"
**Actions:**
1. `frontend/src/pages/InicioPage.tsx`: estado `jogoPreLista` (`useState<string | null>(null)`), botão `Pré-lista` com `className="botao-link"` no `<div className="acoes">` do `Heroi`, **entre** `Alocação` e `Lista oficial`, e `<ModalPreLista jogoId={jogoPreLista} onFechar={…} />` no fim do JSX.
2. `frontend/src/pages/JogosPage.tsx`: mesmo estado, botão `Pré-lista` no `<div className="acoes">` da linha **depois** de `Participantes` e antes de `Ver vans`, e `<ModalPreLista … />` no fim do JSX.
**Validation:**
- [ ] `grep -n "Pré-lista\|ModalPreLista\|jogoPreLista" frontend/src/pages/InicioPage.tsx` encontra os três.
- [ ] `grep -n "Pré-lista\|ModalPreLista\|jogoPreLista" frontend/src/pages/JogosPage.tsx` encontra os três.
- [ ] `npm run build` em `frontend/` exit 0.
**Status:** [x] done

### Task 10: Validação final — builds, testes, CSS, smoke local com a migração

**Objective:** Fechar os NFRs e provar a migração + a feature no Docker Desktop antes de qualquer push.
**Requirements Covered:** FR-001..FR-009, NFR-001..NFR-005
**Design References:** "Testing Strategy", "Migration / Rollback"
**Actions:**
1. Rodar `dotnet build` e `dotnet test` em `backend/CaronaAlvinegra.sln` com o prefixo da Lição L1 (`MSBUILDDISABLENODEREUSE=1`): 0 erros, 0 avisos, 0 falhas.
2. Rodar `npm run build` em `frontend/` e medir `frontend/dist/assets/*.css` (`wc -c` e `gzip -c … | wc -c`): **≤ 28.672** e **≤ 7.168** (NFR-003).
3. **Smoke local (obrigatório antes do push):** `docker compose up -d --build backend frontend`; conferir nos logs do backend a migração `AddPagamentoPagoEm` aplicada e no banco `SELECT "PagoEm" FROM "Pagamentos" LIMIT 5;`; login com o `.env` local; marcar 2 pagamentos com **mais de 1 s de diferença** e conferir a ordem no modal (Início e Jogos); copiar; desmarcar e remarcar um e ver a ordem mudar; conferir `P=15`/`P=16` (blocos e resumo) e o `400` com zero pagamentos; conferir viewport ≤ 640px.
4. Conferir que `git diff --exit-code frontend/src/index.css` só tem o bloco novo e que `ListaOficialService`/`ListaController`/`ListaPage` não mudaram.
5. Registrar o resultado do smoke no relatório do spec (sem commitar segredos).
**Validation:**
- [ ] `dotnet build` (Lição L1) 0 erros e 0 avisos; `dotnet test` (Lição L1) 0 falhas.
- [ ] `npm run build` exit 0.
- [ ] `wc -c frontend/dist/assets/*.css` ≤ 28.672 e `gzip -c … | wc -c` ≤ 7.168.
- [ ] `docker compose ps` com backend/frontend `Up` e a migração `AddPagamentoPagoEm` aplicada no Postgres local.
- [ ] Roteiro manual do passo 3 aprovado (ordem por pagamento, blocos de 15, resumo, 400 sem pagamentos, cópia).
- [ ] `git diff --exit-code backend/src/CaronaAlvinegra.Application/Services/ListaOficialService.cs backend/src/CaronaAlvinegra.Api/Controllers/ListaController.cs frontend/src/pages/ListaPage.tsx` exit 0.
**Status:** [x] done

## Registro do smoke test (2026-12-22, local)

- `dotnet build backend/CaronaAlvinegra.sln` (Lição L1): **0 erros / 0 avisos**; `dotnet test`: **313 aprovados, 0 falhas** (16 novos: 6 `PagamentoTests` + 10 `PreListaServiceTests`).
- `npm run build` (frontend): exit 0; CSS `dist/assets/index-BIMHJZmz.css` = **26.800 bytes** minificado / **5.969 bytes** gzip (limites 28.672 / 7.168).
- `docker compose up -d --build backend frontend`: imagens reconstruídas; a migração `20261222002419_AddPagamentoPagoEm` aparece em `__EFMigrationsHistory` e a coluna `Pagamentos.PagoEm` existe (`timestamp with time zone NULL`).
- Smoke pela porta 80 (nginx → backend local), num jogo temporário criado e removido no fim (`DELETE` → 204):
  - `GET /api/jogos/{id}/pre-lista` com **0 pagos** → `400 {"message":"Nenhum pagamento marcado neste jogo ainda."}`;
  - 2 pagos marcados com **1,3 s** de intervalo → `2 pagos · 1 van · 13 vagas restantes`, na ordem de pagamento (`1- ✅ Rafael Fonseca`, `2- ✅ Murilo Macedo`);
  - 16 pagos → `16 pagos · 2 vans · 14 vagas restantes`, blocos `Van 1` (15) e `Van 2` (`1- ✅ Thiago Pereira`);
  - 15 pagos → `15 pagos · 1 van · 0 vagas restantes`;
  - desmarcar + esperar 1,3 s + remarcar → o remarcado vira o último (`Van 2`, `1- ✅ Lucas Almeida`);
  - desmarcar todos → `400` novamente.
- Bundle servido pelo container contém o modal (`Pré-lista copiada.` presente em `assets/index-*.js`).
- `ListaOficialService`, `ListaController` e `ListaPage` sem alteração (`git diff --exit-code` = 0).
