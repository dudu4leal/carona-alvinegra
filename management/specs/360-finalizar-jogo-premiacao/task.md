<!-- PIPELINE-CONTRACT: Task completion is determined by "**Status:** [x] done" at the end of each "### Task N" section.
     Checkboxes "- [ ]" under "**Validation:**" are human verification guides — the pipeline ignores them completely.
     To mark a task as done, add "**Status:** [x] done". To mark it as pending, use "**Status:** [ ] pending". -->
# Spec 360: Finalizar o jogo (congelamento) e premiação do carona — Implementation Tasks

## Task Order

Tasks MUST be executed sequentially in numerical order. Each task depends on the completion of all preceding tasks.

Ordem justificada: primeiro o spec/roadmap (rastreabilidade); depois o backend na ordem que mantém
o build verde (domínio + configuração + migração; depois `FinalizarAsync`/controller/DTOs/painel;
depois as guardas nos cinco serviços; depois a premiação com repositórios/serviço/controller/DI;
e só então os testes, que exercitam tudo); no frontend, primeiro a base (tipos, client, navegação,
ícone, rota e a tela de premiação) e depois o selo/botão/bloqueios nas telas existentes; por fim
build, testes, CSS, migração local e smoke.

## Tasks

### Task 1: SDD — V23, roadmap e docs do spec

**Objective:** Registrar o valor V23 na vision, a entrada do spec 360 (`finalizar-jogo-premiacao`) no roadmap com o grafo e os três documentos do spec.
**Requirements Covered:** rastreabilidade de FR-001..FR-010
**Design References:** "Design Approach"
**Actions:**
1. `management/vision.md`: bloco `V23` com `**Delivered by:** Spec 360 (finalizar-jogo-premiacao)`.
2. `management/roadmap.md`: linha `| 360 | finalizar-jogo-premiacao | created | V23 |` e entrada no grafo (`360 (finalizar-jogo-premiacao) [...]`).
3. Criar `management/specs/360-finalizar-jogo-premiacao/{requirements.md,design.md,task.md}`.
**Validation:**
- [ ] `grep -n "V23" management/vision.md` encontra o bloco.
- [ ] `grep -n "^| 360 | finalizar-jogo-premiacao |" management/roadmap.md` encontra a linha com `V23`.
- [ ] `grep -n "360 (finalizar-jogo-premiacao)" management/roadmap.md` encontra a entrada do grafo.
- [ ] `ls management/specs/360-finalizar-jogo-premiacao` lista os três arquivos.
**Status:** [x] done

### Task 2: Backend — domínio `Jogo` finalizável, configuração e migração

**Objective:** `Jogo` ganha `Finalizado`/`FinalizadoEm`, `Finalizar(utc)` idempotente e `GarantirAberto()`; `Atualizar` chama a guarda; a migração aditiva cria as duas colunas.
**Requirements Covered:** FR-001, FR-002
**Design References:** "`Jogo.cs`", "`JogoConfiguration.cs`", "`<ts>_AddFinalizacaoJogo.cs`"
**Actions:**
1. `Domain/Entities/Jogo.cs`: `bool Finalizado { get; private set; }`, `DateTime? FinalizadoEm { get; private set; }`; `Finalizar(DateTime)` (não-UTC → `"A data de finalização deve ser UTC."`; já finalizado → `return`); `GarantirAberto()` (finalizado → `"Jogo finalizado. Não é possível alterar."`); `Atualizar` chama `GarantirAberto()` na primeira linha.
2. `Infrastructure/Data/Configurations/JogoConfiguration.cs`: `Finalizado` `IsRequired()`; `FinalizadoEm` nullable.
3. `dotnet ef migrations add AddFinalizacaoJogo` (prefixo da **L1**): `AddColumn<bool>("Finalizado", "Jogos", nullable: false, defaultValue: false)` + `AddColumn<DateTime>("FinalizadoEm", "Jogos", nullable: true)`; `Down` remove na ordem inversa; `.Designer.cs` e snapshot no commit.
**Validation:**
- [ ] `dotnet build` (L1) 0 erros / 0 avisos.
- [ ] `grep -n "GarantirAberto" backend/src/CaronaAlvinegra.Domain/Entities/Jogo.cs` encontra a definição e a chamada em `Atualizar`.
- [x] A migração `AddFinalizacaoJogo` existe e não tem `Sql(...)`.
**Status:** [x] done

### Task 3: Backend — `FinalizarAsync`, controller, DTOs e painel

**Objective:** `POST /api/jogos/{id}/finalizar` funciona (idempotente), `JogoResponse` expõe `finalizado`/`finalizadoEm`, editar/excluir jogo finalizado é rejeitado e o painel ignora jogo finalizado.
**Requirements Covered:** FR-003, FR-005
**Design References:** "`JogoService.cs`", "`JogosController.cs`", "`JogoDtos.cs`", "`PainelService.cs`"
**Actions:**
1. `Application/Dtos/JogoDtos.cs`: `JogoResponse` ganha `bool Finalizado, DateTime? FinalizadoEm` no fim.
2. `Application/Services/JogoService.cs`: injeta `TimeProvider`; `AtualizarAsync`/`ExcluirAsync` chamam `jogo.GarantirAberto()` após o `null` check; novo `FinalizarAsync(Guid)` (null → `null`; `jogo.Finalizar(_relogio.GetUtcNow().UtcDateTime)`, `Update`, `SaveChangesAsync`, `ParaResponse`); `ParaResponse` mapeia os dois campos.
3. `Api/Controllers/JogosController.cs`: `[HttpPost("{id:guid}/finalizar")]` → `200`/`404`.
4. `Application/Services/PainelService.cs`: filtro `!jogo.Finalizado && DateOnly.FromDateTime(jogo.Data) >= hojeBrasilia`.
**Validation:**
- [ ] `grep -n "finalizar" backend/src/CaronaAlvinegra.Api/Controllers/JogosController.cs` encontra a rota.
- [ ] `grep -n "!jogo.Finalizado" backend/src/CaronaAlvinegra.Application/Services/PainelService.cs`.
- [x] `dotnet build` (L1) 0 erros / 0 avisos.
**Status:** [x] done

### Task 4: Backend — guardas de escrita nos serviços

**Objective:** Toda escrita em jogo finalizado lança `"Jogo finalizado. Não é possível alterar."`; nenhuma leitura muda.
**Requirements Covered:** FR-004
**Design References:** "Guardas nos serviços de escrita (modificados)"
**Actions:**
1. `ConvocacaoService`: guarda em `AdicionarAsync`, `RemoverAsync`, `RemoverVariosAsync`.
2. `PagamentoService`: guarda em `MarcarPagoAsync`, `DesmarcarPagoAsync`, `MarcarPagoVariosAsync`, `DesmarcarPagoVariosAsync`.
3. `CheckinService`: guarda em `MarcarEmbarqueAsync`, `DesmarcarEmbarqueAsync`.
4. `AlocacaoService`: guarda em `AlocarJogoAsync`, `CriarVanAsync`, `RemoverVanAsync`, `CriarSpinAsync`, `RemoverSpinAsync`, `MoverAsync`; `DefinirResponsavelVanAsync` passa a carregar o jogo (`null` → `null`) e chamar `GarantirAberto()` antes de `_alocacoes.GetByJogoAsync`.
5. Trocar o padrão `if (await _jogos.GetByIdAsync(jogoId) is null) return null;` por carregar em `var jogo`, checar `null` e chamar `jogo.GarantirAberto()`; não alterar mais nada.
**Validation:**
- [ ] `grep -rn "GarantirAberto" backend/src/CaronaAlvinegra.Application/Services` lista os 5 serviços e os 18 métodos (2 no `JogoService`, 3 no `ConvocacaoService`, 4 no `PagamentoService`, 2 no `CheckinService`, 7 no `AlocacaoService`).
- [ ] Nenhum método de leitura (`ListarAsync`, `ObterAsync`, `ObterResumoAsync`) recebeu a guarda.
- [x] `dotnet build` (L1) 0 erros / 0 avisos.
**Status:** [x] done

### Task 5: Backend — premiação (repositórios, `PremiacaoService`, controller, DI)

**Objective:** `GET /api/premiacao[?ano=]` devolve o ranking derivado do ano (check-in de ida em jogos finalizados) com a lista de anos da divisão.
**Requirements Covered:** FR-006
**Design References:** "`PremiacaoDtos.cs`", "`PremiacaoService.cs`", "`PremiacaoController.cs`", repositórios
**Actions:**
1. `Application/Dtos/PremiacaoDtos.cs`: `PartidaContagem`, `PremiacaoItemResponse`, `PremiacaoResponse`.
2. `Application/Interfaces/ICheckinEmbarqueRepository.cs` + `Infrastructure/Repositories/CheckinEmbarqueRepository.cs`: `ContarPartidasPorAnoAsync(int ano)` com `join` checkins × jogos, `where c.EmbarcouIda && j.Finalizado && j.Data >= inicio && j.Data < fim` (intervalo UTC), `group by c.ParticipanteId`.
3. `Application/Interfaces/IJogoRepository.cs` + `Infrastructure/Repositories/JogoRepository.cs`: `GetAnosComJogoFinalizadoAsync()` (materializa `Data` e usa `.Year` em C#).
4. `Application/Services/PremiacaoService.cs`: `ObterAsync(int?)` conforme o design (ano de Brasília, validação 2000–2100, nomes por `GetByIdsAsync`, ordenação `Partidas` desc + `Nome` asc pt-BR, `Anos` = finalizados ∪ {`anoAtual`,`anoAlvo`} desc).
5. `Api/Controllers/PremiacaoController.cs` (`api/premiacao`, `[Authorize]`, `GET` com `[FromQuery] int? ano`) e `AddScoped<PremiacaoService>()` no `Program.cs`.
**Validation:**
- [ ] `grep -n "EXTRACT" backend/src/CaronaAlvinegra.Infrastructure/Repositories/CheckinEmbarqueRepository.cs` **não** encontra nada.
- [ ] `grep -n "api/premiacao" backend/src/CaronaAlvinegra.Api/Controllers/PremiacaoController.cs`.
- [x] `dotnet build` (L1) 0 erros / 0 avisos.
**Status:** [x] done

### Task 6: Backend — testes

**Objective:** Cobrir finalização, guardas, leitura em jogo finalizado, premiação e painel.
**Requirements Covered:** FR-010
**Design References:** "Testing Strategy"
**Actions:**
1. Novo `JogoFinalizacaoTests.cs` (UTC obrigatório, idempotência, `GarantirAberto`, `Atualizar` em finalizado não altera campos).
2. `JogoServiceTests.cs`: `FinalizarAsync` (marca, inexistente → `null`), `AtualizarAsync`/`ExcluirAsync` em finalizado, `Cenario` com `TimeProvider` fixo.
3. `ConvocacaoServiceTests`, `PagamentoServiceTests`, `CheckinServiceTests`, `AlocacaoServiceTests`/`AlocacaoResponsavelTests`: guarda em cada método de escrita + leitura funcionando em jogo finalizado.
4. Novo `PremiacaoServiceTests.cs` (vazio, ordenação/empate pt-BR, ano de Brasília na virada, `Ano inválido.`, `Anos`, participante sem nome descartado).
5. `PainelServiceTests.cs`: jogo finalizado fora de `ProximoJogo`/`ProximosJogos`/`JogosFuturos`.
6. `TestFakes.cs` e fakes locais: novos membros de `IJogoRepository`/`ICheckinEmbarqueRepository`; helper para finalizar jogo.
**Validation:**
- [ ] `dotnet test` (L1) 0 falhas, com os novos testes listados na saída.
- [x] `grep -rn "Jogo finalizado. Não é possível alterar." backend/tests | wc -l` ≥ 5 (um por serviço).
**Status:** [x] done

### Task 7: Frontend — tipos, client, navegação, ícone, rota e `PremiacaoPage`

**Objective:** A tela `/premiacao` ("Premiação do Carona") funciona com a divisão de anos (2027/2026/…), busca por nome e ranking; a navegação (topo e "Mais") chega nela.
**Requirements Covered:** FR-007, FR-008
**Design References:** "`types/index.ts`", "`api/client.ts`", "`navegacao.ts`", "`PremiacaoPage.tsx`"
**Actions:**
1. `types/index.ts`: `Jogo.finalizado/finalizadoEm`; `PremiacaoItem`; `PremiacaoResposta`.
2. `api/client.ts`: `finalizarJogo` e `obterPremiacao`.
3. `lib/navegacao.ts`: `/premiacao` em `NAVEGACAO_PRINCIPAL` (depois de `/dia-do-jogo`), excluída de `ABAS_MOBILE` e em `ORDEM_MAIS` (depois de `/estadios`).
4. `components/Icone.tsx`: ícone `premiacao`.
5. `App.tsx`: rota `/premiacao`.
6. Novo `pages/PremiacaoPage.tsx` conforme o design (divisão de anos em botões `.anos` com o ativo em `.ativo`/`aria-pressed`, posição `#` da lista completa, filtro no cliente, estados de carregando/erro/vazio).
**Validation:**
- [ ] `npm run build` exit 0.
- [ ] `grep -n "premiacao" frontend/src/lib/navegacao.ts frontend/src/App.tsx` encontra a rota nas três listas.
- [x] `grep -c "useBusca\|CampoBusca\|TabelaRolavel\|className=\"anos\"" frontend/src/pages/PremiacaoPage.tsx` ≥ 4.
**Status:** [x] done

### Task 8: Frontend — selo "Finalizado", botão Finalizar e bloqueio das telas

**Objective:** O jogo finalizado é visível e inalterável pela UI; o Jones finaliza o jogo por `Jogos` e por `Dia do jogo`.
**Requirements Covered:** FR-009
**Design References:** "`index.css`", "`JogosPage.tsx`", "`JogoFormPage.tsx`", demais telas
**Actions:**
1. `index.css`: `.selo-finalizado` logo depois de `.selo-escalado` e o bloco da divisão de anos (`.anos` + `.anos button.ativo`) — únicas adições.
2. `JogosPage`: manter `Participantes`/`Pré-lista`/`Ver vans` sempre; quando `finalizado`, selo `Finalizado` em `td-acoes` **sem** `Editar`/`Excluir`/`Finalizar`; quando aberto, `Editar`/`Excluir` + botão `Finalizar` com `window.confirm` → `finalizarJogo` → `carregar()`.
3. `JogoFormPage`: aviso `.aviso`, campos `disabled`, sem o botão `Salvar` (`Voltar` permanece).
4. `AlocacaoPage`, `JogoParticipantesPage`, `PagamentosPage`, `DiaDoJogoPage`: aviso `.aviso` + `finalizado` somado a todo `disabled` existente (`processando`/`ocupado`); em `AlocacaoPage`, `PessoaArrastavel` com `disabled={processando || finalizado}`, `Coluna` ganha prop `disabled` → `useDroppable({ id, data, disabled })` e `aoTerminarArrasto` retorna cedo.
5. `DiaDoJogoPage`: no cabeçalho do jogo, selo `Finalizado` (quando finalizado) ou botão `Finalizar jogo` (quando aberto, mesmo confirm → `finalizarJogo` → `carregarJogos()`).
**Validation:**
- [ ] `npm run build` exit 0; CSS ≤ 28.672 e ≤ 7.168; `git diff --stat frontend/src/index.css` mostra só os blocos `.selo-finalizado` e `.anos`.
- [ ] `grep -rn "Jogo finalizado. Não é possível alterar." frontend/src/pages | wc -l` ≥ 5.
- [ ] Em `JogosPage` o jogo finalizado mantém `Participantes`/`Pré-lista`/`Ver vans` clicáveis.
- [x] Leitura segue habilitada: PDF, lista oficial e pré-lista continuam clicáveis em jogo finalizado.
**Status:** [x] done

### Task 9: Validação final — build, testes, CSS, migração local e smoke

**Objective:** Fechar os NFRs e provar o congelamento e a premiação no Docker local.
**Requirements Covered:** FR-001..FR-010, NFR-001..NFR-004
**Design References:** "Testing Strategy", "Migration / Rollback"
**Actions:**
1. `dotnet build` e `dotnet test` em `backend/CaronaAlvinegra.sln` (Lição L1): 0 erros, 0 avisos, 0 falhas.
2. `npm run build` em `frontend/` e medir o CSS (`wc -c` e `gzip -c … | wc -c`): ≤ 28.672 / ≤ 7.168.
3. **Smoke local:** `docker compose up -d --build backend frontend`; `\d "Jogos"` (duas colunas novas, legados `Finalizado = f`/`FinalizadoEm NULL`); `POST /api/jogos/{id}/finalizar` → `200`; repetir → mesmo `finalizadoEm`; todas as escritas → `400 "Jogo finalizado. Não é possível alterar."`; todas as leituras → `200`; `GET /api/painel` sem o jogo finalizado; `GET /api/premiacao` com o ranking, `?ano=` filtrando, `?ano=1800` → `400 "Ano inválido."`; check-in só de volta e jogo não finalizado **não** contam; jogo com `data` em **2025** finalizado hoje soma em `?ano=2025` e não em 2026 (o ano é o do jogo, não o da finalização) e `2025` aparece em `anos`; bundle servido com `/api/premiacao`.
4. Conferir que `Alocador`, `ListaOficialService`, `PreListaService`, `VansPdfService`, `QuestPdfVansRenderer`, `PrevisaoDemandaService`, `CopilotoService`, `ExplicacaoAlocacaoService`, `Pseudonimizador`, `predictor/**` e `frontend/src/pwa/**` não mudaram, e que `index.css` mudou só em `.selo-finalizado` e `.anos`.
5. Registrar o resultado no relatório do spec e reverter os dados de smoke.
**Validation:**
- [x] `dotnet build` (Lição L1) 0 erros/0 avisos; `dotnet test` (Lição L1) 0 falhas.
- [x] `npm run build` exit 0; CSS ≤ 28.672 e ≤ 7.168; `index.css` só com `.selo-finalizado` e `.anos`.
- [x] Migração `AddFinalizacaoJogo` aplicada no Postgres local; APIs e tela conforme o smoke.
- [x] Bundles servidos contêm `/api/premiacao`.
**Status:** [x] done

## Registro do smoke test (2026-12-22, local)

- `dotnet build backend/CaronaAlvinegra.sln` (Lição L1): **0 erros / 0 avisos**; `dotnet test`: **412 aprovados, 0 falhas** (29 novos: 7 `JogoFinalizacaoTests`, 7 `PremiacaoServiceTests`, 3 `JogoServiceTests`, 2 `ConvocacaoServiceTests`, 2 `PagamentoServiceTests`, 2 `CheckinServiceTests`, 2 `AlocacaoServiceTests`, 1 `AlocacaoResponsavelTests`, 1 `PainelServiceTests`).
- `npm run build` em `frontend/`: exit 0; CSS `27.345` bytes / `6.058` gzip (teto 28.672 / 7.168). `index.css` ganhou só `.selo-finalizado`, `.anos` e `.anos button.ativo`.
- Migração `20261222033538_AddFinalizacaoJogo` aplicada no Docker local: `\d "Jogos"` mostra `Finalizado boolean NOT NULL DEFAULT false` e `FinalizadoEm timestamptz NULL`; os 4 jogos legados seguem `Finalizado = f`.
- **Smoke da API (56 checks, 0 falhas)** com dois jogos de smoke (um de 2025-05-10, um futuro 2026-12-30):
  `POST /api/jogos/{id}/finalizar` → `200` com `finalizado: true` e `finalizadoEm`; repetir → `200` com o **mesmo** `finalizadoEm` (`2026-12-22T03:56:13.352136Z`); jogo inexistente → `404`.
  Em jogo finalizado, as **19** escritas → `400 "Jogo finalizado. Não é possível alterar."` (PUT/DELETE jogo, convocar, remover individual e em lote, marcar/desmarcar pago individual e em lote, embarcar/desembarcar ida e volta, alocar, criar/remover van, responsável de van, criar/remover spin, mover).
  As **8** leituras → `200` (alocação, resumo, convocados, pagamentos, check-ins, lista oficial, pré-lista, PDF `%PDF-`).
  `GET /api/painel`: o jogo futuro finalizado saiu de `proximosJogos` e `jogosFuturos` caiu de 5 para 4.
  `GET /api/premiacao?ano=2025` → só quem embarcou **na ida** conta (quem só tem check-in de volta não aparece); jogo **não** finalizado não conta; a partida do jogo de 2025 finalizado hoje somou em **2025**, não em 2026, e `2025` apareceu em `anos` (`[2026, 2025]`); `?ano=1800` → `400 "Ano inválido."`; sem `ano` → ano corrente de Brasília (2026).
- Bundle servido pelo nginx contém `/api/premiacao`.
- Dados de smoke removidos (2 jogos apagados por `psql` — cascade em convocações/pagamentos/check-ins/alocações — e o estádio de smoke excluído pela API): banco de volta a 4 jogos, 1 estádio (o real "Nilton Santos"), 118 pagamentos, 13 check-ins e **0 jogos finalizados**.
- `Alocador`, `ListaOficialService`, `PreListaService`, `VansPdfService`, `QuestPdfVansRenderer`, `PrevisaoDemandaService`, `CopilotoService`, `ExplicacaoAlocacaoService`, `Pseudonimizador`, `predictor/**` e `frontend/src/pwa/**` intocados (mtimes anteriores a esta sessão).
- **Desvio do design (1):** em `JogoService.FinalizarAsync` o instante é truncado para **microssegundos** (`agoraUtc.Ticks - agoraUtc.Ticks % 10`) antes de `Jogo.Finalizar`. Motivo: o Postgres guarda `timestamptz` com precisão de microssegundos, então a 1ª resposta (valor em memória, 7 casas) e a repetição (lida do banco, 6 casas) diferiam em `finalizadoEm`, quebrando a idempotência observável exigida em FR-003.
