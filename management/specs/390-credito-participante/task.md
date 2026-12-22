<!-- PIPELINE-CONTRACT: Task completion is determined by "**Status:** [x] done" at the end of each "### Task N" section.
     Checkboxes "- [ ]" under "**Validation:**" are human verification guides — the pipeline ignores them completely.
     To mark a task as done, add "**Status:** [x] done". To mark it as pending, use "**Status:** [ ] pending". -->
# Spec 390: Crédito do participante (1 crédito = 1 viagem) — Implementation Tasks

## Task Order

Tasks MUST be executed sequentially in numerical order. Each task depends on the completion of all preceding tasks.

Ordem justificada: o spec/roadmap primeiro (rastreabilidade); depois o backend na ordem que mantém o
build verde (domínio + testes de domínio; persistência/migração/repositório; os dois serviços novos
com os DTOs; depois os ajustes nos serviços existentes — pagamento, convocação — e os controllers com
o DI; o financeiro em seguida, porque depende do repositório de créditos; o Biriba; e os testes que
exercitam tudo); no frontend, primeiro a base (tipos, client, modal) e depois as telas do jogo
(convocação/pagamentos/participante), por fim o financeiro e o chat; e a validação final com build,
testes, CSS, migração local e smoke.

## Tasks

### Task 1: SDD — V26, roadmap e docs do spec

**Objective:** Registrar o valor V26 na vision, a entrada do spec 390 (`credito-participante`) no roadmap com o grafo e os três documentos do spec.
**Requirements Covered:** rastreabilidade de FR-001..FR-015
**Design References:** "Design Approach"
**Actions:**
1. `management/vision.md`: bloco `V26` com `**Delivered by:** Spec 390 (credito-participante)`.
2. `management/roadmap.md`: linha `| 390 | credito-participante | created | V26 |` (o `/spec-verify` promove para `verified`) e entrada no grafo (`390 (credito-participante) [...]`).
3. Criar `management/specs/390-credito-participante/{requirements.md,design.md,task.md}`.
**Validation:**
- [ ] `grep -n "V26" management/vision.md` encontra o bloco.
- [ ] `grep -n "^| 390 | credito-participante |" management/roadmap.md` encontra a linha com `V26`.
- [ ] `grep -n "390 (credito-participante)" management/roadmap.md` encontra a entrada do grafo.
- [ ] `ls management/specs/390-credito-participante` lista os três arquivos.
**Status:** [x] done

### Task 2: Backend — domínio (`CreditoParticipante`, `OrigemPagamento`, `Pagamento.Origem`) e testes de domínio

**Objective:** O crédito de uma viagem e a origem do pagamento existem no domínio com validações exatas; os testes de domínio cobrem o ciclo de vida.
**Requirements Covered:** FR-001, FR-002, FR-015 (domínio)
**Design References:** "`OrigemPagamento.cs`", "`CreditoParticipante.cs`", "`Pagamento.cs`"
**Actions:**
1. Criar `backend/src/CaronaAlvinegra.Domain/Enums/OrigemPagamento.cs`.
2. Criar `backend/src/CaronaAlvinegra.Domain/Entities/CreditoParticipante.cs` (`Disponivel`, `Usar`, `Liberar`, validações com mensagens exatas).
3. `Pagamento.cs`: `Origem` (default `Dinheiro`), `MarcarPagoComCredito` (idempotente no crédito, recusa pago em dinheiro), `DesmarcarPago` volta a `Dinheiro`.
4. Criar `CreditoParticipanteTests.cs` e atualizar `PagamentoTests.cs` (conforme FR-015).
**Validation:**
- [ ] `grep -n "enum OrigemPagamento" backend/src/CaronaAlvinegra.Domain/Enums/OrigemPagamento.cs` encontra o enum.
- [ ] `grep -n "Disponivel => JogoUsoId is null" backend/src/CaronaAlvinegra.Domain/Entities/CreditoParticipante.cs` encontra a propriedade.
- [ ] `grep -n "MarcarPagoComCredito" backend/src/CaronaAlvinegra.Domain/Entities/Pagamento.cs` encontra o método.
- [ ] `dotnet build backend/CaronaAlvinegra.sln` (Lição L1) com 0 erros e 0 avisos; os testes novos de domínio passando.
**Status:** [x] done

### Task 3: Backend — persistência, `ApplicationDbContext`, migração `AddCreditosParticipante` e repositório

**Objective:** A tabela `CreditosParticipante` e a coluna `Pagamentos.Origem` existem (migração aditiva) e o repositório lê/grava com ordenação determinística.
**Requirements Covered:** FR-003, FR-004
**Design References:** "`CreditoParticipanteConfiguration.cs`", "`PagamentoConfiguration.cs`", "`<ts>_AddCreditosParticipante.cs`", "`ICreditoParticipanteRepository.cs`", "`CreditoParticipanteRepository.cs`"
**Actions:**
1. Criar `CreditoParticipanteConfiguration.cs` (tabela, `Ignore(Disponivel)`, FKs `Cascade`/`SetNull`/`SetNull`, 2 índices únicos).
2. `PagamentoConfiguration.cs`: `Origem` `HasConversion<string>().HasMaxLength(20).IsRequired().HasDefaultValue(Dinheiro)`.
3. `ApplicationDbContext`: `CreditosParticipante`.
4. Criar `ICreditoParticipanteRepository` e `CreditoParticipanteRepository` (7 leituras/contagens + `Add`/`Update`/`Remove`/`SaveChangesAsync`; ordenações por `CriadoEm` e `Id`).
5. Gerar a migração `AddCreditosParticipante` (Lição L1): `CreateTable` + FKs + índices únicos + `AddColumn Origem` NOT NULL com default `"Dinheiro"`; `Down` inverso; sem `Sql(...)`; conferir `.Designer.cs` e snapshot.
**Validation:**
- [ ] `grep -n "CreditosParticipante" backend/src/CaronaAlvinegra.Infrastructure/Migrations/*_AddCreditosParticipante.cs` encontra a tabela.
- [ ] `grep -n "\"Origem\"" backend/src/CaronaAlvinegra.Infrastructure/Migrations/*_AddCreditosParticipante.cs` encontra a coluna.
- [ ] `grep -n "DbSet<CreditoParticipante>" backend/src/CaronaAlvinegra.Infrastructure/Data/ApplicationDbContext.cs` encontra o DbSet.
- [ ] `grep -n "Sql(" backend/src/CaronaAlvinegra.Infrastructure/Migrations/*_AddCreditosParticipante.cs` não encontra nada; `dotnet build` (Lição L1) 0 erros / 0 avisos.
**Status:** [x] done

### Task 4: Backend — `CancelamentoService`, `CreditoService` e DTOs de crédito

**Objective:** Cancelar a participação (com a decisão do dinheiro) e usar/cancelar/consultar crédito estão implementados.
**Requirements Covered:** FR-005, FR-006, FR-008, FR-012 (texto)
**Design References:** "`CreditoDtos.cs`", "`CancelamentoService.cs`", "`CreditoService.cs`"
**Actions:**
1. Criar `Application/Dtos/CreditoDtos.cs` (os seis records do design).
2. Criar `Application/Services/CancelamentoService.cs` (`CancelarAsync` na ordem exata do design).
3. Criar `Application/Services/CreditoService.cs` (`UsarAsync`, `CancelarCreditoAsync`, `ListarDoParticipanteAsync`, `ListarDisponiveisAsync`, `FormatarTexto`, helpers).
**Validation:**
- [ ] `grep -n "CancelarAsync" backend/src/CaronaAlvinegra.Application/Services/CancelamentoService.cs` encontra o método.
- [ ] `grep -n "UsarAsync\|CancelarCreditoAsync\|ListarDoParticipanteAsync\|ListarDisponiveisAsync\|FormatarTexto" backend/src/CaronaAlvinegra.Application/Services/CreditoService.cs` encontra os cinco.
- [ ] `grep -n "jogo.GarantirAberto();" backend/src/CaronaAlvinegra.Application/Services/CancelamentoService.cs backend/src/CaronaAlvinegra.Application/Services/CreditoService.cs` encontra os dois.
- [ ] `dotnet build backend/CaronaAlvinegra.sln` (Lição L1) com 0 erros e 0 avisos.
**Status:** [x] done

### Task 5: Backend — `PagamentoService`, `ConvocacaoService`, controllers e DI

**Objective:** Desmarcar pagamento com crédito devolve o crédito, a convocação expõe o crédito e os endpoints respondem o contrato.
**Requirements Covered:** FR-007, FR-009, FR-010
**Design References:** "`PagamentoService.cs`", "`ConvocacaoService.cs`", "`ConvocacaoDtos.cs`/`PagamentoDtos.cs`", "Controllers e `Program.cs`"
**Actions:**
1. `PagamentoService`: injeta `ICreditoParticipanteRepository`; `LiberarCreditoAsync` no desmarcar individual e no lote; `ParaResponse` devolve `PagoComCredito`.
2. `ConvocacaoService`: injeta `ICreditoParticipanteRepository`; `ListarAsync` preenche `CreditosDisponiveis` e `PagoComCredito`.
3. `ConvocacaoDtos.ConvocadoResponse` ganha `CreditosDisponiveis` e `PagoComCredito`; `PagamentoDtos.PagamentoResponse` ganha `PagoComCredito`.
4. `JogoParticipantesController` (`POST {participanteId}/cancelar`), `PagamentosController` (`POST {participanteId}/usar-credito`), `CreditosController` (`DELETE {creditoId}`) e `ParticipantesController` (`GET {id}/credito`).
5. `Program.cs`: registrar `ICreditoParticipanteRepository`, `CancelamentoService` e `CreditoService`.
**Validation:**
- [ ] `grep -n "cancelar" backend/src/CaronaAlvinegra.Api/Controllers/JogoParticipantesController.cs` e `grep -n "usar-credito" backend/src/CaronaAlvinegra.Api/Controllers/PagamentosController.cs` encontram as rotas.
- [ ] `ls backend/src/CaronaAlvinegra.Api/Controllers/CreditosController.cs` encontra o controller.
- [ ] `grep -n "CancelamentoService\|CreditoService\|ICreditoParticipanteRepository" backend/src/CaronaAlvinegra.Api/Program.cs` encontra os três registros.
- [ ] `dotnet build backend/CaronaAlvinegra.sln` (Lição L1) com 0 erros e 0 avisos.
**Status:** [x] done

### Task 6: Backend — financeiro: receita só em dinheiro e contadores de crédito

**Objective:** A receita ignora pagamentos com crédito e o financeiro (jogo e geral) mostra os contadores de crédito; o texto do Biriba ganha as linhas de crédito.
**Requirements Covered:** FR-011
**Design References:** "`FinancasDtos.cs`/`FinancasService.cs` (modificados)"
**Actions:**
1. `FinancasDtos`: `FinancasVeiculoResponse`/`FinancasJogoResponse`/`FinancasTotaisResponse` com os campos novos (ver design).
2. `FinancasService`: injeta `ICreditoParticipanteRepository`; `Calcular` separa `pagosDinheiro`/`pagosCredito`, calcula `pagantesComCredito`, `creditosGerados`, `creditosUsados` e o novo `receitaNaoAlocada`; `ObterGeralAsync` soma os contadores e calcula `CreditosEmAberto`.
3. `FormatarTexto`: linhas `Créditos usados: n` e `Créditos gerados: n` (só quando > 0), depois de `Lucro do jogo:`.
**Validation:**
- [ ] `grep -n "OrigemPagamento.Dinheiro" backend/src/CaronaAlvinegra.Application/Services/FinancasService.cs` encontra a separação por origem.
- [ ] `grep -n "CreditosEmAberto" backend/src/CaronaAlvinegra.Application/Services/FinancasService.cs backend/src/CaronaAlvinegra.Application/Dtos/FinancasDtos.cs` encontra o contador.
- [ ] `grep -n "Créditos usados" backend/src/CaronaAlvinegra.Application/Services/FinancasService.cs` encontra a linha do texto.
- [ ] `dotnet build backend/CaronaAlvinegra.sln` (Lição L1) com 0 erros e 0 avisos.
**Status:** [x] done

### Task 7: Backend — Biriba: consulta `creditos` e ação `usarCredito`

**Objective:** O Biriba responde quem tem crédito (texto determinístico do backend) e propõe usar o crédito de um participante.
**Requirements Covered:** FR-012
**Design References:** "`CopilotoService.cs` (modificado)"
**Actions:**
1. `CopilotoService`: injeta `CreditoService` (último parâmetro).
2. `PromptSistema`: opção 5 (`creditos`), ação `usarCredito`, regras novas e renumeração da opção de AÇÃO para 6.
3. `InterpretarAsync`: `creditosPorParticipante`/`comCredito`; `snapshot.pessoas[].creditos`; ramo da consulta `creditos`; `ValidarAcao` com `comCredito` e o ramo `usarcredito`.
**Validation:**
- [ ] `grep -n "creditos" backend/src/CaronaAlvinegra.Application/Services/CopilotoService.cs` encontra a opção do prompt, a regra, a consulta e o snapshot.
- [ ] `grep -n "usarcredito\|usarCredito" backend/src/CaronaAlvinegra.Application/Services/CopilotoService.cs` encontra a ação no prompt e a validação.
- [ ] `grep -n "CreditoService" backend/src/CaronaAlvinegra.Application/Services/CopilotoService.cs` encontra o campo, o construtor e a chamada.
- [ ] `dotnet build backend/CaronaAlvinegra.sln` (Lição L1) com 0 erros e 0 avisos.
**Status:** [x] done

### Task 8: Backend — testes (crédito, cancelamento, pagamento, convocação, finanças, copiloto e fakes)

**Objective:** Os testes cobrem o ciclo do crédito, o cancelamento, a liberação ao desmarcar, a receita só em dinheiro e o Biriba; `dotnet test` fica 100% verde.
**Requirements Covered:** FR-015
**Design References:** "Testing Strategy"
**Actions:**
1. `TestFakes.cs`: `FakeCreditoParticipanteRepository`; `CenarioAlocacao`/`CenarioFinancas`/`CenarioIa` ganham o fake e as novas dependências dos serviços.
2. Criar `CancelamentoServiceTests.cs` e `CreditoServiceTests.cs` (casos de FR-015).
3. Atualizar `PagamentoServiceTests.cs`, `ConvocacaoServiceTests.cs`, `FinancasServiceTests.cs` e `CopilotoTests.cs` (casos de FR-015).
**Validation:**
- [ ] `ls backend/tests/CaronaAlvinegra.Domain.Tests/CancelamentoServiceTests.cs backend/tests/CaronaAlvinegra.Domain.Tests/CreditoServiceTests.cs` encontra os dois.
- [ ] `grep -n "FakeCreditoParticipanteRepository" backend/tests/CaronaAlvinegra.Domain.Tests/TestFakes.cs` encontra o fake.
- [ ] `grep -n "usarCredito\|creditos" backend/tests/CaronaAlvinegra.Domain.Tests/CopilotoTests.cs` encontra os casos novos.
- [ ] `dotnet test backend/CaronaAlvinegra.sln` (Lição L1) com 0 falhas.
**Status:** [x] done

### Task 9: Frontend — tipos, client e `ModalCancelarParticipacao`

**Objective:** A base do frontend está pronta: contratos tipados, chamadas de API e o modal de cancelamento com as duas saídas do dinheiro.
**Requirements Covered:** FR-013 (modal), FR-014 (tipos/client)
**Design References:** "Frontend — `types/index.ts`, `client.ts`, `ModalCancelarParticipacao.tsx`"
**Actions:**
1. `types/index.ts`: `Convocado`/`Pagamento`/`Financas*` estendidos; `CreditoItem`, `CreditoDoParticipante`, `CancelarParticipacaoRequest`, `CancelamentoResponse`, `UsarCreditoResponse`; `CopilotoTipoAcao` com `'usarCredito'`.
2. `api/client.ts`: `cancelarParticipacao`, `usarCredito`, `cancelarCredito`, `obterCreditoDoParticipante`.
3. Criar `components/ModalCancelarParticipacao.tsx` (conforme o design, sem CSS novo).
**Validation:**
- [ ] `ls frontend/src/components/ModalCancelarParticipacao.tsx` encontra o componente.
- [ ] `grep -n "cancelarParticipacao\|usarCredito\|cancelarCredito\|obterCreditoDoParticipante" frontend/src/api/client.ts` encontra as quatro.
- [ ] `grep -n "usarCredito" frontend/src/types/index.ts` encontra o tipo da ação.
- [ ] `npx tsc --noEmit` em `frontend/` exit 0.
**Status:** [x] done

### Task 10: Frontend — telas: Convocação, Pagamentos e Participante

**Objective:** Cancelar um pago pergunta o que fazer com o dinheiro; usar crédito fica disponível na convocação e nos pagamentos; o participante mostra saldo e extrato.
**Requirements Covered:** FR-013, FR-014 (convocações/pagamentos/participante)
**Design References:** "`JogoParticipantesPage.tsx`", "`PagamentosPage.tsx`", "`ParticipanteFormPage.tsx`"
**Actions:**
1. `JogoParticipantesPage`: modal no lugar do `desconvocar` de quem está pago; selo `Crédito`; pergunta ao convocar quem tem crédito; célula `Pago` com `Crédito`/`Sim`/`Não`.
2. `PagamentosPage`: botão `Usar crédito`, status `Pago (crédito)`, ação `Cancelar` (modal) e `Marcar pago` oculto para pago com crédito.
3. `ParticipanteFormPage`: cartão `Créditos` (saldo + extrato + `Cancelar crédito`).
**Validation:**
- [ ] `grep -n "ModalCancelarParticipacao" frontend/src/pages/JogoParticipantesPage.tsx frontend/src/pages/PagamentosPage.tsx` encontra os dois.
- [ ] `grep -n "Usar crédito" frontend/src/pages/PagamentosPage.tsx` encontra o botão.
- [ ] `grep -n "Créditos\|obterCreditoDoParticipante" frontend/src/pages/ParticipanteFormPage.tsx` encontra o cartão.
- [ ] `npm run build` em `frontend/` exit 0; `frontend/src/index.css` sem alteração.
**Status:** [x] done

### Task 11: Frontend — Finanças e Biriba (chat)

**Objective:** As telas de finanças mostram os números de crédito e o chat executa a ação `usarCredito`.
**Requirements Covered:** FR-014 (finanças/biriba)
**Design References:** "`JogoFinancasPage.tsx`", "`FinancasPage.tsx`", "`ChatBiriba.tsx`"
**Actions:**
1. `JogoFinancasPage`: linha de apoio com pagantes em dinheiro/credito; linhas `Créditos usados`/`Créditos gerados`; `· N com crédito` no cartão do veículo.
2. `FinancasPage`: linha de resumo com `creditosUsados` e `creditosEmAberto`.
3. `ChatBiriba`: `descricaoDaAcao` e execução do `usarCredito` (importar `usarCredito` do client).
**Validation:**
- [ ] `grep -n "creditosUsados\|creditosEmAberto" frontend/src/pages/FinancasPage.tsx` encontra o resumo.
- [ ] `grep -n "Créditos usados\|pagantesComCredito" frontend/src/pages/JogoFinancasPage.tsx` encontra as linhas.
- [ ] `grep -n "usarCredito" frontend/src/components/ChatBiriba.tsx` encontra descrição e execução.
- [ ] `npm run build` em `frontend/` exit 0; `frontend/src/index.css` sem alteração.
**Status:** [x] done

### Task 12: Validação final — build, testes, CSS, migração local e smoke

**Objective:** Fechar os NFRs e provar o ciclo do crédito no Docker local.
**Requirements Covered:** FR-001..FR-015, NFR-001..NFR-004
**Design References:** "Testing Strategy", "Migration / Rollback"
**Actions:**
1. `dotnet build` e `dotnet test` em `backend/CaronaAlvinegra.sln` (Lição L1): 0 erros, 0 avisos, 0 falhas.
2. `npm run build` em `frontend/` e medir o CSS (`wc -c` e `gzip -c … | wc -c`): ≤ 28.672 / ≤ 7.168; `index.css` inalterado.
3. **Smoke local:** `docker compose up -d --build backend frontend`; conferir `\d "CreditosParticipante"` e `\d "Pagamentos"` (`Origem` default `Dinheiro`); participante convocado e pago → `POST .../cancelar {credito:true}` → `200` (`creditoGerado: true`, `creditosDisponiveis: 1`), convocação some, financeiro do jogo mantém a receita e mostra `creditosGerados: 1`; `GET /api/participantes/{id}/credito` → `saldo: 1`; convocar no jogo seguinte e `POST .../usar-credito` → `200`, financeiro com `pagantesComCredito: 1` e receita inalterada; `POST .../desmarcar-pago` devolve o crédito (`saldo: 1`); `DELETE /api/creditos/{id}` → `204`; `cancelar` com `{credito:false}` apaga o pagamento (receita cai); jogo finalizado → `400 "Jogo finalizado. Não é possível alterar."` em `cancelar`/`usar-credito`; token de Responsável → `403` nos quatro endpoints; bundle com `/cancelar`, `usar-credito` e `ModalCancelarParticipacao`.
4. Conferir que `frontend/src/index.css`, `Alocador`, `AlocacaoService`, `CheckinService`, `PrevisaoDemandaService`, `ExplicacaoAlocacaoService`, `Pseudonimizador` e `predictor/**` não mudaram; apagar os dados de smoke criados.
5. Se houver LLM configurado (`Llm__*`), incluir no smoke do Biriba: `{"comando":"quem tem crédito?"}` → `tipo: "resposta"` com o texto `Créditos — …`; e a proposta `usarCredito`; sem LLM, registrar que os casos foram cobertos pelos testes unitários com `FakeLlmProvider`.
6. Registrar o resultado no relatório do spec.
**Validation:**
- [ ] `dotnet build` (Lição L1) 0 erros/0 avisos; `dotnet test` (Lição L1) 0 falhas.
- [ ] `npm run build` exit 0; CSS ≤ 28.672 e ≤ 7.168; `index.css` inalterado.
- [ ] Migração `AddCreditosParticipante` aplicada no Postgres local; APIs conforme o smoke.
- [ ] Bundle servido contém `/cancelar`, `usar-credito` e `ModalCancelarParticipacao`.
**Status:** [x] done
