---
name: credito-participante
status: verified
references: V26
---

# Spec 390: Crédito do participante (1 crédito = 1 viagem)

## Value Delivery

> **V26: Crédito do participante (1 crédito = 1 viagem)**
>
> Quando alguém **paga e não vai** ao jogo, o dinheiro não é devolvido: o participante fica com
> **1 crédito** para o próximo jogo. O crédito é **uma viagem** (não um valor em reais): se o preço
> do participante subir, o crédito continua valendo a viagem inteira. O caminho é um só — o Jones
> **cancela a participação** da pessoa no jogo (ela sai da convocação, da alocação e do check-in) e o
> sistema **pergunta o que fazer com o dinheiro**: **devolver** (o pagamento é apagado, volta a não
> pago) ou **gerar crédito** (o pagamento fica — a receita fica no jogo onde o dinheiro entrou — e o
> participante ganha 1 crédito). Se a pessoa **não** estava paga, a cancelamento é direto, sem
> pergunta. No próximo jogo em que ela for convocada, o sistema **mostra que ela tem crédito e
> pergunta se quer usar**: usar marca o pagamento como **pago com crédito** e o participante entra
> **“de graça”** naquele jogo (o crédito não é receita nova). Desmarcar um pagamento feito com
> crédito **devolve o crédito** automaticamente; crédito não usado pode ser cancelado; crédito **não
> expira**; gerar crédito só é possível com o **jogo aberto** (o congelamento do jogo finalizado
> continua valendo). No **financeiro**, a receita passa a contar somente os pagantes **em dinheiro**
> (o pagamento com crédito não gera receita no jogo de uso) e aparecem os contadores de **pagantes
> com crédito**, **créditos gerados**, **créditos usados** e **créditos em aberto** (o passivo de
> viagens). O **Biriba** responde “quem tem crédito?” e propõe usar o crédito de alguém. O
> `Alocador`, as regras 12/15/6, o congelamento do jogo finalizado e o restante do sistema não mudam.

## Supersessions

| Spec | O que muda |
|---|---|
| 140 (convocacao-jogo) / 290 (marcar-e-desmarcar-todos) | O bloqueio `"Não é possível remover um participante que já pagou."` continua valendo para o `DELETE` individual e para o **lote** (`remover vários` segue contando `MantidosPorPago`). O caminho para tirar um **pago** do jogo passa a ser o novo **`POST .../participantes/{participanteId}/cancelar`** (com a decisão sobre o dinheiro). `ConvocadoResponse` ganha `CreditosDisponiveis` e `PagoComCredito`. |
| 60 (marcacao-pagamento) | `Pagamento` ganha `Origem` (`Dinheiro` \| `Credito`, default `Dinheiro`); `PagamentoResponse` ganha `PagoComCredito`; **desmarcar** um pagamento com crédito **libera o crédito**; a marcação em **lote** segue marcando só em dinheiro. |
| 380 (financas) | `Receita = valorParticipante × pagantes em **dinheiro** (não isentos)` — pagamento com crédito não gera receita no jogo de uso; novos contadores `pagantesComCredito`, `creditosGerados`, `creditosUsados` (jogo e totais) e `creditosEmAberto` (totais); `ReceitaNaoAlocada` deixa de contar quem virou crédito; `FormatarTexto` (Biriba) ganha as linhas de crédito. |
| 190 (chat-biriba) / 200 (biriba-avancado) | O Biriba ganha a consulta `creditos` (`{"consulta":"creditos"}`) e a ação `usarCredito` (`{"tipo":"usarCredito","pessoas":["P1"]}`). |

## Dependencies

| Spec | O que usa |
|---|---|
| 20 (modelo-dominio) / 60 (marcacao-pagamento) | `Pagamento` (`Pago`, `PagoEm`), `IPagamentoRepository` |
| 140 (convocacao-jogo) | `ParticipanteJogo`, `IParticipanteJogoRepository`, `ConvocacaoService` |
| 120 (alocacao-manual) / 160 | `Alocacao`, `Alocacao.RemoverParticipantes`, `IAlocacaoRepository` |
| 211 / 320 (checkin) | `CheckinEmbarque`, `ICheckinEmbarqueRepository` |
| 300 (pre-listas) | ordenação por `PagoEm` (o pagamento com crédito grava `PagoEm`) |
| 360 (finalizar-jogo-premiacao) | `Jogo.GarantirAberto()` → `Jogo finalizado. Não é possível alterar.` |
| 370 (login-responsavel-van) | política padrão `Admin` — créditos são Admin-only |
| 380 (financas) | `FinancasService.Calcular`, `FinancasDtos`, `FormatarTexto` (superseded em parte) |
| 180/190/200 (biriba) | `CopilotoService` (consulta + ação), `CenarioIa` |
| 150 / 270 (design system / mobile) | `.modal*`, `.selo`, `.acoes`, `.kpis`, `.fichas`, `.aviso`, `.erro`, `.vazio` |
| ADR-006 | o LLM só escolhe consulta/ação; números e textos vêm do backend |

## Functional Requirements

### FR-001: Domínio — `CreditoParticipante` (1 crédito = 1 viagem)

- [ ] Novo `backend/src/CaronaAlvinegra.Domain/Entities/CreditoParticipante.cs`:
      `Guid Id`, `Guid ParticipanteId`, `Guid? JogoOrigemId`, `Guid? JogoUsoId`, `DateTime CriadoEm`
      (private set) e `bool Disponivel => JogoUsoId is null`.
- [ ] Construtor `CreditoParticipante(Guid participanteId, Guid jogoOrigemId, DateTime criadoEmUtc)`
      com `Id = Guid.NewGuid()`.
- [ ] `Usar(Guid jogoUsoId)` e `Liberar()`:
      - `Usar` exige crédito disponível → senão `DomainException("Crédito já utilizado.")` e
        `jogoUsoId == Guid.Empty` → `DomainException("Jogo é obrigatório.")`; grava `JogoUsoId`.
      - `Liberar` volta a disponível (`JogoUsoId = null`); em crédito já disponível é **idempotente**.
- [ ] Validações do construtor (mensagens exatas): `participanteId == Guid.Empty` →
      `"Participante é obrigatório."`; `jogoOrigemId == Guid.Empty` → `"Jogo é obrigatório."`;
      `criadoEmUtc.Kind != DateTimeKind.Utc` → `"A data do crédito deve ser UTC."`.
- [ ] O crédito **não tem valor em reais** e **não expira** (não há campo de valor nem de validade).

### FR-002: Domínio — `Pagamento.Origem`

- [ ] Novo `backend/src/CaronaAlvinegra.Domain/Enums/OrigemPagamento.cs`: `enum OrigemPagamento { Dinheiro, Credito }`.
- [ ] `Pagamento` ganha `OrigemPagamento Origem { get; private set; }` (default `Dinheiro`, inclusive no
      construtor `Pagamento(participanteId, jogoId)`).
- [ ] Novo `MarcarPagoComCredito(DateTime pagoEmUtc)`: mesma validação de UTC de `MarcarPago`
      (`"A data do pagamento deve ser UTC."`), idempotente quando já está pago **com crédito**
      (preserva o primeiro `PagoEm`), **recusa** quando já está pago em dinheiro
      (`DomainException("Pagamento já foi marcado como pago.")`), e grava `Pago = true`,
      `PagoEm = pagoEmUtc` e `Origem = Credito`.
- [ ] `MarcarPago(DateTime pagoEmUtc)` (dinheiro) permanece idempotente e **não** altera a `Origem`
      quando o pagamento já está pago.
- [ ] `DesmarcarPago()` volta `Pago = false`, `PagoEm = null` **e** `Origem = Dinheiro`.

### FR-003: Persistência e migração `AddCreditosParticipante`

- [ ] Novo `backend/src/CaronaAlvinegra.Infrastructure/Data/Configurations/CreditoParticipanteConfiguration.cs`:
      tabela `CreditosParticipante`; `CriadoEm` `IsRequired()`; índices únicos
      `(ParticipanteId, JogoOrigemId)` e `(ParticipanteId, JogoUsoId)`; FK `ParticipanteId` →
      `Participantes` (`Cascade`); FK `JogoOrigemId` → `Jogos` (`SetNull`); FK `JogoUsoId` → `Jogos`
      (`SetNull`).
- [ ] `PagamentoConfiguration`: `Origem` `HasConversion<string>().HasMaxLength(20).IsRequired()` com
      default `"Dinheiro"` (para a coluna nascer preenchida nos pagamentos existentes).
- [ ] `ApplicationDbContext`: `DbSet<CreditoParticipante> CreditosParticipante`.
- [ ] Migração EF `AddCreditosParticipante` (Lição **L1**): `CreateTable("CreditosParticipante")`
      (`Id uuid` PK, `ParticipanteId uuid` NOT NULL, `JogoOrigemId uuid` NULL, `JogoUsoId uuid` NULL,
      `CriadoEm timestamptz` NOT NULL) + as três FKs + os dois índices únicos;
      `AddColumn<string>("Origem", "Pagamentos", type: "character varying(20)", nullable: false,
      defaultValue: "Dinheiro")`. `Down` remove na ordem inversa. **Sem `Sql(...)`**.
      `.Designer.cs` e snapshot no commit.

### FR-004: Aplicação — `ICreditoParticipanteRepository`

- [ ] Novo `backend/src/CaronaAlvinegra.Application/Interfaces/ICreditoParticipanteRepository.cs`:
      `GetByIdAsync(Guid)`, `GetByParticipanteAsync(Guid)` (todos, para o extrato),
      `GetDisponiveisAsync(IReadOnlyCollection<Guid> participanteIds)` (disponíveis desses participantes),
      `GetTodosDisponiveisAsync()` (para o Biriba e para `creditosEmAberto`),
      `GetUsadoAsync(Guid participanteId, Guid jogoId)` (crédito consumido no jogo),
      `GetGeradosNoJogoAsync(Guid jogoId)` (créditos que nasceram no jogo), `ContarUsadosNoJogoAsync(Guid jogoId)`,
      `AddAsync(CreditoParticipante)`, `Update(CreditoParticipante)`, `Remove(CreditoParticipante)`,
      `SaveChangesAsync()`.
- [ ] Novo `backend/src/CaronaAlvinegra.Infrastructure/Repositories/CreditoParticipanteRepository.cs`:
      ordenações determinísticas — `GetByParticipanteAsync` por `CriadoEm` e `Id`;
      `GetDisponiveisAsync`/`GetTodosDisponiveisAsync` por `CriadoEm` e `Id`; `GetUsadoAsync` =
      `FirstOrDefaultAsync(c => c.ParticipanteId == participanteId && c.JogoUsoId == jogoId)`.

### FR-005: Aplicação — `CancelamentoService.CancelarAsync` (a pergunta do dinheiro)

- [ ] Novo `backend/src/CaronaAlvinegra.Application/Services/CancelamentoService.cs` com
      `IJogoRepository`, `IParticipanteJogoRepository`, `IPagamentoRepository`,
      `ICheckinEmbarqueRepository`, `IAlocacaoRepository`, `ICreditoParticipanteRepository` e
      `TimeProvider`.
- [ ] `CancelarAsync(Guid jogoId, Guid participanteId, bool gerarCredito)` →
      `CancelamentoResponse(bool CreditoGerado, int CreditosDisponiveis)?` (`null` se o jogo não existir).
      Ordem exata:
      1. `jogo.GarantirAberto()` (jogo finalizado → `"Jogo finalizado. Não é possível alterar."`).
      2. Carrega `convocacao`; se `null` → `null` (404).
      3. Carrega `pagamento` do par. Se `pagamento is not null && pagamento.Pago`:
         - `gerarCredito == true` → **mantém o pagamento** (a receita do jogo fica), cria
           `CreditoParticipante(participanteId, jogoId, agoraUtc)` e salva; se já existir crédito
           desse participante com `JogoOrigemId == jogoId` →
           `DomainException("Este participante já tem crédito deste jogo.")`;
         - `gerarCredito == false` → **remove o pagamento** (dinheiro devolvido).
         Se `pagamento is null || !pagamento.Pago` → remove o pagamento (se existir) e **ignora**
         `gerarCredito` (`CreditoGerado = false`).
      4. Remove o `CheckinEmbarque` do par (se existir) e a convocação (`ParticipanteJogo`).
      5. Tira o participante de **todas** as alocações do jogo
         (`alocacoes = await _alocacoes.GetByJogoAsync(jogoId)`; para cada uma
         `alocacao.RemoverParticipantes(new[] { participanteId })`) — libera a vaga (e zera o
         responsável se ele era o responsável da van).
      6. `SaveChangesAsync()` e resposta com `CreditoGerado` e `CreditosDisponiveis` (quantos o
         participante tem **depois** da operação).
- [ ] `CancelarAsync` com `gerarCredito == true` e participante **não pago** não cria crédito
      (o crédito só nasce de dinheiro que entrou).

### FR-006: Aplicação — `CreditoService.UsarAsync`

- [ ] Novo `backend/src/CaronaAlvinegra.Application/Services/CreditoService.cs` com
      `IJogoRepository`, `IParticipanteJogoRepository`, `IPagamentoRepository`,
      `IParticipanteRepository`, `IAlocacaoRepository`, `ICreditoParticipanteRepository` e `TimeProvider`.
- [ ] `UsarAsync(Guid jogoId, Guid participanteId)` → `UsarCreditoResponse(Guid PagamentoId, int CreditosDisponiveis)?`
      (`null` se o jogo não existir). Validações, nesta ordem, com mensagens exatas:
      1. `jogo.GarantirAberto()`.
      2. Participante não convocado → `"Participante não está convocado para este jogo."`.
      3. Já existe pagamento pago **em dinheiro** → `"Pagamento já foi marcado como pago."`.
      4. Participante é o **responsável isento** de alguma van do jogo (mesma regra do Spec 380:
         `ResponsavelId != Guid.Empty` e presente em `ParticipanteIds` da van) →
         `"Responsável de van é isento neste jogo; não é preciso usar crédito."`.
      5. Nenhum crédito disponível → `"Participante não tem crédito disponível."`.
- [ ] Efeito: cria (ou reusa) o `Pagamento` do par com `MarcarPagoComCredito(agoraUtc)` e chama
      `Usar(jogoId)` no crédito **mais antigo disponível** (`CriadoEm`, `Id`); salva os dois no
      mesmo `SaveChangesAsync` e devolve o `PagamentoId` e o saldo restante.
- [ ] Idempotência: se o pagamento do par já estava pago **com crédito**, `UsarAsync` retorna o mesmo
      pagamento e o saldo atual **sem consumir outro crédito** — e essa checagem vem **depois** da
      validação 3 (pago em dinheiro) e **antes** das validações 4 e 5, para não responder
      `"Participante não tem crédito disponível."` num crédito já usado.

### FR-007: Aplicação — desmarcar pagamento com crédito libera o crédito

- [ ] `PagamentoService.DesmarcarPagoAsync(jogoId, participanteId)` passa a injetar
      `ICreditoParticipanteRepository`: quando o pagamento era `Origem == Credito`, **libera** o
      crédito usado naquele jogo (`GetUsadoAsync(participanteId, jogoId)` → `Liberar()`) antes do
      `SaveChangesAsync`. O `ReembolsoDevido` continua sendo calculado pela mesma regra (48 h).
- [ ] `PagamentoService.DesmarcarPagoVariosAsync` (lote) faz o mesmo para cada participante cujo
      pagamento era de crédito.
- [ ] `MarcarPagoAsync`/`MarcarPagoVariosAsync` (dinheiro) **não** alteram pagamentos que já estão
      `Origem == Credito` (continuam idempotentes, sem erro).

### FR-008: Aplicação — crédito avulso (cancelar não usado e consultar)

- [ ] `CreditoService.CancelarCreditoAsync(Guid creditoId)` → `bool` (`false` se não existir);
      crédito já usado → `DomainException("Crédito já utilizado.")`; senão remove e salva.
- [ ] `CreditoService.ListarDoParticipanteAsync(Guid participanteId)` →
      `CreditoDoParticipanteResponse(Guid ParticipanteId, string Nome, int Saldo, List<CreditoItemResponse> Creditos)?`
      (`null` se o participante não existir). `Creditos` = todos os créditos do participante
      (disponíveis e usados), em ordem de `CriadoEm` e `Id`, cada um com
      `CreditoItemResponse(Guid Id, string? JogoOrigem, string? JogoUso, DateTime CriadoEm, bool Disponivel)`
      onde `JogoOrigem`/`JogoUso` são `"{CompeticaoCodigo} x {AdversarioNome}"` (ou `null` se o jogo
      foi excluído).
- [ ] `CreditoService.ListarDisponiveisAsync()` → `List<CreditoDisponivelResponse(Guid ParticipanteId, string Nome, Guid CreditoId, string? JogoOrigem, DateTime CriadoEm)>`,
      ordenada por `Nome` (pt-BR, ignorando caixa), depois `CriadoEm` e `Id` — usada pelo Biriba.

### FR-009: Aplicação — convocação e pagamento expõem o crédito

- [ ] `ConvocadoResponse` ganha `int CreditosDisponiveis` e `bool PagoComCredito` (no fim).
      `ConvocacaoService` injeta `ICreditoParticipanteRepository` e preenche: `CreditosDisponiveis` =
      créditos disponíveis do participante (contagem) e `PagoComCredito` = pagamento do par com
      `Origem == Credito`. O campo `Pago` **continua `true`** para pagamento com crédito (ele está
      pago); `PagoComCredito` apenas distingue a origem.
- [ ] `PagamentoResponse` ganha `bool PagoComCredito` (no fim) — `PagamentoService.ParaResponse`
      devolve `pagamento.Origem == OrigemPagamento.Credito`.

### FR-010: API — endpoints de crédito

- [ ] `JogoParticipantesController` (`api/jogos/{jogoId}/participantes`):
      `POST {participanteId}/cancelar` com `[FromBody] CancelarParticipacaoRequest(bool Credito)` →
      `200 CancelamentoResponse` / `404` (jogo ou convocação inexistente).
- [ ] `PagamentosController` (`api/jogos/{jogoId}/pagamentos`):
      `POST {participanteId}/usar-credito` → `200 UsarCreditoResponse` / `404`.
- [ ] Novo `backend/src/CaronaAlvinegra.Api/Controllers/CreditosController.cs`
      (`[ApiController]`, `[Authorize]`, `[Route("api/creditos")]`): `DELETE {creditoId:guid}` →
      `204`/`404`.
- [ ] `ParticipantesController` (`api/participantes`): `GET {id:guid}/credito` →
      `200 CreditoDoParticipanteResponse` / `404`.
- [ ] `Program.cs`: `AddScoped<ICreditoParticipanteRepository, CreditoParticipanteRepository>()`,
      `AddScoped<CancelamentoService>()`, `AddScoped<CreditoService>()`.
- [ ] Todos os endpoints exigem **Admin** (política padrão `[Authorize]`); o perfil `Responsavel`
      recebe `403`.

### FR-011: Financeiro — receita só em dinheiro e contadores de crédito

- [ ] `FinancasService` injeta `ICreditoParticipanteRepository` e passa a separar os pagos por
      origem, na ordem exata:
      1. `pagosDinheiro` = `ParticipanteId` com `Pago == true` e `Origem == Dinheiro`;
         `pagosCredito` = `ParticipanteId` com `Pago == true` e `Origem == Credito`.
      2. `isentos` pela mesma regra do Spec 380 (responsável da van presente na van).
      3. `PagantesComReceita = |pagosDinheiro − isentos|`; **`Receita = ValorParticipante × PagantesComReceita`**.
      4. `PagantesComCredito = |pagosCredito − isentos|`.
      5. Por veículo: `Pagantes = |v.ParticipanteIds ∩ (pagosDinheiro − isentos)|` (base da receita do
         veículo) e `PagantesComCredito = |v.ParticipanteIds ∩ (pagosCredito − isentos)|`.
      6. `CreditosGerados = (await GetGeradosNoJogoAsync(jogoId)).Count`;
         `CreditosUsados = await ContarUsadosNoJogoAsync(jogoId)`.
      7. `ReceitaNaoAlocada = ValorParticipante × |pagantes em dinheiro (não isentos) que não estão em
         nenhum veículo e que NÃO geraram crédito neste jogo|`.
      8. `Lucro`, `MargemPercentual`, `CustoFixo` e `CustosVariaveis` pelas fórmulas do Spec 380.
- [ ] DTOs (`FinancasDtos.cs`): `FinancasVeiculoResponse` ganha `int PagantesComCredito` (depois de
      `Pagantes`); `FinancasJogoResponse` ganha `int PagantesComCredito`, `int CreditosGerados`,
      `int CreditosUsados` (depois de `PagantesComReceita`); `FinancasTotaisResponse` ganha
      `int PagantesComCredito`, `int CreditosGerados`, `int CreditosUsados`, `int CreditosEmAberto`
      (no fim). `FinancasJogoResumoResponse` **não** muda.
- [ ] `ObterGeralAsync`: soma `PagantesComCredito`, `CreditosGerados` e `CreditosUsados` dos jogos do
      recorte; `CreditosEmAberto = (await _creditos.GetTodosDisponiveisAsync()).Count` (independe do ano).
- [ ] `FinancasService.FormatarTexto`: depois da linha `Lucro do jogo: …`, inserir
      `Créditos usados: {n}` e `Créditos gerados: {n}` — cada uma **somente quando `> 0`**; as demais
      linhas seguem o formato do Spec 380 (a linha `Receita` passa a refletir só os pagantes em
      dinheiro).

### FR-012: Biriba — consulta `creditos` e ação `usarCredito`

- [ ] `CopilotoService` injeta `CreditoService` (último parâmetro do construtor).
- [ ] `PromptSistema`: nova opção `5. Se o comando perguntar quem tem crédito (créditos
      disponíveis), responda: {"consulta":"creditos"}` (a opção de AÇÃO é renumerada para 6); nova
      ação `- {"tipo":"usarCredito","pessoas":["P1"]}`; nova regra `Para créditos, responda somente
      {"consulta":"creditos"}; nunca calcule nem estime valores.` e, nas regras de ação,
      `"usarCredito" usa exatamente um rótulo P# de quem está convocado, não está pago e tem crédito disponível.`
- [ ] Snapshot de estado: cada item de `pessoas` ganha `creditos` (quantidade de créditos disponíveis).
- [ ] Consulta `creditos` (comparação `OrdinalIgnoreCase`) → `CreditoService.ListarDisponiveisAsync()` e
      `CreditoService.FormatarTexto(lista)`:
      - vazio: `Nenhum crédito disponível.`
      - senão: `Créditos — 1 disponível:` (um crédito) ou `Créditos — {n} disponíveis:` (dois ou mais),
        seguido de uma linha por crédito `- {Nome}: {JogoOrigem} ({dd/MM/yyyy})` — com `JogoOrigem`
        substituído por `origem removida` quando o jogo de origem foi excluído; o nome é o real (o
        texto é montado pelo backend, sem LLM); linhas unidas por `"\n"`.
      - a formatação da data é `CultureInfo.InvariantCulture` (sem ICU), como no Spec 380.
- [ ] Ação `usarCredito`: em `ValidarAcao`, aceita **exatamente um** `P#` que esteja convocado, **não**
      pago e com crédito disponível → `CopilotoAcao("usarCredito", ParticipanteIds: [id])`; rótulo
      fora dessas condições → `DomainException("Proposta de IA inválida: participante sem crédito disponível.")`
      (mesmo padrão das demais ações inválidas).

### FR-013: Frontend — cancelar participação (a pergunta do dinheiro)

- [ ] Novo `frontend/src/components/ModalCancelarParticipacao.tsx` (padrão do `ModalPreLista`:
      `.modal-fundo` + `.modal`, `role="dialog"`, `Escape` fecha, foco no primeiro botão):
      título `Cancelar participação`, texto com o nome do participante e, quando ele está **pago**,
      as três saídas: **Gerar crédito (1 viagem)** (`credito: true`), **Dinheiro devolvido**
      (`credito: false`) e **Voltar**; quando **não** está pago, só confirma e chama
      `cancelarParticipacao(jogoId, participanteId, false)`.
- [ ] `JogoParticipantesPage`: na ação individual de quem está **pago**, o botão passa a abrir o
      modal (em vez de chamar `desconvocarParticipante`); para quem não está pago, o comportamento
      atual continua. O lote (`Desconvocar todos`) **não** muda.
- [ ] `PagamentosPage`: nova ação **Cancelar** por linha (habilita só com o jogo aberto) que abre o
      mesmo modal.
- [ ] Em ambas as telas, quem tem crédito disponível ganha o selo `selo-parcial` com o texto
      `Crédito` — na Convocação, **só para os convocados** (o `creditosDisponiveis` vem do
      `ConvocadoResponse`; para quem não está convocado a tela não tem o dado) — e o status mostra
      `Pago (crédito)` quando `pagoComCredito`.

### FR-014: Frontend — usar crédito, extrato e números do financeiro

- [ ] `JogoParticipantesPage`: ao **convocar** individualmente, ler o `ConvocadoResponse` devolvido
      por `convocarParticipantes` (é ele que traz `creditosDisponiveis`); se `creditosDisponiveis > 0`,
      confirmar `{nome} tem {n} crédito(s). Usar neste jogo?` (`window.confirm`) e, se sim, chamar
      `usarCredito`; a linha mostra o selo `Crédito` quando há crédito disponível.
- [ ] `PagamentosPage`: botão **Usar crédito** na linha quando o participante está convocado, **não**
      pago e tem crédito disponível; o status vira `selo-pago` com o texto `Pago (crédito)` quando
      `pagoComCredito`; a ação **Marcar pago** não é exibida para quem já está pago com crédito.
- [ ] `ParticipanteFormPage`: novo cartão **Créditos** (depois do formulário) com `Saldo: {n} crédito(s)`
      e a lista `TabelaRolavel` (`Origem` = `jogoOrigem ?? '—'`, `Criado em` dd/mm/aaaa, `Situação` =
      `Disponível` quando `disponivel`; `Usado em {jogoUso}` quando usado e com nome; `Usado`
      quando usado e o jogo de uso foi excluído; ação **Cancelar crédito** com
      `window.confirm('Cancelar o crédito?')` só para disponíveis); vazio: `Nenhum crédito.`; erro da
      API em `.erro`.
- [ ] `JogoFinancasPage`: linha de apoio passa a `{participantesPagos} pago(s) · {responsaveisIsentos}
      responsável(is) isento(s) · {pagantesComReceita} pagante(s) em dinheiro · {pagantesComCredito}
      com crédito`; duas linhas novas (quando `> 0`): `Créditos usados: {n}` e `Créditos gerados: {n}`;
      no cartão do veículo, `· {pagantesComCredito} com crédito` quando `> 0`.
- [ ] `FinancasPage`: a linha de resumo ganha ` · {creditosUsados} crédito(s) usado(s) · {creditosEmAberto}
      em aberto`.
- [ ] `ChatBiriba`: `CopilotoTipoAcao` ganha `'usarCredito'`; a descrição da proposta mostra
      `Usar crédito de {nomes}.` e a execução chama `usarCredito(jogoId, participanteId)` por pessoa.

### FR-015: Testes

- [ ] Novo `CreditoParticipanteTests.cs`: construtor grava campos e `Disponivel = true`; as três
      mensagens de validação (participante vazio, jogo vazio, data não UTC); `Usar` grava `JogoUsoId`
      e `Disponivel = false`; `Usar` em crédito já usado → `"Crédito já utilizado."`; `Usar` com
      `Guid.Empty` → `"Jogo é obrigatório."`; `Liberar` volta a disponível e é idempotente.
- [ ] `PagamentoTests.cs`: `Origem` nasce `Dinheiro`; `MarcarPagoComCredito` grava
      `Pago`/`PagoEm`/`Origem = Credito` e é idempotente (preserva `PagoEm`); `MarcarPago` em
      pagamento de crédito não muda a `Origem`; `DesmarcarPago` volta `Origem = Dinheiro`.
- [ ] `TestFakes.cs`: `FakeCreditoParticipanteRepository` implementando **toda** a
      `ICreditoParticipanteRepository` (as sete leituras/contagens + `AddAsync`/`Update`/`Remove`/
      `SaveChangesAsync`, com as ordenações por `CriadoEm` e `Id`); `CenarioAlocacao`/`CenarioFinancas`/
      `CenarioIa` ganham o fake (e os serviços novos que o usam).
- [ ] Novo `CancelamentoServiceTests.cs`: participante **não pago** → remove convocação + pagamento +
      checkin + alocação e **não** cria crédito (mesmo com `gerarCredito: true`); **pago + crédito** →
      mantém o pagamento pago, cria 1 crédito com `JogoOrigemId` do jogo, remove convocação/checkin/
      alocação e devolve `CreditosDisponiveis`; **pago + devolver** → remove o pagamento e não cria
      crédito; crédito duplicado no mesmo jogo → mensagem exata; jogo finalizado → mensagem exata;
      jogo inexistente → `null`; convocação inexistente → `null`; participante era o responsável da
      van → a van fica sem responsável.
- [ ] Novo `CreditoServiceTests.cs`: `UsarAsync` feliz (marca pago com crédito, consome o crédito mais
      antigo, devolve o saldo restante); não convocado / já pago em dinheiro / responsável isento /
      sem crédito → mensagens exatas; idempotente quando já pago com crédito (não consome outro);
      jogo finalizado → mensagem exata; jogo inexistente → `null`; `CancelarCreditoAsync` (ok,
      inexistente → `false`, usado → mensagem); `ListarDoParticipanteAsync` (saldo, ordem, nomes dos
      jogos, jogos nulos); `ListarDisponiveisAsync` (ordem por nome); `FormatarTexto` (vazio e com
      créditos, linhas exatas).
- [ ] `PagamentoServiceTests.cs`: desmarcar pagamento **com crédito** libera o crédito (volta a
      disponível) e mantém `ReembolsoDevido`; desmarcar pagamento em dinheiro não toca em créditos;
      o lote faz o mesmo para os pagamentos de crédito; `ListarPorJogoAsync` traz `PagoComCredito`.
- [ ] `ConvocacaoServiceTests.cs`: `ListarAsync` devolve `CreditosDisponiveis` e `PagoComCredito`.
- [ ] `FinancasServiceTests.cs`: receita ignora pagamento com crédito (ex.: 13 pagos, 1 isento, 1 com
      crédito → 11 pagantes em dinheiro × 65 = 715); `pagantesComCredito` no jogo e no veículo;
      `creditosGerados`/`creditosUsados`; `receitaNaoAlocada` não conta quem virou crédito; totais do
      geral com os novos contadores e `creditosEmAberto`; `FormatarTexto` com as linhas novas (e sem
      elas quando zero).
- [ ] `CopilotoTests.cs`: consulta `creditos` (vazio e com créditos, texto exato, `Acoes` vazia);
      ação `usarCredito` válida (um `P#` com crédito) e inválida (sem crédito → mensagem exata);
      snapshot `pessoas[].creditos` presente no prompt.

## Non-Functional Requirements

### NFR-001: Backend — build e testes

- [ ] `dotnet build backend/CaronaAlvinegra.sln` (prefixo da **L1**) com **0 erros e 0 avisos**.
- [ ] `dotnet test` com **100%** dos testes passando.

### NFR-002: Frontend — build, tipos e CSS

- [ ] `npm run build` (= `tsc --noEmit && vite build`) com exit 0.
- [ ] `frontend/src/index.css` **não** é alterado; CSS compilado continua `≤ 28.672` bytes
      minificado e `≤ 7.168` bytes gzip.

### NFR-003: Migração aditiva e reversível

- [ ] `AddCreditosParticipante` só cria `CreditosParticipante` (+ FKs/índices únicos) e adiciona
      `Pagamentos.Origem` NOT NULL com default `"Dinheiro"`; sem `Sql(...)`. `Down` remove na ordem
      inversa.
- [ ] `docker compose up -d --build backend frontend` aplica a migração; `\d "CreditosParticipante"`
      e `\d "Pagamentos"` conferem; os pagamentos existentes ficam com `Origem = 'Dinheiro'`.

### NFR-004: Smoke

- [ ] Pela API: participante convocado e pago → `POST .../participantes/{id}/cancelar` com
      `{"credito": true}` → `200` com `creditoGerado: true, creditosDisponiveis: 1`; a convocação
      some e o financeiro do jogo **mantém** a receita e mostra `creditosGerados: 1`; `GET
      /api/participantes/{id}/credito` → `saldo: 1`; convocar no jogo seguinte e `POST
      .../pagamentos/{id}/usar-credito` → `200`; o financeiro do jogo seguinte mostra
      `pagantesComCredito: 1` e **não** soma receita por ele; `POST .../desmarcar-pago` devolve o
      crédito (`saldo` volta a `1`); `DELETE /api/creditos/{id}` → `204`; `cancelar` com
      `{"credito": false}` apaga o pagamento (receita cai); jogo finalizado → `400 "Jogo finalizado.
      Não é possível alterar."` em `cancelar` e `usar-credito`; token de **Responsável** → `403` nos
      quatro endpoints; no frontend, o modal de cancelar oferece as duas saídas, `Usar crédito`
      aparece na tela de Pagamentos e o extrato aparece em Participante; o Biriba responde “quem tem
      crédito?” e propõe `usarCredito`.

## Constraints

- Sem dependência nova (backend ou frontend).
- Mensagens exatas: `"Participante é obrigatório."`, `"Jogo é obrigatório."`,
  `"A data do crédito deve ser UTC."`, `"Crédito já utilizado."`,
  `"Este participante já tem crédito deste jogo."`, `"Participante não está convocado para este jogo."`,
  `"Pagamento já foi marcado como pago."`,
  `"Responsável de van é isento neste jogo; não é preciso usar crédito."`,
  `"Participante não tem crédito disponível."`, `"Jogo finalizado. Não é possível alterar."`,
  `"Proposta de IA inválida: participante sem crédito disponível."`.
- **1 crédito = 1 viagem**: não existe valor em reais, troco, expiração nem crédito parcial.
- A receita fica no jogo **onde o dinheiro entrou**; pagar com crédito **não** gera receita.
- O bloqueio do Spec 290 (`"Não é possível remover um participante que já pagou."`) permanece no
  `DELETE` individual e no lote; o cancelamento de pago passa a ser o novo endpoint.
- Nenhum número/texto de crédito vem do LLM (ADR-006); formatação de data sem ICU (ADR-009).
- Arquivos intocados: `Alocador`, `AlocacaoService`, `CheckinService`, `PrevisaoDemandaService`,
  `ExplicacaoAlocacaoService`, `Pseudonimizador`, `ILlmProvider`, `predictor/**`,
  `frontend/src/index.css`.
- Contratos intocados: `JogoCreateRequest`/`JogoUpdateRequest`/`JogoResponse`, `PainelResponse`,
  `CopilotoRespostaResponse`, `RemoverParticipantesResponse`, `FinancasJogoResumoResponse` e os
  endpoints existentes (só ganham campos ou endpoints novos).

## Out of Scope

- Devolução em dinheiro com estorno/registro contábil (o "Dinheiro devolvido" só apaga o pagamento).
- Crédito em reais, crédito parcial, troco, transferência de crédito entre participantes.
- Expiração de crédito ou prazo de validade.
- Crédito gerado a partir de pagamento feito com crédito (o caminho é desmarcar o pagamento, que
  devolve o crédito).
- Cancelar participação **em lote** gerando crédito (o lote continua só desconvocando não pagos).
- Crédito em lista oficial/pré-lista/PDF (o crédito é financeiro/operacional, não muda os textos).
- Crédito para o perfil `Responsavel` (é Admin-only) e notificação de crédito ao participante.
- Cancelar participação em jogo finalizado (congelamento do Spec 360).

## Edge Cases & Error States

- **Participante não pago que cancela** → sai do jogo (convocação, alocação, checkin) e **não** gera
  crédito, mesmo com `credito: true`.
- **Pago que cancela com `credito: false`** → pagamento removido (receita do jogo cai); nenhum crédito.
- **Pago que cancela com `credito: true`** → pagamento fica pago (`Origem = Dinheiro`), receita do jogo
  fica, `creditosGerados` sobe 1 e o participante sai da convocação/alocação (`ReceitaNaoAlocada` não
  conta esse valor).
- **Crédito usado sai da contagem** → `creditosDisponiveis` do participante cai 1; o
  `Pagamento` do jogo de uso fica `Pago = true, Origem = Credito` e **não** entra em `Receita`.
- **Desmarcar pagamento com crédito** → o crédito volta a disponível (e pode ser usado de novo).
- **Usar crédito quando o participante é o responsável isento do jogo** → `400` (não desperdiça o crédito).
- **Usar crédito já pago em dinheiro** → `400 "Pagamento já foi marcado como pago."`.
- **Usar crédito sem crédito disponível** → `400 "Participante não tem crédito disponível."`.
- **Dois créditos disponíveis** → o uso consome o **mais antigo** (`CriadoEm`, `Id`).
- **Responsável isento pago que cancela com crédito** → **pode** gerar crédito (o crédito não é
  receita, então não há dupla contagem); só o **uso** do crédito é bloqueado para o responsável isento.
- **Cancelar duas vezes o mesmo participante** → a segunda chamada não encontra a convocação e
  responde `404` (o crédito já criado permanece).
- **Cancelar crédito já usado** → `400 "Crédito já utilizado."`.
- **Jogo de origem/uso excluído** → `JogoOrigemId`/`JogoUsoId` viram `NULL` (FK `SetNull`): o crédito
  disponível continua valendo (origem `null` no extrato) e o usado continua usado.
- **Jogo finalizado** → `cancelar` e `usar-credito` → `400 "Jogo finalizado. Não é possível alterar."`.
- **Convocação inexistente no cancelar** → `404`; **jogo inexistente** em `cancelar`/`usar-credito`/
  `GET credito` → `404`.
- **Participante excluído** → créditos apagados em cascata (FK `Cascade`).
- **Sem token** → `401`; **token de Responsável** → `403` em todos os endpoints de crédito.
