---
name: financas
status: verified
references: V25
---

# Spec 380: Finanças — lucro por veículo, por jogo e no geral

## Value Delivery

> **V25: Finanças por veículo, por jogo e no geral**
>
> O Jones passa a ver o **dinheiro** da operação. Cada jogo ganha uma tela de **Financeiro** com
> receita, custo fixo dos veículos, custos variáveis lançados à mão e **lucro por veículo**; e uma
> tela **Finanças** separada soma tudo — **um ano específico** ou a **história toda**. As regras são
> explícitas e determinísticas: a **receita** é **R$ 65 por participante pago** e o **responsável do
> veículo é isento** (nunca gera receita, mesmo marcado como pago); cada **van custa R$ 800** e cada
> **spin R$ 460**; e cada jogo aceita **custos variáveis** (**nome + valor**) lançados enquanto o
> jogo está aberto — jogo finalizado continua congelado. Os três valores (65 / 800 / 460) são
> **configuráveis** e cada jogo guarda um **snapshot** dos valores da época, de modo que mudar o
> preço não reescreve o passado. Os custos variáveis **não são rateados**: o lucro do veículo é a
> receita dos seus pagantes menos o custo do veículo, e o lucro do jogo desconta também os
> variáveis; margem e **lucro médio por veículo** aparecem nas telas. O financeiro do jogo é
> aberto pelo **Início** (herói do próximo jogo) e pelas **ações** da tela **Jogos**. O Biriba ganha
> a consulta **`financas`** (os números vêm sempre do backend; o LLM só escolhe a consulta —
> ADR-006). O `Alocador`, as regras 12/15/6, o schema existente e o restante do sistema não mudam.

## Supersessions

| Spec | O que muda |
|---|---|
| 50 (gestao-jogos) | `Jogos` ganha três colunas de snapshot (`ValorParticipante`, `ValorVan`, `ValorSpin`), gravadas **somente na criação** do jogo a partir dos valores vigentes; `JogoService` injeta `IParametroFinanceiroRepository`. `JogoCreateRequest`, `JogoUpdateRequest` e `JogoResponse` **não** mudam. |
| 190 (chat-biriba) / 200 (biriba-avancado) | O Biriba ganha a consulta `financas` (`{"consulta":"financas"}`): o texto é montado por `FinancasService.FormatarTexto` e o LLM apenas escolhe a consulta. |
| 270 (painel-inicial-e-mobile) | O herói do `InicioPage` ganha o botão **Financeiro** (→ `/jogos/:id/financas`). O contrato de `GET /api/painel` **não** muda. |

## Dependencies

| Spec | O que usa |
|---|---|
| 20 (modelo-dominio) | `Jogo`, `Alocacao`, `VanAlocada`, `SpinAlocado`, `Pagamento` |
| 50 (gestao-jogos) | `JogoService`, `JogoDtos`, `JogosController` |
| 60 (marcacao-pagamento) | `Pagamento.Pago` (`IPagamentoRepository.GetByJogoAsync`) |
| 70 (algoritmo-alocacao) / 120 (alocacao-manual) / 160 (alocacao-manual-outra-rota) | `IAlocacaoRepository.GetByJogoAsync` (vans, spin, `VanAlocada.ResponsavelId`) |
| 110 (atribuicao-responsavel-van) | regra do responsável da van (`ResponsavelId` é um participante da van; `Guid.Empty` quando não há) |
| 150 (design-system-ui) / 270 (painel-inicial-e-mobile) | `.kpis`/`.kpi`, `.fichas`/`.ficha`, `.tabela-rolavel`, `.cartao`, `.formulario`, `.acoes`, `.anos`, `.selo`, `.erro`, `.aviso`, `.vazio` |
| 280 (busca-e-ordenacao-nas-listas) | `CampoBusca`, `useBusca`, `useOrdenacao`, `SeletorOrdenacao`, `CabecalhoOrdenavel` |
| 360 (finalizar-jogo-premiacao) | `Jogo.GarantirAberto()` → `Jogo finalizado. Não é possível alterar.` |
| 370 (login-responsavel-van) | política padrão de autorização (`Papeis.Admin`) — finanças são Admin-only |
| 180/190/200 (copiloto/biriba) | `CopilotoService` (nova consulta) e `CenarioIa` |
| ADR-006 | o LLM interpreta/explica; nunca calcula nem escreve |
| ADR-009 | formatação pt-BR sem depender de cultura do servidor (sem ICU) |
| L1 / L3 / L4 | prefixo `dotnet` no Windows; `DateTime` UTC; Brasília = UTC-3 |

## Functional Requirements

### FR-001: Domínio — `ParametroFinanceiro` (valores vigentes)

- [ ] Novo `backend/src/CaronaAlvinegra.Domain/Entities/ParametroFinanceiro.cs`:
      `Guid Id`, `decimal ValorParticipante`, `decimal ValorVan`, `decimal ValorSpin` (private set).
- [ ] Constantes públicas: `ValorParticipantePadrao = 65m`, `ValorVanPadrao = 800m`,
      `ValorSpinPadrao = 460m`.
- [ ] Construtor `ParametroFinanceiro(decimal valorParticipante, decimal valorVan, decimal valorSpin)`;
      fábrica estática `Padrao()` (nova instância com os três defaults); método
      `Atualizar(decimal valorParticipante, decimal valorVan, decimal valorSpin)`.
- [ ] `Atualizar` valida **antes** de atribuir (atômico: se um valor for inválido, nada é alterado).
- [ ] Normalização: os três valores são arredondados para 2 casas com `MidpointRounding.AwayFromZero`
      (`Normalizar` interno, reusado por `CustoJogo`).
- [ ] Validações com mensagens exatas: `<= 0` → `DomainException("Valor do participante deve ser maior que zero.")`,
      `DomainException("Custo da van deve ser maior que zero.")`,
      `DomainException("Custo do spin deve ser maior que zero.")`.

### FR-002: Domínio — `CustoJogo` (custo variável do jogo)

- [ ] Novo `backend/src/CaronaAlvinegra.Domain/Entities/CustoJogo.cs`:
      `Guid Id`, `Guid JogoId`, `string Nome`, `decimal Valor` (private set); constante
      `NomeMaximo = 100`.
- [ ] Construtor `CustoJogo(Guid jogoId, string nome, decimal valor)` e
      `Atualizar(string nome, decimal valor)`; `Atualizar` valida antes de atribuir.
- [ ] Validações com mensagens exatas (trim no nome; valor arredondado a 2 casas):
      `jogoId == Guid.Empty` → `"Jogo é obrigatório."`;
      nome vazio/só espaços → `"Nome do custo é obrigatório."`;
      nome com mais de 100 caracteres → `"Nome do custo deve ter no máximo 100 caracteres."`;
      valor `<= 0` → `"Valor do custo deve ser maior que zero."`.

### FR-003: Domínio — snapshot dos valores em `Jogo`

- [ ] `backend/src/CaronaAlvinegra.Domain/Entities/Jogo.cs` ganha
      `decimal? ValorParticipante`, `decimal? ValorVan`, `decimal? ValorSpin` (private set).
- [ ] O construtor ganha três parâmetros **opcionais** no fim, depois de `pontoEmbarque`:
      `decimal? valorParticipante = null, decimal? valorVan = null, decimal? valorSpin = null`.
- [ ] Regra de preenchimento (privada, chamada pelo construtor): os três `null` → nada é gravado
      (jogo legado); os três preenchidos → `ParametroFinanceiro.Validar(...)` e grava;
      **parcial** (um ou dois preenchidos) → `DomainException("Valores financeiros do jogo devem ser informados por completo.")`.
- [ ] `Atualizar(...)` **não** recebe nem altera os valores financeiros (snapshot da criação).

### FR-004: Persistência e migração `AddFinancas`

- [ ] Novo `backend/src/CaronaAlvinegra.Infrastructure/Data/Configurations/ParametroFinanceiroConfiguration.cs`:
      tabela `ParametrosFinanceiros`; `ValorParticipante`, `ValorVan`, `ValorSpin`
      `HasPrecision(10, 2).IsRequired()`.
- [ ] Novo `backend/src/CaronaAlvinegra.Infrastructure/Data/Configurations/CustoJogoConfiguration.cs`:
      tabela `CustosJogo`; `Nome` `HasMaxLength(100).IsRequired()`; `Valor` `HasPrecision(10, 2).IsRequired()`;
      FK `JogoId` → `Jogos` com `OnDelete(DeleteBehavior.Cascade)`.
- [ ] `JogoConfiguration.cs`: `Property(j => j.ValorParticipante).HasPrecision(10, 2)` (idem `ValorVan`
      e `ValorSpin`).
- [ ] `ApplicationDbContext`: `DbSet<ParametroFinanceiro> ParametrosFinanceiros`,
      `DbSet<CustoJogo> CustosJogo`.
- [ ] Migração EF `AddFinancas` (Lição **L1**): `CreateTable("ParametrosFinanceiros")`
      (`Id uuid` PK, três `numeric(10,2)` NOT NULL); `CreateTable("CustosJogo")` (`Id uuid` PK,
      `JogoId uuid` NOT NULL, `Nome varchar(100)` NOT NULL, `Valor numeric(10,2)` NOT NULL) + FK
      `FK_CustosJogo_Jogos_JogoId` (`Cascade`) + índice `IX_CustosJogo_JogoId`;
      `AddColumn<decimal>("ValorParticipante", "Jogos", nullable: true)` (idem `ValorVan`, `ValorSpin`).
      `Down` remove na ordem inversa (colunas → tabela `CustosJogo` → tabela `ParametrosFinanceiros`).
      **Sem `Sql(...)`/backfill** — jogos existentes ficam com as três colunas `NULL`.
      `.Designer.cs` e snapshot no commit.

### FR-005: Aplicação — repositórios e DTOs

- [ ] Novo `backend/src/CaronaAlvinegra.Application/Interfaces/IParametroFinanceiroRepository.cs`:
      `Task<ParametroFinanceiro?> GetAsync()`, `Task AddAsync(ParametroFinanceiro)`,
      `void Update(ParametroFinanceiro)`, `Task SaveChangesAsync()`.
- [ ] Novo `backend/src/CaronaAlvinegra.Infrastructure/Repositories/ParametroFinanceiroRepository.cs`:
      `GetAsync()` devolve a primeira linha (`OrderBy(p => p.Id).FirstOrDefaultAsync()`).
- [ ] Novo `backend/src/CaronaAlvinegra.Application/Interfaces/ICustoJogoRepository.cs`:
      `GetByIdAsync(Guid)`, `GetByJogoAsync(Guid)`, `GetByJogosAsync(IReadOnlyCollection<Guid>)`,
      `AddAsync(CustoJogo)`, `Update(CustoJogo)`, `Remove(CustoJogo)`, `SaveChangesAsync()`.
- [ ] Novo `backend/src/CaronaAlvinegra.Infrastructure/Repositories/CustoJogoRepository.cs`:
      `GetByJogoAsync`/`GetByJogosAsync` ordenam por `Nome` e depois `Id` (determinístico);
      `GetByJogosAsync` com coleção vazia devolve lista vazia (sem query).
- [ ] Novo `backend/src/CaronaAlvinegra.Domain/Enums/TipoVeiculo.cs`: `enum TipoVeiculo { Van, Spin }`
      (serializado como string pelo `JsonStringEnumConverter` global do `Program.cs`: `"Van"` / `"Spin"`).
- [ ] Novos DTOs em `backend/src/CaronaAlvinegra.Application/Dtos/FinancasDtos.cs`:
      `CustoJogoRequest(string Nome, decimal Valor)`, `CustoJogoResponse(Guid Id, string Nome, decimal Valor)`,
      `ParametroFinanceiroRequest(decimal ValorParticipante, decimal ValorVan, decimal ValorSpin)`,
      `ParametroFinanceiroResponse(decimal ValorParticipante, decimal ValorVan, decimal ValorSpin)`,
      `FinancasVeiculoResponse(Guid Id, TipoVeiculo Tipo, Rota Rota, int? Numero, string? Responsavel, int Ocupacao, int Pagantes, decimal Receita, decimal Custo, decimal Lucro)`,
      `FinancasJogoResponse(Guid JogoId, string CompeticaoNome, string CompeticaoCodigo, string AdversarioNome, DateTime Data, bool Finalizado, decimal ValorParticipante, decimal ValorVan, decimal ValorSpin, int ParticipantesPagos, int ResponsaveisIsentos, int PagantesComReceita, decimal Receita, decimal CustoFixo, decimal CustosVariaveis, decimal Lucro, decimal? MargemPercentual, decimal ReceitaNaoAlocada, int Vans, int Spins, List<FinancasVeiculoResponse> Veiculos, List<CustoJogoResponse> Custos)`,
      `FinancasJogoResumoResponse(Guid JogoId, string CompeticaoNome, string CompeticaoCodigo, string AdversarioNome, DateTime Data, bool Finalizado, int Vans, int Spins, decimal Receita, decimal CustoFixo, decimal CustosVariaveis, decimal Lucro)`,
      `FinancasTotaisResponse(int Jogos, int JogosFinalizados, int Vans, int Spins, decimal Receita, decimal CustoFixo, decimal CustosVariaveis, decimal Lucro, decimal? MargemPercentual, decimal LucroVeiculos, decimal? LucroMedioPorVeiculo)`,
      `FinancasGeralResponse(int? Ano, List<int> Anos, FinancasTotaisResponse Totais, List<FinancasJogoResumoResponse> Jogos)`.

### FR-006: Aplicação — `FinancasService` e as contas do jogo

- [ ] Novo `backend/src/CaronaAlvinegra.Application/Services/FinancasService.cs`, com
      `IJogoRepository`, `IPagamentoRepository`, `IAlocacaoRepository`, `IParticipanteRepository`,
      `ICustoJogoRepository`, `IParametroFinanceiroRepository` e `TimeProvider`.
- [ ] `ObterDoJogoAsync(Guid jogoId)` → `FinancasJogoResponse?` (`null` se o jogo não existir).
      Contas, na ordem exata:
      1. Valores efetivos: `ValorParticipante = jogo.ValorParticipante ?? parametro.ValorParticipante`
         (idem `ValorVan`, `ValorSpin`), onde `parametro` é a linha de `ParametrosFinanceiros` ou
         `ParametroFinanceiro.Padrao()` quando não houver linha.
      2. `pagos` = `ParticipanteId` dos pagamentos do jogo com `Pago == true`.
      3. `isentos` = `VanAlocada.ResponsavelId` de todas as vans de todas as alocações do jogo,
         **somente** quando `ResponsavelId != Guid.Empty` e `ParticipanteIds` da van contém esse id
         (`HashSet`, para contar uma vez só).
      4. `ParticipantesPagos = pagos.Count`; `ResponsaveisIsentos = pagos.Count(isentos.Contains)`;
         `PagantesComReceita = ParticipantesPagos - ResponsaveisIsentos`.
      5. `Receita = ValorParticipante × PagantesComReceita`.
      6. Por veículo (uma entrada por van de cada alocação, na ordem em que estão armazenadas; depois
         o spin da alocação, se existir): `Ocupacao = ParticipanteIds.Count`;
         `Pagantes = ParticipanteIds.Count(id => pagos.Contains(id) && !isentos.Contains(id))`;
         `Receita = ValorParticipante × Pagantes`; `Custo = ValorVan` (van) ou `ValorSpin` (spin);
         `Lucro = Receita - Custo`. `Numero` = posição 1-based da van dentro da alocação (uma por rota);
         **spin tem `Numero = null`**. `Responsavel` = nome do participante quando é o responsável da van
         (`null` em spin, em van sem responsável ou se o participante não existir mais no cadastro).
      7. `Vans`/`Spins` = contagem de veículos; `CustoFixo = ValorVan × Vans + ValorSpin × Spins`.
      8. `CustosVariaveis = soma de CustoJogo.Valor` do jogo; `Custos` = lançamentos ordenados
         (`Nome`, `Id`).
      9. `Lucro = Receita - CustoFixo - CustosVariaveis`.
      10. `MargemPercentual = Receita == 0 ? null : Round(Lucro / Receita × 100, 1, AwayFromZero)`.
      11. `ReceitaNaoAlocada = Receita - soma(Receita dos veículos)`.
- [ ] Veículos ordenados por `Alocacao.Rota` (Quitandinha antes de Bingen; desempate por `Alocacao.Id`).
- [ ] Os custos variáveis **não** são rateados: `Lucro` do veículo não desconta variáveis.

### FR-007: Aplicação — custos variáveis (CRUD)

- [ ] `CriarCustoAsync(Guid jogoId, CustoJogoRequest)` → `CustoJogoResponse?` (`null` se o jogo não
      existir); chama `jogo.GarantirAberto()` **antes** de criar; persiste e devolve o response.
- [ ] `AtualizarCustoAsync(Guid jogoId, Guid custoId, CustoJogoRequest)` → `CustoJogoResponse?`
      (`null` se o jogo não existir, se o custo não existir ou se `custo.JogoId != jogoId`); chama
      `jogo.GarantirAberto()` **antes** de carregar/alterar o custo.
- [ ] `ExcluirCustoAsync(Guid jogoId, Guid custoId)` → `bool` (`false` se o jogo não existir, se o
      custo não existir ou se for de outro jogo); chama `jogo.GarantirAberto()` antes; remove e salva.
- [ ] Em jogo finalizado as três escritas lançam
      `DomainException("Jogo finalizado. Não é possível alterar.")`.

### FR-008: Aplicação — geral por ano e história toda

- [ ] `ObterGeralAsync(int? ano)` → `FinancasGeralResponse`; `ano == null` = **história toda**.
- [ ] `ano` fora de `2000..2100` → `DomainException("Ano inválido.")` (mesma mensagem do Spec 360).
- [ ] Recorte: `jogo.Data.Year == ano` quando `ano` é informado (o `Data` é a data de calendário
      gravada em 00:00 UTC — Lição L3). Inclui **todos** os jogos do recorte, finalizados e abertos.
- [ ] `Anos` = anos de `jogo.Data` de todos os jogos ∪ `{ano atual em Brasília}` ∪ `{ano pedido}`,
      distintos, em ordem **decrescente**.
- [ ] `Jogos` (resumos) ordenados por `Data` **decrescente** e depois por `Id`.
- [ ] `Totais`: somas de `Receita`, `CustoFixo`, `CustosVariaveis`, `Lucro`, `Vans`, `Spins`,
      `Jogos` (quantidade) e `JogosFinalizados`.
- [ ] `Totais.LucroVeiculos` = soma do `Lucro` dos veículos de todos os jogos do recorte
      (= receita dos veículos − custo fixo); `Totais.LucroMedioPorVeiculo` =
      `Round(LucroVeiculos / (Vans + Spins), 2, AwayFromZero)` ou `null` quando não há veículo.
- [ ] `Totais.MargemPercentual` pela mesma regra de FR-006 (item 10).
- [ ] Os jogos do recorte são calculados pela **mesma** função privada de FR-006 (sem duplicar contas);
      `IPagamentoRepository.GetByJogoAsync`/`IAlocacaoRepository.GetByJogoAsync` são chamados por jogo
      e `ICustoJogoRepository.GetByJogosAsync` uma vez com todos os ids.

### FR-009: Aplicação — parâmetros (valores vigentes)

- [ ] `ObterParametrosAsync()` → `ParametroFinanceiroResponse` com os valores vigentes; **sem linha
      no banco** devolve os defaults `65 / 800 / 460` (sem persistir).
- [ ] `AtualizarParametrosAsync(ParametroFinanceiroRequest)` → cria a linha (quando não existe) ou
      chama `Atualizar` (quando existe), salva e devolve o response; valores inválidos lançam as
      mensagens de FR-001 **sem** gravar nada.

### FR-010: API — endpoints de finanças

- [ ] Novo `backend/src/CaronaAlvinegra.Api/Controllers/FinancasController.cs`
      (`[ApiController]`, `[Authorize]`, `[Route("api/financas")]`):
      `GET` (query opcional `ano`) → `200 FinancasGeralResponse`;
      `GET parametros` → `200 ParametroFinanceiroResponse`;
      `PUT parametros` → `200 ParametroFinanceiroResponse`.
- [ ] Novo `backend/src/CaronaAlvinegra.Api/Controllers/FinancasJogoController.cs`
      (`[ApiController]`, `[Authorize]`, `[Route("api/jogos/{jogoId}/financas")]`):
      `GET` → `200`/`404`; `POST custos` → `201 CreatedAtAction(nameof(Obter), new { jogoId }, custo)`
      ou `404`; `PUT custos/{custoId:guid}` → `200`/`404`; `DELETE custos/{custoId:guid}` →
      `204`/`404`.
- [ ] `Program.cs`: `AddScoped<IParametroFinanceiroRepository, ParametroFinanceiroRepository>()`,
      `AddScoped<ICustoJogoRepository, CustoJogoRepository>()`, `AddScoped<FinancasService>()`.
- [ ] `JogoService`: injeta `IParametroFinanceiroRepository` e, em `CriarAsync`, passa os valores
      vigentes (`GetAsync() ?? ParametroFinanceiro.Padrao()`) ao construtor de `Jogo` (snapshot).

### FR-011: Biriba — consulta `financas`

- [ ] `CopilotoService` injeta `FinancasService` (último parâmetro do construtor).
- [ ] `PromptSistema`: nova opção `4. Se o comando pedir informações financeiras do jogo (receita,
      custo, lucro, quanto sobrou), responda: {"consulta":"financas"}` (as opções seguintes são
      renumeradas) e nova regra `Para finanças, responda somente {"consulta":"financas"}; nunca
      calcule nem estime valores.`
- [ ] No ramo de consulta: `financas` (comparação `OrdinalIgnoreCase`) → `ObterDoJogoAsync(jogoId)`
      (`null` → `return null`) e resposta `CopilotoRespostaResponse("resposta", "", FinancasService.FormatarTexto(financas), [])`.
- [ ] `FinancasService.FormatarTexto(FinancasJogoResponse)` — texto determinístico, em pt-BR, sem
      depender de cultura do servidor (sem ICU), linhas exatas:
      1. `Financeiro — {CompeticaoCodigo} — Botafogo x {AdversarioNome} ({Data:dd/MM/yyyy})`
      2. `Receita: {Moeda(Receita)} — {n pagante(s)} × {Moeda(ValorParticipante)}` + ` ({n responsável(is) isento(s)})` quando `ResponsaveisIsentos > 0`
      3. `Custo fixo: {Moeda(CustoFixo)} — {v} van(s) × {Moeda(ValorVan)} + {s} spin(s) × {Moeda(ValorSpin)}`
      4. `Custos variáveis: {Moeda(CustosVariaveis)} — {k} lançamento(s)`
      5. `Lucro do jogo: {Moeda(Lucro)}` + ` — margem {Percentual(MargemPercentual)}` ou ` (sem receita)` quando a margem é `null`
      6. `Veículos:` (ou `Veículos: nenhum veículo alocado.` quando a lista é vazia) seguido de uma linha por veículo:
         `- {Van N|Spin} ({Rota}) — {n pessoa(s)}[, responsável {Nome}], {p pagante(s)} — receita {Moeda}, custo {Moeda}, lucro {Moeda}`
      7. `Não alocados: {Moeda(ReceitaNaoAlocada)} de pagantes fora de veículo.` — só quando `ReceitaNaoAlocada > 0`
      8. Linhas unidas por `"\n"`.
- [ ] `FinancasService.FormatarMoeda(decimal)` (público, testável — não há `InternalsVisibleTo` no projeto): `>= 0` → `R$ 1.234,50`;
      negativo → `-R$ 1.234,50`; separadores pt-BR montados manualmente a partir de
      `ToString("N2", CultureInfo.InvariantCulture)` (Lições/ADR-009: sem ICU).
      `FormatarPercentual(decimal)` → `-68,4%` (uma casa, vírgula decimal, `ToString("N1", InvariantCulture)`).
- [ ] `Plural(int, string, string)` privado: `1 pagante` / `3 pagantes`; `Numero(decimal, string)` privado:
      separadores pt-BR montados a partir de `ToString("N2"/"N1", CultureInfo.InvariantCulture)`.

### FR-012: Frontend — tela `Finanças` (geral + valores vigentes)

- [ ] `frontend/src/types/index.ts` ganha `TipoVeiculo = 'Van' | 'Spin'`, `CustoJogo`,
      `CustoJogoRequest`, `FinancasVeiculo`, `FinancasJogo`, `FinancasJogoResumo`,
      `FinancasTotais`, `FinancasGeral`, `ParametroFinanceiro` (camelCase igual ao JSON).
- [ ] `frontend/src/api/client.ts` ganha `obterFinancas(ano?: number)`,
      `obterFinancasJogo(jogoId)`, `criarCustoJogo(jogoId, body)`,
      `atualizarCustoJogo(jogoId, custoId, body)`, `excluirCustoJogo(jogoId, custoId)`,
      `obterParametrosFinanceiros()`, `atualizarParametrosFinanceiros(body)`.
- [ ] Novo `frontend/src/lib/moeda.ts`: `formatarMoeda(valor)` (`-1234.5` → `-R$ 1.234,50`;
      `0` → `R$ 0,00`) e `formatarPercentual(valor: number | null)` (`null` → `—`; `-68.4` → `-68,4%`),
      ambos sem `toLocaleString` (determinístico).
- [ ] Novo `frontend/src/pages/FinancasPage.tsx` (`/financas`):
      - `CabecalhoPagina titulo="Finanças"` com `subtitulo` do recorte (`História toda` ou `Ano {ano}`)
        e botão `Atualizar`;
      - seletor `.anos` com um botão **Tudo** (história toda, `ano === null`) + um botão por ano de
        `anos` (o ativo com `className="ativo"` e `aria-pressed`), carregando `obterFinancas(ano)`;
      - a tela **abre em Tudo** (`ano === null`); o estado `ano` passa a espelhar `dados.ano` da
        resposta; `Atualizar` recarrega o recorte atual **e** os valores vigentes;
      - KPIs (`.kpis`/`.kpi`): **Receita**, **Custo fixo**, **Custos variáveis**, **Lucro**, **Margem**
        e **Lucro médio por veículo**, com `formatarMoeda`/`formatarPercentual` (`—` quando `null`);
      - linha de resumo `{jogos} jogo(s) · {jogosFinalizados} finalizado(s) · {vans} van(s) · {spins} spin(s)`;
      - `CampoBusca` + `SeletorOrdenacao` + `CabecalhoOrdenavel` sobre a tabela, via `useBusca` (textos:
        `adversarioNome`, `competicaoNome`, `competicaoCodigo`) e `useOrdenacao` com os campos `data`
        (`Data`) e `lucro` (`Lucro`), `campoInicial: 'data'`, direção inicial `asc` (comportamento do
        hook, como em `JogosPage`) e desempate por `adversarioNome` e depois `data` (pt-BR, ignorando caixa);
      - `TabelaRolavel` com uma linha por jogo: `Código` (selo), `Adversário`, `Data` (dd/mm/aaaa),
        `Status` (`selo-finalizado` = `Finalizado` / `selo-pago` = `Em aberto`), `Vans`, `Spins`,
        `Receita`, `Custo fixo`, `Variáveis`, `Lucro` e ação **Financeiro** (→ `/jogos/{id}/financas`);
        vazio: `Nenhum jogo no período.` / `Nenhum resultado para "{termo}".`;
      - cartão **Valores vigentes** (`PainelCartao`) com `<form className="formulario">`:
        três campos numéricos (`type="number" step="0.01" min="0.01" required`) rotulados
        **Valor por participante (R$)**, **Custo da van (R$)**, **Custo do spin (R$)**, botão
        **Salvar valores**; sucesso → `.aviso` `Valores salvos. Vale para os próximos jogos.`;
        erro da API em `.erro`; texto de apoio: `Mudar os valores não altera jogos já criados.`

### FR-013: Frontend — tela de financeiro do jogo

- [ ] Novo `frontend/src/pages/JogoFinancasPage.tsx` (`/jogos/:id/financas`):
      - `CabecalhoPagina` com título `Financeiro — {adversarioNome}` e subtítulo
        `{competicaoCodigo} · {dd/mm/aaaa}`; botão **Finanças** (link para `/financas`);
      - quando `finalizado`, selo `selo-finalizado` (`Finalizado`) no cabeçalho e `.aviso`
        `Jogo finalizado: os custos não podem ser alterados.`;
      - KPIs (`.kpis`/`.kpi`): **Receita**, **Custo fixo**, **Custos variáveis**, **Lucro**, **Margem**;
      - texto de apoio com `{participantesPagos} pago(s) · {responsaveisIsentos} responsável(is) isento(s) · {pagantesComReceita} pagante(s) com receita` e
        `{vans} van(s) × {formatarMoeda(valorVan)} + {spins} spin(s) × {formatarMoeda(valorSpin)}`;
      - linha `Pagantes fora de veículo: {formatarMoeda(receitaNaoAlocada)}` — só quando `> 0`;
      - lista de veículos em `ul.fichas` → `li.ficha`: `ficha-nome` `Van {numero} · {rota}` ou
        `Spin · {rota}`; `subtitulo` `{ocupacao} pessoa(s), {pagantes} pagante(s)` +
        ` · responsável {responsavel}` quando houver; `ficha-rodape` com `Receita {…} · Custo {…}` e
        o selo `selo-pago` (lucro `>= 0`) ou `selo-nao-pago` (lucro `< 0`) mostrando `{formatarMoeda(lucro)}`;
        vazio: `Nenhum veículo alocado.`;
      - seção **Custos variáveis**: `TabelaRolavel` (`Nome`, `Valor`, `Ações` com `Editar` e `Excluir`);
        `Excluir` pede `window.confirm(\`Excluir o custo "{nome}"?\`)` e chama `excluirCustoJogo`;
        vazio (uma linha `colSpan={3}`): `Nenhum custo variável lançado.`; com jogo **finalizado**, as
        colunas de ação e o formulário **não são renderizados** (tela somente leitura);
      - formulário de custo (campos **Nome do custo** e **Valor (R$)**, `type="number" step="0.01"
        min="0.01" required`): botão **Adicionar custo** cria via `criarCustoJogo`; `Editar` preenche o
        formulário e o botão vira **Salvar** (salva via `atualizarCustoJogo`) com **Cancelar** ao lado
        (limpa os campos e volta a **Adicionar custo**); valor não numérico (`Number.isNaN`) → `.erro`
        `Informe um valor numérico.` sem enviar; após qualquer escrita, recarrega `obterFinancasJogo`;
        **oculto** quando `finalizado`; `404` → `Jogo não encontrado.`

### FR-014: Frontend — rotas, navegação, ícone e atalhos

- [ ] `App.tsx`: rotas `/financas` → `FinancasPage` e `/jogos/:id/financas` → `JogoFinancasPage`
      (no bloco do Admin; o bloco do `Responsavel` não muda).
- [ ] `lib/navegacao.ts`: `NAVEGACAO_PRINCIPAL` ganha `{ para: '/financas', label: 'Finanças', icone: 'financas' }`
      (depois de `Pagamentos`); `ABAS_MOBILE` passa a excluir `'/financas'` (junto de `/lista`,
      `/dia-do-jogo`, `/premiacao`); `ORDEM_MAIS` ganha `'/financas'` depois de `'/participantes'`.
- [ ] `components/Icone.tsx`: `NomeIcone` e `CAMINHOS` ganham `financas` (cédula: retângulo com
      círculo central).
- [ ] `InicioPage.tsx`: no `Heroi`, botão-link **Financeiro** → `/jogos/${jogo.id}/financas` (entre
      `Convocação` e o fim das ações).
- [ ] `JogosPage.tsx`: ação **Financeiro** → `navigate(\`/jogos/${jogo.id}/financas\`)` em **todas** as
      linhas (jogo finalizado incluído), antes do bloco `finalizado ? … : …`.

### FR-015: Testes

- [ ] Novo `CustoJogoTests.cs`: nome vazio/só espaços → mensagem exata; nome com 101 caracteres →
      mensagem exata; valor `0`/negativo → mensagem exata; arredondamento (`10.005` → `10.01`);
      `Atualizar` inválido **não** altera nome/valor; `JogoId` vazio → `"Jogo é obrigatório."`.
- [ ] Novo `ParametroFinanceiroTests.cs`: `Padrao()` devolve `65/800/460`; cada uma das três
      mensagens; `Atualizar` atômico; arredondamento dos três valores.
- [ ] Novo `JogoValoresFinanceirosTests.cs`: construtor com os três valores grava o snapshot;
      sem valores deixa os três `null`; parcial → `"Valores financeiros do jogo devem ser informados por completo."`;
      `Atualizar(...)` preserva o snapshot.
- [ ] Novo `FinancasServiceTests.cs` (fixture `CenarioFinancas` com fakes de jogos, pagamentos,
      alocações, participantes, custos e parâmetros + `RelogioFixo`): jogo sem veículos; van com
      responsável pago (isenção); van sem responsável; spin (460); custos variáveis não rateados;
      snapshot do jogo tem prioridade sobre o vigente; jogo legado sem snapshot usa o vigente;
      pago fora de veículo (`ReceitaNaoAlocada`); margem (1 casa) e margem `null` sem receita;
      ordem/número dos veículos (Quitandinha antes de Bingen, `Numero` 1..n, spin `null`);
      `ObterDoJogoAsync` inexistente → `null`; CRUD de custo (criar/atualizar/excluir, custo de outro
      jogo → `null`/`false`, jogo finalizado → mensagem exata); geral história toda e por ano,
      `Ano inválido.`, `Anos` (desc, ano atual + anos com jogo), `LucroMedioPorVeiculo` (`null` sem
      veículos), ordenação desc por data; parâmetros (defaults sem linha, criar linha, atualizar
      existente, validação); `FormatarMoeda`/`FormatarPercentual` e `FormatarTexto` (linhas exatas,
      com/sem veículos, com/sem isenção, com/sem custos, com `ReceitaNaoAlocada`).
- [ ] `TestFakes.cs`: `FakeCustoJogoRepository` e `FakeParametroFinanceiroRepository` (com
      `GetAsync()` devolvendo `null` quando não há linha).
- [ ] `JogoServiceTests.cs`: `Cenario` injeta `FakeParametroFinanceiroRepository` no `JogoService`;
      novo caso `Criar_GravaSnapshotDosValoresVigentes` (com linha `70/900/500`); novo caso
      `Criar_SemParametro_GravaDefaults` (`65/800/460`); os requests existentes continuam iguais.
- [ ] `CopilotoTests.cs`: `CenarioIa` cria `FinancasService` (fakes) e o injeta no `CopilotoService`;
      novo caso `ConsultaFinancas_TextoDeterministico` (LLM responde `{"consulta":"financas"}`) →
      `Tipo == "resposta"`, `Texto` contém `Financeiro — BR-26 — Botafogo x Vasco` e a linha
      `Lucro do jogo:`; caso com jogo sem veículos; `Acoes` vazia.

## Non-Functional Requirements

### NFR-001: Backend — build e testes

- [ ] `dotnet build backend/CaronaAlvinegra.sln` (prefixo da **L1**) com **0 erros e 0 avisos**.
- [ ] `dotnet test` com **100%** dos testes passando.

### NFR-002: Frontend — build, tipos e CSS

- [ ] `npm run build` (= `tsc --noEmit && vite build`) com exit 0.
- [ ] `frontend/src/index.css` **não** é alterado; CSS compilado continua `≤ 28.672` bytes
      minificado e `≤ 7.168` bytes gzip.

### NFR-003: Migração aditiva e reversível

- [ ] `AddFinancas` só cria `ParametrosFinanceiros`, `CustosJogo` (+ FK/índice) e adiciona as três
      colunas nullable em `Jogos`; sem `Sql(...)`/backfill. `Down` remove na ordem inversa.
- [ ] `docker compose up -d --build backend frontend` aplica a migração; `\d "ParametrosFinanceiros"`,
      `\d "CustosJogo"` e `\d "Jogos"` conferem; jogos existentes continuam com as três colunas `NULL`.

### NFR-004: Smoke

- [ ] Pela API: `GET /api/financas/parametros` → `65/800/460`; `PUT /api/financas/parametros`
      (`70/900/500`) → `200`; `POST /api/jogos` passa a gravar o snapshot (`GET
      /api/jogos/{id}/financas` mostra `valorParticipante: 70`, `valorVan: 900`, `valorSpin: 500`);
      `POST /api/jogos/{id}/financas/custos` (`{"nome":"Pedágio","valor":42}`) → `201`;
      `GET /api/jogos/{id}/financas` com receita/custo/lucro coerentes; `PUT`/`DELETE` do custo →
      `200`/`204`; custo inexistente → `404`; depois de `POST /api/jogos/{id}/finalizar`,
      `POST`/`PUT`/`DELETE` de custo → `400 "Jogo finalizado. Não é possível alterar."`;
      `GET /api/financas` e `GET /api/financas?ano=2026` → `200` com totais e jogos; `?ano=1999` →
      `400 "Ano inválido."`; token de **Responsável** em `GET /api/financas` → `403`; no frontend,
      `/financas` alterna **Tudo**/ano e salva os valores vigentes, o **Financeiro** abre pelo
      Início e por Jogos, e `/jogos/{id}/financas` cria/edita/exclui custo; jogo finalizado esconde
      o formulário e as ações da tabela e mostra o aviso.
- [ ] Biriba (só quando `Llm__*` estiver configurado; sem LLM o caminho é coberto pelo teste unitário
      com `FakeLlmProvider`): `POST /api/jogos/{id}/copiloto/interpretar` com
      `{"comando":"como está o financeiro?"}` → `200` com `tipo: "resposta"`, `acoes: []` e `texto`
      começando em `Financeiro —` e contendo `Lucro do jogo:` e `Veículos:`.

## Constraints

- Sem dependência nova (backend ou frontend).
- Mensagens exatas: `"Valor do participante deve ser maior que zero."`,
  `"Custo da van deve ser maior que zero."`, `"Custo do spin deve ser maior que zero."`,
  `"Jogo é obrigatório."`, `"Nome do custo é obrigatório."`,
  `"Nome do custo deve ter no máximo 100 caracteres."`,
  `"Valor do custo deve ser maior que zero."`,
  `"Valores financeiros do jogo devem ser informados por completo."`, `"Jogo finalizado. Não é possível alterar."`,
  `"Ano inválido."`.
- O **responsável** de uma van é isento: nunca gera receita, mesmo marcado como pago.
- Custos variáveis **não** são rateados por veículo; jogo finalizado continua congelado.
- Nenhum número financeiro vem do LLM (ADR-006); formatação pt-BR sem ICU (ADR-009).
- Arquivos intocados: `Alocador`, `AlocacaoService`, `CheckinService`, `ConvocacaoService`,
  `PrevisaoDemandaService`, `ExplicacaoAlocacaoService`, `Pseudonimizador`, `ILlmProvider`,
  `predictor/**`, `frontend/src/index.css`.
- Contratos intocados: `JogoCreateRequest`, `JogoUpdateRequest`, `JogoResponse`, `PainelResponse`,
  `CopilotoRespostaResponse` e os endpoints existentes.

## Out of Scope

- Rateio de custos variáveis por veículo/rota; custos fixos por rota; despesas globais (fora de jogo).
- Editar o snapshot do jogo, reajustar o passado ou recalcular histórico com o valor vigente.
- Receita por embarcado (check-in) ou por lista de espera; receita parcial; múltiplas moedas.
- Reembolso/estorno automático, Pix, conciliação (itens I2/I3 do backlog de ideias).
- Exportar o financeiro (CSV/PDF), gráficos, séries temporais.
- Finanças para o perfil **Responsável** (é Admin-only) ou para o motorista.
- Usar dados financeiros na previsão de demanda (`predictor/**`).
- Alterar o congelamento do jogo finalizado (Spec 360).

## Edge Cases & Error States

- **Jogo legado (três colunas `NULL`)** → usa os valores **vigentes** (sem erro, sem backfill); o
  `GET /api/jogos/{id}/financas` mostra os valores efetivamente usados.
- **Jogo sem veículos** → `Vans = Spins = 0`, `CustoFixo = 0`, `Veiculos = []`,
  `ReceitaNaoAlocada = Receita` (pagos fora de veículo).
- **Nenhum participante pago** → `Receita = 0`, `MargemPercentual = null` (texto `(sem receita)`).
- **Responsável pago** → conta em `ParticipantesPagos` e em `ResponsaveisIsentos`, **não** em
  `PagantesComReceita`; não gera receita no veículo.
- **Van sem responsável (`ResponsavelId = Guid.Empty`) ou responsável que saiu da van** (o domínio
  zera o `ResponsavelId`) → ninguém é isento naquela van.
- **Mesmo participante responsável de duas vans** → a isenção conta **uma vez** (`HashSet`).
- **Pago fora de veículo** (escalado/pendente) → entra em `Receita` e em `ReceitaNaoAlocada`.
- **Responsável que não existe mais no cadastro** → `responsavel` vem `null` no veículo (sem erro).
- **Custo variável inválido** (nome vazio/longo, valor `<= 0`) → `400` com a mensagem exata;
  `Editar` inválido no domínio não altera nada.
- **Custo de outro jogo / custo inexistente** no `PUT`/`DELETE` → `404`; jogo inexistente →
  `404` em `GET`/`POST`/`PUT`/`DELETE`.
- **Jogo finalizado** → `POST`/`PUT`/`DELETE` de custo → `400 "Jogo finalizado. Não é possível alterar."`;
  a tela mostra o aviso e esconde o formulário; a **leitura** continua livre.
- **`ano` fora de 2000..2100** → `400 "Ano inválido."`; **ano sem jogos** → totais zerados,
  `Jogos = []` e o ano aparece em `Anos`.
- **Valores vigentes inválidos** → `400` com a mensagem exata, sem gravar (nem parcialmente).
- **Valores com mais de 2 casas** (na API ou no formulário) → arredondados a 2 casas (AwayFromZero).
- **Sem token** → `401` (interceptor leva a `/login`); **token de Responsável** → `403`.
