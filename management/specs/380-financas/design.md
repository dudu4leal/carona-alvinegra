# Spec 380: Finanças — lucro por veículo, por jogo e no geral — Design

## Design Approach

A feature tem três peças de domínio e uma de cálculo:

1. **`ParametroFinanceiro`** — os valores **vigentes** da operação (participante 65, van 800, spin 460),
   em uma tabela de linha única (`ParametrosFinanceiros`). Sem linha no banco, os defaults valem
   (nada é semeado).
2. **Snapshot em `Jogo`** — `Jogo.ValorParticipante/ValorVan/ValorSpin` (`decimal?`), gravados **só na
   criação** (o `JogoService` lê o parâmetro vigente e passa ao construtor). Jogo legado (NULL) usa o
   vigente. Sem backfill, sem `Sql(...)`.
3. **`CustoJogo`** — custos variáveis do jogo (`Nome`, `Valor`), com CRUD pela API e barrados pelo
   congelamento (`jogo.GarantirAberto()`), exatamente como as demais escritas do jogo.
4. **`FinancasService`** — um **único** cálculo privado (`Calcular`) alimenta o financeiro do jogo
   (`ObterDoJogoAsync`), o geral (`ObterGeralAsync`) e o texto do Biriba (`FormatarTexto`). Nada é
   calculado no frontend nem no LLM.

As contas (todas `decimal`, arredondadas com `MidpointRounding.AwayFromZero`):

```
pagos        = { ParticipanteId | Pagamento.Pago }
isentos      = { VanAlocada.ResponsavelId | != Guid.Empty e presente na própria van }
Receita      = ValorParticipante × (|pagos| − |pagos ∩ isentos|)
Veículo(v)   = Receita = ValorParticipante × |v.ParticipanteIds ∩ (pagos − isentos)|
               Custo   = 800 (van) | 460 (spin)          → Lucro = Receita − Custo
CustoFixo    = 800 × vans + 460 × spins
Lucro_Jogo   = Receita − CustoFixo − Σ CustosVariaveis     (variáveis NÃO rateados)
Margem%      = Lucro / Receita × 100  (1 casa; null se Receita == 0)
ReceitaNãoAlocada = Receita − Σ Receita(veículos)
```

```
┌─ BACKEND ───────────────────────────────────────────────────────────────────────────┐
│ Domain: ParametroFinanceiro(65/800/460) · CustoJogo(nome, valor) · TipoVeiculo       │
│         Jogo.ValorParticipante/ValorVan/ValorSpin (decimal?, snapshot da criação)     │
│ Infra:  ParametrosFinanceiros (1 linha) · CustosJogo (FK Jogo cascade) · migration    │
│         AddFinancas (aditiva: 2 tabelas + 3 colunas NULL em Jogos, sem backfill)      │
│ App:    FinancasService (Calcular → jogo / geral / FormatarTexto) · JogoService       │
│         grava o snapshot dos valores vigentes                                         │
│ API:    GET/PUT api/financas/parametros · GET api/financas?ano= ·                     │
│         GET api/jogos/{id}/financas · POST/PUT/DELETE .../financas/custos            │
│ IA:     CopilotoService → consulta "financas" → FinancasService.FormatarTexto         │
└──────────────────────────────────────────────────────────────────────────────────────┘
                                    │ JSON
                                    ▼
┌─ FRONTEND ───────────────────────────────────────────────────────────────────────────┐
│ tipos: FinancasJogo / FinancasGeral / FinancasVeiculo / CustoJogo / ParametroFinanceiro│
│ lib:   moeda.ts (formatarMoeda / formatarPercentual, sem ICU)                         │
│ telas: /financas (ano | história toda, KPIs, tabela, valores vigentes)                │
│        /jogos/:id/financas (KPIs, veículos em fichas, custos variáveis CRUD)          │
│ atalhos: herói do Início → "Financeiro" · ações de Jogos → "Financeiro"               │
│ nav:   Finanças (ícone financas) no topo; /financas no "Mais" do celular              │
└──────────────────────────────────────────────────────────────────────────────────────┘
```

## Architecture Decisions

**DA-001 — Valores vigentes em tabela (não `appsettings`).** O Jones muda o preço pela tela; a
fonte precisa ser o banco. `ParametroFinanceiro` é uma linha única em `ParametrosFinanceiros`; o
`ObterParametroEfetivoAsync` do service devolve a linha **ou** `ParametroFinanceiro.Padrao()`
(65/800/460) — nada é semeado no startup e o sistema funciona em banco vazio. `AtualizarParametrosAsync`
faz upsert (cria a linha na primeira gravação).

**DA-002 — Snapshot por jogo, sem backfill.** `Jogos` ganha `ValorParticipante`, `ValorVan`,
`ValorSpin` (`numeric(10,2) NULL`). O `JogoService.CriarAsync` lê o vigente e passa ao construtor
(parâmetros opcionais no fim, para não quebrar os ~18 `new Jogo(` dos testes). `Atualizar(...)` não
toca nos valores: mudar o preço vale para os **próximos** jogos. Jogo legado (NULL) cai no vigente —
é o único ponto do sistema em que o passado depende do parâmetro atual, e está documentado na tela
(`Mudar os valores não altera jogos já criados.`).

**DA-003 — Responsável isento.** A isenção é derivada do estado atual da alocação: `VanAlocada.ResponsavelId`
(≠ `Guid.Empty` e presente em `ParticipanteIds` — o domínio zera o responsável ao removê-lo da van).
Um `HashSet` garante que o mesmo participante não é isentado duas vezes. O `Pagamento` **não** é
alterado: se o responsável estiver marcado pago, ele aparece em `ParticipantesPagos` e em
`ResponsaveisIsentos`, mas **não** em `PagantesComReceita` nem na receita do veículo. Spin não tem
responsável no domínio (`SpinAlocado` não tem `ResponsavelId`).

**DA-004 — Custos variáveis não são rateados.** `FinancasVeiculoResponse.Lucro = Receita − Custo do
veículo`. Os variáveis entram só em `Lucro` do jogo (e no `Lucro`/`Margem` do geral). Para o Jones
comparar veículos, o que importa é `Receita` (pagantes × valor) contra `Custo` (800/460) — o rateio
introduziria um número arbitrário.

**DA-005 — Um cálculo, três saídas.** `FinancasService.Calcular(...)` (privado, estático) devolve
`CalculoJogo` (record privado com os totais e `List<VeiculoCalculo>`), usado por
`ObterDoJogoAsync`, `ObterGeralAsync` e `FormatarTexto`. `ObterGeralAsync` chama
`IPagamentoRepository.GetByJogoAsync`/`IAlocacaoRepository.GetByJogoAsync` por jogo do recorte e
`ICustoJogoRepository.GetByJogosAsync` **uma vez**; os nomes dos responsáveis só são resolvidos no
`ObterDoJogoAsync` (o geral não precisa deles).

**DA-006 — Geral = todos os jogos do recorte.** O recorte por ano usa `jogo.Data.Year` (data de
calendário gravada em 00:00 UTC — Lição L3); o "ano atual" usa `Agora(UTC) + (−3h)` (Lição L4).
Entram jogos finalizados **e** abertos (`Finalizado` no resumo e selo na tela). `Anos` = anos com
jogo ∪ {ano atual} ∪ {ano pedido}, decrescente. `ano` fora de `2000..2100` → `"Ano inválido."`
(mesma mensagem do Spec 360).

**DA-007 — Jogo finalizado continua congelado.** Os três writes de custo chamam
`jogo.GarantirAberto()` **antes** de qualquer leitura/escrita, então respondem
`400 "Jogo finalizado. Não é possível alterar."` sem exceção ao Spec 360. A leitura
(`GET /api/jogos/{id}/financas` e o geral) fica livre. Na UI, o formulário e os botões de custo
desaparecem e aparece `Jogo finalizado: os custos não podem ser alterados.`

**DA-008 — Biriba só escolhe a consulta.** `CopilotoService` ganha o parâmetro
`FinancasService` e a consulta `"financas"`; o `PromptSistema` ganha a opção
`{"consulta":"financas"}` e a regra "nunca calcule nem estime valores". O texto vem de
`FinancasService.FormatarTexto`, em pt-BR montado manualmente (sem ICU — Lição do ADR-009): nenhum
número passa pelo LLM.

**DA-009 — Admin-only, sem tocar em papéis.** Os dois controllers usam `[Authorize]` (política
padrão = `Papeis.Admin`, Spec 370). O perfil `Responsavel` continua com o allowlist do
`ResponsavelController`/`CheckinsController` → `GET /api/financas` com token de responsável responde
`403`. Nada muda em `Papeis.cs`, `Program.cs` (autorização) ou no bloco `perfil === 'Responsavel'`
do `App.tsx`.

**DA-010 — Sem CSS novo.** `index.css` está com 28.466 bytes (teto 28.672 / 7.168 gzip — Spec 150).
As duas telas reusam `.kpis`/`.kpi`, `.painel-cartao`, `.anos`, `.fichas`/`.ficha`, `.tabela-rolavel`,
`.cartao`, `.formulario`, `.acoes`, `.selo-pago`/`.selo-nao-pago` (lucro positivo/negativo),
`.selo-finalizado`, `.erro`, `.aviso`, `.vazio`. `frontend/src/index.css` **não** é alterado.

**DA-011 — Navegação.** `/financas` entra em `NAVEGACAO_PRINCIPAL` (topo do desktop) e em
`ORDEM_MAIS` (folha "Mais" do celular), mas fica **fora** de `ABAS_MOBILE` (a barra inferior continua
com 4 abas + "Mais", como no Spec 270). O ícone novo é `financas` (cédula com círculo central).

## Component / Module Breakdown

### `backend/src/CaronaAlvinegra.Domain/Entities/ParametroFinanceiro.cs` (novo)

```csharp
using CaronaAlvinegra.Domain.Exceptions;

namespace CaronaAlvinegra.Domain.Entities;

/// <summary>Valores vigentes da operação (linha única em ParametrosFinanceiros).</summary>
public class ParametroFinanceiro
{
    public const decimal ValorParticipantePadrao = 65m;
    public const decimal ValorVanPadrao = 800m;
    public const decimal ValorSpinPadrao = 460m;

    public Guid Id { get; private set; }
    public decimal ValorParticipante { get; private set; }
    public decimal ValorVan { get; private set; }
    public decimal ValorSpin { get; private set; }

    private ParametroFinanceiro() { }

    public ParametroFinanceiro(decimal valorParticipante, decimal valorVan, decimal valorSpin)
    {
        Id = Guid.NewGuid();
        (ValorParticipante, ValorVan, ValorSpin) = Validar(valorParticipante, valorVan, valorSpin);
    }

    public static ParametroFinanceiro Padrao() =>
        new(ValorParticipantePadrao, ValorVanPadrao, ValorSpinPadrao);

    public void Atualizar(decimal valorParticipante, decimal valorVan, decimal valorSpin)
    {
        var (vp, vv, vs) = Validar(valorParticipante, valorVan, valorSpin);

        ValorParticipante = vp;
        ValorVan = vv;
        ValorSpin = vs;
    }

    /// <summary>Valida antes de atribuir (atômico) e normaliza para 2 casas (AwayFromZero).</summary>
    internal static (decimal ValorParticipante, decimal ValorVan, decimal ValorSpin) Validar(
        decimal valorParticipante, decimal valorVan, decimal valorSpin)
    {
        var vp = Normalizar(valorParticipante);
        var vv = Normalizar(valorVan);
        var vs = Normalizar(valorSpin);

        if (vp <= 0)
            throw new DomainException("Valor do participante deve ser maior que zero.");

        if (vv <= 0)
            throw new DomainException("Custo da van deve ser maior que zero.");

        if (vs <= 0)
            throw new DomainException("Custo do spin deve ser maior que zero.");

        return (vp, vv, vs);
    }

    internal static decimal Normalizar(decimal valor) =>
        decimal.Round(valor, 2, MidpointRounding.AwayFromZero);
}
```

### `backend/src/CaronaAlvinegra.Domain/Entities/CustoJogo.cs` (novo)

```csharp
using CaronaAlvinegra.Domain.Exceptions;

namespace CaronaAlvinegra.Domain.Entities;

/// <summary>Custo variável da viagem (nome + valor), lançado enquanto o jogo está aberto.</summary>
public class CustoJogo
{
    public const int NomeMaximo = 100;

    public Guid Id { get; private set; }
    public Guid JogoId { get; private set; }
    public string Nome { get; private set; } = string.Empty;
    public decimal Valor { get; private set; }

    private CustoJogo() { }

    public CustoJogo(Guid jogoId, string nome, decimal valor)
    {
        if (jogoId == Guid.Empty)
            throw new DomainException("Jogo é obrigatório.");

        Id = Guid.NewGuid();
        JogoId = jogoId;
        (Nome, Valor) = Validar(nome, valor);
    }

    public void Atualizar(string nome, decimal valor)
    {
        var (nomeValidado, valorValidado) = Validar(nome, valor);

        Nome = nomeValidado;
        Valor = valorValidado;
    }

    private static (string Nome, decimal Valor) Validar(string nome, decimal valor)
    {
        if (string.IsNullOrWhiteSpace(nome))
            throw new DomainException("Nome do custo é obrigatório.");

        var nomeNormalizado = nome.Trim();

        if (nomeNormalizado.Length > NomeMaximo)
            throw new DomainException($"Nome do custo deve ter no máximo {NomeMaximo} caracteres.");

        var valorNormalizado = ParametroFinanceiro.Normalizar(valor);

        if (valorNormalizado <= 0)
            throw new DomainException("Valor do custo deve ser maior que zero.");

        return (nomeNormalizado, valorNormalizado);
    }
}
```

### `backend/src/CaronaAlvinegra.Domain/Entities/Jogo.cs` (modificado)

```csharp
public decimal? ValorParticipante { get; private set; }
public decimal? ValorVan { get; private set; }
public decimal? ValorSpin { get; private set; }

public Jogo(
    Competicao competicao,
    Adversario adversario,
    Estadio estadio,
    DateTime data,
    TimeOnly horarioSaida,
    string pontoEmbarque,
    decimal? valorParticipante = null,
    decimal? valorVan = null,
    decimal? valorSpin = null)
{
    Id = Guid.NewGuid();
    Competicao = competicao;
    Adversario = adversario;
    Estadio = estadio;
    CompeticaoId = competicao.Id;
    AdversarioId = adversario.Id;
    EstadioId = estadio.Id;
    Data = data;
    HorarioSaida = horarioSaida;
    PontoEmbarque = ValidarPontoEmbarque(pontoEmbarque);
    AplicarValoresFinanceiros(valorParticipante, valorVan, valorSpin);
}

/// <summary>Snapshot da criação: os três valores juntos (ou nenhum, em jogo legado).</summary>
private void AplicarValoresFinanceiros(decimal? valorParticipante, decimal? valorVan, decimal? valorSpin)
{
    if (valorParticipante is null && valorVan is null && valorSpin is null)
        return;

    if (valorParticipante is null || valorVan is null || valorSpin is null)
        throw new DomainException("Valores financeiros do jogo devem ser informados por completo.");

    var (vp, vv, vs) = ParametroFinanceiro.Validar(valorParticipante.Value, valorVan.Value, valorSpin.Value);

    ValorParticipante = vp;
    ValorVan = vv;
    ValorSpin = vs;
}
```

`Atualizar(...)` permanece com os 6 parâmetros atuais e **não** altera os valores financeiros.

### `backend/src/CaronaAlvinegra.Domain/Enums/TipoVeiculo.cs` (novo)

```csharp
namespace CaronaAlvinegra.Domain.Enums;

public enum TipoVeiculo
{
    Van,
    Spin
}
```

### `backend/src/CaronaAlvinegra.Infrastructure/Data/Configurations/ParametroFinanceiroConfiguration.cs` (novo)

```csharp
using CaronaAlvinegra.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CaronaAlvinegra.Infrastructure.Data.Configurations;

public class ParametroFinanceiroConfiguration : IEntityTypeConfiguration<ParametroFinanceiro>
{
    public void Configure(EntityTypeBuilder<ParametroFinanceiro> builder)
    {
        builder.ToTable("ParametrosFinanceiros");
        builder.HasKey(p => p.Id);
        builder.Property(p => p.ValorParticipante).HasPrecision(10, 2).IsRequired();
        builder.Property(p => p.ValorVan).HasPrecision(10, 2).IsRequired();
        builder.Property(p => p.ValorSpin).HasPrecision(10, 2).IsRequired();
    }
}
```

### `backend/src/CaronaAlvinegra.Infrastructure/Data/Configurations/CustoJogoConfiguration.cs` (novo)

```csharp
using CaronaAlvinegra.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CaronaAlvinegra.Infrastructure.Data.Configurations;

public class CustoJogoConfiguration : IEntityTypeConfiguration<CustoJogo>
{
    public void Configure(EntityTypeBuilder<CustoJogo> builder)
    {
        builder.ToTable("CustosJogo");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Nome).HasMaxLength(CustoJogo.NomeMaximo).IsRequired();
        builder.Property(c => c.Valor).HasPrecision(10, 2).IsRequired();

        builder.HasOne<Jogo>()
            .WithMany()
            .HasForeignKey(c => c.JogoId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
```

### `JogoConfiguration.cs` (modificado) e `ApplicationDbContext.cs` (modificado)

```csharp
// JogoConfiguration.Configure — acrescentar depois de PontoEmbarque:
builder.Property(j => j.ValorParticipante).HasPrecision(10, 2);
builder.Property(j => j.ValorVan).HasPrecision(10, 2);
builder.Property(j => j.ValorSpin).HasPrecision(10, 2);
```

```csharp
// ApplicationDbContext — novos DbSets
public DbSet<ParametroFinanceiro> ParametrosFinanceiros => Set<ParametroFinanceiro>();
public DbSet<CustoJogo> CustosJogo => Set<CustoJogo>();
```

### `backend/src/CaronaAlvinegra.Infrastructure/Migrations/<ts>_AddFinancas.cs` (novo, gerado)

Up: `CreateTable("ParametrosFinanceiros")` (`Id uuid` PK, `ValorParticipante`/`ValorVan`/`ValorSpin`
`numeric(10,2)` NOT NULL); `CreateTable("CustosJogo")` (`Id uuid` PK, `JogoId uuid` NOT NULL,
`Nome varchar(100)` NOT NULL, `Valor numeric(10,2)` NOT NULL, FK
`FK_CustosJogo_Jogos_JogoId` `Cascade`, índice `IX_CustosJogo_JogoId`);
`AddColumn<decimal>("ValorParticipante", "Jogos", type: "numeric(10,2)", nullable: true)` e o mesmo
para `ValorVan`/`ValorSpin`. Down: as três `DropColumn`, `DropTable("CustosJogo")`,
`DropTable("ParametrosFinanceiros")`. **Sem `Sql(...)`.** `.Designer.cs` e
`ApplicationDbContextModelSnapshot.cs` no commit.

### `backend/src/CaronaAlvinegra.Application/Interfaces/IParametroFinanceiroRepository.cs` (novo)

```csharp
using CaronaAlvinegra.Domain.Entities;

namespace CaronaAlvinegra.Application.Interfaces;

public interface IParametroFinanceiroRepository
{
    Task<ParametroFinanceiro?> GetAsync();
    Task AddAsync(ParametroFinanceiro parametro);
    void Update(ParametroFinanceiro parametro);
    Task SaveChangesAsync();
}
```

### `backend/src/CaronaAlvinegra.Infrastructure/Repositories/ParametroFinanceiroRepository.cs` (novo)

```csharp
public Task<ParametroFinanceiro?> GetAsync() =>
    _context.ParametrosFinanceiros.OrderBy(p => p.Id).FirstOrDefaultAsync();

public async Task AddAsync(ParametroFinanceiro parametro) =>
    await _context.ParametrosFinanceiros.AddAsync(parametro);

public void Update(ParametroFinanceiro parametro) =>
    _context.ParametrosFinanceiros.Update(parametro);

public Task SaveChangesAsync() => _context.SaveChangesAsync();
```

### `backend/src/CaronaAlvinegra.Application/Interfaces/ICustoJogoRepository.cs` (novo)

```csharp
public interface ICustoJogoRepository
{
    Task<CustoJogo?> GetByIdAsync(Guid id);
    Task<List<CustoJogo>> GetByJogoAsync(Guid jogoId);
    Task<List<CustoJogo>> GetByJogosAsync(IReadOnlyCollection<Guid> jogoIds);
    Task AddAsync(CustoJogo custo);
    void Update(CustoJogo custo);
    void Remove(CustoJogo custo);
    Task SaveChangesAsync();
}
```

### `backend/src/CaronaAlvinegra.Infrastructure/Repositories/CustoJogoRepository.cs` (novo)

```csharp
public Task<CustoJogo?> GetByIdAsync(Guid id) =>
    _context.CustosJogo.FirstOrDefaultAsync(c => c.Id == id);

public Task<List<CustoJogo>> GetByJogoAsync(Guid jogoId) =>
    _context.CustosJogo
        .Where(c => c.JogoId == jogoId)
        .OrderBy(c => c.Nome)
        .ThenBy(c => c.Id)
        .ToListAsync();

public Task<List<CustoJogo>> GetByJogosAsync(IReadOnlyCollection<Guid> jogoIds)
{
    if (jogoIds.Count == 0)
        return Task.FromResult(new List<CustoJogo>());

    return _context.CustosJogo
        .Where(c => jogoIds.Contains(c.JogoId))
        .OrderBy(c => c.Nome)
        .ThenBy(c => c.Id)
        .ToListAsync();
}
```

### `backend/src/CaronaAlvinegra.Application/Dtos/FinancasDtos.cs` (novo)

```csharp
using CaronaAlvinegra.Domain.Enums;

namespace CaronaAlvinegra.Application.Dtos;

public record CustoJogoRequest(string Nome, decimal Valor);

public record CustoJogoResponse(Guid Id, string Nome, decimal Valor);

public record ParametroFinanceiroRequest(decimal ValorParticipante, decimal ValorVan, decimal ValorSpin);

public record ParametroFinanceiroResponse(decimal ValorParticipante, decimal ValorVan, decimal ValorSpin);

public record FinancasVeiculoResponse(
    Guid Id,
    TipoVeiculo Tipo,
    Rota Rota,
    int? Numero,
    string? Responsavel,
    int Ocupacao,
    int Pagantes,
    decimal Receita,
    decimal Custo,
    decimal Lucro);

public record FinancasJogoResponse(
    Guid JogoId,
    string CompeticaoNome,
    string CompeticaoCodigo,
    string AdversarioNome,
    DateTime Data,
    bool Finalizado,
    decimal ValorParticipante,
    decimal ValorVan,
    decimal ValorSpin,
    int ParticipantesPagos,
    int ResponsaveisIsentos,
    int PagantesComReceita,
    decimal Receita,
    decimal CustoFixo,
    decimal CustosVariaveis,
    decimal Lucro,
    decimal? MargemPercentual,
    decimal ReceitaNaoAlocada,
    int Vans,
    int Spins,
    List<FinancasVeiculoResponse> Veiculos,
    List<CustoJogoResponse> Custos);

public record FinancasJogoResumoResponse(
    Guid JogoId,
    string CompeticaoNome,
    string CompeticaoCodigo,
    string AdversarioNome,
    DateTime Data,
    bool Finalizado,
    int Vans,
    int Spins,
    decimal Receita,
    decimal CustoFixo,
    decimal CustosVariaveis,
    decimal Lucro);

public record FinancasTotaisResponse(
    int Jogos,
    int JogosFinalizados,
    int Vans,
    int Spins,
    decimal Receita,
    decimal CustoFixo,
    decimal CustosVariaveis,
    decimal Lucro,
    decimal? MargemPercentual,
    decimal LucroVeiculos,
    decimal? LucroMedioPorVeiculo);

public record FinancasGeralResponse(
    int? Ano,
    List<int> Anos,
    FinancasTotaisResponse Totais,
    List<FinancasJogoResumoResponse> Jogos);
```

### `backend/src/CaronaAlvinegra.Application/Services/FinancasService.cs` (novo)

```csharp
using System.Globalization;
using CaronaAlvinegra.Application.Dtos;
using CaronaAlvinegra.Application.Interfaces;
using CaronaAlvinegra.Domain.Entities;
using CaronaAlvinegra.Domain.Enums;
using CaronaAlvinegra.Domain.Exceptions;

namespace CaronaAlvinegra.Application.Services;

public class FinancasService
{
    // Horário de Brasília (UTC-3, sem horário de verão desde 2019) — Lição L4.
    private static readonly TimeSpan FusoBrasilia = TimeSpan.FromHours(-3);

    private readonly IJogoRepository _jogos;
    private readonly IPagamentoRepository _pagamentos;
    private readonly IAlocacaoRepository _alocacoes;
    private readonly IParticipanteRepository _participantes;
    private readonly ICustoJogoRepository _custos;
    private readonly IParametroFinanceiroRepository _parametros;
    private readonly TimeProvider _relogio;

    public FinancasService(
        IJogoRepository jogos,
        IPagamentoRepository pagamentos,
        IAlocacaoRepository alocacoes,
        IParticipanteRepository participantes,
        ICustoJogoRepository custos,
        IParametroFinanceiroRepository parametros,
        TimeProvider relogio) { /* ... */ }

    public async Task<FinancasJogoResponse?> ObterDoJogoAsync(Guid jogoId)
    {
        var jogo = await _jogos.GetByIdAsync(jogoId);

        if (jogo is null)
            return null;

        var parametro = await ObterParametroEfetivoAsync();
        var pagamentos = await _pagamentos.GetByJogoAsync(jogoId);
        var alocacoes = await _alocacoes.GetByJogoAsync(jogoId);
        var custos = await _custos.GetByJogoAsync(jogoId);
        var calculo = Calcular(jogo, parametro, pagamentos, alocacoes, custos);

        var responsavelIds = calculo.Veiculos
            .Where(v => v.ResponsavelId != Guid.Empty)
            .Select(v => v.ResponsavelId)
            .Distinct()
            .ToList();
        var nomes = responsavelIds.Count == 0
            ? new Dictionary<Guid, string>()
            : (await _participantes.GetByIdsAsync(responsavelIds)).ToDictionary(p => p.Id, p => p.Nome);

        var veiculos = calculo.Veiculos
            .Select(v => new FinancasVeiculoResponse(
                v.Id,
                v.Tipo,
                v.Rota,
                v.Numero,
                v.ResponsavelId != Guid.Empty && nomes.TryGetValue(v.ResponsavelId, out var nome) ? nome : null,
                v.Ocupacao,
                v.Pagantes,
                v.Receita,
                v.Custo,
                v.Lucro))
            .ToList();

        return new FinancasJogoResponse(
            jogo.Id,
            jogo.Competicao.Nome,
            jogo.Competicao.Codigo,
            jogo.Adversario.Nome,
            jogo.Data,
            jogo.Finalizado,
            calculo.ValorParticipante,
            calculo.ValorVan,
            calculo.ValorSpin,
            calculo.ParticipantesPagos,
            calculo.ResponsaveisIsentos,
            calculo.PagantesComReceita,
            calculo.Receita,
            calculo.CustoFixo,
            calculo.CustosVariaveis,
            calculo.Lucro,
            calculo.MargemPercentual,
            calculo.ReceitaNaoAlocada,
            calculo.Vans,
            calculo.Spins,
            veiculos,
            custos.Select(c => new CustoJogoResponse(c.Id, c.Nome, c.Valor)).ToList());
    }

    public async Task<FinancasGeralResponse> ObterGeralAsync(int? ano)
    {
        var agoraUtc = _relogio.GetUtcNow().UtcDateTime;
        var anoAtual = agoraUtc.Add(FusoBrasilia).Year;

        if (ano is not null && (ano < 2000 || ano > 2100))
            throw new DomainException("Ano inválido.");

        var todos = await _jogos.GetAllAsync();
        var anos = todos
            .Select(j => j.Data.Year)
            .Append(anoAtual)
            .Concat(ano is null ? Array.Empty<int>() : new[] { ano.Value })
            .Distinct()
            .OrderByDescending(a => a)
            .ToList();

        var jogos = todos
            .Where(j => ano is null || j.Data.Year == ano)
            .OrderByDescending(j => j.Data)
            .ThenBy(j => j.Id)
            .ToList();

        var parametro = await ObterParametroEfetivoAsync();
        var ids = jogos.Select(j => j.Id).ToList();
        var custos = ids.Count == 0 ? new List<CustoJogo>() : await _custos.GetByJogosAsync(ids);
        var custosPorJogo = custos.GroupBy(c => c.JogoId).ToDictionary(g => g.Key, g => g.ToList());

        var resumos = new List<FinancasJogoResumoResponse>();
        decimal receitaTotal = 0, custoFixoTotal = 0, variaveisTotal = 0, lucroTotal = 0, lucroVeiculos = 0;
        var vans = 0;
        var spins = 0;
        var finalizados = 0;

        foreach (var jogo in jogos)
        {
            var calculo = Calcular(
                jogo,
                parametro,
                await _pagamentos.GetByJogoAsync(jogo.Id),
                await _alocacoes.GetByJogoAsync(jogo.Id),
                custosPorJogo.TryGetValue(jogo.Id, out var lista) ? lista : new List<CustoJogo>());

            resumos.Add(new FinancasJogoResumoResponse(
                jogo.Id, jogo.Competicao.Nome, jogo.Competicao.Codigo, jogo.Adversario.Nome,
                jogo.Data, jogo.Finalizado, calculo.Vans, calculo.Spins,
                calculo.Receita, calculo.CustoFixo, calculo.CustosVariaveis, calculo.Lucro));

            receitaTotal += calculo.Receita;
            custoFixoTotal += calculo.CustoFixo;
            variaveisTotal += calculo.CustosVariaveis;
            lucroTotal += calculo.Lucro;
            lucroVeiculos += calculo.Veiculos.Sum(v => v.Lucro);
            vans += calculo.Vans;
            spins += calculo.Spins;

            if (jogo.Finalizado)
                finalizados++;
        }

        var totalVeiculos = vans + spins;

        return new FinancasGeralResponse(
            ano,
            anos,
            new FinancasTotaisResponse(
                resumos.Count,
                finalizados,
                vans,
                spins,
                receitaTotal,
                custoFixoTotal,
                variaveisTotal,
                lucroTotal,
                Margem(lucroTotal, receitaTotal),
                lucroVeiculos,
                totalVeiculos == 0
                    ? null
                    : decimal.Round(lucroVeiculos / totalVeiculos, 2, MidpointRounding.AwayFromZero)),
            resumos);
    }

    public async Task<CustoJogoResponse?> CriarCustoAsync(Guid jogoId, CustoJogoRequest request)
    {
        var jogo = await _jogos.GetByIdAsync(jogoId);

        if (jogo is null)
            return null;

        jogo.GarantirAberto();

        var custo = new CustoJogo(jogoId, request.Nome, request.Valor);
        await _custos.AddAsync(custo);
        await _custos.SaveChangesAsync();

        return new CustoJogoResponse(custo.Id, custo.Nome, custo.Valor);
    }

    public async Task<CustoJogoResponse?> AtualizarCustoAsync(Guid jogoId, Guid custoId, CustoJogoRequest request)
    {
        var jogo = await _jogos.GetByIdAsync(jogoId);

        if (jogo is null)
            return null;

        jogo.GarantirAberto();

        var custo = await _custos.GetByIdAsync(custoId);

        if (custo is null || custo.JogoId != jogoId)
            return null;

        custo.Atualizar(request.Nome, request.Valor);
        _custos.Update(custo);
        await _custos.SaveChangesAsync();

        return new CustoJogoResponse(custo.Id, custo.Nome, custo.Valor);
    }

    public async Task<bool> ExcluirCustoAsync(Guid jogoId, Guid custoId)
    {
        var jogo = await _jogos.GetByIdAsync(jogoId);

        if (jogo is null)
            return false;

        jogo.GarantirAberto();

        var custo = await _custos.GetByIdAsync(custoId);

        if (custo is null || custo.JogoId != jogoId)
            return false;

        _custos.Remove(custo);
        await _custos.SaveChangesAsync();

        return true;
    }

    public async Task<ParametroFinanceiroResponse> ObterParametrosAsync()
    {
        var parametro = await ObterParametroEfetivoAsync();
        return new ParametroFinanceiroResponse(parametro.ValorParticipante, parametro.ValorVan, parametro.ValorSpin);
    }

    public async Task<ParametroFinanceiroResponse> AtualizarParametrosAsync(ParametroFinanceiroRequest request)
    {
        var parametro = await _parametros.GetAsync();

        if (parametro is null)
        {
            parametro = new ParametroFinanceiro(request.ValorParticipante, request.ValorVan, request.ValorSpin);
            await _parametros.AddAsync(parametro);
        }
        else
        {
            parametro.Atualizar(request.ValorParticipante, request.ValorVan, request.ValorSpin);
            _parametros.Update(parametro);
        }

        await _parametros.SaveChangesAsync();

        return new ParametroFinanceiroResponse(parametro.ValorParticipante, parametro.ValorVan, parametro.ValorSpin);
    }

    private async Task<ParametroFinanceiro> ObterParametroEfetivoAsync() =>
        await _parametros.GetAsync() ?? ParametroFinanceiro.Padrao();

    private static decimal? Margem(decimal lucro, decimal receita) =>
        receita == 0 ? null : decimal.Round(lucro / receita * 100, 1, MidpointRounding.AwayFromZero);

    // ---------- o cálculo (único, usado pelo jogo, pelo geral e pelo texto do Biriba) ----------

    private sealed record VeiculoCalculo(
        Guid Id,
        TipoVeiculo Tipo,
        Rota Rota,
        int? Numero,
        Guid ResponsavelId,
        int Ocupacao,
        int Pagantes,
        decimal Receita,
        decimal Custo,
        decimal Lucro);

    private sealed record CalculoJogo(
        decimal ValorParticipante,
        decimal ValorVan,
        decimal ValorSpin,
        int ParticipantesPagos,
        int ResponsaveisIsentos,
        int PagantesComReceita,
        decimal Receita,
        decimal CustoFixo,
        decimal CustosVariaveis,
        decimal Lucro,
        decimal? MargemPercentual,
        decimal ReceitaNaoAlocada,
        int Vans,
        int Spins,
        List<VeiculoCalculo> Veiculos);

    private static CalculoJogo Calcular(
        Jogo jogo,
        ParametroFinanceiro parametro,
        List<Pagamento> pagamentos,
        List<Alocacao> alocacoes,
        List<CustoJogo> custos)
    {
        var valorParticipante = jogo.ValorParticipante ?? parametro.ValorParticipante;
        var valorVan = jogo.ValorVan ?? parametro.ValorVan;
        var valorSpin = jogo.ValorSpin ?? parametro.ValorSpin;

        var pagos = pagamentos.Where(p => p.Pago).Select(p => p.ParticipanteId).ToHashSet();

        // Responsável da van é isento (Spec 380/DA-003): só quando ainda está na van.
        var isentos = alocacoes
            .SelectMany(a => a.Vans)
            .Where(v => v.ResponsavelId != Guid.Empty && v.ParticipanteIds.Contains(v.ResponsavelId))
            .Select(v => v.ResponsavelId)
            .ToHashSet();

        var participantesPagos = pagos.Count;
        var responsaveisIsentos = pagos.Count(isentos.Contains);
        var pagantesComReceita = participantesPagos - responsaveisIsentos;
        var receita = valorParticipante * pagantesComReceita;

        var veiculos = new List<VeiculoCalculo>();
        var vans = 0;
        var spins = 0;

        foreach (var alocacao in alocacoes.OrderBy(a => a.Rota).ThenBy(a => a.Id))
        {
            for (var i = 0; i < alocacao.Vans.Count; i++)
            {
                var van = alocacao.Vans[i];
                vans++;
                var pagantes = van.ParticipanteIds.Count(id => pagos.Contains(id) && !isentos.Contains(id));
                var receitaVan = valorParticipante * pagantes;

                veiculos.Add(new VeiculoCalculo(
                    van.Id, TipoVeiculo.Van, alocacao.Rota, i + 1, van.ResponsavelId,
                    van.Ocupacao, pagantes, receitaVan, valorVan, receitaVan - valorVan));
            }

            if (alocacao.Spin is not null)
            {
                var spin = alocacao.Spin;
                spins++;
                var pagantesSpin = spin.ParticipanteIds.Count(id => pagos.Contains(id) && !isentos.Contains(id));
                var receitaSpin = valorParticipante * pagantesSpin;

                veiculos.Add(new VeiculoCalculo(
                    spin.Id, TipoVeiculo.Spin, alocacao.Rota, null, Guid.Empty,
                    spin.Ocupacao, pagantesSpin, receitaSpin, valorSpin, receitaSpin - valorSpin));
            }
        }

        var custoFixo = valorVan * vans + valorSpin * spins;
        var custosVariaveis = custos.Sum(c => c.Valor);
        var lucro = receita - custoFixo - custosVariaveis;
        var receitaNaoAlocada = receita - veiculos.Sum(v => v.Receita);

        return new CalculoJogo(
            valorParticipante,
            valorVan,
            valorSpin,
            participantesPagos,
            responsaveisIsentos,
            pagantesComReceita,
            receita,
            custoFixo,
            custosVariaveis,
            lucro,
            Margem(lucro, receita),
            receitaNaoAlocada,
            vans,
            spins,
            veiculos);
    }

    // ---------- texto determinístico do Biriba (sem ICU — ADR-009) ----------

    public static string FormatarTexto(FinancasJogoResponse financas)
    {
        var data = financas.Data.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);

        var linhas = new List<string>
        {
            $"Financeiro — {financas.CompeticaoCodigo} — Botafogo x {financas.AdversarioNome} ({data})",
            $"Receita: {FormatarMoeda(financas.Receita)} — {Plural(financas.PagantesComReceita, "pagante", "pagantes")} × " +
            $"{FormatarMoeda(financas.ValorParticipante)}" +
            (financas.ResponsaveisIsentos > 0
                ? $" ({Plural(financas.ResponsaveisIsentos, "responsável isento", "responsáveis isentos")})"
                : string.Empty),
            $"Custo fixo: {FormatarMoeda(financas.CustoFixo)} — {Plural(financas.Vans, "van", "vans")} × " +
            $"{FormatarMoeda(financas.ValorVan)} + {Plural(financas.Spins, "spin", "spins")} × {FormatarMoeda(financas.ValorSpin)}",
            $"Custos variáveis: {FormatarMoeda(financas.CustosVariaveis)} — " +
            $"{Plural(financas.Custos.Count, "lançamento", "lançamentos")}",
            $"Lucro do jogo: {FormatarMoeda(financas.Lucro)}" +
            (financas.MargemPercentual is null
                ? " (sem receita)"
                : $" — margem {FormatarPercentual(financas.MargemPercentual.Value)}")
        };

        if (financas.Veiculos.Count == 0)
        {
            linhas.Add("Veículos: nenhum veículo alocado.");
        }
        else
        {
            linhas.Add("Veículos:");

            foreach (var veiculo in financas.Veiculos)
            {
                var nome = veiculo.Tipo == TipoVeiculo.Van ? $"Van {veiculo.Numero}" : "Spin";
                var responsavel = veiculo.Responsavel is null ? string.Empty : $", responsável {veiculo.Responsavel}";

                linhas.Add(
                    $"- {nome} ({veiculo.Rota}) — {Plural(veiculo.Ocupacao, "pessoa", "pessoas")}{responsavel}, " +
                    $"{Plural(veiculo.Pagantes, "pagante", "pagantes")} — receita {FormatarMoeda(veiculo.Receita)}, " +
                    $"custo {FormatarMoeda(veiculo.Custo)}, lucro {FormatarMoeda(veiculo.Lucro)}");
            }
        }

        if (financas.ReceitaNaoAlocada > 0)
            linhas.Add($"Não alocados: {FormatarMoeda(financas.ReceitaNaoAlocada)} de pagantes fora de veículo.");

        return string.Join("\n", linhas);
    }

    public static string FormatarMoeda(decimal valor) =>
        valor < 0 ? $"-R$ {Numero(valor, "N2")}" : $"R$ {Numero(valor, "N2")}";

    public static string FormatarPercentual(decimal valor) =>
        (valor < 0 ? "-" : string.Empty) + Numero(valor, "N1") + "%";

    // 1234.5 → "1.234,50" sem depender de cultura do servidor (sem ICU).
    private static string Numero(decimal valor, string formato) =>
        Math.Abs(valor).ToString(formato, CultureInfo.InvariantCulture)
            .Replace(",", "§")
            .Replace(".", ",")
            .Replace("§", ".");

    private static string Plural(int quantidade, string singular, string plural) =>
        $"{quantidade} {(quantidade == 1 ? singular : plural)}";
}
```

### `backend/src/CaronaAlvinegra.Application/Services/JogoService.cs` (modificado)

```csharp
public JogoService(
    IJogoRepository jogos,
    ICompeticaoRepository competicoes,
    IAdversarioRepository adversarios,
    IEstadioRepository estadios,
    IParametroFinanceiroRepository parametros,
    TimeProvider relogio) { /* ... */ }

// CriarAsync — antes de montar o Jogo:
var parametro = await _parametros.GetAsync() ?? ParametroFinanceiro.Padrao();

var jogo = new Jogo(
    competicao,
    adversario,
    estadio,
    NormalizarData(request.Data),
    request.HorarioSaida,
    request.PontoEmbarque,
    parametro.ValorParticipante,
    parametro.ValorVan,
    parametro.ValorSpin);
```

`AtualizarAsync` e `ParaResponse` **não** mudam (`JogoResponse` continua sem os valores).

### `backend/src/CaronaAlvinegra.Api/Controllers/FinancasController.cs` (novo)

```csharp
[ApiController]
[Authorize]
[Route("api/financas")]
public class FinancasController : ControllerBase
{
    private readonly FinancasService _service;

    public FinancasController(FinancasService service) => _service = service;

    [HttpGet]
    public async Task<ActionResult<FinancasGeralResponse>> Geral([FromQuery] int? ano) =>
        Ok(await _service.ObterGeralAsync(ano));

    [HttpGet("parametros")]
    public async Task<ActionResult<ParametroFinanceiroResponse>> Parametros() =>
        Ok(await _service.ObterParametrosAsync());

    [HttpPut("parametros")]
    public async Task<ActionResult<ParametroFinanceiroResponse>> AtualizarParametros(
        [FromBody] ParametroFinanceiroRequest request) =>
        Ok(await _service.AtualizarParametrosAsync(request));
}
```

### `backend/src/CaronaAlvinegra.Api/Controllers/FinancasJogoController.cs` (novo)

```csharp
[ApiController]
[Authorize]
[Route("api/jogos/{jogoId}/financas")]
public class FinancasJogoController : ControllerBase
{
    private readonly FinancasService _service;

    public FinancasJogoController(FinancasService service) => _service = service;

    [HttpGet]
    public async Task<ActionResult<FinancasJogoResponse>> Obter(Guid jogoId)
    {
        var financas = await _service.ObterDoJogoAsync(jogoId);
        return financas is null ? NotFound() : Ok(financas);
    }

    [HttpPost("custos")]
    public async Task<ActionResult<CustoJogoResponse>> CriarCusto(Guid jogoId, [FromBody] CustoJogoRequest request)
    {
        var custo = await _service.CriarCustoAsync(jogoId, request);
        return custo is null ? NotFound() : CreatedAtAction(nameof(Obter), new { jogoId }, custo);
    }

    [HttpPut("custos/{custoId:guid}")]
    public async Task<ActionResult<CustoJogoResponse>> AtualizarCusto(
        Guid jogoId, Guid custoId, [FromBody] CustoJogoRequest request)
    {
        var custo = await _service.AtualizarCustoAsync(jogoId, custoId, request);
        return custo is null ? NotFound() : Ok(custo);
    }

    [HttpDelete("custos/{custoId:guid}")]
    public async Task<IActionResult> ExcluirCusto(Guid jogoId, Guid custoId) =>
        await _service.ExcluirCustoAsync(jogoId, custoId) ? NoContent() : NotFound();
}
```

### `backend/src/CaronaAlvinegra.Api/Program.cs` (modificado)

```csharp
builder.Services.AddScoped<IParametroFinanceiroRepository, ParametroFinanceiroRepository>();
builder.Services.AddScoped<ICustoJogoRepository, CustoJogoRepository>();
builder.Services.AddScoped<FinancasService>();
```

### `backend/src/CaronaAlvinegra.Application/Services/CopilotoService.cs` (modificado)

```csharp
// Construtor: último parâmetro
private readonly FinancasService _financas;
public CopilotoService(..., PrevisaoDemandaService previsaoDemanda, FinancasService financas) { ... }

// PromptSistema: nova opção (as seguintes são renumeradas)
// 4. Se o comando pedir informações financeiras do jogo (receita, custo, lucro, quanto sobrou), responda:
// {"consulta":"financas"}
// ...e, nas regras obrigatórias:
// - Para finanças, responda somente {"consulta":"financas"}; nunca calcule nem estime valores.

// No ramo `if (temConsulta)`, depois de previsao_demanda:
if (string.Equals(consulta, "financas", StringComparison.OrdinalIgnoreCase))
{
    var financas = await _financas.ObterDoJogoAsync(jogoId);

    if (financas is null)
        return null;

    return new CopilotoRespostaResponse(
        "resposta",
        string.Empty,
        FinancasService.FormatarTexto(financas),
        new List<CopilotoAcao>());
}
```

### `frontend/src/types/index.ts` (modificado)

```ts
export type TipoVeiculo = 'Van' | 'Spin';

export interface CustoJogo {
  id: string;
  nome: string;
  valor: number;
}

export interface CustoJogoRequest {
  nome: string;
  valor: number;
}

export interface FinancasVeiculo {
  id: string;
  tipo: TipoVeiculo;
  rota: Rota;
  numero: number | null;
  responsavel: string | null;
  ocupacao: number;
  pagantes: number;
  receita: number;
  custo: number;
  lucro: number;
}

export interface FinancasJogo {
  jogoId: string;
  competicaoNome: string;
  competicaoCodigo: string;
  adversarioNome: string;
  data: string;
  finalizado: boolean;
  valorParticipante: number;
  valorVan: number;
  valorSpin: number;
  participantesPagos: number;
  responsaveisIsentos: number;
  pagantesComReceita: number;
  receita: number;
  custoFixo: number;
  custosVariaveis: number;
  lucro: number;
  margemPercentual: number | null;
  receitaNaoAlocada: number;
  vans: number;
  spins: number;
  veiculos: FinancasVeiculo[];
  custos: CustoJogo[];
}

export interface FinancasJogoResumo {
  jogoId: string;
  competicaoNome: string;
  competicaoCodigo: string;
  adversarioNome: string;
  data: string;
  finalizado: boolean;
  vans: number;
  spins: number;
  receita: number;
  custoFixo: number;
  custosVariaveis: number;
  lucro: number;
}

export interface FinancasTotais {
  jogos: number;
  jogosFinalizados: number;
  vans: number;
  spins: number;
  receita: number;
  custoFixo: number;
  custosVariaveis: number;
  lucro: number;
  margemPercentual: number | null;
  lucroVeiculos: number;
  lucroMedioPorVeiculo: number | null;
}

export interface FinancasGeral {
  ano: number | null;
  anos: number[];
  totais: FinancasTotais;
  jogos: FinancasJogoResumo[];
}

export interface ParametroFinanceiro {
  valorParticipante: number;
  valorVan: number;
  valorSpin: number;
}
```

### `frontend/src/api/client.ts` (modificado)

```ts
export function obterFinancas(ano?: number): Promise<FinancasGeral> {
  return api
    .get<FinancasGeral>('/api/financas', { params: ano ? { ano } : undefined })
    .then((response) => response.data);
}

export function obterFinancasJogo(jogoId: string): Promise<FinancasJogo> {
  return api.get<FinancasJogo>(`/api/jogos/${jogoId}/financas`).then((response) => response.data);
}

export function criarCustoJogo(jogoId: string, body: CustoJogoRequest): Promise<CustoJogo> {
  return api
    .post<CustoJogo>(`/api/jogos/${jogoId}/financas/custos`, body)
    .then((response) => response.data);
}

export function atualizarCustoJogo(
  jogoId: string,
  custoId: string,
  body: CustoJogoRequest,
): Promise<CustoJogo> {
  return api
    .put<CustoJogo>(`/api/jogos/${jogoId}/financas/custos/${custoId}`, body)
    .then((response) => response.data);
}

export function excluirCustoJogo(jogoId: string, custoId: string): Promise<void> {
  return api.delete(`/api/jogos/${jogoId}/financas/custos/${custoId}`).then(() => undefined);
}

export function obterParametrosFinanceiros(): Promise<ParametroFinanceiro> {
  return api.get<ParametroFinanceiro>('/api/financas/parametros').then((response) => response.data);
}

export function atualizarParametrosFinanceiros(
  body: ParametroFinanceiro,
): Promise<ParametroFinanceiro> {
  return api.put<ParametroFinanceiro>('/api/financas/parametros', body).then((response) => response.data);
}
```

### `frontend/src/lib/moeda.ts` (novo)

```ts
/** 1234.5 → "R$ 1.234,50"; -1234.5 → "-R$ 1.234,50" (sem toLocaleString/ICU). */
export function formatarMoeda(valor: number): string {
  const [inteiro, centavos] = Math.abs(valor).toFixed(2).split('.');
  const comMilhar = inteiro.replace(/\B(?=(\d{3})+(?!\d))/g, '.');
  return `${valor < 0 ? '-' : ''}R$ ${comMilhar},${centavos}`;
}

/** 62.5 → "62,5%"; -68.4 → "-68,4%"; null → "—". */
export function formatarPercentual(valor: number | null): string {
  return valor === null ? '—' : `${valor.toFixed(1).replace('.', ',')}%`;
}
```

### `frontend/src/App.tsx` (modificado)

```tsx
import FinancasPage from './pages/FinancasPage';
import JogoFinancasPage from './pages/JogoFinancasPage';

// ... bloco do Admin, junto das demais rotas:
<Route path="/financas" element={<FinancasPage />} />
<Route path="/jogos/:id/financas" element={<JogoFinancasPage />} />
```

O bloco `perfil === 'Responsavel'` **não** muda (o responsável continua vendo só `/dia-do-jogo`).

### `frontend/src/lib/navegacao.ts` / `components/Icone.tsx` (modificados)

```ts
// NAVEGACAO_PRINCIPAL: depois de Pagamentos
{ para: '/financas', label: 'Finanças', icone: 'financas' },

// ABAS_MOBILE: excluir também '/financas'
export const ABAS_MOBILE: ItemNav[] = NAVEGACAO_PRINCIPAL.filter(
  (item) => item.para !== '/lista' && item.para !== '/dia-do-jogo'
    && item.para !== '/premiacao' && item.para !== '/financas',
);

// ORDEM_MAIS: '/financas' depois de '/participantes'
```

```tsx
// Icone.tsx — NomeIcone ganha 'financas'; CAMINHOS ganha:
financas: 'M2 7h20v10H2zM12 15a3 3 0 1 0 0-6 3 3 0 0 0 0 6ZM5 12h.01M19 12h.01',
```

### `frontend/src/pages/InicioPage.tsx` / `pages/JogosPage.tsx` (modificados)

```tsx
// InicioPage — dentro de .acoes do Heroi, depois de "Convocação":
<Link className="botao-link" to={`/jogos/${jogo.id}/financas`}>
  Financeiro
</Link>
```

```tsx
// JogosPage — célula Ações, antes do bloco `jogo.finalizado ? … : …`:
<button type="button" onClick={() => navigate(`/jogos/${jogo.id}/financas`)}>
  Financeiro
</button>
```

### `frontend/src/pages/FinancasPage.tsx` (novo)

Estrutura (sem CSS novo; só classes existentes):

```tsx
import { useCallback, useEffect, useState } from 'react';
import type { FormEvent } from 'react';
import { Link } from 'react-router-dom';
import {
  apiErrorMessage,
  atualizarParametrosFinanceiros,
  obterFinancas,
  obterParametrosFinanceiros,
} from '../api/client';
import CabecalhoPagina from '../components/CabecalhoPagina';
import CabecalhoOrdenavel from '../components/CabecalhoOrdenavel';
import CampoBusca from '../components/CampoBusca';
import PainelCartao from '../components/PainelCartao';
import SeletorOrdenacao from '../components/SeletorOrdenacao';
import TabelaRolavel from '../components/TabelaRolavel';
import { useBusca } from '../hooks/useBusca';
import { useOrdenacao } from '../hooks/useOrdenacao';
import { formatarMoeda, formatarPercentual } from '../lib/moeda';
import type { FinancasGeral, FinancasJogoResumo } from '../types';

type CampoFinancas = 'data' | 'lucro';

const CAMPOS_ORDENACAO: { valor: CampoFinancas; label: string }[] = [
  { valor: 'data', label: 'Data' },
  { valor: 'lucro', label: 'Lucro' },
];

const textosDoJogo = (jogo: FinancasJogoResumo) => [
  jogo.adversarioNome,
  jogo.competicaoNome,
  jogo.competicaoCodigo,
];

function compararAdversario(a: FinancasJogoResumo, b: FinancasJogoResumo): number {
  return a.adversarioNome.localeCompare(b.adversarioNome, 'pt-BR', { sensitivity: 'base' });
}

function desempatar(a: FinancasJogoResumo, b: FinancasJogoResumo): number {
  return compararAdversario(a, b) || a.data.localeCompare(b.data);
}

function formatarData(valor: string): string {
  const [ano, mes, dia] = valor.slice(0, 10).split('-');
  return ano && mes && dia ? `${dia}/${mes}/${ano}` : valor;
}

export default function FinancasPage() {
  const [ano, setAno] = useState<number | null>(null);
  const [dados, setDados] = useState<FinancasGeral | null>(null);
  const [busca, setBusca] = useState('');
  const [carregando, setCarregando] = useState(true);
  const [erro, setErro] = useState('');
  const [aviso, setAviso] = useState('');
  const [valorParticipante, setValorParticipante] = useState('');
  const [valorVan, setValorVan] = useState('');
  const [valorSpin, setValorSpin] = useState('');
  const [salvando, setSalvando] = useState(false);

  const carregar = useCallback(async (anoEscolhido: number | null) => {
    setCarregando(true);

    try {
      const resposta = await obterFinancas(anoEscolhido ?? undefined);
      setDados(resposta);
      setAno(resposta.ano);
      setErro('');
    } catch (error) {
      setErro(apiErrorMessage(error));
    } finally {
      setCarregando(false);
    }
  }, []);

  const carregarParametros = useCallback(async () => {
    try {
      const parametros = await obterParametrosFinanceiros();
      setValorParticipante(String(parametros.valorParticipante));
      setValorVan(String(parametros.valorVan));
      setValorSpin(String(parametros.valorSpin));
    } catch (error) {
      setErro(apiErrorMessage(error));
    }
  }, []);

  useEffect(() => {
    void carregar(null);
    void carregarParametros();
  }, [carregar, carregarParametros]);

  const comparar = useCallback(
    (a: FinancasJogoResumo, b: FinancasJogoResumo, campo: CampoFinancas) =>
      campo === 'lucro' ? a.lucro - b.lucro : a.data.localeCompare(b.data),
    [],
  );

  const jogos = dados?.jogos ?? [];
  const visiveis = useBusca(jogos, busca, textosDoJogo);
  const { ordenados, campo, direcao, ordenarPor } = useOrdenacao<FinancasJogoResumo, CampoFinancas>(
    visiveis,
    comparar,
    'data',
    desempatar,
  );
  const totais = dados?.totais;

  async function salvarParametros(event: FormEvent) {
    event.preventDefault();
    setSalvando(true);
    try {
      await atualizarParametrosFinanceiros({
        valorParticipante: Number(valorParticipante),
        valorVan: Number(valorVan),
        valorSpin: Number(valorSpin),
      });
      setAviso('Valores salvos. Vale para os próximos jogos.');
      setErro('');
    } catch (error) {
      setErro(apiErrorMessage(error));
    } finally {
      setSalvando(false);
    }
  }

  return (
    <section>
      <CabecalhoPagina titulo="Finanças" subtitulo={ano === null ? 'História toda' : `Ano ${ano}`}>
        <button
          type="button"
          disabled={carregando}
          onClick={() => {
            void carregar(ano);
            void carregarParametros();
          }}
        >
          Atualizar
        </button>
      </CabecalhoPagina>

      {erro && <p className="erro">{erro}</p>}
      {aviso && <p className="aviso">{aviso}</p>}

      <div className="anos" role="group" aria-label="Período">
        <button
          type="button"
          className={ano === null ? 'ativo' : undefined}
          aria-pressed={ano === null}
          onClick={() => void carregar(null)}
        >
          Tudo
        </button>
        {(dados?.anos ?? []).map((a) => (
          <button
            key={a}
            type="button"
            className={a === ano ? 'ativo' : undefined}
            aria-pressed={a === ano}
            onClick={() => void carregar(a)}
          >
            {a}
          </button>
        ))}
      </div>

      {carregando && !dados ? (
        <p className="carregando">Carregando…</p>
      ) : (
        totais && (
          <>
            <div className="kpis">
              <div className="kpi">
                <span className="kpi-valor">{formatarMoeda(totais.receita)}</span>
                <span className="kpi-rotulo">Receita</span>
              </div>
              <div className="kpi">
                <span className="kpi-valor">{formatarMoeda(totais.custoFixo)}</span>
                <span className="kpi-rotulo">Custo fixo</span>
              </div>
              <div className="kpi">
                <span className="kpi-valor">{formatarMoeda(totais.custosVariaveis)}</span>
                <span className="kpi-rotulo">Custos variáveis</span>
              </div>
              <div className="kpi">
                <span className="kpi-valor">{formatarMoeda(totais.lucro)}</span>
                <span className="kpi-rotulo">Lucro</span>
              </div>
              <div className="kpi">
                <span className="kpi-valor">{formatarPercentual(totais.margemPercentual)}</span>
                <span className="kpi-rotulo">Margem</span>
              </div>
              <div className="kpi">
                <span className="kpi-valor">
                  {totais.lucroMedioPorVeiculo === null
                    ? '—'
                    : formatarMoeda(totais.lucroMedioPorVeiculo)}
                </span>
                <span className="kpi-rotulo">Lucro médio por veículo</span>
              </div>
            </div>

            <p className="vazio">
              {totais.jogos} jogo(s) · {totais.jogosFinalizados} finalizado(s) · {totais.vans} van(s) ·{' '}
              {totais.spins} spin(s)
            </p>

            <CampoBusca
              valor={busca}
              onChange={setBusca}
              placeholder="Pesquisar por adversário ou competição"
            />

            <SeletorOrdenacao
              campos={CAMPOS_ORDENACAO}
              campoAtivo={campo}
              direcao={direcao}
              onOrdenar={ordenarPor}
            />

            <TabelaRolavel>
              <thead>
                <tr>
                  <th>Código</th>
                  <th>Adversário</th>
                  <CabecalhoOrdenavel
                    label="Data"
                    campo="data"
                    campoAtivo={campo}
                    direcao={direcao}
                    onOrdenar={ordenarPor}
                  />
                  <th>Status</th>
                  <th>Vans</th>
                  <th>Spins</th>
                  <th>Receita</th>
                  <th>Custo fixo</th>
                  <th>Variáveis</th>
                  <CabecalhoOrdenavel
                    label="Lucro"
                    campo="lucro"
                    campoAtivo={campo}
                    direcao={direcao}
                    onOrdenar={ordenarPor}
                  />
                  <th>Ações</th>
                </tr>
              </thead>
              <tbody>
                {ordenados.length === 0 && (
                  <tr>
                    <td colSpan={11} className="vazio">
                      {jogos.length === 0
                        ? 'Nenhum jogo no período.'
                        : `Nenhum resultado para "${busca.trim()}".`}
                    </td>
                  </tr>
                )}

                {ordenados.map((jogo) => (
                  <tr key={jogo.jogoId}>
                    <td data-label="Código">
                      <span className="selo selo-rota">{jogo.competicaoCodigo}</span>
                    </td>
                    <td data-label="Adversário">{jogo.adversarioNome}</td>
                    <td data-label="Data">{formatarData(jogo.data)}</td>
                    <td data-label="Status">
                      {jogo.finalizado ? (
                        <span className="selo selo-finalizado">Finalizado</span>
                      ) : (
                        <span className="selo selo-pago">Em aberto</span>
                      )}
                    </td>
                    <td data-label="Vans">{jogo.vans}</td>
                    <td data-label="Spins">{jogo.spins}</td>
                    <td data-label="Receita">{formatarMoeda(jogo.receita)}</td>
                    <td data-label="Custo fixo">{formatarMoeda(jogo.custoFixo)}</td>
                    <td data-label="Variáveis">{formatarMoeda(jogo.custosVariaveis)}</td>
                    <td data-label="Lucro">{formatarMoeda(jogo.lucro)}</td>
                    <td className="td-acoes">
                      <div className="acoes">
                        <Link className="botao-link" to={`/jogos/${jogo.jogoId}/financas`}>
                          Financeiro
                        </Link>
                      </div>
                    </td>
                  </tr>
                ))}
              </tbody>
            </TabelaRolavel>
          </>
        )
      )}

      <PainelCartao titulo="Valores vigentes" icone="financas">
        <form className="formulario" onSubmit={(event) => void salvarParametros(event)}>
          <label>
            Valor por participante (R$)
            <input
              type="number"
              step="0.01"
              min="0.01"
              value={valorParticipante}
              onChange={(event) => setValorParticipante(event.target.value)}
              required
            />
          </label>

          <label>
            Custo da van (R$)
            <input
              type="number"
              step="0.01"
              min="0.01"
              value={valorVan}
              onChange={(event) => setValorVan(event.target.value)}
              required
            />
          </label>

          <label>
            Custo do spin (R$)
            <input
              type="number"
              step="0.01"
              min="0.01"
              value={valorSpin}
              onChange={(event) => setValorSpin(event.target.value)}
              required
            />
          </label>

          <div className="acoes">
            <button type="submit" disabled={salvando}>
              {salvando ? 'Salvando…' : 'Salvar valores'}
            </button>
          </div>

          <p className="vazio">Mudar os valores não altera jogos já criados.</p>
        </form>
      </PainelCartao>
    </section>
  );
}
```

Detalhes obrigatórios: `formatarData` (dd/mm/aaaa) local, como em `JogosPage`; botão **Salvar valores**
desabilitado durante o envio (`Salvando…`); `formatarPercentual(totais.margemPercentual)` já devolve
`—` quando `null`; `lucroMedioPorVeiculo === null` → `—`; `colSpan={11}` no vazio;
`dados?.jogos ?? []` para `useBusca`/`useOrdenacao` tolerarem o estado inicial; imports novos: `Link`,
`CabecalhoOrdenavel`, `PainelCartao`, `SeletorOrdenacao`, `useBusca`, `useOrdenacao`,
`formatarMoeda`/`formatarPercentual`.

### `frontend/src/pages/JogoFinancasPage.tsx` (novo)

```tsx
export default function JogoFinancasPage() {
  const { id } = useParams<{ id: string }>();
  const [financas, setFinancas] = useState<FinancasJogo | null>(null);
  const [nome, setNome] = useState('');
  const [valor, setValor] = useState('');
  const [custoEmEdicao, setCustoEmEdicao] = useState<CustoJogo | null>(null);
  const [erro, setErro] = useState('');
  const [carregando, setCarregando] = useState(true);

  const carregar = useCallback(async () => {
    if (!id) return;
    setCarregando(true);
    try {
      setFinancas(await obterFinancasJogo(id));
      setErro('');
    } catch (error) {
      setErro(
        axios.isAxiosError(error) && error.response?.status === 404
          ? 'Jogo não encontrado.'
          : apiErrorMessage(error),
      );
    } finally {
      setCarregando(false);
    }
  }, [id]);

  useEffect(() => {
    void carregar();
  }, [carregar]);

  function limparFormulario() {
    setNome('');
    setValor('');
    setCustoEmEdicao(null);
  }

  async function salvarCusto(event: FormEvent) {
    event.preventDefault();

    if (!id) return;

    const valorNumerico = Number(valor);

    if (Number.isNaN(valorNumerico)) {
      setErro('Informe um valor numérico.');
      return;
    }

    try {
      const body = { nome, valor: valorNumerico };

      if (custoEmEdicao) {
        await atualizarCustoJogo(id, custoEmEdicao.id, body);
      } else {
        await criarCustoJogo(id, body);
      }

      limparFormulario();
      setErro('');
      await carregar();
    } catch (error) {
      setErro(apiErrorMessage(error));
    }
  }

  async function excluirCusto(custo: CustoJogo) {
    if (!id || !window.confirm(`Excluir o custo "${custo.nome}"?`)) return;

    try {
      await excluirCustoJogo(id, custo.id);
      setErro('');
      await carregar();
    } catch (error) {
      setErro(apiErrorMessage(error));
    }
  }

  if (carregando && !financas) {
    return <p className="carregando">Carregando…</p>;
  }

  if (!financas) {
    return <p className="erro">{erro || 'Jogo não encontrado.'}</p>;
  }

  return (
    <section>
      <CabecalhoPagina
        titulo={`Financeiro — ${financas.adversarioNome}`}
        subtitulo={`${financas.competicaoCodigo} · ${formatarData(financas.data)}`}
      >
        <Link className="botao-link" to="/financas">
          Finanças
        </Link>
      </CabecalhoPagina>

      {financas.finalizado && (
        <>
          <p>
            <span className="selo selo-finalizado">Finalizado</span>
          </p>
          <p className="aviso">Jogo finalizado: os custos não podem ser alterados.</p>
        </>
      )}

      {erro && <p className="erro">{erro}</p>}

      <div className="kpis">
        <div className="kpi">
          <span className="kpi-valor">{formatarMoeda(financas.receita)}</span>
          <span className="kpi-rotulo">Receita</span>
        </div>
        <div className="kpi">
          <span className="kpi-valor">{formatarMoeda(financas.custoFixo)}</span>
          <span className="kpi-rotulo">Custo fixo</span>
        </div>
        <div className="kpi">
          <span className="kpi-valor">{formatarMoeda(financas.custosVariaveis)}</span>
          <span className="kpi-rotulo">Custos variáveis</span>
        </div>
        <div className="kpi">
          <span className="kpi-valor">{formatarMoeda(financas.lucro)}</span>
          <span className="kpi-rotulo">Lucro</span>
        </div>
        <div className="kpi">
          <span className="kpi-valor">{formatarPercentual(financas.margemPercentual)}</span>
          <span className="kpi-rotulo">Margem</span>
        </div>
      </div>

      <p className="vazio">
        {financas.participantesPagos} pago(s) · {financas.responsaveisIsentos} responsável(is) isento(s) ·{' '}
        {financas.pagantesComReceita} pagante(s) com receita
      </p>

      <p className="vazio">
        {financas.vans} van(s) × {formatarMoeda(financas.valorVan)} + {financas.spins} spin(s) ×{' '}
        {formatarMoeda(financas.valorSpin)}
      </p>

      {financas.receitaNaoAlocada > 0 && (
        <p className="aviso">
          Pagantes fora de veículo: {formatarMoeda(financas.receitaNaoAlocada)}
        </p>
      )}

      {financas.veiculos.length === 0 ? (
        <p className="vazio">Nenhum veículo alocado.</p>
      ) : (
        <ul className="fichas">
          {financas.veiculos.map((veiculo) => (
            <li key={veiculo.id} className="ficha">
              <div className="ficha-topo">
                <strong className="ficha-nome">
                  {veiculo.tipo === 'Van' ? `Van ${veiculo.numero}` : 'Spin'} · {veiculo.rota}
                </strong>
                <span className={veiculo.lucro >= 0 ? 'selo selo-pago' : 'selo selo-nao-pago'}>
                  {formatarMoeda(veiculo.lucro)}
                </span>
              </div>

              <p className="subtitulo">
                {veiculo.ocupacao} pessoa(s), {veiculo.pagantes} pagante(s)
                {veiculo.responsavel ? ` · responsável ${veiculo.responsavel}` : ''}
              </p>

              <div className="ficha-rodape">
                Receita {formatarMoeda(veiculo.receita)} · Custo {formatarMoeda(veiculo.custo)}
              </div>
            </li>
          ))}
        </ul>
      )}

      <h2>Custos variáveis</h2>

      <TabelaRolavel>
        <thead>
          <tr>
            <th>Nome</th>
            <th>Valor</th>
            {!financas.finalizado && <th>Ações</th>}
          </tr>
        </thead>
        <tbody>
          {financas.custos.length === 0 && (
            <tr>
              <td colSpan={financas.finalizado ? 2 : 3} className="vazio">
                Nenhum custo variável lançado.
              </td>
            </tr>
          )}

          {financas.custos.map((custo) => (
            <tr key={custo.id}>
              <td data-label="Nome">{custo.nome}</td>
              <td data-label="Valor">{formatarMoeda(custo.valor)}</td>
              {!financas.finalizado && (
                <td data-label="Ações">
                  <div className="acoes">
                    <button
                      type="button"
                      onClick={() => {
                        setNome(custo.nome);
                        setValor(String(custo.valor));
                        setCustoEmEdicao(custo);
                      }}
                    >
                      Editar
                    </button>
                    <button type="button" className="perigo" onClick={() => void excluirCusto(custo)}>
                      Excluir
                    </button>
                  </div>
                </td>
              )}
            </tr>
          ))}
        </tbody>
      </TabelaRolavel>

      {!financas.finalizado && (
        <form className="formulario" onSubmit={(event) => void salvarCusto(event)}>
          <label>
            Nome do custo
            <input value={nome} onChange={(event) => setNome(event.target.value)} required />
          </label>

          <label>
            Valor (R$)
            <input
              type="number"
              step="0.01"
              min="0.01"
              value={valor}
              onChange={(event) => setValor(event.target.value)}
              required
            />
          </label>

          <div className="acoes">
            <button type="submit">{custoEmEdicao ? 'Salvar' : 'Adicionar custo'}</button>
            {custoEmEdicao && (
              <button type="button" onClick={limparFormulario}>
                Cancelar
              </button>
            )}
          </div>
        </form>
      )}
    </section>
  );
}
```

Regras: `Editar` preenche `nome`/`valor` (`String(custo.valor)`) e marca `custoEmEdicao` — o botão
do formulário vira **Salvar** e aparece **Cancelar** (que chama `limparFormulario`); o botão de
criação é **Adicionar custo**; após qualquer escrita bem-sucedida, `limparFormulario()` + `carregar()`.
`valor` é `Number(valor)` — se `Number.isNaN`, `setErro('Informe um valor numérico.')` e não envia.
`formatarData` (dd/mm/aaaa) é local, igual a `JogosPage`; imports novos: `useCallback`/`useEffect`/
`useState`, `useParams`, `Link`, `axios`, `apiErrorMessage`, `obterFinancasJogo`, `criarCustoJogo`,
`atualizarCustoJogo`, `excluirCustoJogo`, `TabelaRolavel`, `formatarMoeda`/`formatarPercentual`.

## Data Flow

```
POST api/jogos → JogoService.CriarAsync → IParametroFinanceiroRepository.GetAsync() (ou Padrao())
  → new Jogo(..., 65, 800, 460) → Jogos.ValorParticipante/ValorVan/ValorSpin (snapshot)

GET api/jogos/{id}/financas → FinancasJogoController → FinancasService.ObterDoJogoAsync
  → Jogo + Pagamentos(jogo) + Alocacoes(jogo) + CustosJogo(jogo) + ParametroFinanceiro
  → Calcular(...) → FinancasJogoResponse (KPIs, veículos, custos)

POST/PUT/DELETE api/jogos/{id}/financas/custos[/{custoId}] → FinancasService
  → jogo.GarantirAberto() → CustoJogo (domínio) → CustosJogo → recarrega o GET

GET api/financas[?ano] → FinancasService.ObterGeralAsync → Calcular(...) por jogo → totais + resumos
GET/PUT api/financas/parametros → ParametroFinanceiro (linha única; Padrao() sem linha)

POST api/jogos/{id}/copiloto/interpretar {"consulta":"financas"}
  → CopilotoService → FinancasService.ObterDoJogoAsync → FormatarTexto (texto determinístico)
```

## Data Structures

| Camada | Estrutura |
|---|---|
| Domínio | `ParametroFinanceiro { Id, ValorParticipante, ValorVan, ValorSpin }` · `CustoJogo { Id, JogoId, Nome, Valor }` · `Jogo { …, ValorParticipante?, ValorVan?, ValorSpin? }` · `TipoVeiculo { Van, Spin }` |
| Banco | `"ParametrosFinanceiros" (Id uuid PK, ValorParticipante/ValorVan/ValorSpin numeric(10,2) NOT NULL)` · `"CustosJogo" (Id uuid PK, JogoId uuid FK→Jogos CASCADE, Nome varchar(100), Valor numeric(10,2))` · `"Jogos"."ValorParticipante/ValorVan/ValorSpin" numeric(10,2) NULL` |
| API | `FinancasGeralResponse(ano?, anos[], totais, jogos[])` · `FinancasJogoResponse(…, veiculos[], custos[])` · `CustoJogoRequest/Response` · `ParametroFinanceiroRequest/Response` |
| Biriba | resposta `"resposta"` com `Texto = FinancasService.FormatarTexto(...)` e `Acoes = []` |
| TS | `FinancasGeral`, `FinancasJogo`, `FinancasVeiculo`, `FinancasJogoResumo`, `FinancasTotais`, `CustoJogo`, `ParametroFinanceiro`, `TipoVeiculo` |

## File / Module Layout

**Novos (backend):** `Domain/Entities/ParametroFinanceiro.cs`, `Domain/Entities/CustoJogo.cs`,
`Domain/Enums/TipoVeiculo.cs`, `Infrastructure/Data/Configurations/ParametroFinanceiroConfiguration.cs`,
`Infrastructure/Data/Configurations/CustoJogoConfiguration.cs`,
`Infrastructure/Repositories/ParametroFinanceiroRepository.cs`,
`Infrastructure/Repositories/CustoJogoRepository.cs`,
`Infrastructure/Migrations/<ts>_AddFinancas.cs` (+ `.Designer.cs`),
`Application/Interfaces/IParametroFinanceiroRepository.cs`, `Application/Interfaces/ICustoJogoRepository.cs`,
`Application/Dtos/FinancasDtos.cs`, `Application/Services/FinancasService.cs`,
`Api/Controllers/FinancasController.cs`, `Api/Controllers/FinancasJogoController.cs`;
testes `CustoJogoTests.cs`, `ParametroFinanceiroTests.cs`, `JogoValoresFinanceirosTests.cs`,
`FinancasServiceTests.cs`.

**Modificados (backend):** `Domain/Entities/Jogo.cs`, `Infrastructure/Data/ApplicationDbContext.cs`,
`Infrastructure/Data/Configurations/JogoConfiguration.cs`, `Application/Services/JogoService.cs`,
`Application/Services/CopilotoService.cs`, `Api/Program.cs`,
`Infrastructure/Migrations/ApplicationDbContextModelSnapshot.cs`; testes `TestFakes.cs`,
`JogoServiceTests.cs`, `CopilotoTests.cs`.

**Novos (frontend):** `src/lib/moeda.ts`, `src/pages/FinancasPage.tsx`,
`src/pages/JogoFinancasPage.tsx`.

**Modificados (frontend):** `src/types/index.ts`, `src/api/client.ts`, `src/App.tsx`,
`src/lib/navegacao.ts`, `src/components/Icone.tsx`, `src/pages/InicioPage.tsx`,
`src/pages/JogosPage.tsx`.

**Modificados (docs):** `management/vision.md`, `management/roadmap.md`.

**Não modificados:** `frontend/src/index.css`, `Alocador`, `AlocacaoService`, `CheckinService`,
`ConvocacaoService`, `PrevisaoDemandaService`, `ExplicacaoAlocacaoService`, `Pseudonimizador`,
`ILlmProvider`, `predictor/**`, `deploy.md`, `deploy-railway.md`, `docker-compose.yml`.

## Error Handling

| Situação | Comportamento |
|---|---|
| Valores vigentes inválidos (`<= 0`) | `400` `"Valor do participante deve ser maior que zero."` / `"Custo da van deve ser maior que zero."` / `"Custo do spin deve ser maior que zero."` — nada é gravado |
| Custo com nome vazio | `400` `"Nome do custo é obrigatório."` |
| Custo com nome > 100 caracteres | `400` `"Nome do custo deve ter no máximo 100 caracteres."` |
| Custo com valor `<= 0` | `400` `"Valor do custo deve ser maior que zero."` |
| `CustoJogo` sem jogo | `400` `"Jogo é obrigatório."` |
| Snapshot parcial no `Jogo` | `400` `"Valores financeiros do jogo devem ser informados por completo."` |
| Escrita de custo em jogo finalizado | `400` `"Jogo finalizado. Não é possível alterar."`; na UI o formulário some e aparece o aviso |
| Jogo inexistente | `404` em `GET`/`POST`/`PUT`/`DELETE` de custo; `404` no `GET` do financeiro |
| Custo inexistente ou de outro jogo | `404` (`null` no service) |
| Ano fora de 2000..2100 | `400` `"Ano inválido."` |
| Valor numérico inválido no formulário | `.erro` `Informe um valor numérico.` (não envia) |
| Responsável que não existe mais no cadastro | `responsavel` vem `null` no veículo (sem erro) |
| Jogo não encontrado na tela de finanças | `.erro` `Jogo não encontrado.` (tela só com a mensagem) |
| Sem token | `401` (interceptor leva a `/login`) |
| Token de Responsável | `403` (política padrão Admin) |

## Testing Strategy

1. `dotnet build` (L1) → 0 erros / 0 avisos; `dotnet test` → 100% (`CustoJogoTests`,
   `ParametroFinanceiroTests`, `JogoValoresFinanceirosTests`, `FinancasServiceTests` e as
   atualizações de `JogoServiceTests`/`CopilotoTests`/`TestFakes` listadas em FR-015).
2. `npm run build` em `frontend/` → exit 0; `index.css` inalterado; CSS ≤ 28.672 / ≤ 7.168.
3. **Smoke local** (`docker compose up -d --build backend frontend`): `\d "ParametrosFinanceiros"`,
   `\d "CustosJogo"`, `\d "Jogos"`; `GET/PUT /api/financas/parametros`; `POST /api/jogos` gravando o
   snapshot; CRUD de custos; `GET /api/jogos/{id}/financas`; finalizar → `400` nas escritas de
   custo; `GET /api/financas` e `?ano=`; `?ano=1999` → `400`; token de Responsável → `403`; bundle do
   frontend com `/api/financas` e `Financeiro`.

## Migration / Rollback

- **Up:** cria `ParametrosFinanceiros` e `CustosJogo` (+ FK/índice) e adiciona
  `Jogos.ValorParticipante/ValorVan/ValorSpin` (`numeric(10,2) NULL`) — aditivo, sem backfill.
- **Down:** `DropColumn` das três colunas de `Jogos`; `DropTable("CustosJogo")`;
  `DropTable("ParametrosFinanceiros")`.
- **Rollback operacional:** redeploy do build anterior + `dotnet ef database update <migração-anterior>`.
  (Os jogos criados com snapshot perdem as colunas e voltam a usar o valor vigente.)
