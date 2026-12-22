# Spec 390: Crédito do participante (1 crédito = 1 viagem) — Design

## Design Approach

O crédito é **uma viagem** devida ao participante (não dinheiro): uma linha em `CreditosParticipante`
com `JogoOrigemId` (de onde o dinheiro veio) e `JogoUsoId` (onde a viagem foi usada). `Disponivel`
é derivado (`JogoUsoId == null`). Não há valor em reais, troco nem expiração — se o preço do
participante subir, o crédito continua valendo a viagem inteira.

O dinheiro é tratado por **caixa**: a receita fica no jogo **onde o dinheiro entrou** (o pagamento
do jogo de origem continua `Pago` com `Origem = Dinheiro`); usar o crédito no jogo seguinte marca o
pagamento com `Origem = Credito` e **não** gera receita nova. Isso supersede a fórmula da receita do
Spec 380 (`Receita = valor × pagantes em dinheiro`).

Dois serviços novos, com responsabilidades separadas:

- **`CancelamentoService`** — tira o participante do jogo (convocação, alocação, check-in) e decide o
  dinheiro (`gerarCredito: true` mantém o pagamento e cria o crédito; `false` apaga o pagamento).
- **`CreditoService`** — usar o crédito (marca pago com crédito), cancelar crédito não usado,
  extrato/saldo e o texto determinístico do Biriba.

```
CAIXA (receita) e CRÉDITO (viagem)
  jogo A: pagou 65 → Pago/Dinheiro → Receita(A) += 65
          cancela com crédito → Pagamento(A) fica pago, Participante sai de A, crédito +1
  jogo B: usa crédito → Pago/Credito (PagoEm = agora) → Receita(B) += 0
          desmarca o pagamento → Pagamento(B) some, crédito volta a disponível
```

```
┌─ BACKEND ───────────────────────────────────────────────────────────────────────────┐
│ Domain: CreditoParticipante(ParticipanteId, JogoOrigemId?, JogoUsoId?, CriadoEm)      │
│         OrigemPagamento { Dinheiro, Credito } · Pagamento.Origem                      │
│ Infra:  CreditosParticipante (2 índices únicos + FKs Cascade/SetNull) ·              │
│         Pagamentos.Origem varchar(20) NOT NULL default 'Dinheiro' · migration        │
│ App:    CancelamentoService (cancelar + crédito) · CreditoService (usar, cancelar,    │
│         listar, FormatarTexto) · PagamentoService libera crédito ao desmarcar ·       │
│         ConvocacaoService expõe crédito · FinancasService: receita só em dinheiro      │
│ API:    POST api/jogos/{j}/participantes/{p}/cancelar ·                               │
│         POST api/jogos/{j}/pagamentos/{p}/usar-credito ·                              │
│         DELETE api/creditos/{id} · GET api/participantes/{id}/credito                 │
│ IA:     CopilotoService → consulta "creditos" + ação "usarCredito"                    │
└──────────────────────────────────────────────────────────────────────────────────────┘
                                    │ JSON
                                    ▼
┌─ FRONTEND ───────────────────────────────────────────────────────────────────────────┐
│ modal:   ModalCancelarParticipacao (Gerar crédito | Dinheiro devolvido | Voltar)       │
│ telas:   Convocação (selo Crédito + pergunta ao convocar) · Pagamentos (Usar crédito,  │
│          selo Pago (crédito), Cancelar) · Participante (Saldo + extrato + cancelar)    │
│          Finanças (pagantes em dinheiro, créditos usados/gerados/em aberto)            │
│ biriba:  Chip/consulta "créditos" + proposta usarCredito                               │
└──────────────────────────────────────────────────────────────────────────────────────┘
```

## Architecture Decisions

**DA-001 — 1 crédito = 1 viagem, sem valor.** `CreditoParticipante` não tem campo de valor. O saldo é
a contagem de créditos disponíveis. Preço novo não afeta crédito antigo (não há troco nem
"crédito insuficiente"). Simplifica todas as telas e o financeiro: `creditosGerados`/`creditosUsados`
são contagens.

**DA-002 — `Pagamento.Origem` em vez de inferir pelo crédito.** Guardar a origem no próprio
pagamento deixa a receita e os contadores do Spec 380 triviais (`Pago && Origem == Dinheiro`) e
sobrevive à exclusão do crédito. Invariante mantida pelos serviços: `Origem == Credito` ⟺ existe
crédito com `JogoUsoId = jogo` e `ParticipanteId` (os dois são gravados no mesmo `SaveChanges`).

**DA-003 — Cancelar é uma ação só; a pergunta é sobre o dinheiro.** `CancelarAsync` remove
`ParticipanteJogo`, `CheckinEmbarque` (se houver) e tira o participante de **todas** as alocações do
jogo (libera a vaga e zera o responsável se ele era o responsável). Com o pagamento pago:
`gerarCredito: true` mantém o `Pagamento` e cria o crédito; `false` remove o `Pagamento`. O `DELETE
.../participantes/{id}` (Spec 140) e o lote (Spec 290) continuam como estão — o bloqueio
`"Não é possível remover um participante que já pagou."` segue valendo para eles.

**DA-004 — Receita por caixa.** `Receita = valorParticipante × |pagos em dinheiro − isentos|`;
pagamento com crédito entra em `pagantesComCredito` e não soma receita. `ReceitaNaoAlocada` deixa de
contar quem virou crédito no jogo (senão o valor apareceria como "fora de veículo" para sempre).
`CreditosEmAberto` é uma foto global (independe do ano filtrado).

**DA-005 — `SetNull` nas duas FKs de jogo (e `Cascade` no participante).** Excluir o jogo de origem
não apaga o crédito (o participante continua devendo uma viagem; a origem vira `null` no extrato).
Excluir o jogo de uso devolve o crédito (`JogoUsoId → null`). Excluir o participante apaga os
créditos (cascata, como checkins/pagamentos). Sem campo `UsadoEm`: "usado" é `JogoUsoId != null`,
então `SetNull` nunca deixa estado inconsistente.

**DA-006 — O crédito consumido é o mais antigo.** `UsarAsync` pega `GetDisponiveisAsync(participante)`
ordenado por `CriadoEm` e `Id` e usa o primeiro (FIFO). Determinístico e explicável.

**DA-007 — Responsável isento não usa crédito.** `UsarAsync` recusa quando o participante é o
responsável da van no jogo (mesma regra do Spec 380) — ele não geraria receita de qualquer forma, e o
crédito seria desperdiçado. Gerar crédito, por outro lado, é permitido para qualquer pagamento pago
(o crédito não é receita, então não há dupla contagem).

**DA-008 — Admin-only, sem tocar em papéis.** Todos os endpoints novos usam `[Authorize]` (política
padrão `Admin`, Spec 370). O `Responsavel` recebe `403`. Nada muda em `Papeis.cs`/`App.tsx`.

**DA-009 — Sem CSS novo.** `ModalCancelarParticipacao` reusa `.modal-fundo`/`.modal`/`.modal-topo`/
`.acoes`; os selos reusam `.selo-parcial`/`.selo-pago`/`.selo-nao-pago`. `index.css` não muda
(teto 28.672 / 7.168 — hoje 28.466 / 6.218).

**DA-010 — Biriba: texto determinístico e ação validada.** A consulta `creditos` devolve o texto de
`CreditoService.FormatarTexto` (nomes reais, montado no backend — o LLM não participa); a ação
`usarCredito` só é proposta pelo LLM e executada pelo frontend via o endpoint existente, depois da
confirmação do Jones (ADR-006).

**DA-011 — Um modal para a decisão do dinheiro.** `ModalCancelarParticipacao` é usado nas telas de
Convocação e de Pagamentos; a pergunta "usar crédito?" ao convocar usa `window.confirm` (padrão da
casa para confirmações simples). Nada de modal dentro de modal.

## Component / Module Breakdown

### `backend/src/CaronaAlvinegra.Domain/Enums/OrigemPagamento.cs` (novo)

```csharp
namespace CaronaAlvinegra.Domain.Enums;

public enum OrigemPagamento
{
    Dinheiro,
    Credito
}
```

### `backend/src/CaronaAlvinegra.Domain/Entities/CreditoParticipante.cs` (novo)

```csharp
using CaronaAlvinegra.Domain.Exceptions;

namespace CaronaAlvinegra.Domain.Entities;

/// <summary>Crédito de uma viagem do participante (1 crédito = 1 viagem).</summary>
public class CreditoParticipante
{
    public Guid Id { get; private set; }
    public Guid ParticipanteId { get; private set; }
    public Guid? JogoOrigemId { get; private set; }
    public Guid? JogoUsoId { get; private set; }
    public DateTime CriadoEm { get; private set; }

    public bool Disponivel => JogoUsoId is null;

    private CreditoParticipante() { }

    public CreditoParticipante(Guid participanteId, Guid jogoOrigemId, DateTime criadoEmUtc)
    {
        if (participanteId == Guid.Empty)
            throw new DomainException("Participante é obrigatório.");

        if (jogoOrigemId == Guid.Empty)
            throw new DomainException("Jogo é obrigatório.");

        if (criadoEmUtc.Kind != DateTimeKind.Utc)
            throw new DomainException("A data do crédito deve ser UTC.");

        Id = Guid.NewGuid();
        ParticipanteId = participanteId;
        JogoOrigemId = jogoOrigemId;
        CriadoEm = criadoEmUtc;
    }

    public void Usar(Guid jogoUsoId)
    {
        if (!Disponivel)
            throw new DomainException("Crédito já utilizado.");

        if (jogoUsoId == Guid.Empty)
            throw new DomainException("Jogo é obrigatório.");

        JogoUsoId = jogoUsoId;
    }

    /// <summary>Volta o crédito a ficar disponível (desfaz o uso). Idempotente.</summary>
    public void Liberar() => JogoUsoId = null;
}
```

### `backend/src/CaronaAlvinegra.Domain/Entities/Pagamento.cs` (modificado)

```csharp
public OrigemPagamento Origem { get; private set; } = OrigemPagamento.Dinheiro;

public void MarcarPago(DateTime pagoEmUtc)
{
    if (pagoEmUtc.Kind != DateTimeKind.Utc)
        throw new DomainException("A data do pagamento deve ser UTC.");

    if (Pago)
        return;

    Pago = true;
    PagoEm = pagoEmUtc;
}

/// <summary>Marcar pago usando 1 crédito. Idempotente no crédito; recusa se já pago em dinheiro.</summary>
public void MarcarPagoComCredito(DateTime pagoEmUtc)
{
    if (pagoEmUtc.Kind != DateTimeKind.Utc)
        throw new DomainException("A data do pagamento deve ser UTC.");

    if (Pago && Origem == OrigemPagamento.Dinheiro)
        throw new DomainException("Pagamento já foi marcado como pago.");

    if (Pago && Origem == OrigemPagamento.Credito)
        return;

    Pago = true;
    PagoEm = pagoEmUtc;
    Origem = OrigemPagamento.Credito;
}

public void DesmarcarPago()
{
    Pago = false;
    PagoEm = null;
    Origem = OrigemPagamento.Dinheiro;
}
```

### `backend/src/CaronaAlvinegra.Infrastructure/Data/Configurations/CreditoParticipanteConfiguration.cs` (novo)

```csharp
using CaronaAlvinegra.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CaronaAlvinegra.Infrastructure.Data.Configurations;

public class CreditoParticipanteConfiguration : IEntityTypeConfiguration<CreditoParticipante>
{
    public void Configure(EntityTypeBuilder<CreditoParticipante> builder)
    {
        builder.ToTable("CreditosParticipante");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.CriadoEm).IsRequired();
        builder.Ignore(c => c.Disponivel);

        builder.HasOne<Participante>()
            .WithMany()
            .HasForeignKey(c => c.ParticipanteId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne<Jogo>()
            .WithMany()
            .HasForeignKey(c => c.JogoOrigemId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne<Jogo>()
            .WithMany()
            .HasForeignKey(c => c.JogoUsoId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasIndex(c => new { c.ParticipanteId, c.JogoOrigemId }).IsUnique();
        builder.HasIndex(c => new { c.ParticipanteId, c.JogoUsoId }).IsUnique();
    }
}
```

### `PagamentoConfiguration.cs` (modificado) e `ApplicationDbContext.cs` (modificado)

```csharp
// PagamentoConfiguration.Configure — acrescentar:
builder.Property(p => p.Origem)
    .HasConversion<string>()
    .HasMaxLength(20)
    .IsRequired()
    .HasDefaultValue(OrigemPagamento.Dinheiro);
```

```csharp
// ApplicationDbContext — novo DbSet
public DbSet<CreditoParticipante> CreditosParticipante => Set<CreditoParticipante>();
```

### `backend/src/CaronaAlvinegra.Infrastructure/Migrations/<ts>_AddCreditosParticipante.cs` (novo, gerado)

Up: `CreateTable("CreditosParticipante")` (`Id uuid` PK, `ParticipanteId uuid` NOT NULL,
`JogoOrigemId uuid` NULL, `JogoUsoId uuid` NULL, `CriadoEm timestamptz` NOT NULL) + FKs
`FK_CreditosParticipante_Participantes_ParticipanteId` (Cascade),
`FK_..._Jogos_JogoOrigemId` e `FK_..._Jogos_JogoUsoId` (SetNull) + índices únicos
`IX_CreditosParticipante_ParticipanteId_JogoOrigemId` e
`IX_CreditosParticipante_ParticipanteId_JogoUsoId`; `AddColumn<string>("Origem", "Pagamentos",
type: "character varying(20)", maxLength: 20, nullable: false, defaultValue: "Dinheiro")`.
Down: `DropColumn("Origem", "Pagamentos")` + `DropTable("CreditosParticipante")`. **Sem `Sql(...)`.**

### `backend/src/CaronaAlvinegra.Application/Interfaces/ICreditoParticipanteRepository.cs` (novo)

```csharp
using CaronaAlvinegra.Domain.Entities;

namespace CaronaAlvinegra.Application.Interfaces;

public interface ICreditoParticipanteRepository
{
    Task<CreditoParticipante?> GetByIdAsync(Guid id);
    Task<List<CreditoParticipante>> GetByParticipanteAsync(Guid participanteId);
    Task<List<CreditoParticipante>> GetDisponiveisAsync(IReadOnlyCollection<Guid> participanteIds);
    Task<List<CreditoParticipante>> GetTodosDisponiveisAsync();
    Task<CreditoParticipante?> GetUsadoAsync(Guid participanteId, Guid jogoId);
    Task<List<CreditoParticipante>> GetGeradosNoJogoAsync(Guid jogoId);
    Task<int> ContarUsadosNoJogoAsync(Guid jogoId);
    Task AddAsync(CreditoParticipante credito);
    void Update(CreditoParticipante credito);
    void Remove(CreditoParticipante credito);
    Task SaveChangesAsync();
}
```

### `backend/src/CaronaAlvinegra.Infrastructure/Repositories/CreditoParticipanteRepository.cs` (novo)

```csharp
public Task<CreditoParticipante?> GetByIdAsync(Guid id) =>
    _context.CreditosParticipante.FirstOrDefaultAsync(c => c.Id == id);

public Task<List<CreditoParticipante>> GetByParticipanteAsync(Guid participanteId) =>
    _context.CreditosParticipante
        .Where(c => c.ParticipanteId == participanteId)
        .OrderBy(c => c.CriadoEm)
        .ThenBy(c => c.Id)
        .ToListAsync();

public Task<List<CreditoParticipante>> GetDisponiveisAsync(IReadOnlyCollection<Guid> participanteIds)
{
    if (participanteIds.Count == 0)
        return Task.FromResult(new List<CreditoParticipante>());

    return _context.CreditosParticipante
        .Where(c => c.JogoUsoId == null && participanteIds.Contains(c.ParticipanteId))
        .OrderBy(c => c.CriadoEm)
        .ThenBy(c => c.Id)
        .ToListAsync();
}

public Task<List<CreditoParticipante>> GetTodosDisponiveisAsync() =>
    _context.CreditosParticipante
        .Where(c => c.JogoUsoId == null)
        .OrderBy(c => c.CriadoEm)
        .ThenBy(c => c.Id)
        .ToListAsync();

public Task<CreditoParticipante?> GetUsadoAsync(Guid participanteId, Guid jogoId) =>
    _context.CreditosParticipante.FirstOrDefaultAsync(c =>
        c.ParticipanteId == participanteId && c.JogoUsoId == jogoId);

public Task<List<CreditoParticipante>> GetGeradosNoJogoAsync(Guid jogoId) =>
    _context.CreditosParticipante
        .Where(c => c.JogoOrigemId == jogoId)
        .OrderBy(c => c.CriadoEm)
        .ThenBy(c => c.Id)
        .ToListAsync();

public Task<int> ContarUsadosNoJogoAsync(Guid jogoId) =>
    _context.CreditosParticipante.CountAsync(c => c.JogoUsoId == jogoId);

public async Task AddAsync(CreditoParticipante credito) =>
    await _context.CreditosParticipante.AddAsync(credito);

public void Update(CreditoParticipante credito) => _context.CreditosParticipante.Update(credito);

public void Remove(CreditoParticipante credito) => _context.CreditosParticipante.Remove(credito);

public Task SaveChangesAsync() => _context.SaveChangesAsync();
```

### `backend/src/CaronaAlvinegra.Application/Dtos/CreditoDtos.cs` (novo)

```csharp
namespace CaronaAlvinegra.Application.Dtos;

public record CancelarParticipacaoRequest(bool Credito);

public record CancelamentoResponse(bool CreditoGerado, int CreditosDisponiveis);

public record UsarCreditoResponse(Guid PagamentoId, int CreditosDisponiveis);

public record CreditoItemResponse(Guid Id, string? JogoOrigem, string? JogoUso, DateTime CriadoEm, bool Disponivel);

public record CreditoDoParticipanteResponse(
    Guid ParticipanteId,
    string Nome,
    int Saldo,
    List<CreditoItemResponse> Creditos);

public record CreditoDisponivelResponse(
    Guid ParticipanteId,
    string Nome,
    Guid CreditoId,
    string? JogoOrigem,
    DateTime CriadoEm);
```

### `backend/src/CaronaAlvinegra.Application/Services/CancelamentoService.cs` (novo)

```csharp
using CaronaAlvinegra.Application.Dtos;
using CaronaAlvinegra.Application.Interfaces;
using CaronaAlvinegra.Domain.Entities;
using CaronaAlvinegra.Domain.Exceptions;

namespace CaronaAlvinegra.Application.Services;

public class CancelamentoService
{
    private readonly IJogoRepository _jogos;
    private readonly IParticipanteJogoRepository _convocacoes;
    private readonly IPagamentoRepository _pagamentos;
    private readonly ICheckinEmbarqueRepository _checkins;
    private readonly IAlocacaoRepository _alocacoes;
    private readonly ICreditoParticipanteRepository _creditos;
    private readonly TimeProvider _relogio;

    public CancelamentoService(
        IJogoRepository jogos,
        IParticipanteJogoRepository convocacoes,
        IPagamentoRepository pagamentos,
        ICheckinEmbarqueRepository checkins,
        IAlocacaoRepository alocacoes,
        ICreditoParticipanteRepository creditos,
        TimeProvider relogio)
    {
        _jogos = jogos;
        _convocacoes = convocacoes;
        _pagamentos = pagamentos;
        _checkins = checkins;
        _alocacoes = alocacoes;
        _creditos = creditos;
        _relogio = relogio;
    }

    public async Task<CancelamentoResponse?> CancelarAsync(Guid jogoId, Guid participanteId, bool gerarCredito)
    {
        var jogo = await _jogos.GetByIdAsync(jogoId);

        if (jogo is null)
            return null;

        jogo.GarantirAberto();

        var convocacao = await _convocacoes.GetAsync(jogoId, participanteId);

        if (convocacao is null)
            return null;

        var pagamento = await _pagamentos.GetByParticipanteJogoAsync(participanteId, jogoId);
        var creditoGerado = false;

        if (pagamento is not null && pagamento.Pago && gerarCredito)
        {
            var creditos = await _creditos.GetByParticipanteAsync(participanteId);

            if (creditos.Any(c => c.JogoOrigemId == jogoId))
                throw new DomainException("Este participante já tem crédito deste jogo.");

            await _creditos.AddAsync(new CreditoParticipante(
                participanteId,
                jogoId,
                _relogio.GetUtcNow().UtcDateTime));
            creditoGerado = true;
        }
        else if (pagamento is not null)
        {
            // Pago com "dinheiro devolvido" ou não pago: o pagamento do par sai.
            _pagamentos.Remove(pagamento);
        }

        var checkin = await _checkins.GetByParticipanteJogoAsync(participanteId, jogoId);

        if (checkin is not null)
            _checkins.Remove(checkin);

        _convocacoes.Remove(convocacao);

        foreach (var alocacao in await _alocacoes.GetByJogoAsync(jogoId))
            alocacao.RemoverParticipantes(new[] { participanteId });

        await _convocacoes.SaveChangesAsync();

        var disponiveis = (await _creditos.GetDisponiveisAsync(new[] { participanteId })).Count;

        return new CancelamentoResponse(creditoGerado, disponiveis);
    }
}
```

### `backend/src/CaronaAlvinegra.Application/Services/CreditoService.cs` (novo)

```csharp
using System.Globalization;
using CaronaAlvinegra.Application.Dtos;
using CaronaAlvinegra.Application.Interfaces;
using CaronaAlvinegra.Domain.Entities;
using CaronaAlvinegra.Domain.Enums;
using CaronaAlvinegra.Domain.Exceptions;

namespace CaronaAlvinegra.Application.Services;

public class CreditoService
{
    private static readonly StringComparer ComparadorNome =
        StringComparer.Create(CultureInfo.GetCultureInfo("pt-BR"), ignoreCase: true);

    private readonly IJogoRepository _jogos;
    private readonly IParticipanteRepository _participantes;
    private readonly IParticipanteJogoRepository _convocacoes;
    private readonly IPagamentoRepository _pagamentos;
    private readonly IAlocacaoRepository _alocacoes;
    private readonly ICreditoParticipanteRepository _creditos;
    private readonly TimeProvider _relogio;

    public CreditoService(
        IJogoRepository jogos,
        IParticipanteRepository participantes,
        IParticipanteJogoRepository convocacoes,
        IPagamentoRepository pagamentos,
        IAlocacaoRepository alocacoes,
        ICreditoParticipanteRepository creditos,
        TimeProvider relogio)
    {
        _jogos = jogos;
        _participantes = participantes;
        _convocacoes = convocacoes;
        _pagamentos = pagamentos;
        _alocacoes = alocacoes;
        _creditos = creditos;
        _relogio = relogio;
    }

    public async Task<UsarCreditoResponse?> UsarAsync(Guid jogoId, Guid participanteId)
    {
        var jogo = await _jogos.GetByIdAsync(jogoId);

        if (jogo is null)
            return null;

        jogo.GarantirAberto();

        if (!(await _convocacoes.GetParticipanteIdsAsync(jogoId)).Contains(participanteId))
            throw new DomainException("Participante não está convocado para este jogo.");

        var pagamento = await _pagamentos.GetByParticipanteJogoAsync(participanteId, jogoId);

        if (pagamento is not null && pagamento.Pago && pagamento.Origem == OrigemPagamento.Dinheiro)
            throw new DomainException("Pagamento já foi marcado como pago.");

        if (pagamento is not null && pagamento.Pago && pagamento.Origem == OrigemPagamento.Credito)
        {
            var saldoAtual = (await _creditos.GetDisponiveisAsync(new[] { participanteId })).Count;
            return new UsarCreditoResponse(pagamento.Id, saldoAtual);
        }

        if (await EhResponsavelIsentoAsync(jogoId, participanteId))
            throw new DomainException("Responsável de van é isento neste jogo; não é preciso usar crédito.");

        var disponiveis = await _creditos.GetDisponiveisAsync(new[] { participanteId });

        if (disponiveis.Count == 0)
            throw new DomainException("Participante não tem crédito disponível.");

        var credito = disponiveis[0];
        credito.Usar(jogoId);
        _creditos.Update(credito);

        var agora = _relogio.GetUtcNow().UtcDateTime;

        if (pagamento is null)
        {
            pagamento = new Pagamento(participanteId, jogoId);
            pagamento.MarcarPagoComCredito(agora);
            await _pagamentos.AddAsync(pagamento);
        }
        else
        {
            pagamento.MarcarPagoComCredito(agora);
            _pagamentos.Update(pagamento);
        }

        await _creditos.SaveChangesAsync();

        return new UsarCreditoResponse(pagamento.Id, disponiveis.Count - 1);
    }

    public async Task<bool> CancelarCreditoAsync(Guid creditoId)
    {
        var credito = await _creditos.GetByIdAsync(creditoId);

        if (credito is null)
            return false;

        if (!credito.Disponivel)
            throw new DomainException("Crédito já utilizado.");

        _creditos.Remove(credito);
        await _creditos.SaveChangesAsync();

        return true;
    }

    public async Task<CreditoDoParticipanteResponse?> ListarDoParticipanteAsync(Guid participanteId)
    {
        var participante = await _participantes.GetByIdAsync(participanteId);

        if (participante is null)
            return null;

        var creditos = await _creditos.GetByParticipanteAsync(participanteId);
        var nomesDosJogos = await NomesDosJogosAsync();

        var itens = creditos
            .Select(c => new CreditoItemResponse(
                c.Id,
                NomeDoJogo(nomesDosJogos, c.JogoOrigemId),
                NomeDoJogo(nomesDosJogos, c.JogoUsoId),
                c.CriadoEm,
                c.Disponivel))
            .ToList();

        return new CreditoDoParticipanteResponse(
            participante.Id,
            participante.Nome,
            creditos.Count(c => c.Disponivel),
            itens);
    }

    public async Task<List<CreditoDisponivelResponse>> ListarDisponiveisAsync()
    {
        var disponiveis = await _creditos.GetTodosDisponiveisAsync();

        if (disponiveis.Count == 0)
            return new List<CreditoDisponivelResponse>();

        var pessoas = await _participantes.GetByIdsAsync(disponiveis.Select(c => c.ParticipanteId).Distinct());
        var nomes = pessoas.ToDictionary(p => p.Id, p => p.Nome);
        var nomesDosJogos = await NomesDosJogosAsync();

        return disponiveis
            .Where(c => nomes.ContainsKey(c.ParticipanteId))
            .Select(c => new CreditoDisponivelResponse(
                c.ParticipanteId,
                nomes[c.ParticipanteId],
                c.Id,
                NomeDoJogo(nomesDosJogos, c.JogoOrigemId),
                c.CriadoEm))
            .OrderBy(c => c.Nome, ComparadorNome)
            .ThenBy(c => c.CriadoEm)
            .ThenBy(c => c.CreditoId)
            .ToList();
    }

    /// <summary>Texto determinístico do Biriba (nomes reais; sem ICU).</summary>
    public static string FormatarTexto(IReadOnlyList<CreditoDisponivelResponse> creditos)
    {
        if (creditos.Count == 0)
            return "Nenhum crédito disponível.";

        var linhas = new List<string>
        {
            creditos.Count == 1 ? "Créditos — 1 disponível:" : $"Créditos — {creditos.Count} disponíveis:"
        };

        foreach (var credito in creditos)
        {
            var origem = credito.JogoOrigem ?? "origem removida";
            var data = credito.CriadoEm.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);

            linhas.Add($"- {credito.Nome}: {origem} ({data})");
        }

        return string.Join("\n", linhas);
    }

    private async Task<bool> EhResponsavelIsentoAsync(Guid jogoId, Guid participanteId) =>
        (await _alocacoes.GetByJogoAsync(jogoId))
            .SelectMany(a => a.Vans)
            .Any(v => v.ResponsavelId == participanteId && v.ResponsavelNaVan);

    private async Task<Dictionary<Guid, string>> NomesDosJogosAsync() =>
        (await _jogos.GetAllAsync()).ToDictionary(j => j.Id, j => $"{j.Competicao.Codigo} x {j.Adversario.Nome}");

    private static string? NomeDoJogo(Dictionary<Guid, string> nomes, Guid? jogoId) =>
        jogoId is { } id && nomes.TryGetValue(id, out var nome) ? nome : null;
}
```

### `PagamentoService.cs` (modificado)

```csharp
// Construtor: injeta ICreditoParticipanteRepository (antes do TimeProvider)
public PagamentoService(
    IPagamentoRepository pagamentos,
    IJogoRepository jogos,
    IParticipanteRepository participantes,
    IParticipanteJogoRepository convocacoes,
    ICreditoParticipanteRepository creditos,
    TimeProvider relogio)

// DesmarcarPagoAsync — capturar a origem ANTES de DesmarcarPago (que zera a Origem):
var eraCredito = pagamento.Origem == OrigemPagamento.Credito;

pagamento.DesmarcarPago();
_pagamentos.Update(pagamento);

if (eraCredito)
    await LiberarCreditoAsync(participanteId, jogoId);

await _pagamentos.SaveChangesAsync();

// helper privado (usado também no lote DesmarcarPagoVariosAsync, por id):
private async Task LiberarCreditoAsync(Guid participanteId, Guid jogoId)
{
    var credito = await _creditos.GetUsadoAsync(participanteId, jogoId);

    if (credito is null)
        return;

    credito.Liberar();
    _creditos.Update(credito);
}

// ParaResponse:
private static PagamentoResponse ParaResponse(Pagamento pagamento) =>
    new(pagamento.Id, pagamento.ParticipanteId, pagamento.JogoId, pagamento.Pago,
        pagamento.Origem == OrigemPagamento.Credito);
```

### `ConvocacaoService.cs` (modificado)

```csharp
// Construtor: injeta ICreditoParticipanteRepository (depois de checkins)
// ListarAsync:
var pagamentos = await _pagamentos.GetByJogoAsync(jogoId);
var pagos = pagamentos.Where(p => p.Pago).Select(p => p.ParticipanteId).ToHashSet();
var pagosComCredito = pagamentos
    .Where(p => p.Pago && p.Origem == OrigemPagamento.Credito)
    .Select(p => p.ParticipanteId)
    .ToHashSet();
var creditos = await _creditos.GetDisponiveisAsync(ids);

return participantes
    .OrderBy(p => p.Nome, ComparadorNome)
    .Select(p => new ConvocadoResponse(
        p.Id,
        p.Nome,
        p.Rota,
        p.GrupoId,
        pagos.Contains(p.Id),
        creditos.Count(c => c.ParticipanteId == p.Id),
        pagosComCredito.Contains(p.Id)))
    .ToList();
```

```csharp
// ConvocacaoDtos.cs
public record ConvocadoResponse(
    Guid ParticipanteId,
    string Nome,
    Rota Rota,
    Guid? GrupoId,
    bool Pago,
    int CreditosDisponiveis,
    bool PagoComCredito);

// PagamentoDtos.cs
public record PagamentoResponse(Guid Id, Guid ParticipanteId, Guid JogoId, bool Pago, bool PagoComCredito);
```

`RemoverAsync`/`RemoverVariosAsync` **não** mudam (o bloqueio do pago continua).

### `FinancasDtos.cs` / `FinancasService.cs` (modificados)

```csharp
// FinancasDtos.cs
public record FinancasVeiculoResponse(
    Guid Id, TipoVeiculo Tipo, Rota Rota, int? Numero, string? Responsavel,
    int Ocupacao, int Pagantes, int PagantesComCredito, decimal Receita, decimal Custo, decimal Lucro);

public record FinancasJogoResponse(
    ..., int ParticipantesPagos, int ResponsaveisIsentos, int PagantesComReceita,
    int PagantesComCredito, int CreditosGerados, int CreditosUsados,
    decimal Receita, ...);

public record FinancasTotaisResponse(
    ..., decimal LucroVeiculos, decimal? LucroMedioPorVeiculo,
    int PagantesComCredito, int CreditosGerados, int CreditosUsados, int CreditosEmAberto);
```

```csharp
// Construtor de FinancasService: injeta ICreditoParticipanteRepository _creditos
// (depois de _parametros e antes de TimeProvider).
// Todos os repositórios compartilham o mesmo ApplicationDbContext: um único SaveChangesAsync
// persiste tudo (é o que CancelamentoService e CreditoService.UsarAsync usam).

// FinancasService — Calcular passa a receber os créditos do jogo
private static CalculoJogo Calcular(
    Jogo jogo,
    ParametroFinanceiro parametro,
    List<Pagamento> pagamentos,
    List<Alocacao> alocacoes,
    List<CustoJogo> custos,
    List<CreditoParticipante> creditosGerados,
    int creditosUsados)
{
    var pagosDinheiro = pagamentos
        .Where(p => p.Pago && p.Origem == OrigemPagamento.Dinheiro)
        .Select(p => p.ParticipanteId)
        .ToHashSet();
    var pagosCredito = pagamentos
        .Where(p => p.Pago && p.Origem == OrigemPagamento.Credito)
        .Select(p => p.ParticipanteId)
        .ToHashSet();

    // Mesma regra do Spec 380, agora numa única propriedade de domínio (`VanAlocada.ResponsavelNaVan`):
    var isentos = alocacoes
        .SelectMany(a => a.Vans)
        .Where(v => v.ResponsavelNaVan)
        .Select(v => v.ResponsavelId)
        .ToHashSet();

    var pagantesComReceita = pagosDinheiro.Count(id => !isentos.Contains(id));
    var receita = valorParticipante * pagantesComReceita;
    var pagantesComCredito = pagosCredito.Count(id => !isentos.Contains(id));

    var veiculos = new List<VeiculoCalculo>();
    var idsEmVeiculos = new HashSet<Guid>();
    // por van:
    //   pagantes = van.ParticipanteIds.Count(id => pagosDinheiro.Contains(id) && !isentos.Contains(id));
    //   pagantesCredito = van.ParticipanteIds.Count(id => pagosCredito.Contains(id) && !isentos.Contains(id));
    //   idsEmVeiculos.UnionWith(van.ParticipanteIds);
    // (idem para o spin)

    var creditados = creditosGerados.Select(c => c.ParticipanteId).ToHashSet();
    var naoAlocados = pagosDinheiro.Count(id =>
        !isentos.Contains(id) && !idsEmVeiculos.Contains(id) && !creditados.Contains(id));
    var receitaNaoAlocada = valorParticipante * naoAlocados;

    // custoFixo, custosVariaveis, lucro e margem: fórmulas do Spec 380

    return new CalculoJogo(..., pagantesComCredito, creditosGerados.Count, creditosUsados, ...);
}

// ObterDoJogoAsync:
var creditosGerados = await _creditos.GetGeradosNoJogoAsync(jogoId);
var creditosUsados = await _creditos.ContarUsadosNoJogoAsync(jogoId);

// ObterGeralAsync: por jogo, os mesmos dois valores; nos totais, a soma de
// PagantesComCredito/CreditosGerados/CreditosUsados e
// CreditosEmAberto = (await _creditos.GetTodosDisponiveisAsync()).Count  (independe do ano)

// FormatarTexto — depois da linha "Lucro do jogo: ...":
if (financas.CreditosUsados > 0)
    linhas.Add($"Créditos usados: {financas.CreditosUsados}");

if (financas.CreditosGerados > 0)
    linhas.Add($"Créditos gerados: {financas.CreditosGerados}");
```

### Controllers e `Program.cs`

```csharp
// JogoParticipantesController (api/jogos/{jogoId}/participantes)
//   construtor ganha CancelamentoService _cancelamento (além do ConvocacaoService atual)
[HttpPost("{participanteId}/cancelar")]
public async Task<ActionResult<CancelamentoResponse>> Cancelar(
    Guid jogoId, Guid participanteId, [FromBody] CancelarParticipacaoRequest request)
{
    var resultado = await _cancelamento.CancelarAsync(jogoId, participanteId, request.Credito);
    return resultado is null ? NotFound() : Ok(resultado);
}

// PagamentosController (api/jogos/{jogoId}/pagamentos)
//   construtor ganha CreditoService _creditos (além do PagamentoService atual)
[HttpPost("{participanteId}/usar-credito")]
public async Task<ActionResult<UsarCreditoResponse>> UsarCredito(Guid jogoId, Guid participanteId)
{
    var resultado = await _creditos.UsarAsync(jogoId, participanteId);
    return resultado is null ? NotFound() : Ok(resultado);
}

// CreditosController (novo): [ApiController], [Authorize], [Route("api/creditos")]
//   construtor recebe CreditoService _creditos
[HttpDelete("{creditoId:guid}")]
public async Task<IActionResult> Cancelar(Guid creditoId) =>
    await _creditos.CancelarCreditoAsync(creditoId) ? NoContent() : NotFound();

// ParticipantesController (api/participantes)
//   construtor ganha CreditoService _creditos (além do ParticipanteService atual)
[HttpGet("{id:guid}/credito")]
public async Task<ActionResult<CreditoDoParticipanteResponse>> Credito(Guid id)
{
    var credito = await _creditos.ListarDoParticipanteAsync(id);
    return credito is null ? NotFound() : Ok(credito);
}
```

```csharp
// Program.cs
builder.Services.AddScoped<ICreditoParticipanteRepository, CreditoParticipanteRepository>();
builder.Services.AddScoped<CancelamentoService>();
builder.Services.AddScoped<CreditoService>();
```

### `CopilotoService.cs` (modificado)

```csharp
// Construtor: último parâmetro
private readonly CreditoService _creditos;
public CopilotoService(..., FinancasService financas, CreditoService creditos) { ... }

// PromptSistema
// 5. Se o comando perguntar quem tem crédito (créditos disponíveis), responda:
// {"consulta":"creditos"}
// 6. Se o comando pedir uma AÇÃO, proponha (não execute):     ← era 4
// ...ações: nova linha
// - {"tipo":"usarCredito","pessoas":["P1"]}
// ...regras:
// - Para créditos, responda somente {"consulta":"creditos"}; nunca calcule nem estime valores.
// - "usarCredito" usa exatamente um rótulo P# de quem está convocado, não está pago e tem crédito disponível.

// InterpretarAsync: créditos disponíveis por pessoa (para o snapshot e a validação)
var creditosPorParticipante = (await _creditos.ListarDisponiveisAsync())
    .GroupBy(c => c.ParticipanteId)
    .ToDictionary(g => g.Key, g => g.Count());
var comCredito = creditosPorParticipante.Keys.ToHashSet();

// snapshot.pessoas ganha:
creditos = creditosPorParticipante.GetValueOrDefault(p.Id)

// ramo de consulta:
if (string.Equals(consulta, "creditos", StringComparison.OrdinalIgnoreCase))
{
    var lista = await _creditos.ListarDisponiveisAsync();
    return new CopilotoRespostaResponse("resposta", string.Empty, CreditoService.FormatarTexto(lista), new List<CopilotoAcao>());
}

// ValidarAcao ganha o parâmetro IReadOnlySet<Guid> comCredito — e a chamada em InterpretarAsync
// passa o conjunto:
// acoes.Add(ValidarAcao(acaoBruta, mapa, veiculosPorRef, criadas, convocadosIdsConjunto, pagos, comCredito));
// ...e o ramo novo:
if (tipo == "usarcredito")
{
    var ids = ResolverPessoas(acao.Pessoas, mapa);

    if (ids.Count != 1)
        throw new DomainException("Proposta de IA inválida: participante sem crédito disponível.");

    var id = ids[0];

    if (!convocados.Contains(id) || pagos.Contains(id) || !comCredito.Contains(id))
        throw new DomainException("Proposta de IA inválida: participante sem crédito disponível.");

    return new CopilotoAcao("usarCredito", ParticipanteIds: ids);
}
```

### Frontend

**`src/types/index.ts`** — `Convocado` ganha `creditosDisponiveis: number; pagoComCredito: boolean;`;
`Pagamento` ganha `pagoComCredito: boolean`; novos `CreditoItem { id, jogoOrigem, jogoUso, criadoEm, disponivel }`,
`CreditoDoParticipante { participanteId, nome, saldo, creditos }`,
`CancelarParticipacaoRequest { credito: boolean }`, `CancelamentoResponse { creditoGerado, creditosDisponiveis }`,
`UsarCreditoResponse { pagamentoId, creditosDisponiveis }`; `CopilotoTipoAcao` ganha `'usarCredito'`;
`FinancasVeiculo` ganha `pagantesComCredito`; `FinancasJogo` ganha `pagantesComCredito`, `creditosGerados`,
`creditosUsados`; `FinancasTotais` ganha `pagantesComCredito`, `creditosGerados`, `creditosUsados`,
`creditosEmAberto`.

**`src/api/client.ts`**

```ts
export function cancelarParticipacao(
  jogoId: string,
  participanteId: string,
  credito: boolean,
): Promise<CancelamentoResponse> {
  return api
    .post<CancelamentoResponse>(`/api/jogos/${jogoId}/participantes/${participanteId}/cancelar`, { credito })
    .then((response) => response.data);
}

export function usarCredito(jogoId: string, participanteId: string): Promise<UsarCreditoResponse> {
  return api
    .post<UsarCreditoResponse>(`/api/jogos/${jogoId}/pagamentos/${participanteId}/usar-credito`)
    .then((response) => response.data);
}

export function cancelarCredito(creditoId: string): Promise<void> {
  return api.delete(`/api/creditos/${creditoId}`).then(() => undefined);
}

export function obterCreditoDoParticipante(participanteId: string): Promise<CreditoDoParticipante> {
  return api
    .get<CreditoDoParticipante>(`/api/participantes/${participanteId}/credito`)
    .then((response) => response.data);
}
```

**`src/components/ModalCancelarParticipacao.tsx` (novo)**

```tsx
import { useEffect, useRef } from 'react';

export interface ParticipanteParaCancelar {
  id: string;
  nome: string;
  pago: boolean;
}

interface Props {
  jogoId: string | null;
  participante: ParticipanteParaCancelar | null;
  onFechar: () => void;
  onConfirmar: (credito: boolean) => void;
}

export default function ModalCancelarParticipacao({ jogoId, participante, onFechar, onConfirmar }: Props) {
  const refVoltar = useRef<HTMLButtonElement>(null);

  useEffect(() => {
    if (participante) refVoltar.current?.focus();
  }, [participante]);

  useEffect(() => {
    if (!participante) return;
    function aoTeclar(event: KeyboardEvent) {
      if (event.key === 'Escape') onFechar();
    }
    window.addEventListener('keydown', aoTeclar);
    return () => window.removeEventListener('keydown', aoTeclar);
  }, [participante, onFechar]);

  if (!jogoId || !participante) return null;

  return (
    <>
      <button type="button" className="modal-fundo" aria-label="Fechar cancelamento" onClick={onFechar} />

      <div className="modal" role="dialog" aria-modal="true" aria-label="Cancelar participação">
        <div className="modal-topo">
          <h2>Cancelar participação</h2>
          <button type="button" onClick={onFechar}>Fechar</button>
        </div>

        <p className="subtitulo">{participante.nome}</p>

        <p>
          {participante.pago
            ? 'O pagamento já foi marcado. O que fazer com o dinheiro?'
            : 'O participante sai da convocação e da alocação deste jogo.'}
        </p>

        <div className="acoes">
          {participante.pago && (
            <button type="button" onClick={() => onConfirmar(true)}>
              Gerar crédito (1 viagem)
            </button>
          )}
          <button
            type="button"
            className={participante.pago ? 'perigo' : undefined}
            onClick={() => onConfirmar(false)}
          >
            {participante.pago ? 'Dinheiro devolvido' : 'Cancelar participação'}
          </button>
          <button type="button" ref={refVoltar} onClick={onFechar}>Voltar</button>
        </div>
      </div>
    </>
  );
}
```

**`src/pages/JogoParticipantesPage.tsx` (modificado)**

- estado `paraCancelar: ParticipanteParaCancelar | null`; handler `confirmarCancelamento(credito)` que
  chama `cancelarParticipacao(id, paraCancelar.id, credito)`, fecha o modal, recarrega e mostra o
  `.aviso` (`Crédito gerado.` ou `Participação cancelada.`).
- `alternar`: se o participante está convocado **e pago** → `setParaCancelar({ id, nome, pago: true })`
  e para (não chama `desconvocarParticipante`); senão chama `desconvocarParticipante` como hoje.
  Ao **convocar**, usa a lista devolvida por `convocarParticipantes` para achar o convocado; se
  `creditosDisponiveis > 0`, pergunta
  `window.confirm(`${participante.nome} tem ${convocado.creditosDisponiveis} crédito(s). Usar neste jogo?`)`
  e, se sim, chama `usarCredito(id, participante.id)`.
- célula `Pago`: `pagoComCredito ? 'Crédito' : pago ? 'Sim' : 'Não'` (classe `selo-pago` nos dois
  primeiros casos, `selo-nao-pago` no último); na célula `Nome`, selo `selo-parcial` `Crédito` quando
  `convocado && convocado.creditosDisponiveis > 0`.
- renderiza `<ModalCancelarParticipacao jogoId={id ?? null} participante={paraCancelar} … />`.
- o **lote** (`desmarcarTodos`) não muda.

```tsx
const [paraCancelar, setParaCancelar] = useState<ParticipanteParaCancelar | null>(null);

async function confirmarCancelamento(credito: boolean) {
  if (!id || !paraCancelar) return;

  setProcessando(true);

  try {
    const resultado = await cancelarParticipacao(id, paraCancelar.id, credito);
    setErro('');
    setParaCancelar(null);
    await carregar();
    setAviso(resultado.creditoGerado ? 'Crédito gerado.' : 'Participação cancelada.');
  } catch (error) {
    setErro(apiErrorMessage(error));
  } finally {
    setProcessando(false);
  }
}

async function alternar(participante: Participante) {
  if (!id) return;

  const convocado = convocadoPorId.get(participante.id);

  if (convocado?.pago) {
    setParaCancelar({ id: participante.id, nome: participante.nome, pago: true });
    return;
  }

  setAviso('');
  setProcessando(true);

  try {
    if (convocado) {
      await desconvocarParticipante(id, participante.id);
    } else {
      const lista = await convocarParticipantes(id, { participanteIds: [participante.id] });
      const novo = lista.find((c) => c.participanteId === participante.id);

      if (
        novo &&
        novo.creditosDisponiveis > 0 &&
        window.confirm(`${participante.nome} tem ${novo.creditosDisponiveis} crédito(s). Usar neste jogo?`)
      ) {
        await usarCredito(id, participante.id);
      }
    }

    await carregar();
  } catch (error) {
    setErro(apiErrorMessage(error));
  } finally {
    setProcessando(false);
  }
}
```

**`src/pages/PagamentosPage.tsx` (modificado)**

- `usarCreditoNaLinha(participanteId)`: chama `usarCredito` e recarrega.
- ação **Cancelar** por linha (disabled em `finalizado`) → abre `ModalCancelarParticipacao` (mesmo
  handler de confirmação, com `credito` true/false).
- status: `pagoComCredito ? 'Pago (crédito)' : pago ? 'Pago' : 'Não pago'` (classe `selo-pago` para
  os dois primeiros) — `pagoComCredito` vem de `pagamentoDe(id)?.pagoComCredito ?? convocado.pagoComCredito`.
- botão **Usar crédito** (habilitado com o jogo aberto) quando `!pago && convocado.creditosDisponiveis > 0`;
  com `pagoComCredito`, **não** mostra **Marcar pago** (mostra **Desmarcar**, como hoje).
- as ações em lote (`Marcar todos`/`Desmarcar todos`) não mudam.

```tsx
const [paraCancelar, setParaCancelar] = useState<ParticipanteParaCancelar | null>(null);

async function usarCreditoNaLinha(participanteId: string) {
  setProcessando(true);

  try {
    const resultado = await usarCredito(jogoId, participanteId);
    setErro('');
    await carregarJogo(jogoId);
    setAviso(`Crédito usado. Restam ${resultado.creditosDisponiveis} crédito(s).`);
  } catch (error) {
    setErro(apiErrorMessage(error));
  } finally {
    setProcessando(false);
  }
}

// confirmarCancelamento(credito): igual ao da Convocação — cancelarParticipacao(jogoId, paraCancelar.id, credito),
// fecha o modal, recarrega (carregarJogo(jogoId)) e mostra o `.aviso` (`Crédito gerado.`/`Participação cancelada.`).

// na célula de ações, antes de Marcar/Desmarcar:
{!pago && convocado.creditosDisponiveis > 0 && (
  <button
    type="button"
    disabled={processando || finalizado}
    onClick={() => void usarCreditoNaLinha(convocado.participanteId)}
  >
    Usar crédito
  </button>
)}
<button
  type="button"
  disabled={processando || finalizado}
  onClick={() => setParaCancelar({ id: convocado.participanteId, nome: convocado.nome, pago })}
>
  Cancelar
</button>
```

**`src/pages/ParticipanteFormPage.tsx` (modificado)**

- carrega `obterCreditoDoParticipante(id)` junto do participante; novo `PainelCartao titulo="Créditos"`
  com `Saldo: {saldo} crédito(s)`, `TabelaRolavel` (`Origem` = `jogoOrigem ?? '—'`, `Criado em` =
  dd/mm/aaaa, `Situação` = `Disponível` / `Usado em {jogoUso}` / `Usado`, ação **Cancelar crédito**
  com `window.confirm('Cancelar o crédito?')` só quando `disponivel`); vazio: `Nenhum crédito.`

```tsx
<PainelCartao titulo="Créditos" icone="financas">
  <p className="subtitulo">Saldo: {credito.saldo} crédito(s)</p>

  {credito.creditos.length === 0 ? (
    <p className="vazio">Nenhum crédito.</p>
  ) : (
    <TabelaRolavel>
      <thead>
        <tr>
          <th>Origem</th>
          <th>Criado em</th>
          <th>Situação</th>
          <th>Ações</th>
        </tr>
      </thead>
      <tbody>
        {credito.creditos.map((item) => (
          <tr key={item.id}>
            <td data-label="Origem">{item.jogoOrigem ?? '—'}</td>
            <td data-label="Criado em">{formatarData(item.criadoEm)}</td>
            <td data-label="Situação">
              {item.disponivel ? 'Disponível' : item.jogoUso ? `Usado em ${item.jogoUso}` : 'Usado'}
            </td>
            <td data-label="Ações">
              {item.disponivel && (
                <button type="button" className="perigo" onClick={() => void cancelarCreditoNaTela(item.id)}>
                  Cancelar crédito
                </button>
              )}
            </td>
          </tr>
        ))}
      </tbody>
    </TabelaRolavel>
  )}
</PainelCartao>
```

```ts
// cancelarCreditoNaTela(id): window.confirm('Cancelar o crédito?') → await cancelarCredito(id) → recarrega o crédito
```

Imports novos em `ParticipanteFormPage`: `PainelCartao`, `TabelaRolavel`, `obterCreditoDoParticipante`
e `cancelarCredito` (de `../api/client`); `participanteId`/`id` do `useParams`. O helper local
`formatarData(valor)` (dd/mm/aaaa, igual ao das outras telas) recebe `item.criadoEm` (ISO) e usa
`valor.slice(0, 10)`.

**`src/pages/JogoFinancasPage.tsx` (modificado)**

- linha de apoio: `{participantesPagos} pago(s) · {responsaveisIsentos} responsável(is) isento(s) · {pagantesComReceita} pagante(s) em dinheiro · {pagantesComCredito} com crédito`.
- duas linhas novas (só quando `> 0`): `Créditos usados: {creditosUsados}` e
  `Créditos gerados: {creditosGerados}` (classe `vazio`).
- cartão do veículo: ` · {pagantesComCredito} com crédito` quando `> 0`.

**`src/pages/FinancasPage.tsx` (modificado)**

- linha de resumo: acrescentar ` · {creditosUsados} crédito(s) usado(s) · {creditosEmAberto} em aberto`.

**`src/components/ChatBiriba.tsx` (modificado)**

- `descricaoDaAcao`: `if (acao.tipo === 'usarCredito') return \`Usar crédito de ${nomes}.\`;`
- execução: `} else if (acao.tipo === 'usarCredito') { for (const participanteId of acao.participanteIds ?? []) await usarCredito(alvo, participanteId); }`
- importar `usarCredito` de `../api/client`.

## Data Flow

```
Cancelar (pago):
  frontend ModalCancelarParticipacao → POST api/jogos/{j}/participantes/{p}/cancelar {credito:true}
  → CancelamentoService.CancelarAsync → GarantirAberto → credito? (mantém Pagamento + CreditoParticipante)
                                        ou Remove(Pagamento) → Remove(Checkin/ParticipanteJogo)
                                        → Alocacao.RemoverParticipantes → SaveChanges
  → { creditoGerado, creditosDisponiveis } → recarrega convocação/pagamentos

Usar crédito:
  Pagamentos → POST api/jogos/{j}/pagamentos/{p}/usar-credito → CreditoService.UsarAsync
  → convocado? pago em dinheiro? responsável isento? tem crédito? → credito.Usar(jogo)
  → Pagamento.MarcarPagoComCredito(agora) → SaveChanges → { pagamentoId, creditosDisponiveis }

Desmarcar pagamento com crédito:
  POST .../desmarcar-pago → PagamentoService → eraCredito? → Credito.Liberar() + DesmarcarPago()

Financeiro:
  GET api/jogos/{j}/financas → FinancasService.ObterDoJogoAsync
  → pagamentos (Origem) + alocações + custos + créditos gerados/usados → Calcular
  → Receita só em dinheiro; pagantesComCredito; creditosGerados; creditosUsados; receitaNaoAlocada

Biriba:
  POST api/jogos/{j}/copiloto/interpretar {"consulta":"creditos"} → CreditoService.FormatarTexto
  POST ... {"tipo":"usarCredito","pessoas":["P1"]} → proposta → confirmação → usar-credito
```

## Data Structures

| Camada | Estrutura |
|---|---|
| Domínio | `CreditoParticipante { Id, ParticipanteId, JogoOrigemId?, JogoUsoId?, CriadoEm }` (`Disponivel => JogoUsoId is null`) · `OrigemPagamento { Dinheiro, Credito }` · `Pagamento.Origem` |
| Banco | `"CreditosParticipante" (Id uuid PK, ParticipanteId uuid NOT NULL, JogoOrigemId uuid NULL, JogoUsoId uuid NULL, CriadoEm timestamptz NOT NULL, UNIQUE (ParticipanteId, JogoOrigemId), UNIQUE (ParticipanteId, JogoUsoId))` · `"Pagamentos"."Origem" varchar(20) NOT NULL DEFAULT 'Dinheiro'` |
| API | `CancelarParticipacaoRequest(credito)`/`CancelamentoResponse(creditoGerado, creditosDisponiveis)` · `UsarCreditoResponse(pagamentoId, creditosDisponiveis)` · `CreditoDoParticipanteResponse(participanteId, nome, saldo, creditos[])` · `CreditoDisponivelResponse` |
| Convocação/Pagamento | `ConvocadoResponse(..., pago, creditosDisponiveis, pagoComCredito)` · `PagamentoResponse(..., pago, pagoComCredito)` |
| Finanças | `FinancasVeiculoResponse(..., pagantes, pagantesComCredito, …)` · `FinancasJogoResponse(..., pagantesComCredito, creditosGerados, creditosUsados, …)` · `FinancasTotaisResponse(..., pagantesComCredito, creditosGerados, creditosUsados, creditosEmAberto)` |
| Biriba | consulta `creditos` → texto de `CreditoService.FormatarTexto` · ação `usarCredito` |
| TS | `CreditoItem`, `CreditoDoParticipante`, `CancelarParticipacaoRequest`, `CancelamentoResponse`, `UsarCreditoResponse`, `Convocado`/`Pagamento`/`Financas*` estendidos |

## File / Module Layout

**Novos (backend):** `Domain/Enums/OrigemPagamento.cs`, `Domain/Entities/CreditoParticipante.cs`,
`Infrastructure/Data/Configurations/CreditoParticipanteConfiguration.cs`,
`Infrastructure/Repositories/CreditoParticipanteRepository.cs`,
`Infrastructure/Migrations/<ts>_AddCreditosParticipante.cs` (+ `.Designer.cs`),
`Application/Interfaces/ICreditoParticipanteRepository.cs`, `Application/Dtos/CreditoDtos.cs`,
`Application/Services/CancelamentoService.cs`, `Application/Services/CreditoService.cs`,
`Api/Controllers/CreditosController.cs`; testes `CreditoParticipanteTests.cs`,
`CancelamentoServiceTests.cs`, `CreditoServiceTests.cs`.

**Modificados (backend):** `Domain/Entities/Pagamento.cs`,
`Infrastructure/Data/Configurations/PagamentoConfiguration.cs`,
`Infrastructure/Data/ApplicationDbContext.cs`, `Infrastructure/Migrations/ApplicationDbContextModelSnapshot.cs`,
`Application/Dtos/ConvocacaoDtos.cs`, `Application/Dtos/PagamentoDtos.cs`,
`Application/Dtos/FinancasDtos.cs`, `Application/Services/PagamentoService.cs`,
`Application/Services/ConvocacaoService.cs`, `Application/Services/FinancasService.cs`,
`Application/Services/CopilotoService.cs`, `Api/Controllers/JogoParticipantesController.cs`,
`Api/Controllers/PagamentosController.cs`, `Api/Controllers/ParticipantesController.cs`,
`Api/Program.cs`; testes `TestFakes.cs`, `PagamentoTests.cs`, `PagamentoServiceTests.cs`,
`ConvocacaoServiceTests.cs`, `FinancasServiceTests.cs`, `CopilotoTests.cs`.

**Novos (frontend):** `src/components/ModalCancelarParticipacao.tsx`.

**Modificados (frontend):** `src/types/index.ts`, `src/api/client.ts`,
`src/pages/JogoParticipantesPage.tsx`, `src/pages/PagamentosPage.tsx`,
`src/pages/ParticipanteFormPage.tsx`, `src/pages/JogoFinancasPage.tsx`, `src/pages/FinancasPage.tsx`,
`src/components/ChatBiriba.tsx`.

**Modificados (docs):** `management/vision.md`, `management/roadmap.md`.

**Não modificados:** `frontend/src/index.css`, `Alocador`, `AlocacaoService`, `CheckinService`,
`PrevisaoDemandaService`, `ExplicacaoAlocacaoService`, `Pseudonimizador`, `ILlmProvider`,
`predictor/**`, `deploy.md`, `deploy-railway.md`, `docker-compose.yml`.

## Error Handling

| Situação | Comportamento |
|---|---|
| `cancelar` sem convocação / jogo inexistente | `404` |
| `cancelar` com `credito: true` e crédito já existente no mesmo jogo | `400` `"Este participante já tem crédito deste jogo."` |
| `cancelar`/`usar-credito` em jogo finalizado | `400` `"Jogo finalizado. Não é possível alterar."` |
| `usar-credito` sem convocação | `400` `"Participante não está convocado para este jogo."` |
| `usar-credito` já pago em dinheiro | `400` `"Pagamento já foi marcado como pago."` |
| `usar-credito` responsável isento do jogo | `400` `"Responsável de van é isento neste jogo; não é preciso usar crédito."` |
| `usar-credito` sem crédito disponível | `400` `"Participante não tem crédito disponível."` |
| `DELETE /api/creditos/{id}` inexistente | `404` |
| `DELETE /api/creditos/{id}` já usado | `400` `"Crédito já utilizado."` |
| `GET /api/participantes/{id}/credito` inexistente | `404` |
| `CréditoParticipante` com participante/jogo vazio ou data não UTC | `400` `"Participante é obrigatório."` / `"Jogo é obrigatório."` / `"A data do crédito deve ser UTC."` |
| Ação do Biriba `usarCredito` inválida | `400` `"Proposta de IA inválida: participante sem crédito disponível."` |
| Sem token / Responsável | `401` / `403` |

## Testing Strategy

1. `dotnet build` (L1) → 0 erros / 0 avisos; `dotnet test` → 100% (`CreditoParticipanteTests`,
   `CancelamentoServiceTests`, `CreditoServiceTests` e as atualizações de `PagamentoTests`,
   `PagamentoServiceTests`, `ConvocacaoServiceTests`, `FinancasServiceTests`, `CopilotoTests`,
   `TestFakes` listadas em FR-015).
2. `npm run build` em `frontend/` → exit 0; `index.css` inalterado; CSS ≤ 28.672 / ≤ 7.168.
3. **Smoke local** (`docker compose up -d --build backend frontend`): `\d "CreditosParticipante"`,
   `\d "Pagamentos"` (`Origem` default `Dinheiro`); criar participante pago, cancelar com crédito,
   conferir financeiro (receita mantida + `creditosGerados`), saldo no extrato, usar no jogo
   seguinte (receita não sobe), desmarcar (devolve o crédito), cancelar crédito, cancelar com
   `credito: false` (receita cai), jogo finalizado → 400, Responsável → 403; bundle com
   `/cancelar`, `usar-credito`, `ModalCancelarParticipacao`.

## Migration / Rollback

- **Up:** cria `CreditosParticipante` (+ FKs/índices únicos) e adiciona `Pagamentos.Origem`
  NOT NULL com default `"Dinheiro"` — aditivo, sem backfill manual.
- **Down:** `DropColumn("Origem", "Pagamentos")`; `DropTable("CreditosParticipante")`.
- **Rollback operacional:** redeploy do build anterior + `dotnet ef database update <migração-anterior>`.
  (Os créditos são perdidos e os pagamentos de crédito voltam a ser lidos como dinheiro — por isso o
  rollback exige reverter também os pagamentos `Origem = Credito` antes de subir o build antigo.)
