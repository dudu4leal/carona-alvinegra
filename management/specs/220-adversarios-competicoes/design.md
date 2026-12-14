# Spec 220: Adversários e competições — catálogo próprio — Design

## Design Approach

Dois cadastros novos (`Adversario`, `Competicao`) seguindo **o mesmo padrão de `Grupo`** (Spec 40): entidade validante → configuração EF → interface de repositório (Application) → repositório EF (Infrastructure) → serviço (Application, reutilizando o `ExclusaoResult` já existente) → controller `[Authorize]` → tela de CRUD no frontend.

`Jogo` troca as duas strings (`CompeticaoCodigo`, `Adversario`) por duas FKs (`CompeticaoId`, `AdversarioId`) **com navegações** (`Competicao`, `Adversario`). As navegações resolvem todos os leitores atuais sem mudar assinatura de serviço: `ListaOficialService`, `CopilotoService` e `ExplicacaoAlocacaoService` passam a ler `jogo.Competicao.Codigo` / `jogo.Adversario.Nome` no lugar das strings.

`JogoResponse` passa a expor **ids e nomes** (`CompeticaoId`, `CompeticaoNome`, `CompeticaoCodigo`, `AdversarioId`, `AdversarioNome`) para que as telas não precisem cruzar listas.

```
Domain        Adversario · Competicao · Jogo (CompeticaoId/AdversarioId + navegações)
Application   IAdversarioRepository · ICompeticaoRepository · IJogoRepository (+2 Exists)
              AdversarioService · CompeticaoService · JogoService (ids + nomes)
              AdversarioDtos · CompeticaoDtos · JogoDtos (ids + nomes)
Infrastructure Configurations · Repositories · migration AddAdversariosECompeticoes (backfill)
API           AdversariosController (api/adversarios) · CompeticoesController (api/competicoes)
Frontend      CadastrosPage · AdversarioFormPage · CompeticaoFormPage
              JogosPage/JogoFormPage (selects) · 5 rótulos · Layout · Icone · App · types
```

## Architecture Decisions

- **ADR-001 (DDD tático):** validação de nome/código na entidade; regra de unicidade e de conflito de exclusão no serviço; EF na Infrastructure; controller só traduz HTTP.
- **ADR-004 (JWT):** os dois controllers novos usam `[Authorize]`.
- **Um `Request` por entidade (KISS):** `AdversarioRequest(string Nome)` e `CompeticaoRequest(string Nome, string Codigo)` servem `POST` e `PUT` — os campos são idênticos; não há `CreateRequest`/`UpdateRequest` separados como em `Grupo` (justificado por DRY sem custo de clareza).
- **Navegações em `Jogo` em vez de repositórios extras nos serviços de leitura:** `ListaOficialService`, `CopilotoService` e `ExplicacaoAlocacaoService` não ganham dependência nova; `JogoRepository` faz `Include` das duas navegações.
- **Construtor de `Jogo` recebe as entidades** (`Competicao`, `Adversario`), não os ids: o domínio nunca fica com uma referência que não existe, e os testes continuam construindo `Jogo` sem repositório. `private Jogo() { }` existe só para o EF Core materializar.
- **FK `Restrict`:** não é possível apagar adversário/competição com jogos; o serviço devolve `ExclusaoResult.Conflito` (→ `409`), como `GrupoService` faz com participantes.
- **Unicidade case-insensitive no serviço + índice único no banco:** o serviço dá a mensagem amigável (`400`); o índice é a rede de segurança.
- **Backfill na migração** (sem tela/script): deduplica por `LOWER(TRIM(...))` e preenche as FKs antes do `NOT NULL`.

## Component: `Adversario` (Domain)

**File:** `backend/src/CaronaAlvinegra.Domain/Entities/Adversario.cs`

```csharp
using CaronaAlvinegra.Domain.Exceptions;

namespace CaronaAlvinegra.Domain.Entities;

public class Adversario
{
    public Guid Id { get; private set; }
    public string Nome { get; private set; }

    public Adversario(string nome)
    {
        Id = Guid.NewGuid();
        Nome = ValidarNome(nome);
    }

    public void Atualizar(string nome) => Nome = ValidarNome(nome);

    private static string ValidarNome(string nome)
    {
        if (string.IsNullOrWhiteSpace(nome))
            throw new DomainException("Nome do adversário é obrigatório.");

        return nome.Trim();
    }
}
```

## Component: `Competicao` (Domain)

**File:** `backend/src/CaronaAlvinegra.Domain/Entities/Competicao.cs`

```csharp
using CaronaAlvinegra.Domain.Exceptions;

namespace CaronaAlvinegra.Domain.Entities;

public class Competicao
{
    public Guid Id { get; private set; }
    public string Nome { get; private set; }
    public string Codigo { get; private set; }

    public Competicao(string nome, string codigo)
    {
        Id = Guid.NewGuid();
        Nome = ValidarNome(nome);
        Codigo = ValidarCodigo(codigo);
    }

    public void Atualizar(string nome, string codigo)
    {
        Nome = ValidarNome(nome);
        Codigo = ValidarCodigo(codigo);
    }

    private static string ValidarNome(string nome)
    {
        if (string.IsNullOrWhiteSpace(nome))
            throw new DomainException("Nome da competição é obrigatório.");

        return nome.Trim();
    }

    private static string ValidarCodigo(string codigo)
    {
        if (string.IsNullOrWhiteSpace(codigo))
            throw new DomainException("Código da competição é obrigatório.");

        return codigo.Trim();
    }
}
```

## Component: `Jogo` (Domain) — alteração

**File:** `backend/src/CaronaAlvinegra.Domain/Entities/Jogo.cs` (substituir o conteúdo inteiro por)

```csharp
using CaronaAlvinegra.Domain.Exceptions;

namespace CaronaAlvinegra.Domain.Entities;

public class Jogo
{
    public Guid Id { get; private set; }
    public Guid CompeticaoId { get; private set; }
    public Guid AdversarioId { get; private set; }
    public Competicao Competicao { get; private set; } = null!;
    public Adversario Adversario { get; private set; } = null!;
    public DateTime Data { get; private set; }
    public TimeOnly HorarioSaida { get; private set; }
    public string PontoEmbarque { get; private set; } = string.Empty;

    private Jogo() { }

    public Jogo(
        Competicao competicao,
        Adversario adversario,
        DateTime data,
        TimeOnly horarioSaida,
        string pontoEmbarque)
    {
        Id = Guid.NewGuid();
        Competicao = competicao;
        Adversario = adversario;
        CompeticaoId = competicao.Id;
        AdversarioId = adversario.Id;
        Data = data;
        HorarioSaida = horarioSaida;
        PontoEmbarque = ValidarPontoEmbarque(pontoEmbarque);
    }

    public void Atualizar(
        Competicao competicao,
        Adversario adversario,
        DateTime data,
        TimeOnly horarioSaida,
        string pontoEmbarque)
    {
        Competicao = competicao;
        Adversario = adversario;
        CompeticaoId = competicao.Id;
        AdversarioId = adversario.Id;
        Data = data;
        HorarioSaida = horarioSaida;
        PontoEmbarque = ValidarPontoEmbarque(pontoEmbarque);
    }

    private static string ValidarPontoEmbarque(string pontoEmbarque)
    {
        if (string.IsNullOrWhiteSpace(pontoEmbarque))
            throw new DomainException("Ponto de embarque é obrigatório.");

        return pontoEmbarque.Trim();
    }
}
```

## Component: Configurações EF

**File:** `backend/src/CaronaAlvinegra.Infrastructure/Data/Configurations/AdversarioConfiguration.cs` (novo)

```csharp
using CaronaAlvinegra.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CaronaAlvinegra.Infrastructure.Data.Configurations;

public class AdversarioConfiguration : IEntityTypeConfiguration<Adversario>
{
    public void Configure(EntityTypeBuilder<Adversario> builder)
    {
        builder.ToTable("Adversarios");
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Nome).HasMaxLength(100).IsRequired();
        builder.HasIndex(a => a.Nome).IsUnique();
    }
}
```

**File:** `backend/src/CaronaAlvinegra.Infrastructure/Data/Configurations/CompeticaoConfiguration.cs` (novo)

```csharp
using CaronaAlvinegra.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CaronaAlvinegra.Infrastructure.Data.Configurations;

public class CompeticaoConfiguration : IEntityTypeConfiguration<Competicao>
{
    public void Configure(EntityTypeBuilder<Competicao> builder)
    {
        builder.ToTable("Competicoes");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Nome).HasMaxLength(100).IsRequired();
        builder.Property(c => c.Codigo).HasMaxLength(20).IsRequired();
        builder.HasIndex(c => c.Nome).IsUnique();
        builder.HasIndex(c => c.Codigo).IsUnique();
    }
}
```

**File:** `backend/src/CaronaAlvinegra.Infrastructure/Data/Configurations/JogoConfiguration.cs` (substituir)

```csharp
using CaronaAlvinegra.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CaronaAlvinegra.Infrastructure.Data.Configurations;

public class JogoConfiguration : IEntityTypeConfiguration<Jogo>
{
    public void Configure(EntityTypeBuilder<Jogo> builder)
    {
        builder.ToTable("Jogos");
        builder.HasKey(j => j.Id);
        builder.Property(j => j.Data).IsRequired();
        builder.Property(j => j.HorarioSaida).IsRequired();
        builder.Property(j => j.PontoEmbarque).HasMaxLength(200).IsRequired();

        builder.HasOne(j => j.Competicao)
            .WithMany()
            .HasForeignKey(j => j.CompeticaoId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(j => j.Adversario)
            .WithMany()
            .HasForeignKey(j => j.AdversarioId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
```

**`ApplicationDbContext`:** adicionar aos `DbSet` existentes:

```csharp
public DbSet<Adversario> Adversarios => Set<Adversario>();
public DbSet<Competicao> Competicoes => Set<Competicao>();
```

## Component: Repositórios

**File:** `backend/src/CaronaAlvinegra.Application/Interfaces/IAdversarioRepository.cs` (novo)

```csharp
using CaronaAlvinegra.Domain.Entities;

namespace CaronaAlvinegra.Application.Interfaces;

public interface IAdversarioRepository
{
    Task<Adversario?> GetByIdAsync(Guid id);
    Task<List<Adversario>> GetAllAsync();
    Task<bool> ExistsByNomeAsync(string nome, Guid? ignorarId = null);
    Task AddAsync(Adversario adversario);
    void Update(Adversario adversario);
    void Remove(Adversario adversario);
    Task SaveChangesAsync();
}
```

**File:** `backend/src/CaronaAlvinegra.Application/Interfaces/ICompeticaoRepository.cs` (novo)

```csharp
using CaronaAlvinegra.Domain.Entities;

namespace CaronaAlvinegra.Application.Interfaces;

public interface ICompeticaoRepository
{
    Task<Competicao?> GetByIdAsync(Guid id);
    Task<List<Competicao>> GetAllAsync();
    Task<bool> ExistsByNomeAsync(string nome, Guid? ignorarId = null);
    Task<bool> ExistsByCodigoAsync(string codigo, Guid? ignorarId = null);
    Task AddAsync(Competicao competicao);
    void Update(Competicao competicao);
    void Remove(Competicao competicao);
    Task SaveChangesAsync();
}
```

**File:** `backend/src/CaronaAlvinegra.Infrastructure/Repositories/AdversarioRepository.cs` (novo)

```csharp
using CaronaAlvinegra.Application.Interfaces;
using CaronaAlvinegra.Domain.Entities;
using CaronaAlvinegra.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace CaronaAlvinegra.Infrastructure.Repositories;

public class AdversarioRepository : IAdversarioRepository
{
    private readonly ApplicationDbContext _context;

    public AdversarioRepository(ApplicationDbContext context)
    {
        _context = context;
    }

    public Task<Adversario?> GetByIdAsync(Guid id) =>
        _context.Adversarios.FirstOrDefaultAsync(a => a.Id == id);

    public Task<List<Adversario>> GetAllAsync() =>
        _context.Adversarios.OrderBy(a => a.Nome).ToListAsync();

    public Task<bool> ExistsByNomeAsync(string nome, Guid? ignorarId = null) =>
        _context.Adversarios.AnyAsync(a =>
            a.Nome.ToLower() == nome.ToLower() && (ignorarId == null || a.Id != ignorarId));

    public async Task AddAsync(Adversario adversario) =>
        await _context.Adversarios.AddAsync(adversario);

    public void Update(Adversario adversario) => _context.Adversarios.Update(adversario);

    public void Remove(Adversario adversario) => _context.Adversarios.Remove(adversario);

    public Task SaveChangesAsync() => _context.SaveChangesAsync();
}
```

**File:** `backend/src/CaronaAlvinegra.Infrastructure/Repositories/CompeticaoRepository.cs` (novo) — mesma forma, sobre `_context.Competicoes`, com dois `Exists`:

```csharp
public Task<bool> ExistsByNomeAsync(string nome, Guid? ignorarId = null) =>
    _context.Competicoes.AnyAsync(c =>
        c.Nome.ToLower() == nome.ToLower() && (ignorarId == null || c.Id != ignorarId));

public Task<bool> ExistsByCodigoAsync(string codigo, Guid? ignorarId = null) =>
    _context.Competicoes.AnyAsync(c =>
        c.Codigo.ToLower() == codigo.ToLower() && (ignorarId == null || c.Id != ignorarId));
```

**File:** `backend/src/CaronaAlvinegra.Infrastructure/Repositories/JogoRepository.cs` (alterar) — `Include` nas duas consultas:

```csharp
public Task<Jogo?> GetByIdAsync(Guid id) =>
    _context.Jogos
        .Include(j => j.Competicao)
        .Include(j => j.Adversario)
        .FirstOrDefaultAsync(j => j.Id == id);

public Task<List<Jogo>> GetAllAsync() =>
    _context.Jogos
        .Include(j => j.Competicao)
        .Include(j => j.Adversario)
        .OrderBy(j => j.Data)
        .ToListAsync();
```

**File:** `backend/src/CaronaAlvinegra.Application/Interfaces/IJogoRepository.cs` (alterar) — acrescentar as duas assinaturas:

```csharp
Task<bool> ExistsByAdversarioAsync(Guid adversarioId);
Task<bool> ExistsByCompeticaoAsync(Guid competicaoId);
```

Implementação em `JogoRepository`:

```csharp
public Task<bool> ExistsByAdversarioAsync(Guid adversarioId) =>
    _context.Jogos.AnyAsync(j => j.AdversarioId == adversarioId);

public Task<bool> ExistsByCompeticaoAsync(Guid competicaoId) =>
    _context.Jogos.AnyAsync(j => j.CompeticaoId == competicaoId);
```

## Component: DTOs

**File:** `backend/src/CaronaAlvinegra.Application/Dtos/AdversarioDtos.cs` (novo)

```csharp
namespace CaronaAlvinegra.Application.Dtos;

public record AdversarioRequest(string Nome);
public record AdversarioResponse(Guid Id, string Nome);
```

**File:** `backend/src/CaronaAlvinegra.Application/Dtos/CompeticaoDtos.cs` (novo)

```csharp
namespace CaronaAlvinegra.Application.Dtos;

public record CompeticaoRequest(string Nome, string Codigo);
public record CompeticaoResponse(Guid Id, string Nome, string Codigo);
```

**File:** `backend/src/CaronaAlvinegra.Application/Dtos/JogoDtos.cs` (substituir)

```csharp
namespace CaronaAlvinegra.Application.Dtos;

public record JogoCreateRequest(
    Guid CompeticaoId,
    Guid AdversarioId,
    DateTime Data,
    TimeOnly HorarioSaida,
    string PontoEmbarque);

public record JogoUpdateRequest(
    Guid CompeticaoId,
    Guid AdversarioId,
    DateTime Data,
    TimeOnly HorarioSaida,
    string PontoEmbarque);

public record JogoResponse(
    Guid Id,
    Guid CompeticaoId,
    string CompeticaoNome,
    string CompeticaoCodigo,
    Guid AdversarioId,
    string AdversarioNome,
    DateTime Data,
    TimeOnly HorarioSaida,
    string PontoEmbarque);
```

## Component: `AdversarioService` (Application)

**File:** `backend/src/CaronaAlvinegra.Application/Services/AdversarioService.cs` (novo)

```csharp
using CaronaAlvinegra.Application.Dtos;
using CaronaAlvinegra.Application.Interfaces;
using CaronaAlvinegra.Domain.Entities;
using CaronaAlvinegra.Domain.Exceptions;

namespace CaronaAlvinegra.Application.Services;

public class AdversarioService
{
    private readonly IAdversarioRepository _adversarios;
    private readonly IJogoRepository _jogos;

    public AdversarioService(IAdversarioRepository adversarios, IJogoRepository jogos)
    {
        _adversarios = adversarios;
        _jogos = jogos;
    }

    public async Task<AdversarioResponse> CriarAsync(AdversarioRequest request)
    {
        var nome = (request.Nome ?? string.Empty).Trim();

        if (await _adversarios.ExistsByNomeAsync(nome))
            throw new DomainException("Já existe um adversário com este nome.");

        var adversario = new Adversario(request.Nome);

        await _adversarios.AddAsync(adversario);
        await _adversarios.SaveChangesAsync();

        return ParaResponse(adversario);
    }

    public async Task<List<AdversarioResponse>> ListarAsync()
    {
        var adversarios = await _adversarios.GetAllAsync();
        return adversarios.Select(ParaResponse).ToList();
    }

    public async Task<AdversarioResponse?> ObterAsync(Guid id)
    {
        var adversario = await _adversarios.GetByIdAsync(id);
        return adversario is null ? null : ParaResponse(adversario);
    }

    public async Task<AdversarioResponse?> AtualizarAsync(Guid id, AdversarioRequest request)
    {
        var adversario = await _adversarios.GetByIdAsync(id);

        if (adversario is null)
            return null;

        var nome = (request.Nome ?? string.Empty).Trim();

        if (await _adversarios.ExistsByNomeAsync(nome, id))
            throw new DomainException("Já existe um adversário com este nome.");

        adversario.Atualizar(request.Nome);
        _adversarios.Update(adversario);
        await _adversarios.SaveChangesAsync();

        return ParaResponse(adversario);
    }

    public async Task<ExclusaoResult> ExcluirAsync(Guid id)
    {
        var adversario = await _adversarios.GetByIdAsync(id);

        if (adversario is null)
            return ExclusaoResult.NotFound;

        if (await _jogos.ExistsByAdversarioAsync(id))
            return ExclusaoResult.Conflito;

        _adversarios.Remove(adversario);
        await _adversarios.SaveChangesAsync();

        return ExclusaoResult.Ok;
    }

    private static AdversarioResponse ParaResponse(Adversario adversario) =>
        new(adversario.Id, adversario.Nome);
}
```

## Component: `CompeticaoService` (Application)

**File:** `backend/src/CaronaAlvinegra.Application/Services/CompeticaoService.cs` (novo) — mesma forma de `AdversarioService`, com as duas checagens:

```csharp
// CriarAsync: depois de montar nome/codigo com Trim():
if (await _competicoes.ExistsByNomeAsync(nome))
    throw new DomainException("Já existe uma competição com este nome.");

if (await _competicoes.ExistsByCodigoAsync(codigo))
    throw new DomainException("Já existe uma competição com este código.");

var competicao = new Competicao(request.Nome, request.Codigo);
```

```csharp
// AtualizarAsync: mesma forma, passando id como ignorarId:
if (await _competicoes.ExistsByNomeAsync(nome, id))
    throw new DomainException("Já existe uma competição com este nome.");

if (await _competicoes.ExistsByCodigoAsync(codigo, id))
    throw new DomainException("Já existe uma competição com este código.");

competicao.Atualizar(request.Nome, request.Codigo);
```

`ExcluirAsync` usa `_jogos.ExistsByCompeticaoAsync(id)` para `Conflito`; `ParaResponse` devolve `new CompeticaoResponse(competicao.Id, competicao.Nome, competicao.Codigo)`.

## Component: `JogoService` (Application) — alteração

**File:** `backend/src/CaronaAlvinegra.Application/Services/JogoService.cs` (substituir)

```csharp
using CaronaAlvinegra.Application.Dtos;
using CaronaAlvinegra.Application.Interfaces;
using CaronaAlvinegra.Domain.Entities;
using CaronaAlvinegra.Domain.Exceptions;

namespace CaronaAlvinegra.Application.Services;

public class JogoService
{
    private readonly IJogoRepository _jogos;
    private readonly ICompeticaoRepository _competicoes;
    private readonly IAdversarioRepository _adversarios;

    public JogoService(
        IJogoRepository jogos,
        ICompeticaoRepository competicoes,
        IAdversarioRepository adversarios)
    {
        _jogos = jogos;
        _competicoes = competicoes;
        _adversarios = adversarios;
    }

    public async Task<JogoResponse> CriarAsync(JogoCreateRequest request)
    {
        var competicao = await _competicoes.GetByIdAsync(request.CompeticaoId)
            ?? throw new DomainException("Competição não encontrada.");
        var adversario = await _adversarios.GetByIdAsync(request.AdversarioId)
            ?? throw new DomainException("Adversário não encontrado.");

        var jogo = new Jogo(
            competicao,
            adversario,
            NormalizarData(request.Data),
            request.HorarioSaida,
            request.PontoEmbarque);

        await _jogos.AddAsync(jogo);
        await _jogos.SaveChangesAsync();

        return ParaResponse(jogo, competicao, adversario);
    }

    public async Task<List<JogoResponse>> ListarAsync()
    {
        var jogos = await _jogos.GetAllAsync();
        return jogos.Select(jogo => ParaResponse(jogo, jogo.Competicao, jogo.Adversario)).ToList();
    }

    public async Task<JogoResponse?> ObterAsync(Guid id)
    {
        var jogo = await _jogos.GetByIdAsync(id);
        return jogo is null ? null : ParaResponse(jogo, jogo.Competicao, jogo.Adversario);
    }

    public async Task<JogoResponse?> AtualizarAsync(Guid id, JogoUpdateRequest request)
    {
        var jogo = await _jogos.GetByIdAsync(id);

        if (jogo is null)
            return null;

        var competicao = await _competicoes.GetByIdAsync(request.CompeticaoId)
            ?? throw new DomainException("Competição não encontrada.");
        var adversario = await _adversarios.GetByIdAsync(request.AdversarioId)
            ?? throw new DomainException("Adversário não encontrado.");

        jogo.Atualizar(
            competicao,
            adversario,
            NormalizarData(request.Data),
            request.HorarioSaida,
            request.PontoEmbarque);

        _jogos.Update(jogo);
        await _jogos.SaveChangesAsync();

        return ParaResponse(jogo, competicao, adversario);
    }

    public async Task<bool> ExcluirAsync(Guid id)
    {
        var jogo = await _jogos.GetByIdAsync(id);

        if (jogo is null)
            return false;

        _jogos.Remove(jogo);
        await _jogos.SaveChangesAsync();

        return true;
    }

    // Npgsql mapeia DateTime para "timestamp with time zone", que só aceita UTC.
    private static DateTime NormalizarData(DateTime data) =>
        data.Kind switch
        {
            DateTimeKind.Utc => data,
            DateTimeKind.Local => data.ToUniversalTime(),
            _ => DateTime.SpecifyKind(data, DateTimeKind.Utc)
        };

    private static JogoResponse ParaResponse(Jogo jogo, Competicao competicao, Adversario adversario) =>
        new(
            jogo.Id,
            competicao.Id,
            competicao.Nome,
            competicao.Codigo,
            adversario.Id,
            adversario.Nome,
            jogo.Data,
            jogo.HorarioSaida,
            jogo.PontoEmbarque);
}
```

## Component: Controllers

**File:** `backend/src/CaronaAlvinegra.Api/Controllers/AdversariosController.cs` (novo) — cópia estrutural de `GruposController`:

```csharp
using CaronaAlvinegra.Application.Dtos;
using CaronaAlvinegra.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CaronaAlvinegra.Api.Controllers;

[ApiController]
[Route("api/adversarios")]
[Authorize]
public class AdversariosController : ControllerBase
{
    private readonly AdversarioService _service;

    public AdversariosController(AdversarioService service)
    {
        _service = service;
    }

    [HttpPost]
    public async Task<ActionResult<AdversarioResponse>> Criar(AdversarioRequest request)
    {
        var adversario = await _service.CriarAsync(request);
        return CreatedAtAction(nameof(Obter), new { id = adversario.Id }, adversario);
    }

    [HttpGet]
    public async Task<ActionResult<List<AdversarioResponse>>> Listar()
    {
        return Ok(await _service.ListarAsync());
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<AdversarioResponse>> Obter(Guid id)
    {
        var adversario = await _service.ObterAsync(id);
        return adversario is null ? NotFound() : Ok(adversario);
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<AdversarioResponse>> Atualizar(Guid id, AdversarioRequest request)
    {
        var adversario = await _service.AtualizarAsync(id, request);
        return adversario is null ? NotFound() : Ok(adversario);
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Excluir(Guid id)
    {
        var resultado = await _service.ExcluirAsync(id);

        return resultado switch
        {
            ExclusaoResult.Ok => NoContent(),
            ExclusaoResult.NotFound => NotFound(),
            ExclusaoResult.Conflito => Conflict(),
            _ => StatusCode(StatusCodes.Status500InternalServerError)
        };
    }
}
```

**File:** `backend/src/CaronaAlvinegra.Api/Controllers/CompeticoesController.cs` (novo) — idêntico, trocando `Adversario*` por `Competicao*` e a rota para `api/competicoes`.

**File:** `backend/src/CaronaAlvinegra.Api/Program.cs` (alterar) — junto aos demais registros:

```csharp
builder.Services.AddScoped<IAdversarioRepository, AdversarioRepository>();
builder.Services.AddScoped<AdversarioService>();
builder.Services.AddScoped<ICompeticaoRepository, CompeticaoRepository>();
builder.Services.AddScoped<CompeticaoService>();
```

## Component: Leitores das navegações (alteração de 2 linhas cada)

**`ListaOficialService.cs` → `MontarCabecalho`:**

```csharp
$"{jogo.Competicao.Codigo}\n" +
...
$"Botafogo x {jogo.Adversario.Nome}";
```

**`ExplicacaoAlocacaoService.cs`:**

```csharp
competicao = jogo.Competicao.Codigo,
adversario = jogo.Adversario.Nome,
```

**`CopilotoService.cs`:**

```csharp
competicao = jogo.Competicao.Codigo,
adversario = jogo.Adversario.Nome,
```

Nenhum dos três ganha dependência nova.

## Component: Migração `AddAdversariosECompeticoes`

Gerar com (workaround do L1):

```bash
env 'PROGRAMFILES(X86)=C:\Program Files (x86)' 'PROGRAMFILES=C:\Program Files' \
    'PROGRAMDATA=C:\ProgramData' "APPDATA=$HOME/AppData/Roaming" \
    "LOCALAPPDATA=$HOME/AppData/Local" MSBUILDDISABLENODEREUSE=1 \
    dotnet ef migrations add AddAdversariosECompeticoes \
      --project backend/src/CaronaAlvinegra.Infrastructure \
      --startup-project backend/src/CaronaAlvinegra.Api
```

Substituir o corpo de `Up` e `Down` pelo código abaixo (o scaffold do EF não gera o backfill nem a ordem correta).

```csharp
protected override void Up(MigrationBuilder migrationBuilder)
{
    migrationBuilder.CreateTable(
        name: "Adversarios",
        columns: table => new
        {
            Id = table.Column<Guid>(type: "uuid", nullable: false),
            Nome = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false)
        },
        constraints: table =>
        {
            table.PrimaryKey("PK_Adversarios", x => x.Id);
        });

    migrationBuilder.CreateTable(
        name: "Competicoes",
        columns: table => new
        {
            Id = table.Column<Guid>(type: "uuid", nullable: false),
            Nome = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
            Codigo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false)
        },
        constraints: table =>
        {
            table.PrimaryKey("PK_Competicoes", x => x.Id);
        });

    migrationBuilder.CreateIndex(name: "IX_Adversarios_Nome", table: "Adversarios", column: "Nome", unique: true);
    migrationBuilder.CreateIndex(name: "IX_Competicoes_Nome", table: "Competicoes", column: "Nome", unique: true);
    migrationBuilder.CreateIndex(name: "IX_Competicoes_Codigo", table: "Competicoes", column: "Codigo", unique: true);

    migrationBuilder.AddColumn<Guid>(
        name: "AdversarioId", table: "Jogos", type: "uuid", nullable: true);
    migrationBuilder.AddColumn<Guid>(
        name: "CompeticaoId", table: "Jogos", type: "uuid", nullable: true);

    migrationBuilder.Sql("""
        INSERT INTO "Competicoes" ("Id", "Nome", "Codigo")
        SELECT gen_random_uuid(), MIN(TRIM("CompeticaoCodigo")), MIN(TRIM("CompeticaoCodigo"))
        FROM "Jogos"
        GROUP BY LOWER(TRIM("CompeticaoCodigo"));

        INSERT INTO "Adversarios" ("Id", "Nome")
        SELECT gen_random_uuid(), MIN(TRIM("Adversario"))
        FROM "Jogos"
        GROUP BY LOWER(TRIM("Adversario"));

        UPDATE "Jogos" j
        SET "CompeticaoId" = c."Id"
        FROM "Competicoes" c
        WHERE LOWER(TRIM(j."CompeticaoCodigo")) = LOWER(c."Codigo");

        UPDATE "Jogos" j
        SET "AdversarioId" = a."Id"
        FROM "Adversarios" a
        WHERE LOWER(TRIM(j."Adversario")) = LOWER(a."Nome");
        """);

    migrationBuilder.AlterColumn<Guid>(
        name: "AdversarioId", table: "Jogos", type: "uuid", nullable: false,
        oldClrType: typeof(Guid), oldType: "uuid", oldNullable: true);
    migrationBuilder.AlterColumn<Guid>(
        name: "CompeticaoId", table: "Jogos", type: "uuid", nullable: false,
        oldClrType: typeof(Guid), oldType: "uuid", oldNullable: true);

    migrationBuilder.AddForeignKey(
        name: "FK_Jogos_Adversarios_AdversarioId",
        table: "Jogos",
        column: "AdversarioId",
        principalTable: "Adversarios",
        principalColumn: "Id",
        onDelete: ReferentialAction.Restrict);

    migrationBuilder.AddForeignKey(
        name: "FK_Jogos_Competicoes_CompeticaoId",
        table: "Jogos",
        column: "CompeticaoId",
        principalTable: "Competicoes",
        principalColumn: "Id",
        onDelete: ReferentialAction.Restrict);

    migrationBuilder.DropColumn(name: "Adversario", table: "Jogos");
    migrationBuilder.DropColumn(name: "CompeticaoCodigo", table: "Jogos");
}

protected override void Down(MigrationBuilder migrationBuilder)
{
    migrationBuilder.AddColumn<string>(
        name: "Adversario", table: "Jogos", type: "character varying(100)",
        maxLength: 100, nullable: true);
    migrationBuilder.AddColumn<string>(
        name: "CompeticaoCodigo", table: "Jogos", type: "character varying(20)",
        maxLength: 20, nullable: true);

    migrationBuilder.Sql("""
        UPDATE "Jogos" j
        SET "Adversario" = a."Nome",
            "CompeticaoCodigo" = c."Codigo"
        FROM "Adversarios" a, "Competicoes" c
        WHERE a."Id" = j."AdversarioId" AND c."Id" = j."CompeticaoId";
        """);

    migrationBuilder.AlterColumn<string>(
        name: "Adversario", table: "Jogos", type: "character varying(100)",
        maxLength: 100, nullable: false, oldClrType: typeof(string), oldType: "character varying(100)",
        oldMaxLength: 100, oldNullable: true);
    migrationBuilder.AlterColumn<string>(
        name: "CompeticaoCodigo", table: "Jogos", type: "character varying(20)",
        maxLength: 20, nullable: false, oldClrType: typeof(string), oldType: "character varying(20)",
        oldMaxLength: 20, oldNullable: true);

    migrationBuilder.DropForeignKey(name: "FK_Jogos_Adversarios_AdversarioId", table: "Jogos");
    migrationBuilder.DropForeignKey(name: "FK_Jogos_Competicoes_CompeticaoId", table: "Jogos");

    migrationBuilder.DropColumn(name: "AdversarioId", table: "Jogos");
    migrationBuilder.DropColumn(name: "CompeticaoId", table: "Jogos");

    migrationBuilder.DropTable(name: "Adversarios");
    migrationBuilder.DropTable(name: "Competicoes");
}
```

## Frontend

### `frontend/src/types/index.ts`

Substituir `Jogo` e `JogoRequest` e acrescentar os quatro tipos novos:

```ts
export interface Adversario {
  id: string;
  nome: string;
}

export interface Competicao {
  id: string;
  nome: string;
  codigo: string;
}

export interface AdversarioRequest {
  nome: string;
}

export interface CompeticaoRequest {
  nome: string;
  codigo: string;
}

export interface Jogo {
  id: string;
  competicaoId: string;
  competicaoNome: string;
  competicaoCodigo: string;
  adversarioId: string;
  adversarioNome: string;
  data: string;
  horarioSaida: string;
  pontoEmbarque: string;
}

export interface JogoRequest {
  competicaoId: string;
  adversarioId: string;
  data: string;
  horarioSaida: string;
  pontoEmbarque: string;
}
```

### `frontend/src/pages/CadastrosPage.tsx` (novo)

Espelha `GruposPage`: formulário inline de criação + `TabelaRolavel` com `Editar`/`Excluir`, agora em duas seções.

```tsx
import CabecalhoPagina from '../components/CabecalhoPagina';
import TabelaRolavel from '../components/TabelaRolavel';
import { useCallback, useEffect, useState } from 'react';
import type { FormEvent } from 'react';
import { useNavigate } from 'react-router-dom';
import axios from 'axios';
import { api, apiErrorMessage } from '../api/client';
import type { Adversario, Competicao } from '../types';

export default function CadastrosPage() {
  const navigate = useNavigate();
  const [adversarios, setAdversarios] = useState<Adversario[]>([]);
  const [competicoes, setCompeticoes] = useState<Competicao[]>([]);
  const [nomeAdversario, setNomeAdversario] = useState('');
  const [nomeCompeticao, setNomeCompeticao] = useState('');
  const [codigoCompeticao, setCodigoCompeticao] = useState('');
  const [erro, setErro] = useState('');
  const [carregando, setCarregando] = useState(true);

  const carregar = useCallback(async () => {
    setCarregando(true);

    try {
      const [adversariosRes, competicoesRes] = await Promise.all([
        api.get<Adversario[]>('/api/adversarios'),
        api.get<Competicao[]>('/api/competicoes'),
      ]);

      setAdversarios(adversariosRes.data);
      setCompeticoes(competicoesRes.data);
      setErro('');
    } catch (error) {
      setErro(apiErrorMessage(error));
    } finally {
      setCarregando(false);
    }
  }, []);

  useEffect(() => {
    void carregar();
  }, [carregar]);

  async function criarAdversario(event: FormEvent) {
    event.preventDefault();

    try {
      await api.post('/api/adversarios', { nome: nomeAdversario });
      setNomeAdversario('');
      await carregar();
    } catch (error) {
      setErro(apiErrorMessage(error));
    }
  }

  async function criarCompeticao(event: FormEvent) {
    event.preventDefault();

    try {
      await api.post('/api/competicoes', { nome: nomeCompeticao, codigo: codigoCompeticao });
      setNomeCompeticao('');
      setCodigoCompeticao('');
      await carregar();
    } catch (error) {
      setErro(apiErrorMessage(error));
    }
  }

  async function excluirAdversario(adversario: Adversario) {
    if (!window.confirm(`Excluir "${adversario.nome}"? Esta ação não pode ser desfeita.`)) {
      return;
    }

    try {
      await api.delete(`/api/adversarios/${adversario.id}`);
      await carregar();
    } catch (error) {
      if (axios.isAxiosError(error) && error.response?.status === 409) {
        setErro('Não é possível excluir um adversário que possui jogos.');
      } else {
        setErro(apiErrorMessage(error));
      }
    }
  }

  async function excluirCompeticao(competicao: Competicao) {
    if (!window.confirm(`Excluir "${competicao.nome}"? Esta ação não pode ser desfeita.`)) {
      return;
    }

    try {
      await api.delete(`/api/competicoes/${competicao.id}`);
      await carregar();
    } catch (error) {
      if (axios.isAxiosError(error) && error.response?.status === 409) {
        setErro('Não é possível excluir uma competição que possui jogos.');
      } else {
        setErro(apiErrorMessage(error));
      }
    }
  }

  return (
    <section>
      <CabecalhoPagina titulo="Cadastros" subtitulo="Adversários e competições usados nos jogos." />

      {erro && <p className="erro">{erro}</p>}

      <article className="cartao">
        <h2>Adversários</h2>

        <form onSubmit={(event) => void criarAdversario(event)} className="formulario">
          <label>
            Nome
            <input
              value={nomeAdversario}
              onChange={(event) => setNomeAdversario(event.target.value)}
              required
            />
          </label>

          <div className="acoes">
            <button type="submit">Criar</button>
          </div>
        </form>

        {carregando ? (
          <p className="carregando">Carregando…</p>
        ) : (
          <TabelaRolavel>
            <thead>
              <tr>
                <th>Nome</th>
                <th>Ações</th>
              </tr>
            </thead>
            <tbody>
              {adversarios.length === 0 && (
                <tr>
                  <td colSpan={2} className="vazio">Nenhum adversário cadastrado.</td>
                </tr>
              )}

              {adversarios.map((adversario) => (
                <tr key={adversario.id}>
                  <td>{adversario.nome}</td>
                  <td>
                    <div className="acoes">
                      <button
                        type="button"
                        onClick={() => navigate(`/cadastros/adversarios/${adversario.id}`)}
                      >
                        Editar
                      </button>
                      <button
                        type="button"
                        className="perigo"
                        onClick={() => void excluirAdversario(adversario)}
                      >
                        Excluir
                      </button>
                    </div>
                  </td>
                </tr>
              ))}
            </tbody>
          </TabelaRolavel>
        )}
      </article>

      <article className="cartao">
        <h2>Competições</h2>

        <form onSubmit={(event) => void criarCompeticao(event)} className="formulario">
          <label>
            Nome
            <input
              value={nomeCompeticao}
              onChange={(event) => setNomeCompeticao(event.target.value)}
              required
            />
          </label>

          <label>
            Código
            <input
              value={codigoCompeticao}
              onChange={(event) => setCodigoCompeticao(event.target.value)}
              placeholder="BR-26"
              required
            />
          </label>

          <div className="acoes">
            <button type="submit">Criar</button>
          </div>
        </form>

        {carregando ? (
          <p className="carregando">Carregando…</p>
        ) : (
          <TabelaRolavel>
            <thead>
              <tr>
                <th>Nome</th>
                <th>Código</th>
                <th>Ações</th>
              </tr>
            </thead>
            <tbody>
              {competicoes.length === 0 && (
                <tr>
                  <td colSpan={3} className="vazio">Nenhuma competição cadastrada.</td>
                </tr>
              )}

              {competicoes.map((competicao) => (
                <tr key={competicao.id}>
                  <td>{competicao.nome}</td>
                  <td><span className="selo selo-rota">{competicao.codigo}</span></td>
                  <td>
                    <div className="acoes">
                      <button
                        type="button"
                        onClick={() => navigate(`/cadastros/competicoes/${competicao.id}`)}
                      >
                        Editar
                      </button>
                      <button
                        type="button"
                        className="perigo"
                        onClick={() => void excluirCompeticao(competicao)}
                      >
                        Excluir
                      </button>
                    </div>
                  </td>
                </tr>
              ))}
            </tbody>
          </TabelaRolavel>
        )}
      </article>
    </section>
  );
}
```

### `frontend/src/pages/AdversarioFormPage.tsx` (novo)

Cópia estrutural de `GrupoFormPage`, com `GET/PUT /api/adversarios/{id}`, um único campo `Nome`, `h1` `Editar adversário` e navegação de volta para `/cadastros`.

```tsx
import { useEffect, useState } from 'react';
import type { FormEvent } from 'react';
import { useNavigate, useParams } from 'react-router-dom';
import axios from 'axios';
import { api, apiErrorMessage } from '../api/client';
import type { Adversario, AdversarioRequest } from '../types';

export default function AdversarioFormPage() {
  const { id } = useParams<{ id: string }>();
  const navigate = useNavigate();
  const [nome, setNome] = useState('');
  const [erro, setErro] = useState('');
  const [carregando, setCarregando] = useState(true);
  const [naoEncontrado, setNaoEncontrado] = useState(false);

  useEffect(() => {
    if (!id) {
      setNaoEncontrado(true);
      setCarregando(false);
      return;
    }

    let ativo = true;

    void (async () => {
      try {
        const { data } = await api.get<Adversario>(`/api/adversarios/${id}`);

        if (!ativo) {
          return;
        }

        setNome(data.nome);
      } catch (error) {
        if (!ativo) {
          return;
        }

        if (axios.isAxiosError(error) && error.response?.status === 404) {
          setNaoEncontrado(true);
        } else {
          setErro(apiErrorMessage(error));
        }
      } finally {
        if (ativo) {
          setCarregando(false);
        }
      }
    })();

    return () => {
      ativo = false;
    };
  }, [id]);

  async function salvar(event: FormEvent) {
    event.preventDefault();

    if (!id) {
      return;
    }

    const payload: AdversarioRequest = { nome };

    try {
      await api.put(`/api/adversarios/${id}`, payload);
      navigate('/cadastros');
    } catch (error) {
      setErro(apiErrorMessage(error));
    }
  }

  if (naoEncontrado) {
    return (
      <section>
        <h1>Editar adversário</h1>
        <p className="erro">Registro não encontrado.</p>
        <button type="button" onClick={() => navigate('/cadastros')}>
          Voltar
        </button>
      </section>
    );
  }

  return (
    <section>
      <h1>Editar adversário</h1>

      {erro && <p className="erro">{erro}</p>}

      {carregando ? (
        <p className="carregando">Carregando…</p>
      ) : (
        <form onSubmit={(event) => void salvar(event)} className="formulario">
          <label>
            Nome
            <input value={nome} onChange={(event) => setNome(event.target.value)} required />
          </label>

          <div className="acoes">
            <button type="submit">Salvar</button>
            <button type="button" onClick={() => navigate('/cadastros')}>
              Cancelar
            </button>
          </div>
        </form>
      )}
    </section>
  );
}
```

### `frontend/src/pages/CompeticaoFormPage.tsx` (novo)

Idêntico a `AdversarioFormPage`, trocando o tipo para `Competicao`/`CompeticaoRequest`, a rota para `/api/competicoes/{id}`, o `h1` para `Editar competição` e acrescentando o campo:

```tsx
<label>
  Código
  <input
    value={codigo}
    onChange={(event) => setCodigo(event.target.value)}
    required
  />
</label>
```

(o estado é `const [codigo, setCodigo] = useState('');`, preenchido com `setCodigo(data.codigo)` e enviado em `{ nome, codigo }`).

### `frontend/src/pages/JogosPage.tsx` (alterar)

- Estado: remover `competicaoCodigo`/`adversario`; adicionar `competicoes: Competicao[]`, `adversarios: Adversario[]`, `competicaoId: string` e `adversarioId: string`.
- `carregar`: `Promise.all([api.get<Jogo[]>('/api/jogos'), api.get<Competicao[]>('/api/competicoes'), api.get<Adversario[]>('/api/adversarios')])` → `setJogos`, `setCompeticoes`, `setAdversarios`.
- `limpar`: zera `competicaoId`, `adversarioId`, `data`, `horarioSaida`, `pontoEmbarque`.
- `salvar`: `payload: JogoRequest = { competicaoId, adversarioId, data, horarioSaida, pontoEmbarque }`.
- `excluir`: `const rotulo = \`${jogo.competicaoCodigo} — ${jogo.adversarioNome}\`;`.
- Formulário: os dois primeiros campos viram

```tsx
<label>
  Competição
  <select value={competicaoId} onChange={(event) => setCompeticaoId(event.target.value)} required>
    <option value="">Selecione…</option>
    {competicoes.map((competicao) => (
      <option key={competicao.id} value={competicao.id}>
        {competicao.nome} — {competicao.codigo}
      </option>
    ))}
  </select>
</label>

<label>
  Adversário
  <select value={adversarioId} onChange={(event) => setAdversarioId(event.target.value)} required>
    <option value="">Selecione…</option>
    {adversarios.map((adversario) => (
      <option key={adversario.id} value={adversario.id}>
        {adversario.nome}
      </option>
    ))}
  </select>
</label>
```

- Tabela: `{jogo.competicaoCodigo}` no selo e `{jogo.adversarioNome}` na coluna `Adversário`.

### `frontend/src/pages/JogoFormPage.tsx` (alterar)

- Estado: `competicaoId`, `adversarioId` (strings) no lugar de `competicaoCodigo`/`adversario`; mais `competicoes` e `adversarios`.
- No efeito de carga, em paralelo com `GET /api/jogos/{id}`: `api.get<Competicao[]>('/api/competicoes')` e `api.get<Adversario[]>('/api/adversarios')`; preencher `setCompeticaoId(jogo.competicaoId)`, `setAdversarioId(jogo.adversarioId)`, `setData(jogo.data.slice(0, 10))`, `setHorarioSaida(jogo.horarioSaida.slice(0, 5))`, `setPontoEmbarque(jogo.pontoEmbarque)`.
- `salvar`: `payload: JogoRequest = { competicaoId, adversarioId, data, horarioSaida, pontoEmbarque }`.
- Formulário: os campos `Código` e `Adversário` (inputs) viram os dois `<select>` com `Selecione…` exatamente como em `JogosPage`.

### Rótulos de jogo nas outras telas (alterar 5 linhas)

Trocar `{jogo.competicaoCodigo} — {jogo.adversario}` (ou `jogo?.` nas telas com jogo opcional) por `{jogo.competicaoCodigo} — {jogo.adversarioNome}` em:

| Arquivo | Linha de referência |
|---|---|
| `frontend/src/pages/AlocacaoPage.tsx` | `<option>` do `<select>` de Jogo |
| `frontend/src/pages/ListaPage.tsx` | `<option>` do `<select>` de Jogo |
| `frontend/src/pages/PagamentosPage.tsx` | `<option>` do `<select>` de Jogo |
| `frontend/src/pages/JogoParticipantesPage.tsx` | linha de cabeçalho do jogo |
| `frontend/src/pages/JogoVansPage.tsx` | linha de cabeçalho do jogo |

### Rotas, menu e ícone

- `frontend/src/App.tsx`: importar `CadastrosPage`, `AdversarioFormPage`, `CompeticaoFormPage` e registrar, **depois** de `/lista`:

```tsx
<Route path="/cadastros" element={<CadastrosPage />} />
<Route path="/cadastros/adversarios/:id" element={<AdversarioFormPage />} />
<Route path="/cadastros/competicoes/:id" element={<CompeticaoFormPage />} />
```

- `frontend/src/components/Layout.tsx`: acrescentar como **último** item de `NAVEGACAO`:

```ts
{ para: '/cadastros', label: 'Cadastros', icone: 'cadastros' },
```

- `frontend/src/components/Icone.tsx`: acrescentar `'cadastros'` ao union `NomeIcone` e ao mapa `CAMINHOS`:

```ts
cadastros: 'M4 4h16v16H4zM4 9h16M4 14h16M9 4v16',
```

## Data Flow

**Criar adversário:** `CadastrosPage` → `POST /api/adversarios { nome }` → `AdversarioService.CriarAsync` (trim + `ExistsByNomeAsync` → `DomainException` se duplicado) → `Adversario` → `Adversarios` → `201` com `{ id, nome }` → lista recarregada.

**Excluir adversário:** `DELETE /api/adversarios/{id}` → serviço: inexistente → `404`; `_jogos.ExistsByAdversarioAsync(id)` → `409`; senão remove → `204`.

**Criar jogo:** `JogosPage` → `POST /api/jogos { competicaoId, adversarioId, data, horarioSaida, pontoEmbarque }` → `JogoService.CriarAsync` carrega competição e adversário (inexistente → `400`) → `new Jogo(competicao, adversario, …)` → `201` com ids + nomes → tabela.

**Listar/obter jogo:** `JogoRepository` faz `Include(Competicao)` e `Include(Adversario)`; `JogoService` monta `JogoResponse` com `CompeticaoNome`, `CompeticaoCodigo`, `AdversarioNome`.

**Lista oficial / snapshots:** leem `jogo.Competicao.Codigo` e `jogo.Adversario.Nome` direto das navegações (o `Jogo` vem do `JogoRepository`, que já inclui as duas).

**Renomear adversário:** `PUT /api/adversarios/{id}` → `Adversario.Atualizar` → qualquer leitura posterior (jogos, lista oficial, snapshots) já mostra o novo nome.

## Data Structures

**Tabela `Adversarios`** (nova): `Id` `uuid` PK; `Nome` `character varying(100)` NOT NULL; índice único `IX_Adversarios_Nome`.

**Tabela `Competicoes`** (nova): `Id` `uuid` PK; `Nome` `character varying(100)` NOT NULL; `Codigo` `character varying(20)` NOT NULL; índices únicos `IX_Competicoes_Nome` e `IX_Competicoes_Codigo`.

**Tabela `Jogos`** (alterada):

| Coluna | Tipo | Nulo | Restrição |
|---|---|---|---|
| `CompeticaoId` | `uuid` | não | FK → `Competicoes.Id`, `Restrict` |
| `AdversarioId` | `uuid` | não | FK → `Adversarios.Id`, `Restrict` |
| ~~`CompeticaoCodigo`~~ | — | — | removida |
| ~~`Adversario`~~ | — | — | removida |

**`JogoResponse` (JSON camelCase):**

```json
{
  "id": "guid",
  "competicaoId": "guid",
  "competicaoNome": "Brasileirão 2026",
  "competicaoCodigo": "BR-26",
  "adversarioId": "guid",
  "adversarioNome": "Vasco",
  "data": "2026-10-07T00:00:00Z",
  "horarioSaida": "17:00:00",
  "pontoEmbarque": "Praça 14 bis"
}
```

## File / Module Layout

**Novos (backend):**
- `backend/src/CaronaAlvinegra.Domain/Entities/Adversario.cs`
- `backend/src/CaronaAlvinegra.Domain/Entities/Competicao.cs`
- `backend/src/CaronaAlvinegra.Application/Interfaces/IAdversarioRepository.cs`
- `backend/src/CaronaAlvinegra.Application/Interfaces/ICompeticaoRepository.cs`
- `backend/src/CaronaAlvinegra.Application/Dtos/AdversarioDtos.cs`
- `backend/src/CaronaAlvinegra.Application/Dtos/CompeticaoDtos.cs`
- `backend/src/CaronaAlvinegra.Application/Services/AdversarioService.cs`
- `backend/src/CaronaAlvinegra.Application/Services/CompeticaoService.cs`
- `backend/src/CaronaAlvinegra.Infrastructure/Data/Configurations/AdversarioConfiguration.cs`
- `backend/src/CaronaAlvinegra.Infrastructure/Data/Configurations/CompeticaoConfiguration.cs`
- `backend/src/CaronaAlvinegra.Infrastructure/Repositories/AdversarioRepository.cs`
- `backend/src/CaronaAlvinegra.Infrastructure/Repositories/CompeticaoRepository.cs`
- `backend/src/CaronaAlvinegra.Api/Controllers/AdversariosController.cs`
- `backend/src/CaronaAlvinegra.Api/Controllers/CompeticoesController.cs`
- `backend/src/CaronaAlvinegra.Infrastructure/Migrations/<timestamp>_AddAdversariosECompeticoes.cs` (+ `.Designer.cs`)
- `backend/tests/CaronaAlvinegra.Domain.Tests/AdversarioCompeticaoTests.cs`
- `backend/tests/CaronaAlvinegra.Domain.Tests/AdversarioServiceTests.cs`
- `backend/tests/CaronaAlvinegra.Domain.Tests/CompeticaoServiceTests.cs`

**Modificados (backend):** `Jogo.cs`, `JogoConfiguration.cs`, `JogoDtos.cs`, `JogoService.cs`, `IJogoRepository.cs`, `JogoRepository.cs`, `ApplicationDbContext.cs`, `Program.cs`, `ListaOficialService.cs`, `CopilotoService.cs`, `ExplicacaoAlocacaoService.cs`, `Migrations/ApplicationDbContextModelSnapshot.cs` (gerado) e os testes `JogoServiceTests.cs`, `GrupoTests.cs`, `ConvocacaoServiceTests.cs`, `PagamentoServiceTests.cs`, `ListaOficialServiceTests.cs`, `TestFakes.cs`.

**Novos (frontend):** `frontend/src/pages/CadastrosPage.tsx`, `frontend/src/pages/AdversarioFormPage.tsx`, `frontend/src/pages/CompeticaoFormPage.tsx`.

**Modificados (frontend):** `types/index.ts`, `pages/JogosPage.tsx`, `pages/JogoFormPage.tsx`, `pages/AlocacaoPage.tsx`, `pages/ListaPage.tsx`, `pages/PagamentosPage.tsx`, `pages/JogoParticipantesPage.tsx`, `pages/JogoVansPage.tsx`, `components/Layout.tsx`, `components/Icone.tsx`, `App.tsx`.

**Não modificados:** `frontend/src/api/client.ts`, `frontend/src/index.css`, `frontend/nginx.conf`, `frontend/Dockerfile`, `frontend/package.json`.

## Testing Strategy

**Fakes:** acrescentar `FakeAdversarioRepository : IAdversarioRepository` e `FakeCompeticaoRepository : ICompeticaoRepository` em `TestFakes.cs`, com lista interna e `Exists*` comparando `ToLower()` (case-insensitive). **Existem dois `FakeJogoRepository`** — o de `TestFakes.cs` e o privado declarado dentro de `JogoServiceTests.cs` — e os **dois** ganham `ExistsByAdversarioAsync`/`ExistsByCompeticaoAsync` (consultando a própria lista `Jogos`). `CenarioAlocacao` (em `TestFakes.cs`) ganha `public Competicao Competicao { get; } = new("Brasileirão 2026", "BR-26");` e `public Adversario Adversario { get; } = new("Vasco");`, e `CriarJogo()` passa a criar `new Jogo(Competicao, Adversario, …)`. Em `JogoServiceTests`, `CriarRequest()` passa a usar os ids de instâncias fixas de `Competicao`/`Adversario` registradas nos fakes, e as construções viram `new JogoService(repo, competicoes, adversarios)`.

**Testes novos e atualizados:**

| # | Arquivo | Teste | Espera |
|---|---|---|---|
| 1 | `AdversarioCompeticaoTests` | `Adversario_RejeitaNomeVazio` | `DomainException` |
| 2 | `AdversarioCompeticaoTests` | `Adversario_AplicaTrimNoNome` | `Nome == "Vasco"` para `"  Vasco  "` |
| 3 | `AdversarioCompeticaoTests` | `Competicao_RejeitaNomeVazio` / `Competicao_RejeitaCodigoVazio` | `DomainException` |
| 4 | `AdversarioCompeticaoTests` | `Jogo_RejeitaPontoEmbarqueVazio` | `DomainException` |
| 5 | `AdversarioServiceTests` | `CriarAsync_PersisteAdversario` | lista com 1, response com id/nome |
| 6 | `AdversarioServiceTests` | `CriarAsync_NomeDuplicado_LancaDomainException` (inclui `vasco` × `Vasco`) | mensagem `Já existe um adversário` |
| 7 | `AdversarioServiceTests` | `AtualizarAsync_Renomeia` / `AtualizarAsync_Inexistente_RetornaNull` | nome novo / `null` |
| 8 | `AdversarioServiceTests` | `AtualizarAsync_MesmoNome_NaoEhDuplicidade` | sucesso |
| 9 | `AdversarioServiceTests` | `ExcluirAsync_Ok` / `_NotFound` / `_Conflito` (jogo referencia) | `Ok` / `NotFound` / `Conflito` |
| 10 | `CompeticaoServiceTests` | `CriarAsync_Persiste` / `_NomeDuplicado` / `_CodigoDuplicado` | ok / `DomainException` |
| 11 | `CompeticaoServiceTests` | `AtualizarAsync_Renomeia` / `_Inexistente` / `_MesmoCodigo` | ok / `null` / ok |
| 12 | `CompeticaoServiceTests` | `ExcluirAsync_Ok` / `_Conflito` | `Ok` / `Conflito` |
| 13 | `JogoServiceTests` | `CriarAsync_CompeticaoInexistente_LancaDomainException` | `Competição não encontrada.` |
| 14 | `JogoServiceTests` | `CriarAsync_AdversarioInexistente_LancaDomainException` | `Adversário não encontrado.` |
| 15 | `JogoServiceTests` | `CriarAsync_PersisteJogo` | `CompeticaoCodigo == "BR-26"`, `AdversarioNome == "Vasco"` |
| 16 | `JogoServiceTests` | `AtualizarAsync_AlteraDadosDoJogo` | `AdversarioNome == "Flamengo"` |
| 17 | `ListaOficialServiceTests` | (existentes) | texto com `BR-26` e `Botafogo x Vasco` inalterado |
| 18 | `ConvocacaoServiceTests`, `PagamentoServiceTests`, `ListaOficialServiceTests` | (ajuste de construção: `new Jogo(competicao, adversario, …)`) | 0 falhas |
| 18b | `GrupoTests` | **remover** `Jogo_RejeitaAdversarioVazio` (adversário deixou de ser string; a validação de `PontoEmbarque` fica no teste 4) | 0 falhas |

**Verificações de comando:**

| # | Comando | Espera |
|---|---|---|
| 19 | `dotnet build backend/CaronaAlvinegra.sln` | 0 erros |
| 20 | `dotnet test backend/tests/CaronaAlvinegra.Domain.Tests` | 0 falhas |
| 21 | `npx tsc --noEmit` em `frontend/` | exit 0 |
| 22 | `npm run build` em `frontend/` | exit 0 |
| 23 | `docker compose up -d --build` + `docker compose ps` | `db` healthy, `backend`/`frontend` running (migração aplicada) |
| 24 | `curl -fsS -X POST http://127.0.0.1/api/adversarios -H "Authorization: Bearer <token>" -H "Content-Type: application/json" -d '{"nome":"Vasco"}'` | `201` |
| 25 | `curl -fsS -o /dev/null -w "%{http_code}" -X DELETE http://127.0.0.1/api/adversarios/<id-com-jogo> -H "Authorization: Bearer <token>"` | `409` |

## Migration / Rollback

- **Migração:** `AddAdversariosECompeticoes` cria duas tabelas, converte duas colunas de texto em FKs com backfill e remove as colunas antigas. Aplicada no startup do backend (`db.Database.Migrate()`).
- **Rollback:** `Down` reconstrói `Jogos.Adversario`/`Jogos.CompeticaoCodigo` a partir das tabelas novas e derruba as duas tabelas — **mas perde** renomeações feitas depois da migração (o `Down` copia o nome/código atuais). Para rollback completo, reverter o commit e rodar `dotnet ef database update <migração-anterior>`.
- **Compatibilidade:** `GET /api/jogos` muda de formato (ids + nomes) — o frontend e o Dia do Jogo (Specs 211/212) precisam estar na mesma versão; o deploy é atômico (`docker compose up -d --build`).
