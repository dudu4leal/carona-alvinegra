<!-- PIPELINE-CONTRACT: Task completion is determined by "**Status:** [x] done" at the end of each "### Task N" section.
     Checkboxes "- [ ]" under "**Validation:**" are human verification guides — the pipeline ignores them completely.
     To mark a task as done, add "**Status:** [x] done". To mark a task as pending, use "**Status:** [ ] pending". -->
# Spec 380: Finanças — lucro por veículo, por jogo e no geral — Implementation Tasks

## Task Order

Tasks MUST be executed sequentially in numerical order. Each task depends on the completion of all preceding tasks.

Ordem justificada: o spec/roadmap primeiro (rastreabilidade); depois o backend na ordem que mantém o
build verde (domínio + testes de domínio; persistência/migração/repositórios; o `FinancasService`
com os DTOs; só então o `JogoService` com o snapshot, os controllers e o DI, fechando o caminho HTTP;
depois o Biriba; e os testes de serviço/copiloto que exercitam tudo); no frontend, primeiro a base
compartilhada (tipos, client, `moeda.ts`, rotas, navegação, ícone e atalhos) e depois as duas telas;
por fim build, testes, CSS, migração local e smoke.

## Tasks

### Task 1: SDD — V25, roadmap e docs do spec

**Objective:** Registrar o valor V25 na vision, a entrada do spec 380 (`financas`) no roadmap com o grafo e os três documentos do spec.
**Requirements Covered:** rastreabilidade de FR-001..FR-015
**Design References:** "Design Approach"
**Actions:**
1. `management/vision.md`: bloco `V25` com `**Delivered by:** Spec 380 (financas)`.
2. `management/roadmap.md`: linha `| 380 | financas | created | V25 |` (o `/spec-verify` promove para `verified`) e entrada no grafo (`380 (financas) [...]`).
3. Criar `management/specs/380-financas/{requirements.md,design.md,task.md}`.
**Validation:**
- [ ] `grep -n "V25" management/vision.md` encontra o bloco.
- [ ] `grep -n "^| 380 | financas |" management/roadmap.md` encontra a linha com `V25`.
- [ ] `grep -n "380 (financas)" management/roadmap.md` encontra a entrada do grafo.
- [ ] `ls management/specs/380-financas` lista os três arquivos.
**Status:** [x] done

### Task 2: Backend — domínio (`ParametroFinanceiro`, `CustoJogo`, `TipoVeiculo`, snapshot em `Jogo`) e testes de domínio

**Objective:** As entidades de finanças existem no domínio com validações exatas; `Jogo` guarda o snapshot dos três valores; os testes de domínio cobrem as mensagens e o arredondamento.
**Requirements Covered:** FR-001, FR-002, FR-003, FR-015 (domínio)
**Design References:** "`ParametroFinanceiro.cs`", "`CustoJogo.cs`", "`Jogo.cs`", "`TipoVeiculo.cs`"
**Actions:**
1. Criar `backend/src/CaronaAlvinegra.Domain/Entities/ParametroFinanceiro.cs` (constantes `65/800/460`, `Padrao()`, `Atualizar` atômico, `Validar`/`Normalizar` internos).
2. Criar `backend/src/CaronaAlvinegra.Domain/Entities/CustoJogo.cs` (`NomeMaximo = 100`, validações exatas, `Atualizar` atômico).
3. Criar `backend/src/CaronaAlvinegra.Domain/Enums/TipoVeiculo.cs`.
4. `Jogo.cs`: `ValorParticipante/ValorVan/ValorSpin` (`decimal?`), parâmetros opcionais no fim do construtor e `AplicarValoresFinanceiros` (tudo-ou-nada); `Atualizar` intocado.
5. Criar `CustoJogoTests.cs`, `ParametroFinanceiroTests.cs` e `JogoValoresFinanceirosTests.cs` (conforme FR-015).
**Validation:**
- [ ] `grep -n "ValorParticipantePadrao" backend/src/CaronaAlvinegra.Domain/Entities/ParametroFinanceiro.cs` encontra a constante.
- [ ] `grep -n "NomeMaximo" backend/src/CaronaAlvinegra.Domain/Entities/CustoJogo.cs` encontra a constante.
- [ ] `grep -n "ValorParticipante" backend/src/CaronaAlvinegra.Domain/Entities/Jogo.cs` encontra o snapshot.
- [ ] `dotnet build backend/CaronaAlvinegra.sln` (Lição L1) com 0 erros e 0 avisos; `dotnet test` com os 3 novos arquivos passando.
**Status:** [x] done

### Task 3: Backend — persistência, `ApplicationDbContext`, migração `AddFinancas` e repositórios

**Objective:** As duas tabelas novas e as três colunas de snapshot existem no banco (migração aditiva) e os repositórios leem/gravam com ordenação determinística.
**Requirements Covered:** FR-004, FR-005 (repositórios)
**Design References:** "`ParametroFinanceiroConfiguration.cs`", "`CustoJogoConfiguration.cs`", "`JogoConfiguration.cs`", "`<ts>_AddFinancas.cs`", "`IParametroFinanceiroRepository.cs`", "`ParametroFinanceiroRepository.cs`", "`ICustoJogoRepository.cs`", "`CustoJogoRepository.cs`"
**Actions:**
1. Criar `ParametroFinanceiroConfiguration.cs` e `CustoJogoConfiguration.cs` (FK `JogoId` cascade, `Nome` 100, `numeric(10,2)`).
2. `JogoConfiguration.cs`: `HasPrecision(10, 2)` nas três colunas de snapshot.
3. `ApplicationDbContext`: `ParametrosFinanceiros` e `CustosJogo`.
4. `IParametroFinanceiroRepository`/`ParametroFinanceiroRepository` e `ICustoJogoRepository`/`CustoJogoRepository` (ordenação por `Nome` e `Id`; `GetByJogosAsync` vazio devolve lista vazia).
5. Gerar a migração `AddFinancas` (Lição L1): duas `CreateTable` (+ FK/índice) e três `AddColumn` nullable em `Jogos`; `Down` inverso; sem `Sql(...)`; conferir `.Designer.cs` e o snapshot.
**Validation:**
- [ ] `grep -n "ParametrosFinanceiros\\|CustosJogo" backend/src/CaronaAlvinegra.Infrastructure/Migrations/*_AddFinancas.cs` encontra as duas tabelas e as três colunas de `Jogos`.
- [ ] `grep -n "DbSet<CustoJogo>\\|DbSet<ParametroFinanceiro>" backend/src/CaronaAlvinegra.Infrastructure/Data/ApplicationDbContext.cs` encontra os dois.
- [ ] `grep -n "Sql(" backend/src/CaronaAlvinegra.Infrastructure/Migrations/*_AddFinancas.cs` não encontra nada.
- [ ] `dotnet build backend/CaronaAlvinegra.sln` (Lição L1) com 0 erros e 0 avisos.
**Status:** [x] done

### Task 4: Backend — `FinancasService` e DTOs

**Objective:** O cálculo único de finanças está implementado (jogo, geral, texto do Biriba) com os DTOs do contrato.
**Requirements Covered:** FR-005 (DTOs), FR-006, FR-007, FR-008, FR-009, FR-011 (formatação)
**Design References:** "`FinancasDtos.cs`", "`FinancasService.cs`"
**Actions:**
1. Criar `Application/Dtos/FinancasDtos.cs` (requests/responses de custo, parâmetros, veículo, jogo, resumo, totais e geral).
2. Criar `Application/Services/FinancasService.cs` com `Calcular` privado único, `ObterDoJogoAsync`, `ObterGeralAsync`, `CriarCustoAsync`/`AtualizarCustoAsync`/`ExcluirCustoAsync` (com `GarantirAberto()` antes de tudo), `ObterParametrosAsync`/`AtualizarParametrosAsync` (upsert; `Padrao()` sem linha), `FormatarTexto`, `FormatarMoeda`, `FormatarPercentual`, `Numero` e `Plural`.
3. Conferir as regras: responsável isento (só quando ainda está na van), spin com `Numero = null`, custos variáveis **não** rateados, `ReceitaNaoAlocada`, `MargemPercentual` (`null` com receita 0), `LucroMedioPorVeiculo` (`null` sem veículo), `Ano inválido.` fora de 2000..2100.
**Validation:**
- [ ] `grep -n "ObterDoJogoAsync\\|ObterGeralAsync\\|CriarCustoAsync\\|AtualizarParametrosAsync\\|FormatarTexto" backend/src/CaronaAlvinegra.Application/Services/FinancasService.cs` encontra os cinco.
- [ ] `grep -n "GarantirAberto" backend/src/CaronaAlvinegra.Application/Services/FinancasService.cs` encontra as três escritas de custo.
- [ ] `grep -n "ToLocaleString\\|CultureInfo.GetCultureInfo" backend/src/CaronaAlvinegra.Application/Services/FinancasService.cs` não encontra nada (sem ICU).
- [ ] `dotnet build backend/CaronaAlvinegra.sln` (Lição L1) com 0 erros e 0 avisos.
**Status:** [x] done

### Task 5: Backend — `JogoService` com snapshot, controllers e DI

**Objective:** O jogo novo grava o snapshot dos valores vigentes e os endpoints de finanças respondem o contrato.
**Requirements Covered:** FR-010, FR-015 (fakes)
**Design References:** "`JogoService.cs`", "`FinancasController.cs`", "`FinancasJogoController.cs`", "`Program.cs`"
**Actions:**
1. `JogoService`: injeta `IParametroFinanceiroRepository` e passa `GetAsync() ?? ParametroFinanceiro.Padrao()` ao construtor de `Jogo` em `CriarAsync`.
2. Criar `FinancasController` (`api/financas`: GET com `ano`, GET/PUT `parametros`) e `FinancasJogoController` (`api/jogos/{jogoId}/financas`: GET, POST/PUT/DELETE `custos`, com `201 CreatedAtAction`, `204` e `404`).
3. `Program.cs`: registrar `IParametroFinanceiroRepository`, `ICustoJogoRepository` e `FinancasService`.
4. `TestFakes.cs`: criar `FakeParametroFinanceiroRepository` e `FakeCustoJogoRepository`; `JogoServiceTests.Cenario` passa a injetar o fake de parâmetros no `JogoService` (o build fica verde).
**Validation:**
- [ ] `grep -n "api/financas" backend/src/CaronaAlvinegra.Api/Controllers/FinancasController.cs` e `grep -n "custos" backend/src/CaronaAlvinegra.Api/Controllers/FinancasJogoController.cs` encontram as rotas.
- [ ] `grep -n "FinancasService\\|IParametroFinanceiroRepository\\|ICustoJogoRepository" backend/src/CaronaAlvinegra.Api/Program.cs` encontra os três registros.
- [ ] `grep -n "ValorParticipante" backend/src/CaronaAlvinegra.Application/Services/JogoService.cs` encontra o snapshot.
- [ ] `dotnet build backend/CaronaAlvinegra.sln` (Lição L1) com 0 erros e 0 avisos.
**Status:** [x] done

### Task 6: Backend — Biriba: consulta `financas`

**Objective:** O Biriba responde o financeiro do jogo com o texto determinístico do backend, sem calcular nada no LLM.
**Requirements Covered:** FR-011, FR-015 (cenário)
**Design References:** "`CopilotoService.cs`"
**Actions:**
1. `CopilotoService`: injeta `FinancasService` (último parâmetro).
2. `PromptSistema`: nova opção `{"consulta":"financas"}` (renumerar as seguintes) e a regra "Para finanças, responda somente `{"consulta":"financas"}`; nunca calcule nem estime valores."
3. Ramo de consulta: `financas` → `ObterDoJogoAsync(jogoId)` (`null` → `return null`) → `CopilotoRespostaResponse("resposta", "", FinancasService.FormatarTexto(financas), [])`.
4. `TestFakes.cs`: `CenarioIa` passa a criar o `FinancasService` (com `Base.Jogos`, `Base.Pagamentos`, `Base.Alocacoes`, `Base.Participantes`, `Custos` e `Parametros`) e a passá-lo ao `CopilotoService`.
**Validation:**
- [ ] `grep -n "financas" backend/src/CaronaAlvinegra.Application/Services/CopilotoService.cs` encontra a opção do prompt, a regra e o ramo de consulta.
- [ ] `grep -n "FinancasService" backend/src/CaronaAlvinegra.Application/Services/CopilotoService.cs` encontra o campo, o construtor e a chamada.
- [ ] `dotnet build backend/CaronaAlvinegra.sln` (Lição L1) com 0 erros e 0 avisos.
**Status:** [x] done

### Task 7: Backend — testes de serviço, `JogoService`, copiloto e fakes

**Objective:** Os testes cobrem as contas, o snapshot e a consulta do Biriba; `dotnet test` fica 100% verde.
**Requirements Covered:** FR-015
**Design References:** "Testing Strategy"
**Actions:**
1. Criar `FinancasServiceTests.cs` com `CenarioFinancas` (fakes da Task 5 + `RelogioFixo`) e todos os casos de FR-015.
2. `JogoServiceTests.cs`: `Criar_GravaSnapshotDosValoresVigentes` e `Criar_SemParametro_GravaDefaults`.
3. `CopilotoTests.cs`: novo caso `ConsultaFinancas_TextoDeterministico` (e o caso sem veículos).
**Validation:**
- [ ] `ls backend/tests/CaronaAlvinegra.Domain.Tests/FinancasServiceTests.cs` encontra o arquivo.
- [ ] `grep -n "FakeCustoJogoRepository\\|FakeParametroFinanceiroRepository" backend/tests/CaronaAlvinegra.Domain.Tests/TestFakes.cs` encontra os dois.
- [ ] `grep -n "consulta.:.financas\\|ConsultaFinancas" backend/tests/CaronaAlvinegra.Domain.Tests/CopilotoTests.cs` encontra o caso.
- [ ] `dotnet test backend/CaronaAlvinegra.sln` (Lição L1) com 0 falhas.
**Status:** [x] done

### Task 8: Frontend — tipos, client, `moeda.ts`, rotas, navegação, ícone e atalhos

**Objective:** A base do frontend está pronta: tipos, chamadas de API, formatação de moeda, rotas, item de navegação, ícone e os dois atalhos (Início e Jogos).
**Requirements Covered:** FR-012 (tipos/client/moeda), FR-014
**Design References:** "`types/index.ts`", "`client.ts`", "`moeda.ts`", "`App.tsx`", "`navegacao.ts`/`Icone.tsx`", "`InicioPage.tsx`/`JogosPage.tsx`"
**Actions:**
1. `types/index.ts`: `TipoVeiculo`, `CustoJogo`, `CustoJogoRequest`, `FinancasVeiculo`, `FinancasJogo`, `FinancasJogoResumo`, `FinancasTotais`, `FinancasGeral`, `ParametroFinanceiro`.
2. `api/client.ts`: as sete funções de finanças (FR-012).
3. Criar `lib/moeda.ts` (`formatarMoeda`, `formatarPercentual`).
4. `App.tsx`: rotas `/financas` e `/jogos/:id/financas`.
5. `lib/navegacao.ts` (`NAVEGACAO_PRINCIPAL`, `ABAS_MOBILE` excluindo `/financas`, `ORDEM_MAIS`) e `Icone.tsx` (`financas`).
6. `InicioPage.tsx` (botão-link `Financeiro` no herói) e `JogosPage.tsx` (ação `Financeiro` em todas as linhas).
**Validation:**
- [ ] `ls frontend/src/lib/moeda.ts` encontra o arquivo.
- [ ] `grep -n "financas" frontend/src/App.tsx frontend/src/lib/navegacao.ts frontend/src/components/Icone.tsx` encontra os três.
- [ ] `grep -n "Financeiro" frontend/src/pages/InicioPage.tsx frontend/src/pages/JogosPage.tsx` encontra os dois.
- [ ] `npm run build` em `frontend/` exit 0.
**Status:** [x] done

### Task 9: Frontend — `FinancasPage` (geral: ano/história toda, KPIs, tabela, valores vigentes)

**Objective:** A tela `/financas` mostra o geral (Tudo + um botão por ano), os KPIs, a tabela de jogos com busca/ordenação e o formulário de valores vigentes.
**Requirements Covered:** FR-012
**Design References:** "`FinancasPage.tsx`"
**Actions:**
1. Criar `pages/FinancasPage.tsx` com `CabecalhoPagina`, `.anos` (`Tudo` + anos, `ativo`/`aria-pressed`), os 6 KPIs (Receita, Custo fixo, Custos variáveis, Lucro, Margem, Lucro médio por veículo), a linha de resumo, `CampoBusca` + `SeletorOrdenacao` + `CabecalhoOrdenavel` (`useBusca` por adversário/competição; `useOrdenacao` com `data`/`lucro`, `campoInicial: 'data'` e desempate por adversário), `TabelaRolavel` de 11 colunas com selos de status e ação `Financeiro`.
2. Cartão **Valores vigentes** (`PainelCartao` + `<form className="formulario">`, três inputs numéricos, `Salvar valores` desabilitado durante o envio, `.aviso` de sucesso, texto de apoio `Mudar os valores não altera jogos já criados.`).
3. Abrir em **Tudo** (`ano === null`), espelhar `dados.ano`, `Atualizar` recarregando recorte + valores; tratar vazio (`Nenhum jogo no período.`), busca sem resultado, erro da API e carregamento (`p.className="carregando"`). Sem CSS novo.
**Validation:**
- [ ] `ls frontend/src/pages/FinancasPage.tsx` encontra o arquivo.
- [ ] `grep -n "formatarMoeda\\|formatarPercentual" frontend/src/pages/FinancasPage.tsx` encontra os dois.
- [ ] `grep -n "Tudo\\|anos" frontend/src/pages/FinancasPage.tsx` encontra o seletor de período.
- [ ] `npm run build` em `frontend/` exit 0; `frontend/src/index.css` sem alteração.
**Status:** [x] done

### Task 10: Frontend — `JogoFinancasPage` (KPIs, veículos, custos variáveis)

**Objective:** A tela `/jogos/:id/financas` mostra KPIs, os veículos em fichas com o lucro por veículo e o CRUD de custos variáveis (bloqueado em jogo finalizado).
**Requirements Covered:** FR-013
**Design References:** "`JogoFinancasPage.tsx`"
**Actions:**
1. Criar `pages/JogoFinancasPage.tsx`: carga por `id` (`404` → `Jogo não encontrado.`), `CabecalhoPagina` + selo `Finalizado` + `.aviso` quando finalizado, KPIs, textos de apoio e `Pagantes fora de veículo` (quando `> 0`).
2. `ul.fichas`/`li.ficha` por veículo (`Van {numero} · {rota}` / `Spin · {rota}`, responsável, ocupação/pagantes, receita/custo e selo `selo-pago`/`selo-nao-pago` no lucro); vazio `Nenhum veículo alocado.`
3. Seção **Custos variáveis**: `TabelaRolavel` (`Nome`, `Valor`, `Editar`, `Excluir` com `window.confirm`), formulário de criar/editar (botão **Adicionar custo** / **Salvar** + **Cancelar**), guarda de `Number.isNaN`, recarregar após cada escrita; com `finalizado`, ocultar a coluna de ações e o formulário (usar `colSpan` 2 ou 3 conforme a coluna). Sem CSS novo.
**Validation:**
- [ ] `ls frontend/src/pages/JogoFinancasPage.tsx` encontra o arquivo.
- [ ] `grep -n "criarCustoJogo\\|atualizarCustoJogo\\|excluirCustoJogo" frontend/src/pages/JogoFinancasPage.tsx` encontra os três.
- [ ] `grep -n "selo-nao-pago\\|finalizado" frontend/src/pages/JogoFinancasPage.tsx` encontra o selo e o bloqueio.
- [ ] `npm run build` em `frontend/` exit 0; `frontend/src/index.css` sem alteração.
**Status:** [x] done

### Task 11: Validação final — build, testes, CSS, migração local e smoke

**Objective:** Fechar os NFRs e provar as finanças no Docker local.
**Requirements Covered:** FR-001..FR-015, NFR-001..NFR-004
**Design References:** "Testing Strategy", "Migration / Rollback"
**Actions:**
1. `dotnet build` e `dotnet test` em `backend/CaronaAlvinegra.sln` (Lição L1): 0 erros, 0 avisos, 0 falhas.
2. `npm run build` em `frontend/` e medir o CSS (`wc -c` e `gzip -c … | wc -c`): ≤ 28.672 / ≤ 7.168; `index.css` inalterado.
3. **Smoke local:** `docker compose up -d --build backend frontend`; conferir `\d "ParametrosFinanceiros"`, `\d "CustosJogo"` e `\d "Jogos"` (colunas novas `NULL` nos legados); `GET/PUT /api/financas/parametros`; `POST /api/jogos` gravando o snapshot; `POST/PUT/DELETE` de custo (e `404` em custo inexistente); `GET /api/jogos/{id}/financas`; finalizar o jogo → `400 "Jogo finalizado. Não é possível alterar."` nas escritas de custo; `GET /api/financas` e `?ano=`; `?ano=1999` → `400 "Ano inválido."`; token de Responsável → `403`; bundle do frontend com `/api/financas` e `Financeiro`.
4. Conferir que `frontend/src/index.css`, `Alocador`, `AlocacaoService`, `CheckinService`, `ConvocacaoService`, `PrevisaoDemandaService`, `ExplicacaoAlocacaoService`, `Pseudonimizador` e `predictor/**` não mudaram; restaurar os valores vigentes (65/800/460) e apagar os dados de smoke.
5. Se houver LLM configurado (`Llm__*`), incluir no smoke do Biriba: `POST /api/jogos/{id}/copiloto/interpretar` com `{"comando":"como está o financeiro?"}` → `tipo: "resposta"`, `acoes: []` e `texto` começando em `Financeiro —`; sem LLM, registrar que a consulta foi coberta pelo teste unitário com `FakeLlmProvider`.
6. Registrar o resultado no relatório do spec.
**Validation:**
- [ ] `dotnet build` (Lição L1) 0 erros/0 avisos; `dotnet test` (Lição L1) 0 falhas.
- [ ] `npm run build` exit 0; CSS ≤ 28.672 e ≤ 7.168; `index.css` inalterado.
- [ ] Migração `AddFinancas` aplicada no Postgres local; APIs conforme o smoke.
- [ ] Bundles servidos contêm `/api/financas` e `Financeiro`.
**Status:** [x] done

## Registro do smoke test (2026-12-22, local)

- `dotnet build backend/CaronaAlvinegra.sln` (Lição L1): **0 erros / 0 avisos**; `dotnet test`: **527 aprovados, 0 falhas** (73 novos: 12 `CustoJogoTests`, 8 `ParametroFinanceiroTests`, 7 `JogoValoresFinanceirosTests`, 42 `FinancasServiceTests`, 2 `JogoServiceTests` e 2 `CopilotoTests`).
- `npm run build` em `frontend/` exit 0; `npx tsc --noEmit` exit 0; CSS `28.466` bytes / `6.218` gzip (inalterado; `frontend/src/index.css` sem diff novo — o diff que aparece no `git diff` é do Spec 370, anterior a este spec).
- Migração `20261222155812_AddFinancas` aplicada no Docker local: `\d "ParametrosFinanceiros"` (PK `Id`, três `numeric(10,2)` NOT NULL), `\d "CustosJogo"` (PK `Id`, `JogoId` FK cascade, `Nome varchar(100)`, `Valor numeric(10,2)`, `IX_CustosJogo_JogoId`) e `\d "Jogos"` com `ValorParticipante`, `ValorVan` e `ValorSpin` `numeric(10,2) NULL` (os 4 jogos legados seguem `NULL`).
- **Smoke da API (33 checks, 0 falhas)** com o jogo `fd3d2cee-7b5e-4c83-b46c-290c12afffcd`:
  `GET /api/financas/parametros` → `65/800/460`; `PUT` `70/900/500` → `200`; `PUT` com spin `0` → `400 "Custo do spin deve ser maior que zero."` e os valores vigentes intactos; `POST /api/jogos` → `201` e `GET /api/jogos/{id}/financas` mostra o **snapshot** `valorParticipante: 70, valorVan: 900, valorSpin: 500` (receita/lucro `0`, `veiculos: []`, `custos: []`, `margemPercentual: null`); `POST .../financas/custos` (`Pedágio`, 42) → `201` e o `GET` passa a `custosVariaveis: 42` com `lucro: -42`; `PUT` do custo → `200` (`45`); nome vazio → `400 "Nome do custo é obrigatório."`; valor `0` → `400 "Valor do custo deve ser maior que zero."`; `DELETE` → `204` e repetir → `404`; `GET /api/jogos/{id}/financas` de jogo inexistente → `404`; `GET /api/financas` → `200` (`ano: null`, `2026` em `anos`, jogos presentes) e `?ano=2026` → `200` (só jogos de 2026); `?ano=1999` → `400 "Ano inválido."`;
  depois de `POST /api/jogos/{id}/finalizar`: `POST`/`PUT`/`DELETE` de custo → `400 "Jogo finalizado. Não é possível alterar."` e `GET` do financeiro continua `200` (leitura livre, `custosVariaveis: 10`);
  usuário **Responsável** criado e logado → `403` em `GET /api/financas`, `GET /api/financas/parametros` e `GET /api/jogos/{id}/financas`, e o acesso excluído ao final → `204`;
  **Biriba** (LLM configurado no `.env`) com `{"comando":"como está o financeiro?"}` → `tipo: "resposta"`, `acoes: []` e `texto` iniciando em `Financeiro —` com `Lucro do jogo:`.
- Bundle do nginx contém `/api/financas` (2x) e `Financeiro` (2x).
- Dados de smoke revertidos: jogo apagado (cascata em `CustosJogo`), linha de `ParametrosFinanceiros` removida (voltam os defaults) e acesso Responsável excluído; banco de volta a 4 jogos, 0 custos, 0 parâmetros, 3 usuários e 1 vínculo `ResponsaveisVan` (todos anteriores ao smoke).
- **Desvio do design (1):** os `[Theory]` de `JogoValoresFinanceirosTests` usam parâmetros `double?` e convertem para `decimal?` no corpo — o xUnit não converte `InlineData` `int` para `decimal?` (`System.ArgumentException`). Nada mais diverge do design; os controllers e o `FinancasService` seguem o desenho (corpos de método explícitos, no estilo dos controllers existentes).

## Auditoria (2026-12-22)

- As ferramentas `spec-tracer --trace` / `--acceptance` **não existem** neste repositório (`src/tools/spec-tracer.mjs` ausente; o bundle `dscode.mjs` só expõe o modo interativo). A verificação determinística equivalente foi executada por script: **112 critérios mecânicos, 112 PASS** (o único FAIL do primeiro passe era erro do próprio verificador — a mensagem `"Nome do custo deve ter no máximo 100 caracteres."` confere, com `NomeMaximo = 100`).
- Tasks: **11/11** `[x] done`, 0 pendentes. Todos os arquivos previstos no design existem (20 novos) e os modificados são exatamente os das listas "Novos/Modificados" do design — nenhum arquivo fora de escopo foi tocado (o diff em `frontend/src/index.css`, `UsuariosPage.tsx`, `CampoBusca.tsx`, `IdentityUsuarios.cs` e `CheckinServiceTests.cs` é do Spec 370, anterior a este spec).
- Cobertura: FR-001..FR-015 e NFR-001..NFR-004 rastreados ao código (112 checagens mecânicas + 73 testes novos + smoke de 33 checks + E2E abaixo).
- **Verificação vertical (E2E) ao vivo no Docker (14 checks, 0 falhas):** 13 participantes → convocação → pagamentos → `POST /alocar` (1 van em Quitandinha) → responsável definido pela API → `GET /api/jogos/{id}/financas` com `participantesPagos: 13, responsaveisIsentos: 1, pagantesComReceita: 12, receita: 780, custoFixo: 800, lucro: -20, margemPercentual: -2.6, receitaNaoAlocada: 0`; veículo `Van 1 (Quitandinha)` com `responsavel` pelo nome, `ocupacao: 13, pagantes: 12, receita: 780, custo: 800, lucro: -20`; custo variável `Pedágio 42` → jogo `-62` (margem `-7.9`) e **o veículo continua `-20`** (não rateado); `GET /api/financas?ano=2026` devolve a linha do jogo (`receita 780, custoFixo 800, variáveis 42, lucro -62, vans 1`); Biriba devolve o texto determinístico **exato** (comparado caractere a caractere, com a linha `(1 responsável isento)` e o nome do responsável no veículo); dados de auditoria apagados (jogo + 13 participantes; contagem restaurada).
- **Correções da auditoria (2, só código de teste em `FinancasServiceTests.cs`):** removido o `using System.Globalization;` sem uso e o helper `CriarCenarioGeralAsync` (async com `await Task.CompletedTask`) virou `CriarCenarioGeral` síncrono, com os 3 call sites ajustados. Sem mudança de comportamento: `dotnet build` 0 erros / 0 avisos e `dotnet test` **527 aprovados, 0 falhas**.
- Design: a implementação adere ao `design.md` (DA-001..DA-011, DTOs, rotas, telas, layout de arquivos); a única divergência segue a já registrada no smoke (`double?` nos `[Theory]`).
- Qualidade: KISS/DRY/SRP atendidos — um único `Calcular` para as três saídas, sem dependência nova, sem CSS novo, dependências por interface estreita. Observações sem ação: `FinancasService` concentra cálculo + CRUD de custos + parâmetros + formatação do texto (coeso na feature e alinhado ao padrão da casa, como em `PrevisaoDemandaService.FormatarTexto`); `formatarData` repetido nas duas telas novas (prescrito no design como "local, como em `JogosPage`").
