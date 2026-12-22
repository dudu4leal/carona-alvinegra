<!-- PIPELINE-CONTRACT: Task completion is determined by "**Status:** [x] done" at the end of each "### Task N" section.
     Checkboxes "- [ ]" under "**Validation:**" are human verification guides — the pipeline ignores them completely.
     To mark a task as done, add "**Status:** [x] done". To mark it as pending, use "**Status:** [ ] pending". -->
# Spec 290: Ações em lote — marcar e desmarcar todos — Implementation Tasks

## Task Order

Tasks MUST be executed sequentially in numerical order. Each task depends on the completion of all preceding tasks.

Ordem justificada: DTOs e serviços do backend antes dos controllers e dos testes; testes antes do
frontend (contrato verificável); no frontend, tipos/client/plural antes das duas páginas; build,
testes, orçamento de CSS e diffs fecham no fim. **Pré-requisito externo:** o Spec 280
(`busca-e-ordenacao-nas-listas`) deve estar implementado antes das Tasks 8, 9 e 10 (as páginas usam
`visiveis` e `CampoBusca` do 280).

## Tasks

### Task 1: SDD — V16 e roadmap

**Objective:** Registrar o valor V16 na vision e a entrada do spec 290 (`marcar-e-desmarcar-todos`) no roadmap, com o grafo de dependências.
**Requirements Covered:** rastreabilidade de FR-001..FR-008
**Design References:** "Design Approach"
**Actions:**
1. `management/vision.md`: adicionar o bloco `V16` com `**Delivered by:** Spec 290 (marcar-e-desmarcar-todos)`.
2. `management/roadmap.md`: adicionar a linha `| 290 | marcar-e-desmarcar-todos | created | V16 |` e a entrada do 290 no grafo de dependências.
3. Criar `management/specs/290-marcar-e-desmarcar-todos/{requirements.md,design.md,task.md}`.
**Validation:**
- [ ] `grep -n "V16" management/vision.md` encontra o bloco.
- [ ] `grep -n "^| 290 | marcar-e-desmarcar-todos |" management/roadmap.md` encontra a linha com `V16`.
- [ ] `grep -n "290 (marcar-e-desmarcar-todos)" management/roadmap.md` encontra a entrada do grafo.
- [ ] `ls management/specs/290-marcar-e-desmarcar-todos` lista os três arquivos.
**Status:** [x] done

### Task 2: Backend — desconvocação em lote (`RemoverVariosAsync` + helper de cascata)

**Objective:** Entregar DTOs e o caso de uso de desconvocar participantes em lote no `ConvocacaoService`, com a cascata de remoção em um helper único.
**Requirements Covered:** FR-001
**Design References:** "`ConvocacaoDtos.cs` (modificado)", "`ConvocacaoService.cs` (modificado)"
**Actions:**
1. Em `backend/src/CaronaAlvinegra.Application/Dtos/ConvocacaoDtos.cs`, acrescentar `RemoverParticipantesRequest` e `RemoverParticipantesResponse` exatamente como no design.
2. Em `backend/src/CaronaAlvinegra.Application/Services/ConvocacaoService.cs`, extrair o helper síncrono `RemoverRegistros(ParticipanteJogo, Pagamento?, CheckinEmbarque?)` (remove convocação + pagamento se recebido + checkin se recebido) e fazer `RemoverAsync` usá-lo (buscando pagamento e checkin do par como hoje), mantendo o comportamento atual (pago lança `DomainException`).
3. Acrescentar `RemoverVariosAsync(Guid jogoId, List<Guid> participanteIds)` exatamente como no design (jogo inexistente → `null`; ids vazios/nulos → `DomainException("Informe ao menos um participante.")`; não convocado ignorado; pago mantido em `MantidosPorPago`; não pago removido + contado; pagamentos e checkins do jogo lidos uma vez cada com `GetByJogoAsync`, sem busca de checkin por item; um único `SaveChangesAsync`; retorna `RemoverParticipantesResponse`).
**Validation:**
- [ ] `grep -n "record RemoverParticipantesRequest\|record RemoverParticipantesResponse" backend/src/CaronaAlvinegra.Application/Dtos/ConvocacaoDtos.cs` encontra os dois.
- [ ] `grep -n "RemoverVariosAsync\|RemoverRegistros" backend/src/CaronaAlvinegra.Application/Services/ConvocacaoService.cs` encontra a declaração pública e o helper.
- [ ] `grep -n "Não é possível remover um participante que já pagou." backend/src/CaronaAlvinegra.Application/Services/ConvocacaoService.cs` continua encontrando a mensagem no `RemoverAsync`.
- [ ] `dotnet build backend/CaronaAlvinegra.sln` (com as variáveis da Lição L1) conclui com 0 erros e 0 avisos.
**Status:** [x] done

### Task 3: Backend — marcação e desmarcação de pagamentos em lote

**Objective:** Entregar DTOs e os casos de uso `MarcarPagoVariosAsync` e `DesmarcarPagoVariosAsync` no `PagamentoService`.
**Requirements Covered:** FR-002, FR-003
**Design References:** "`PagamentoDtos.cs` (modificado)", "`PagamentoService.cs` (modificado)"
**Actions:**
1. Em `backend/src/CaronaAlvinegra.Application/Dtos/PagamentoDtos.cs`, acrescentar `MarcarPagamentosRequest`, `MarcarPagamentosResponse`, `DesmarcarPagamentosRequest` e `DesmarcarPagamentosResponse` exatamente como no design.
2. Em `backend/src/CaronaAlvinegra.Application/Services/PagamentoService.cs`, acrescentar `MarcarPagoVariosAsync` (jogo → `null`; ids vazios → `DomainException`; participante inexistente → 400 `Participante não encontrado.`; não convocado → 400 `Participante não está convocado para este jogo.`; cria/atualiza `Pagamento` pago para cada id; um `SaveChangesAsync`; retorna `Marcados = ids.Count`).
3. Acrescentar `DesmarcarPagoVariosAsync` (jogo → `null`; ids vazios → `DomainException`; só `Pago == true` vira `false` e conta em `Desmarcados`; `SaveChangesAsync` apenas quando `Desmarcados > 0`; `ReembolsoDevido = Desmarcados > 0 && DateTime.UtcNow <= momentoJogoUtc.AddHours(-48)` com a fórmula de `DesmarcarPagoAsync`).
**Validation:**
- [ ] `grep -n "record MarcarPagamentosRequest\|record MarcarPagamentosResponse\|record DesmarcarPagamentosRequest\|record DesmarcarPagamentosResponse" backend/src/CaronaAlvinegra.Application/Dtos/PagamentoDtos.cs` encontra os quatro.
- [ ] `grep -n "MarcarPagoVariosAsync\|DesmarcarPagoVariosAsync" backend/src/CaronaAlvinegra.Application/Services/PagamentoService.cs` encontra as duas declarações.
- [ ] `grep -n "Participante não está convocado para este jogo." backend/src/CaronaAlvinegra.Application/Services/PagamentoService.cs` encontra a mensagem nas duas validações (individual e lote).
- [ ] `grep -n "DateTime.UtcNow <= momentoJogoUtc.AddHours(-48)" backend/src/CaronaAlvinegra.Application/Services/PagamentoService.cs` retorna 2 ocorrências.
- [ ] `dotnet build backend/CaronaAlvinegra.sln` (Lição L1) conclui com 0 erros e 0 avisos.
**Status:** [x] done

### Task 4: Backend — endpoints em lote nos controllers

**Objective:** Expor as três operações em lote com as rotas literais, sem alterar as actions existentes.
**Requirements Covered:** FR-001, FR-002, FR-003, FR-008
**Design References:** "`JogoParticipantesController.cs` (modificado)", "`PagamentosController.cs` (modificado)"
**Actions:**
1. `backend/src/CaronaAlvinegra.Api/Controllers/JogoParticipantesController.cs`: acrescentar `[HttpPost("remover")] RemoverVarios(Guid jogoId, [FromBody] RemoverParticipantesRequest request)` → `null` vira `NotFound()`, senão `Ok(resultado)`.
2. `backend/src/CaronaAlvinegra.Api/Controllers/PagamentosController.cs`: acrescentar `[HttpPost("marcar-pago")] MarcarPagoVarios(...)` e `[HttpPost("desmarcar-pago")] DesmarcarPagoVarios(...)` com o mesmo padrão `null → NotFound() / Ok(resultado)`.
**Validation:**
- [ ] `grep -n "HttpPost(\"remover\")" backend/src/CaronaAlvinegra.Api/Controllers/JogoParticipantesController.cs` encontra 1 ocorrência.
- [ ] `grep -n "HttpPost(\"marcar-pago\")\|HttpPost(\"desmarcar-pago\")" backend/src/CaronaAlvinegra.Api/Controllers/PagamentosController.cs` encontra 2 ocorrências (rotas de lote, sem `{participanteId}`).
- [ ] `grep -n "HttpDelete\|HttpPost\|HttpGet" backend/src/CaronaAlvinegra.Api/Controllers/JogoParticipantesController.cs backend/src/CaronaAlvinegra.Api/Controllers/PagamentosController.cs` continua listando as 3 actions originais em cada controller além das novas.
- [ ] `dotnet build backend/CaronaAlvinegra.sln` (Lição L1) conclui com 0 erros e 0 avisos.
**Status:** [x] done

### Task 5: Backend — testes de desconvocação em lote

**Objective:** Cobrir `RemoverVariosAsync` com os 4 casos do design, sem alterar os testes existentes.
**Requirements Covered:** FR-001, NFR-001, NFR-005
**Design References:** "`ConvocacaoServiceTests.cs` (modificado)"
**Actions:**
1. Acrescentar ao fim de `backend/tests/CaronaAlvinegra.Domain.Tests/ConvocacaoServiceTests.cs` os testes 1 a 4 da tabela do design: `RemoverVariosAsync_JogoInexistente_RetornaNull`, `RemoverVariosAsync_ListaVazia_LancaDomainException`, `RemoverVariosAsync_RemoveNaoPagos_EPreservaPago`, `RemoverVariosAsync_IgnoraNaoConvocadoERepetidos`.
2. Reutilizar os helpers existentes (`CriarServico()`, `CriarJogo`, `CriarParticipante`) e os fakes de `TestFakes.cs`; não alterar `TestFakes.cs` nem os testes existentes.
**Validation:**
- [ ] `grep -n "RemoverVariosAsync_" backend/tests/CaronaAlvinegra.Domain.Tests/ConvocacaoServiceTests.cs` encontra 4 testes.
- [ ] `dotnet test backend/CaronaAlvinegra.sln` (Lição L1) conclui com 0 falhas.
**Status:** [x] done

### Task 6: Backend — testes de pagamentos em lote

**Objective:** Ajustar a fixture local do `PagamentoServiceTests` e cobrir `MarcarPagoVariosAsync`/`DesmarcarPagoVariosAsync` com os 12 casos do design.
**Requirements Covered:** FR-002, FR-003, NFR-001, NFR-005
**Design References:** "`PagamentoServiceTests.cs` (modificado)"
**Actions:**
1. No fake privado `FakeParticipanteJogoRepository` do arquivo, acrescentar `Convocados` e fazer `GetParticipanteIdsAsync` devolver `Convocados.ToList()` (manter `Convocado`/`ExistsAsync`).
2. Em `CriarServico`, devolver o fake de convocação como 5º elemento e ajustar as 10 chamadas existentes acrescentando `, _` na 5ª posição (as 12 chamadas novas já desconstroem 5 elementos; nenhuma asserção muda).
3. Acrescentar os testes 5 a 16 da tabela do design (4 de `MarcarPagoVariosAsync` de erro, 2 de `MarcarPagoVariosAsync` de sucesso/idempotência, 2 de `DesmarcarPagoVariosAsync` de erro, 4 de `DesmarcarPagoVariosAsync` de reembolso/ignorados).
**Validation:**
- [ ] `grep -c "Async_" backend/tests/CaronaAlvinegra.Domain.Tests/PagamentoServiceTests.cs` retorna 22 (10 existentes + 12 novos).
- [ ] `grep -n "Convocados" backend/tests/CaronaAlvinegra.Domain.Tests/PagamentoServiceTests.cs` encontra o campo no fake e os usos nos testes novos.
- [ ] `grep -c "CriarServico(" backend/tests/CaronaAlvinegra.Domain.Tests/PagamentoServiceTests.cs` retorna 23 (1 declaração + 10 chamadas existentes + 12 chamadas novas) e `grep -c "= CriarServico" backend/tests/CaronaAlvinegra.Domain.Tests/PagamentoServiceTests.cs` retorna 22.
- [ ] `dotnet test backend/CaronaAlvinegra.sln` (Lição L1) conclui com 0 falhas.
**Status:** [x] done

### Task 7: Frontend — tipos, client e `lib/plural.ts`

**Objective:** Preparar o contrato tipado e as chamadas das três rotas em lote, além do helper de plural.
**Requirements Covered:** FR-004
**Design References:** "`types/index.ts` (modificado)", "`api/client.ts` (modificado)", "`lib/plural.ts` (novo)"
**Actions:**
1. `frontend/src/types/index.ts`: acrescentar `ParticipantesLoteRequest`, `RemoverParticipantesResponse`, `MarcarPagamentosResponse`, `DesmarcarPagamentosResponse`.
2. `frontend/src/api/client.ts`: importar os novos tipos e acrescentar `removerParticipantes`, `marcarPagamentos`, `desmarcarPagamentos` (rotas exatas do design).
3. Criar `frontend/src/lib/plural.ts` com `plural(n, singular, plural)`.
**Validation:**
- [ ] `grep -n "ParticipantesLoteRequest\|RemoverParticipantesResponse\|MarcarPagamentosResponse\|DesmarcarPagamentosResponse" frontend/src/types/index.ts frontend/src/api/client.ts` encontra os quatro tipos no `types` e no `client`.
- [ ] `grep -n "export function removerParticipantes\|export function marcarPagamentos\|export function desmarcarPagamentos" frontend/src/api/client.ts` retorna 3 linhas.
- [ ] `grep -n "export function plural" frontend/src/lib/plural.ts` retorna 1 linha.
- [ ] `npm run build` em `frontend/` conclui com exit 0.
**Status:** [x] done

### Task 8: Frontend — `/jogos/:id/participantes` (marcar/desmarcar todos)

**Objective:** Adicionar os botões `Marcar todos`/`Desmarcar todos` na tela de convocação, operando sobre `visiveis` (Spec 280), com confirmação, uma chamada por ação, reload e aviso.
**Requirements Covered:** FR-005, FR-007
**Design References:** "`JogoParticipantesPage.tsx` (modificado)"
**Actions:**
1. Importar `removerParticipantes` e `plural`; adicionar o estado `aviso`.
2. Derivar `aMarcar`, `aDesmarcar` e `pagosVisiveis` com `useMemo` sobre `visiveis`/`convocadoPorId`.
3. Implementar `marcarTodos` (confirmação `Convocar os N participantes visíveis?` → `convocarParticipantes` → `carregar()` → aviso `plural(...)`) e `desmarcarTodos` (confirmação base + sufixo de pagos → `removerParticipantes` → `carregar()` → aviso com `removidos`/`mantidosPorPago`) exatamente como no design.
4. Acrescentar `setAviso('')` no início de `alternar`; renderizar os dois botões dentro do `.formulario` (após `Voltar`) e `{aviso && <p className="aviso">{aviso}</p>}` após o `.formulario`.
**Validation:**
- [ ] `grep -n "Marcar todos (\|Desmarcar todos (" frontend/src/pages/JogoParticipantesPage.tsx` encontra as duas labels.
- [ ] `grep -n "removerParticipantes\|window.confirm\|plural(" frontend/src/pages/JogoParticipantesPage.tsx` encontra os três.
- [ ] `grep -n "aMarcar\|aDesmarcar\|pagosVisiveis" frontend/src/pages/JogoParticipantesPage.tsx` encontra os três derivados.
- [ ] `npm run build` em `frontend/` conclui com exit 0.
**Status:** [x] done

### Task 9: Frontend — `/pagamentos` (marcar/desmarcar todos)

**Objective:** Adicionar os botões `Marcar todos`/`Desmarcar todos` na tela de pagamentos, operando sobre `visiveis` (Spec 280), com confirmação, uma chamada por ação, reload e aviso (incluindo reembolso).
**Requirements Covered:** FR-006, FR-007
**Design References:** "`PagamentosPage.tsx` (modificado)"
**Actions:**
1. Importar `useMemo`, `marcarPagamentos`, `desmarcarPagamentos` e `plural`.
2. Adicionar `pagoDe(convocado)` e derivar `aMarcar`/`aDesmarcar` com `useMemo` (`[visiveis, pagamentos, convocados]`).
3. Implementar `marcarTodos` (confirmação `Marcar os N pagamentos visíveis?` → `marcarPagamentos` → `carregarJogo` → aviso `N pagamentos marcados.`) e `desmarcarTodos` (confirmação `Desmarcar os M pagamentos visíveis?` → `desmarcarPagamentos` → `carregarJogo` → aviso `...: reembolso devido.`/`...: sem reembolso.`).
4. Renderizar os botões dentro do `.formulario` do `Jogo` (após o `</label>`), condicionalmente a `jogoId && !carregando && convocados.length > 0`, exatamente como no design.
**Validation:**
- [ ] `grep -n "Marcar todos (\|Desmarcar todos (" frontend/src/pages/PagamentosPage.tsx` encontra as duas labels.
- [ ] `grep -n "marcarPagamentos\|desmarcarPagamentos\|pagoDe\|plural(" frontend/src/pages/PagamentosPage.tsx` encontra os quatro.
- [ ] `grep -n "reembolso devido" frontend/src/pages/PagamentosPage.tsx` encontra a mensagem no aviso do lote (além do aviso individual existente).
- [ ] `npm run build` em `frontend/` conclui com exit 0.
**Status:** [x] done

### Task 10: Validação final — builds, testes, orçamento de CSS, diffs e roteiro manual

**Objective:** Fechar os NFRs e o roteiro manual da spec: backend compila e testa (16 testes novos), frontend compila, CSS inalterado, domínio/infra intactos e smoke funcional das duas telas.
**Requirements Covered:** FR-007, FR-008, NFR-001, NFR-002, NFR-003, NFR-004, NFR-005
**Design References:** "Testing Strategy"
**Actions:**
1. Rodar `dotnet build` e `dotnet test` em `backend/CaronaAlvinegra.sln` com o prefixo de ambiente da Lição L1 (`MSBUILDDISABLENODEREUSE=1`); confirmar 0 erros, 0 avisos e 0 falhas.
2. Rodar `npm run build` em `frontend/` e medir `frontend/dist/assets/*.css` (`wc -c` e `gzip -c … | wc -c`) — ≤ 26.624 e ≤ 6.144.
3. Conferir `git diff --exit-code frontend/src/index.css frontend/package.json backend/src/CaronaAlvinegra.Domain backend/src/CaronaAlvinegra.Infrastructure` (exit 0).
4. Executar o roteiro manual da "Testing Strategy" (itens 11 a 16): `Marcar todos` e `Desmarcar todos` nas duas telas, com busca ativa e sem busca, com convocado pago, cancelamento de confirmação e viewport ≤ 640px.
5. Conferir os `grep`s dos itens 3 a 10 da "Testing Strategy".
**Validation:**
- [ ] `dotnet build backend/CaronaAlvinegra.sln` (Lição L1) com 0 erros e 0 avisos.
- [ ] `dotnet test backend/CaronaAlvinegra.sln` (Lição L1) com 0 falhas, incluindo os 16 testes novos.
- [ ] `npm run build` em `frontend/` exit 0.
- [ ] `wc -c frontend/dist/assets/*.css` ≤ 26.624 e `gzip -c frontend/dist/assets/*.css | wc -c` ≤ 6.144.
- [ ] `git diff --exit-code frontend/src/index.css frontend/package.json backend/src/CaronaAlvinegra.Domain backend/src/CaronaAlvinegra.Infrastructure` exit 0.
- [ ] Roteiro manual (itens 11 a 16 da "Testing Strategy") aprovado.
**Status:** [x] done
