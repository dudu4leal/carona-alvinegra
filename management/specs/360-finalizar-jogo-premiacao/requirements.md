---
name: finalizar-jogo-premiacao
status: verified
references: V23
---

# Spec 360: Finalizar o jogo (congelamento) e premiação do carona

## Value Delivery

> **V23: Fim do jogo e premiação do carona**
>
> O jogo ganha um estado **finalizado**: o Jones fecha o jogo (**irreversível**) e nada mais nele
> pode ser alterado — editar/excluir o jogo, convocar/remover, marcar/desmarcar pago,
> marcar/desmarcar embarque (ida e volta) e toda a alocação (alocar, vans, spins, responsável,
> mover) passam a responder `Jogo finalizado. Não é possível alterar.`. A leitura continua livre
> (alocação, convocação, pagamentos, check-in, lista oficial, pré-lista, PDF, painel) e o painel
> **Início** deixa de tratar jogo finalizado como próximo jogo.
>
> Com o jogo fechado nasce a **Premiação do Carona**: uma página com o ranking do ano em que cada
> participante soma **uma partida por jogo finalizado em que embarcou na ida** (check-in). A
> contagem é **derivada por consulta** — não existe coluna de contador nem rotina de virada: o
> "zerar no fim do ano" é apenas o filtro pelo **ano da data do jogo** (intervalo UTC, Lições
> L3/L4), e a divisão de anos na tela entrega o histórico de graça. Só jogo finalizado entra na contagem;
> excluir um participante apaga o histórico dele (check-ins em cascata).

## Supersessions

| Spec | O que muda |
|---|---|
| 50 (gestao-jogos) | `Jogo` ganha `Finalizado`/`FinalizadoEm`; `JogoResponse` ganha os dois campos; novo `POST /api/jogos/{id}/finalizar`; editar e excluir jogo finalizado passam a responder `400`. |
| 60 (marcacao-pagamento) / 120 (alocacao-manual) / 140 (convocacao-jogo) / 160 (alocacao-manual-outra-rota) / 211 (checkin-embarque) | Toda **escrita** no jogo finalizado é rejeitada (`400`); a leitura permanece idêntica. |
| 270 (painel-inicial-e-mobile) | O painel deixa de considerar jogo finalizado em `ProximoJogo`, `ProximosJogos` e `JogosFuturos`. |
| 350 (estadios) | O NFR que mantinha `frontend/src/index.css` intocado passa a permitir **duas** adições (`.selo-finalizado` e `.anos`/`.anos button.ativo`), dentro do mesmo teto de CSS. |

## Dependencies

| Spec | O que usa |
|---|---|
| 20 (modelo-dominio) / 50 (gestao-jogos) | `Jogo`, `JogoService`, `JogoDtos`, `JogosController` |
| 60 / 120 / 140 / 160 / 211 | serviços de escrita que recebem a guarda: `PagamentoService`, `AlocacaoService`, `ConvocacaoService`, `CheckinService` |
| 270 (painel-inicial-e-mobile) | `PainelService` (filtro de próximos jogos) e padrão de telas/`InicioPage` |
| 280 (busca-e-ordenacao-nas-listas) | `CampoBusca`, `useBusca`, `TabelaRolavel` |
| 150 (design-system-ui) | `CabecalhoPagina`, `.selo`, `.aviso`, `.vazio`, `.erro`, `.carregando` |
| 211 / 212 / 320 | `CheckinEmbarque.EmbarcouIda` e `ICheckinEmbarqueRepository` (fonte da contagem) e a fila offline do PWA |
| L3 / L4 | `Jogo.Data` é data de calendário gravada em `00:00` UTC; horário de Brasília = UTC-3 sem DST |

## Functional Requirements

### FR-001: Domínio — finalização no `Jogo`

- [ ] `Jogo` ganha `public bool Finalizado { get; private set; }` e
      `public DateTime? FinalizadoEm { get; private set; }` (iniciam `false`/`null`).
- [ ] Novo `public void Finalizar(DateTime finalizadoEmUtc)`:
      - `finalizadoEmUtc.Kind != DateTimeKind.Utc` →
        `throw new DomainException("A data de finalização deve ser UTC.")`;
      - **idempotente**: se `Finalizado` já é `true`, retorna sem alterar nada (preserva o
        `FinalizadoEm` original);
      - senão `Finalizado = true; FinalizadoEm = finalizadoEmUtc;`.
- [ ] Novo `public void GarantirAberto()`: se `Finalizado` →
      `throw new DomainException("Jogo finalizado. Não é possível alterar.")`.
- [ ] `Atualizar(...)` chama `GarantirAberto()` na **primeira linha** (antes de qualquer
      atribuição — a entidade não fica parcialmente alterada).
- [ ] **Não** existe método nem endpoint de reabertura: a finalização é **irreversível**.

### FR-002: Persistência e migração

- [ ] `JogoConfiguration`: `builder.Property(j => j.Finalizado).IsRequired();` e
      `builder.Property(j => j.FinalizadoEm);` (nullable).
- [ ] Migração EF `AddFinalizacaoJogo` (executar com o prefixo da Lição **L1**):
      - `migrationBuilder.AddColumn<bool>(name: "Finalizado", table: "Jogos", type: "boolean", nullable: false, defaultValue: false);`
      - `migrationBuilder.AddColumn<DateTime>(name: "FinalizadoEm", table: "Jogos", type: "timestamp with time zone", nullable: true);`
      - `Down`: `DropColumn("FinalizadoEm", "Jogos")` e `DropColumn("Finalizado", "Jogos")`.
      - **Sem backfill**: os jogos existentes ficam `Finalizado = false` / `FinalizadoEm NULL`.
      - `.Designer.cs` e `ApplicationDbContextModelSnapshot.cs` no mesmo commit.

### FR-003: API — finalizar jogo

- [ ] `JogoResponse` ganha `bool Finalizado, DateTime? FinalizadoEm` **no fim** (depois de
      `PontoEmbarque`).
- [ ] `JogoService` passa a injetar `TimeProvider relogio` (último parâmetro do construtor).
- [ ] Novo `JogoService.FinalizarAsync(Guid id)` → `Task<JogoResponse?>`:
      - `await _jogos.GetByIdAsync(id)`; se `null` → devolve `null`;
      - `jogo.Finalizar(_relogio.GetUtcNow().UtcDateTime)`;
      - `_jogos.Update(jogo)` + `await _jogos.SaveChangesAsync()`;
      - devolve `ParaResponse(jogo, jogo.Competicao, jogo.Adversario)`.
      - Chamar duas vezes devolve `200` com o **mesmo** `FinalizadoEm` (idempotência de FR-001).
- [ ] `JogoService.AtualizarAsync` e `JogoService.ExcluirAsync` chamam `jogo.GarantirAberto()`
      logo após o `if (jogo is null) return null;` (a de `AtualizarAsync` repete a de
      `Jogo.Atualizar`, por clareza).
- [ ] `JogoService.ParaResponse` mapeia `jogo.Finalizado` e `jogo.FinalizadoEm` no fim.
- [ ] `JogosController` ganha:
      `[HttpPost("{id:guid}/finalizar")]` → `ActionResult<JogoResponse>`;
      `var jogo = await _service.FinalizarAsync(id); return jogo is null ? NotFound() : Ok(jogo);`.

### FR-004: Guarda de escrita — congelamento do jogo

- [ ] Depois de finalizado, **toda** operação de escrita do jogo lança
      `DomainException("Jogo finalizado. Não é possível alterar.")` (o
      `DomainExceptionMiddleware` converte em `400` com `{ "message": ... }`).
- [ ] A guarda é sempre `jogo.GarantirAberto()` imediatamente **após** carregar o jogo
      (`await _jogos.GetByIdAsync(jogoId)`), nos métodos:

      | Serviço | Métodos com a guarda |
      |---|---|
      | `JogoService` | `AtualizarAsync`, `ExcluirAsync` |
      | `ConvocacaoService` | `AdicionarAsync`, `RemoverAsync`, `RemoverVariosAsync` |
      | `PagamentoService` | `MarcarPagoAsync`, `DesmarcarPagoAsync`, `MarcarPagoVariosAsync`, `DesmarcarPagoVariosAsync` |
      | `CheckinService` | `MarcarEmbarqueAsync`, `DesmarcarEmbarqueAsync` |
      | `AlocacaoService` | `AlocarJogoAsync`, `CriarVanAsync`, `RemoverVanAsync`, `CriarSpinAsync`, `RemoverSpinAsync`, `MoverAsync`, `DefinirResponsavelVanAsync` |

- [ ] `AlocacaoService.DefinirResponsavelVanAsync` hoje **não** carrega o jogo: passa a fazer
      `var jogo = await _jogos.GetByIdAsync(jogoId); if (jogo is null) return null; jogo.GarantirAberto();`
      antes de `_alocacoes.GetByJogoAsync(jogoId)`.
- [ ] Onde o padrão atual é `if (await _jogos.GetByIdAsync(jogoId) is null) return null;`, trocar
      por `var jogo = await _jogos.GetByIdAsync(jogoId); if (jogo is null) return null; jogo.GarantirAberto();`.
- [ ] **Nenhuma outra regra** desses serviços muda (mesmas validações, mesmas mensagens, mesma
      ordem de checagens depois da guarda).
- [ ] Leitura **não** muda: `ListarAsync`, `ObterAsync`, `ObterResumoAsync`, lista oficial,
      pré-lista, PDF das vans, painel, previsão de demanda e explicação continuam funcionando
      em jogo finalizado. O `CopilotoService`/Biriba só **interpreta** o comando (não escreve);
      quando o Jones **aplica** a proposta, o frontend chama os endpoints normais, que já
      respondem `400` — nenhuma mudança de código no copiloto.

### FR-005: Painel ignora jogo finalizado

- [ ] `PainelService.ObterAsync`: o filtro de `futuros` passa a ser
      `!jogo.Finalizado && DateOnly.FromDateTime(jogo.Data) >= hojeBrasilia`.
      `ProximoJogo`, `ProximosJogos` e `JogosFuturos` decorrem do mesmo `futuros`.
- [ ] `PainelDtos`/`JogoPainelResponse` **não** mudam (não é preciso expor `finalizado` no painel).

### FR-006: Contagem de partidas e endpoint de premiação

- [ ] **Regra de contagem (derivada, sem coluna de contador):** as partidas de um participante
      no ano `A` = número de jogos **distintos** em que existe `CheckinEmbarque` com
      `EmbarcouIda = true` **e** o `Jogo` tem `Finalizado = true` **e** `Jogo.Data` no intervalo
      `[A-01-01T00:00:00Z, (A+1)-01-01T00:00:00Z)`. O índice único
      `(ParticipanteId, JogoId)` garante 1 linha por jogo.
- [ ] O ano é o **ano da data de calendário** de `Jogo.Data` (gravada em `00:00` UTC — Lição L3).
      A seleção é feita por **intervalo UTC** (`>= inicio && < fim`), **nunca** por
      `EXTRACT(YEAR FROM ...)`/`Data.Year` em SQL — a extração de ano de `timestamptz` depende do
      fuso da sessão do Postgres (Lição L4).
- [ ] **O ano é o do jogo, não o da finalização:** finalizar em 02/01/2027 um jogo de 31/12/2026
      soma a partida em **2026** (e 2026 passa a existir em `Anos`). **Não** existe trava,
      bloqueio nem fechamento por ano — decisão de produto.
- [ ] `ICheckinEmbarqueRepository` ganha
      `Task<List<PartidaContagem>> ContarPartidasPorAnoAsync(int ano)`.
- [ ] `CheckinEmbarqueRepository` implementa com `join` `CheckinsEmbarque × Jogos`,
      `where c.EmbarcouIda && j.Finalizado && j.Data >= inicio && j.Data < fim`,
      `group by c.ParticipanteId` → `new PartidaContagem(g.Key, g.Count())`
      (com `inicio = new DateTime(ano, 1, 1, 0, 0, 0, DateTimeKind.Utc)` e `fim = inicio.AddYears(1)`).
- [ ] `IJogoRepository` ganha `Task<List<int>> GetAnosComJogoFinalizadoAsync()`;
      `JogoRepository` materializa `_context.Jogos.Where(j => j.Finalizado).Select(j => j.Data)`
      e devolve `datas.Select(d => d.Year).Distinct().ToList()` (o `.Year` é calculado em C# sobre
      o `DateTime` UTC materializado — sem `EXTRACT` no SQL).
- [ ] Novo `backend/src/CaronaAlvinegra.Application/Dtos/PremiacaoDtos.cs`:
      - `public record PartidaContagem(Guid ParticipanteId, int Partidas);`
      - `public record PremiacaoItemResponse(Guid ParticipanteId, string Nome, int Partidas);`
      - `public record PremiacaoResponse(int Ano, List<PremiacaoItemResponse> Itens, List<int> Anos);`
- [ ] Novo `backend/src/CaronaAlvinegra.Application/Services/PremiacaoService.cs`:
      - injeta `ICheckinEmbarqueRepository`, `IJogoRepository`, `IParticipanteRepository`,
        `TimeProvider`;
      - `anoAtual` = ano da data de **Brasília** (`_relogio.GetUtcNow().UtcDateTime + (-3h)`);
        `anoAlvo = ano ?? anoAtual`;
      - `anoAlvo < 2000 || anoAlvo > 2100` → `throw new DomainException("Ano inválido.")`;
      - busca `ContarPartidasPorAnoAsync(anoAlvo)`; nomes via
        `IParticipanteRepository.GetByIdsAsync(ids)` (`ids.Count == 0` → lista vazia, sem chamar o
        repositório de participantes); contagem de `ParticipanteId` sem nome correspondente é
        descartada (participante removido entre as duas consultas);
      - `Itens` ordenados por `Partidas` **desc** e depois por `Nome` **asc** com comparador pt-BR
        case-insensitive (`StringComparer.Create(CultureInfo.GetCultureInfo("pt-BR"), ignoreCase: true)`,
        como `ConvocacaoService`);
      - `Anos` = `GetAnosComJogoFinalizadoAsync()` ∪ `{ anoAtual }` ∪ `{ anoAlvo }`, distintos,
        **desc**;
      - participante sem partida no ano **não** aparece.
- [ ] Novo `backend/src/CaronaAlvinegra.Api/Controllers/PremiacaoController.cs`:
      `[ApiController]`, `[Route("api/premiacao")]`, `[Authorize]`,
      `[HttpGet] Obter([FromQuery] int? ano)` → `Ok(await _service.ObterAsync(ano))`.
- [ ] `Program.cs`: `builder.Services.AddScoped<PremiacaoService>();`.

### FR-007: Frontend — tipos, client e navegação

- [ ] `frontend/src/types/index.ts`:
      - `Jogo` ganha `finalizado: boolean; finalizadoEm: string | null;` (no fim);
      - novos `PremiacaoItem { participanteId: string; nome: string; partidas: number }` e
        `PremiacaoResposta { ano: number; itens: PremiacaoItem[]; anos: number[] }`.
- [ ] `frontend/src/api/client.ts`:
      - `finalizarJogo(jogoId: string): Promise<Jogo>` → `api.post<Jogo>(`/api/jogos/${jogoId}/finalizar`)`
        devolvendo `response.data`;
      - `obterPremiacao(ano?: number): Promise<PremiacaoResposta>` →
        `api.get<PremiacaoResposta>('/api/premiacao', { params: ano ? { ano } : undefined })`
        devolvendo `response.data`.
- [ ] `frontend/src/lib/navegacao.ts`:
      - `NAVEGACAO_PRINCIPAL` ganha `{ para: '/premiacao', label: 'Premiação', icone: 'premiacao' }`
        **depois** de `/dia-do-jogo`;
      - `ABAS_MOBILE` passa a excluir também `'/premiacao'` (mantém as 4 abas + `Mais`);
      - `ORDEM_MAIS` ganha `'/premiacao'` **depois** de `'/estadios'`.
- [ ] `frontend/src/components/Icone.tsx`: `NomeIcone` ganha `'premiacao'` e `CAMINHOS` ganha
      `premiacao: 'M12 13a4 4 0 1 0 0-8 4 4 0 0 0 0 8ZM9 12.5 7 21l5-2.5L17 21l-2-8.5'`.
- [ ] `frontend/src/App.tsx`: `<Route path="/premiacao" element={<PremiacaoPage />} />`.

### FR-008: Frontend — tela "Premiação do Carona"

- [ ] Novo `frontend/src/pages/PremiacaoPage.tsx`:
      - `CabecalhoPagina` com `titulo="Premiação do Carona"` e
        `subtitulo={`Embarcou (ida) em jogos finalizados de ${ano}`}` (quando `ano` já carregou);
      - no primeiro load chama `obterPremiacao()` (sem ano) e guarda `ano`, `itens`, `anos`;
      - **divisão de anos** (é ela que guarda o histórico):
        `<div className="anos" role="group" aria-label="Ano">` com um `<button type="button">` por
        ano de `anos` (já em ordem desc — o mais recente primeiro),
        `aria-pressed={ano === a}` e `className={ano === a ? 'ativo' : undefined}`; clicar refaz
        `obterPremiacao(a)` e atualiza `ano`/`itens`/`anos`. Ex.: clicar `2026` mostra o ranking de
        2026, clicar `2027` mostra o de 2027;
      - `CampoBusca` (`placeholder="Pesquisar por nome"`) + `useBusca(itens, busca, textosDoItem)`
        com `textosDoItem = (i: PremiacaoItem) => [i.nome]` — filtro **no cliente**, sem nova chamada;
      - `TabelaRolavel` com `<thead>` (`#`, `Participante`, `Partidas`) e uma linha por item:
        posição = índice **na lista completa** (`itens`), não na filtrada
        (mapa `participanteId → posição 1-based` montado com `useMemo` sobre `itens`);
        a tabela **não** é ordenável (a ordem é a da API: partidas desc, nome asc);
      - estados: `carregando` → `<p className="carregando">Carregando…</p>`;
        erro → `<p className="erro">{erro}</p>`;
        `itens.length === 0` → `<p className="vazio">Nenhuma partida registrada em {ano}.</p>`;
        busca sem resultado → `<p className="vazio">Nenhum participante encontrado.</p>`;
      - reusa `.pagina-topo`, `.tabela-rolavel`, `.vazio`, `.erro`, `.carregando`; o **único** CSS
        novo da tela é o bloco `.anos` (ver FR-009).

### FR-009: Frontend — selo "Finalizado", botão Finalizar e bloqueio das telas

- [ ] `frontend/src/index.css`: **duas** adições no spec:
      - `.selo-finalizado`, espelhando `.selo-escalado`
        (`color: var(--ink-muted); background: var(--realce-suave); border-color: var(--line-strong);`),
        declarada logo depois de `.selo-escalado`;
      - `.anos` (contêiner da divisão de anos da `PremiacaoPage`:
        `display: flex; gap: 0.4rem; flex-wrap: wrap; margin: 0.5rem 0 1rem;`) e
        `.anos button.ativo`
        (`background: var(--ink); border-color: var(--ink); color: var(--ink-contraste);`),
        declarados no fim do grupo de componentes (os botões herdam o `button` global).
- [ ] `frontend/src/pages/JogosPage.tsx` (célula `td-acoes`; os botões atuais são
      `Participantes`, `Pré-lista`, `Ver vans`, `Editar`, `Excluir`):
      - `Participantes`, `Pré-lista` e `Ver vans` são **leitura** e continuam renderizados em
        qualquer jogo (finalizado ou não);
      - quando `jogo.finalizado`: **sem** `Editar`, **sem** `Excluir` e **sem** `Finalizar`;
        acrescentar `<span className="selo selo-finalizado">Finalizado</span>`;
      - quando **não** finalizado: `Editar` e `Excluir` como hoje, mais o botão `Finalizar` →
        `window.confirm(`Finalizar "${jogo.adversarioNome}"? Depois de finalizado, o jogo não pode mais ser alterado.`)`
        → `await finalizarJogo(jogo.id)` → recarrega a lista (`carregar()`); erro →
        `setErro(apiErrorMessage(error))`.
- [ ] `frontend/src/pages/JogoFormPage.tsx`: se `jogo.finalizado` →
      `<p className="aviso">Jogo finalizado. Não é possível alterar.</p>` no topo, `disabled` em
      todos os campos (selects de competição/adversário/estádio, data, horário e embarque) e o
      `<button type="submit">Salvar</button>` **não** é renderizado; o botão `Voltar` permanece.
- [ ] `AlocacaoPage`, `JogoParticipantesPage`, `PagamentosPage`, `DiaDoJogoPage`: quando o jogo
      selecionado tem `finalizado === true`:
      - `<p className="aviso">Jogo finalizado. Não é possível alterar.</p>` no topo do conteúdo;
      - `finalizado` entra como condição **adicional** em todo `disabled` já existente
        (`processando` em `AlocacaoPage`/`JogoParticipantesPage`/`PagamentosPage`; `ocupado` em
        `DiaDoJogoPage`), cobrindo: alocar, criar/remover van e spin, definir responsável,
        mover/convocar/desconvocar, marcar/desmarcar pago, embarcar/desembarcar (ida e volta) e
        os botões de lote;
      - `AlocacaoPage`: as 3 chamadas de `<PessoaArrastavel>` passam a
        `disabled={processando || finalizado}` (o componente já repassa `disabled` ao
        `useDraggable`); o componente `Coluna` ganha a prop `disabled: boolean` e a repassa ao
        `useDroppable({ id, data: dados, disabled })`, com `disabled={finalizado}` nas 3
        chamadas; `aoTerminarArrasto` retorna cedo quando `finalizado`.
- [ ] `frontend/src/pages/DiaDoJogoPage.tsx`: no parágrafo do cabeçalho do jogo
      (`{jogoSelecionado && (<p>…)}`), acrescentar o selo
      `<span className="selo selo-finalizado">Finalizado</span>` quando `finalizado` e, quando
      **não** finalizado, o botão `Finalizar jogo` com o mesmo `window.confirm` →
      `await finalizarJogo(jogoId)` → `carregarJogos()`.
- [ ] Leituras continuam habilitadas nas telas: PDF das vans (`JogoVansPage`), lista oficial
      (`ListaPage`), pré-lista (`ModalPreLista`), navegação e filtros.

### FR-010: Testes

- [ ] Novo `backend/tests/CaronaAlvinegra.Domain.Tests/JogoFinalizacaoTests.cs`:
      - `Finalizar` com `Kind = Unspecified`/`Local` → `"A data de finalização deve ser UTC."`;
      - `Finalizar` com UTC marca `Finalizado`/`FinalizadoEm`;
      - `Finalizar` duas vezes mantém o primeiro `FinalizadoEm` (idempotente);
      - `GarantirAberto` em jogo finalizado → `"Jogo finalizado. Não é possível alterar."`;
      - `Atualizar` em jogo finalizado lança e **não** altera nenhum campo.
- [ ] `JogoServiceTests`: `FinalizarAsync` marca e devolve `Finalizado`/`FinalizadoEm`; inexistente
      → `null`; `AtualizarAsync`/`ExcluirAsync` em jogo finalizado → mensagem exata; o `Cenario`
      passa a injetar `TimeProvider` fixo.
- [ ] `ConvocacaoServiceTests`, `PagamentoServiceTests`, `CheckinServiceTests`,
      `AlocacaoServiceTests`/`AlocacaoResponsavelTests`: um caso por serviço garantindo que a
      escrita em jogo finalizado lança `"Jogo finalizado. Não é possível alterar."` e que a
      **leitura** (`ListarAsync`/`ObterAsync`/`ObterResumoAsync`) continua funcionando.
- [ ] Novo `PremiacaoServiceTests.cs` (fakes de `ICheckinEmbarqueRepository`,
      `IJogoRepository`, `IParticipanteRepository` e `TimeProvider` fixo):
      - ano sem partidas → `Itens` vazio;
      - ordenação: `Partidas` desc e, no empate, `Nome` asc (pt-BR, ignorando caixa/acento);
      - `ano` nulo usa o ano de **Brasília** (caso de virada: `2027-01-01T01:00Z` → ano 2026);
      - `ano` fora de 2000–2100 → `"Ano inválido."`;
      - `Anos` = anos com jogo finalizado ∪ `{anoAtual, anoAlvo}`, desc;
      - participante removido (contagem sem nome) é descartado.
- [ ] `PainelServiceTests`: jogo finalizado não aparece em `ProximoJogo`/`ProximosJogos` e não
      conta em `JogosFuturos`.
- [ ] `TestFakes.cs`: helpers para finalizar jogo (`JogoDeTeste.Finalizar(jogo)` ou
      `jogo.Finalizar(Utc)`), fakes ganhando `ContarPartidasPorAnoAsync` e
      `GetAnosComJogoFinalizadoAsync`.
- [ ] Atualizar os fakes de `IJogoRepository` e `ICheckinEmbarqueRepository` existentes para os
      novos membros das interfaces.

## Non-Functional Requirements

### NFR-001: Backend — build e testes

- [ ] `dotnet build backend/CaronaAlvinegra.sln` (prefixo da **L1**) com **0 erros e 0 avisos**.
- [ ] `dotnet test` com **100%** dos testes passando.

### NFR-002: Frontend — build, tipos e CSS

- [ ] `npm run build` (= `tsc --noEmit && vite build`) com exit 0.
- [ ] `frontend/src/index.css` ganha **apenas** `.selo-finalizado` e `.anos`/`.anos button.ativo`;
      CSS compilado continua `≤ 28.672` bytes minificado e `≤ 7.168` bytes gzip.

### NFR-003: Migração aditiva e reversível

- [ ] `AddFinalizacaoJogo` só adiciona as duas colunas em `Jogos` (`Finalizado` NOT NULL default
      `false`, `FinalizadoEm` NULL); sem backfill. `Down` remove na ordem inversa.
- [ ] `docker compose up -d --build backend frontend` aplica a migração; `\d "Jogos"` mostra as
      duas colunas; os jogos existentes ficam `Finalizado = f` / `FinalizadoEm NULL`.

### NFR-004: Smoke

- [ ] `POST /api/jogos/{id}/finalizar` → `200` com `finalizado: true` e `finalizadoEm` preenchido;
      repetir → `200` com o mesmo `finalizadoEm`.
- [ ] Em jogo finalizado, todas as escritas → `400 "Jogo finalizado. Não é possível alterar."`:
      `PUT`/`DELETE /api/jogos/{id}`, convocar/remover (individual e em lote), marcar/desmarcar
      pago (individual e em lote), embarcar/desembarcar (ida e volta), `POST .../alocar`,
      criar/remover van e spin, `PUT .../alocar/vans/{vanId}`, `POST .../alocar/mover`.
- [ ] Leituras em jogo finalizado → `200`: alocação, resumo, convocados, pagamentos, check-ins,
      lista oficial, pré-lista, PDF das vans; `GET /api/painel` não devolve o jogo finalizado.
- [ ] `GET /api/premiacao` → ranking do ano com os participantes que embarcaram (ida) em jogos
      finalizados, ordenado; `GET /api/premiacao?ano=<outro>` filtra; `?ano=1800` → `400
      "Ano inválido."`; participante que só tem check-in de volta não aparece; jogo não finalizado
      não conta.
- [ ] Jogo com data de **2025** finalizado hoje → soma em `?ano=2025` e **não** em 2026 (prova que
      o ano é o do jogo, não o da finalização); `2025` passa a aparecer em `anos`.
- [ ] No frontend: `/premiacao` mostra a **divisão de anos** (2027/2026/…), troca o ranking ao
      clicar no ano e busca por nome; em `Jogos` o jogo
      finalizado mostra o selo e não oferece `Editar`/`Excluir`; `Dia do jogo` finaliza o jogo;
      as telas de escrita ficam desabilitadas com o aviso.

## Constraints

- Sem dependência nova (backend ou frontend).
- Mensagens exatas: `"A data de finalização deve ser UTC."`,
  `"Jogo finalizado. Não é possível alterar."`, `"Ano inválido."`.
- **Não** criar coluna de contador, tabela de ranking nem rotina de reset anual: a contagem é
  sempre derivada do `CheckinEmbarque` + `Jogos.Finalizado` + ano da data do jogo.
- **Não** existe endpoint/método de reabertura de jogo.
- Renomear participante/adversário/competição/estádio continua refletindo no passado e no futuro
  (regra da V11) — o congelamento não copia texto.
- Arquivos intocados: `Alocador` (serviço de domínio), `ListaOficialService`, `PreListaService`,
  `VansPdfService`, `QuestPdfVansRenderer`, `PrevisaoDemandaService`, `CopilotoService`,
  `ExplicacaoAlocacaoService`, `Pseudonimizador`, `predictor/**`, `frontend/src/pwa/**`
  (a fila offline já descarta `400`), `frontend/src/index.css` **exceto** `.selo-finalizado`,
  `.anos` e `.anos button.ativo`.

## Out of Scope

- Reabrir um jogo finalizado.
- Snapshot de nomes/textos no congelamento.
- Contador materializado ou histórico de ranking persistido.
- Exibir as partidas na lista de Participantes, no formulário do participante, no Início ou no
  Biriba/copiloto/preditor.
- Listar participantes com 0 partidas no ano; pódio, medalhas ou exportação (CSV/PDF) do ranking.
- Finalizar em lote vários jogos; agendar finalização automática por data/hora.
- Impedir a finalização por pendências (pagamentos em aberto, check-in incompleto) — a
  finalização é livre; a UI só mostra um resumo na confirmação.
- **Fechar/travar um ano** da premiação (impedir que o ranking de um ano passado mude): o ranking
  de 2026 continua podendo mudar se um jogo de 2026 for finalizado depois — isso é **desejado**
  (fechar um jogo de 2026 mais tarde soma em 2026).

## Edge Cases & Error States

- **Jogo legado (migração)** → `Finalizado = false`, `FinalizadoEm = null`; comporta-se como jogo
  aberto.
- **Finalizar duas vezes** → `200` idempotente, mantém o `FinalizadoEm` original.
- **Finalizar jogo com data futura** → permitido (ex.: jogo cancelado/remarcado); o jogo deixa de
  aparecer no painel porque `Início` também filtra `!Finalizado`.
- **Check-in offline da fila do PWA sincronizando após a finalização** → a API responde `400`
  `"Jogo finalizado. Não é possível alterar."`; `filaCheckins` já remove o item em `400` e devolve
  a mensagem em `erros` (comportamento atual, sem mudança de código).
- **Biriba/copiloto em jogo finalizado** → `POST /api/jogos/{id}/copiloto/interpretar` continua
  respondendo (só lê); ao **aplicar** a proposta, o frontend chama os endpoints normais e recebe
  `400 "Jogo finalizado. Não é possível alterar."`, exibido no chat via `apiErrorMessage`.
- **Participante excluído** → os `CheckinsEmbarque` caem por `Cascade`; ele desaparece da
  contagem do ano (decisão de produto). Contagem cujo `ParticipanteId` não tem nome é descartada.
- **Participante renomeado** → aparece com o nome novo no ranking (FK por id).
- **Jogo não finalizado** → não entra na contagem do ano, mesmo com check-ins marcados.
- **Jogo de um ano anterior finalizado depois** → conta no **ano da data do jogo** (ex.: jogo de
  31/12/2026 finalizado em 02/01/2027 soma em 2026), e aquele ano passa a aparecer em `Anos`.
  Nenhum bloqueio por ano.
- **Check-in só de volta (`EmbarcouIda = false`)** → não conta partida.
- **Empate em partidas** → ordem alfabética pt-BR (ignorando caixa/acento).
- **Ano sem jogos finalizados** → `Itens` vazio; a tela mostra
  `Nenhuma partida registrada em {ano}.`; `Anos` sempre contém o ano corrente e o solicitado.
- **`ano` fora de 2000–2100** → `400 "Ano inválido."`.
- **`ano` nulo** → ano corrente de **Brasília** (virada de ano: `2027-01-01T01:00Z` ainda é 2026).
- **Sem token / expirado** → `401` (interceptor do client leva para `/login`).
