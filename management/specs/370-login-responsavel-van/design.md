# Spec 370: Acessos — login de responsável de van e novos administradores — Design

## Design Approach

Dois perfis sobre o mesmo `IdentityUser` (ASP.NET Core Identity + JWT):

- **Admin** (`Papeis.Admin = "Admin"`): o Jones. Tem acesso a tudo, como hoje, e ganha a tela
  **Acessos** para criar/excluir logins de Admin e de Responsável.
- **Responsável** (`Papeis.Responsavel = "Responsavel"`): login criado pelo Admin e vinculado a
  **um participante** (`ResponsavelVan { UsuarioId, ParticipanteId }`). Em cada jogo, a "van dele"
  é a `VanAlocada` cujo `ResponsavelId` é aquele participante. Ele só vê/opera essa van.

O isolamento é **fechado por padrão** no backend: a política padrão de autorização exige o papel
`Admin` (`DefaultPolicy`), então **todos** os endpoints existentes viram Admin-only sem editá-los.
A allowlist do `Responsavel` tem exatamente 5 rotas:

1. `GET /api/responsavel/jogos` (os jogos em que ele é responsável de van);
2. `GET /api/responsavel/jogos/{jogoId}` (a van dele + pessoas, só id e nome);
3. `GET /api/jogos/{jogoId}/checkins` (check-ins só da van dele);
4. `POST /api/jogos/{jogoId}/checkins/{participanteId}/embarcar/{sentido}`;
5. `POST /api/jogos/{jogoId}/checkins/{participanteId}/desembarcar/{sentido}`.

O JWT carrega `sub`, `email` e uma claim `ClaimTypes.Role` por papel; `MapInboundClaims = false`
mantém as claims exatamente como emitidas. `OnTokenValidated` valida que o usuário ainda existe →
excluir um acesso invalida o token na hora (`401`).

No frontend, a sessão passa a guardar `token`, `perfil` e `usuarioId`. O `Responsavel` só enxerga
`/dia-do-jogo` (rota `*` redireciona para ela, sem nav superior/barra inferior). A tela **Dia do
jogo** continua com os **mesmos endpoints de check-in e a mesma fila offline do PWA**; só o
**carregamento** muda para o responsável (lista de jogos própria + recorte da van, convertido para
as estruturas `Alocacao`/`Participante` já usadas pela página).

```
┌─ BACKEND ─────────────────────────────────────────────────────────────────────────────┐
│ Domain: ResponsavelVan(UsuarioId, ParticipanteId)                                     │
│ Infra:  migration AddResponsavelVan · ResponsavelVanRepository · IdentityUsuarios     │
│         JwtTokenService(claims de papel) · JogoRepository/AlocacaoRepository (+query)  │
│ App:    Papeis · UsuarioService (Acessos) · ResponsavelVanService (van do responsável)│
│         CheckinService (escopo de van para Responsavel) · JogoService.ParaResponse    │
│ API:    DefaultPolicy = Admin · UsuariosController · ResponsavelController ·          │
│         CheckinsController (Admin,Responsavel) · AuthController (perfil no login)     │
│         JwtBearer OnTokenValidated (usuário existe)                                   │
└───────────────────────────────────────────────────────────────────────────────────────┘
                                     │ JSON
                                     ▼
┌─ FRONTEND ────────────────────────────────────────────────────────────────────────────┐
│ sessão: token + perfil + usuarioId (localStorage) · AuthContext expõe perfil/usuarioId │
│ LoginPage: redireciona por perfil · Layout: Responsável sem nav/barra · App: rotas     │
│ DiaDoJogoPage: carrega jogos/van do responsável e reusa render/check-in/fila           │
│ UsuariosPage (/usuarios, "Acessos"): lista + criar + excluir (Admin)                    │
└───────────────────────────────────────────────────────────────────────────────────────┘
```

## Architecture Decisions

**DA-001 — Papéis no ASP.NET Identity, política padrão `Admin`.** O Identity já está configurado
(`IdentityDbContext<IdentityUser>`, tabelas `AspNetRoles`/`AspNetUserRoles` criadas na migração
`AddIdentity`). Basta `.AddRoles<IdentityRole>()` no `AddIdentityCore` — **sem migração de papéis**.
`options.DefaultPolicy` passa a exigir `RequireRole(Papeis.Admin)`: todo `[Authorize]` existente fica
Admin-only automaticamente (seguro por padrão, sem tocar nos ~20 controllers). As exceções usam
`[Authorize(Roles = ...)]`, que substitui a política padrão (não a combina).

**DA-002 — Papéis como constantes em `Application/Papeis.cs`.** Uma única fonte para os nomes
`"Admin"`/`"Responsavel"` (usados por Api, Application, Infrastructure, seeder e JWT). Perfis são
strings sem acento no banco/API/JWT; a UI traduz (`Administrador`/`Responsável`).

**DA-003 — Vínculo do responsável é uma tabela própria (`ResponsaveisVan`).** `UsuarioId` (PK,
string do `AspNetUsers.Id`) → `ParticipanteId` (FK `Participantes`, `ON DELETE CASCADE`, índice
único). Não se altera o tipo do `IdentityUser` (evita trocar `IdentityCore<IdentityUser>` e
mexer em todas as assinaturas do Identity); a entidade `ResponsavelVan` é de domínio e **não** tem
FK para `AspNetUsers` (o domínio não conhece Identity). Um login ↔ um participante (índice único);
um participante pode ser responsável de vans diferentes em jogos diferentes (o vínculo é ao
participante, a van sai da alocação do jogo).

**DA-004 — "A van dele" = `VanAlocada.ResponsavelId == participante vinculado`.** A van já carrega
o responsável (Spec 110). A consulta de jogos do responsável é uma query única
(`Alocacoes.Where(a => a.Vans.Any(v => v.ResponsavelId == participanteId))` → `JogoId` distintos).
Spins não têm responsável e nunca aparecem para o `Responsavel`.

**DA-005 — Allowlist mínima de endpoints para o `Responsavel`.** Em vez de tornar os endpoints
admin "cientes de perfil" (arriscando vazamento de CPF/WhatsApp de `/api/participantes` e de outras
vans), o responsável tem endpoints próprios e enxutos:
`GET /api/responsavel/jogos` (reusa `JogoResponse`), `GET /api/responsavel/jogos/{id}`
(`ResponsavelJogoResponse` com **só** id + nome das pessoas da van) e os check-ins do jogo
(escopo de van no `CheckinService`). O `JogoService.ParaResponse` vira `internal static` para não
duplicar o mapeamento do jogo.

**DA-006 — Check-in compartilha o núcleo, só o escopo muda.** `CheckinService` extrai
`MarcarEmbarqueCoreAsync`/`DesmarcarEmbarqueCoreAsync` (lógica atual: `GarantirAberto`, convocação,
upsert) e ganha variantes `...DoResponsavelAsync`, que validam a van antes de delegar:
`permitidos = ObterParticipantesDaVanAsync(usuarioId, jogoId)`; `null` → `null` (404);
participante fora de `permitidos` → `DomainException("Participante não está na sua van.")`.
`ListarDoResponsavelAsync` filtra a lista de check-ins da van. Admin e Responsável compartilham a
mesma regra (DRY) e a fila offline do PWA continua nos mesmos endpoints.

**DA-007 — Sessão explícita com perfil no login.** `LoginResponse` devolve
`(Token, Perfil, UsuarioId)`; o frontend guarda `perfil` e `usuarioId` junto do token. É mais
simples e testável que decodificar o JWT no frontend. Sessão legada (token sem perfil) é
descartada no load — os tokens antigos não têm claim de papel e dariam `403` em tudo. `clearToken`
limpa as três chaves (também no `401` do interceptor).

**DA-008 — Revogação imediata na exclusão (`OnTokenValidated`).** O JWT é stateless (480 min);
para que excluir um acesso realmente corte o acesso, `AddJwtBearer` ganha `OnTokenValidated` que
consulta `UserManager<IdentityUser>.FindByIdAsync(sub)` e chama `context.Fail("Usuário não existe mais.")`
quando o usuário sumiu. Custo: 1 consulta por requisição autenticada (escala do projeto: 1 punhado
de usuários). `MapInboundClaims = false` fixa o formato das claims (`sub`, `email`,
`ClaimTypes.Role`), eliminando a tradução implícita do handler.

**DA-009 — Regras de gestão de acessos no `UsuarioService` (Application).** Validações de negócio
(e-mail, perfil, senha ≥ 6, participante obrigatório/existente/único, auto-exclusão, último admin)
ficam no `UsuarioService`, com mensagens exatas; as operações de Identity ficam atrás de
`IUsuariosIdentity` (implementação `IdentityUsuarios` na Infrastructure, usando
`UserManager`/`RoleManager`). Compensação: se a atribuição de papel ou do vínculo falhar depois de
`CriarAsync`, o usuário criado é excluído (`ExcluirAsync`) e o erro é relançado.

**DA-010 — Tela Acessos reaproveita o design system; seletor de responsável em modal.** Lista em
`TabelaRolavel`, formulário com `.formulario`, estados `.carregando`/`.erro`/`.vazio`, e a seleção
de participante é um campo compacto (`.campo-seletor`) que abre um **modal** no padrão do
`ModalPreLista` com `CampoBusca` + `useBusca` + lista rolável `.escolher-lista` (limite de 40
resultados, rota em `.selo.selo-rota`), filtrando no cliente. `CampoBusca` ganha a prop opcional
`autoFocus`. O CSS novo é só o bloco `Acessos: seletor de participante` em `index.css`; o ícone
`acessos` em `Icone.tsx` é SVG inline.

**DA-011 — Dia do Jogo do responsável reusa a página existente.** O `DiaDoJogoPage` só troca a
origem dos dados (lista de jogos + recorte da van → estruturas `Alocacao`/`Participante` já
renderizadas). Marcar/desmarcar, PWA offline, contadores, selo `Finalizado` e desabilitados
continuam exatamente como estão; o botão `Finalizar jogo` é o único elemento escondido para o
responsável.

## Component / Module Breakdown

### `backend/src/CaronaAlvinegra.Application/Papeis.cs` (novo)

```csharp
namespace CaronaAlvinegra.Application;

public static class Papeis
{
    public const string Admin = "Admin";
    public const string Responsavel = "Responsavel";
    public const string AdminOuResponsavel = Admin + "," + Responsavel;
}
```

### `backend/src/CaronaAlvinegra.Domain/Entities/ResponsavelVan.cs` (novo)

```csharp
using CaronaAlvinegra.Domain.Exceptions;

namespace CaronaAlvinegra.Domain.Entities;

public class ResponsavelVan
{
    public string UsuarioId { get; private set; } = string.Empty;
    public Guid ParticipanteId { get; private set; }
    public Participante Participante { get; private set; } = null!;

    private ResponsavelVan() { }

    public ResponsavelVan(string usuarioId, Guid participanteId)
    {
        if (string.IsNullOrWhiteSpace(usuarioId))
            throw new DomainException("Usuário é obrigatório.");

        if (participanteId == Guid.Empty)
            throw new DomainException("Participante é obrigatório.");

        UsuarioId = usuarioId.Trim();
        ParticipanteId = participanteId;
    }
}
```

### `backend/src/CaronaAlvinegra.Infrastructure/Data/Configurations/ResponsavelVanConfiguration.cs` (novo)

```csharp
using CaronaAlvinegra.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CaronaAlvinegra.Infrastructure.Data.Configurations;

public class ResponsavelVanConfiguration : IEntityTypeConfiguration<ResponsavelVan>
{
    public void Configure(EntityTypeBuilder<ResponsavelVan> builder)
    {
        builder.ToTable("ResponsaveisVan");
        builder.HasKey(r => r.UsuarioId);
        builder.Property(r => r.UsuarioId).IsRequired();

        builder.HasOne(r => r.Participante)
            .WithMany()
            .HasForeignKey(r => r.ParticipanteId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(r => r.ParticipanteId).IsUnique();
    }
}
```

### `backend/src/CaronaAlvinegra.Infrastructure/Data/ApplicationDbContext.cs` (modificado)

```csharp
public DbSet<ResponsavelVan> ResponsaveisVan => Set<ResponsavelVan>();
```

### `backend/src/CaronaAlvinegra.Infrastructure/Migrations/<ts>_AddResponsavelVan.cs` (novo, gerado)

Gerada com `dotnet ef migrations add AddResponsavelVan` (prefixo da **L1**). Up:

```csharp
migrationBuilder.CreateTable(
    name: "ResponsaveisVan",
    columns: table => new
    {
        UsuarioId = table.Column<string>(type: "text", nullable: false),
        ParticipanteId = table.Column<Guid>(type: "uuid", nullable: false)
    },
    constraints: table =>
    {
        table.PrimaryKey("PK_ResponsaveisVan", x => x.UsuarioId);
        table.ForeignKey(
            name: "FK_ResponsaveisVan_Participantes_ParticipanteId",
            column: x => x.ParticipanteId,
            principalTable: "Participantes",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);
    });

migrationBuilder.CreateIndex(
    name: "IX_ResponsaveisVan_ParticipanteId",
    table: "ResponsaveisVan",
    column: "ParticipanteId",
    unique: true);
```

Down: `migrationBuilder.DropTable(name: "ResponsaveisVan");`. `.Designer.cs` e
`ApplicationDbContextModelSnapshot.cs` no mesmo commit. Sem `Sql(...)`.

### `backend/src/CaronaAlvinegra.Application/Dtos/UsuarioDtos.cs` (novo)

```csharp
namespace CaronaAlvinegra.Application.Dtos;

public record UsuarioResponse(
    string Id,
    string Email,
    string Perfil,
    Guid? ParticipanteId,
    string? ParticipanteNome);

public record CriarUsuarioRequest(
    string Email,
    string Senha,
    string Perfil,
    Guid? ParticipanteId);

public record UsuarioIdentity(
    string Id,
    string Email,
    IList<string> Papeis);
```

### `backend/src/CaronaAlvinegra.Application/Interfaces/IUsuariosIdentity.cs` (novo)

```csharp
using CaronaAlvinegra.Application.Dtos;

namespace CaronaAlvinegra.Application.Interfaces;

public interface IUsuariosIdentity
{
    Task<bool> EmailExisteAsync(string email);
    Task<string> CriarAsync(string email, string senha);
    Task AdicionarPapelAsync(string usuarioId, string papel);
    Task<UsuarioIdentity?> ObterAsync(string usuarioId);
    Task<List<UsuarioIdentity>> ListarAsync();
    Task<int> ContarAdminsAsync();
    Task ExcluirAsync(string usuarioId);
}
```

### `backend/src/CaronaAlvinegra.Infrastructure/Services/IdentityUsuarios.cs` (novo)

```csharp
using CaronaAlvinegra.Application;
using CaronaAlvinegra.Application.Dtos;
using CaronaAlvinegra.Application.Interfaces;
using CaronaAlvinegra.Domain.Exceptions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace CaronaAlvinegra.Infrastructure.Services;

public class IdentityUsuarios : IUsuariosIdentity
{
    private readonly UserManager<IdentityUser> _users;

    public IdentityUsuarios(UserManager<IdentityUser> users)
    {
        _users = users;
    }

    public async Task<bool> EmailExisteAsync(string email) =>
        await _users.FindByEmailAsync(email) is not null;

    public async Task<string> CriarAsync(string email, string senha)
    {
        var user = new IdentityUser { UserName = email, Email = email };
        var resultado = await _users.CreateAsync(user, senha);

        if (resultado.Succeeded)
            return user.Id;

        if (resultado.Errors.Any(e => e.Code is "DuplicateUserName" or "DuplicateEmail"))
            throw new DomainException("E-mail já cadastrado.");

        if (resultado.Errors.Any(e => e.Code.StartsWith("Password", StringComparison.Ordinal)))
            throw new DomainException("A senha deve ter ao menos 6 caracteres.");

        throw new DomainException(resultado.Errors.First().Description);
    }

    public async Task AdicionarPapelAsync(string usuarioId, string papel)
    {
        var user = await _users.FindByIdAsync(usuarioId)
            ?? throw new DomainException("Usuário não encontrado.");

        var resultado = await _users.AddToRoleAsync(user, papel);

        if (!resultado.Succeeded)
            throw new DomainException(resultado.Errors.First().Description);
    }

    public async Task<UsuarioIdentity?> ObterAsync(string usuarioId)
    {
        var user = await _users.FindByIdAsync(usuarioId);

        if (user is null)
            return null;

        return new UsuarioIdentity(user.Id, user.Email ?? string.Empty, (await _users.GetRolesAsync(user)).ToList());
    }

    public async Task<List<UsuarioIdentity>> ListarAsync()
    {
        var resultado = new List<UsuarioIdentity>();

        foreach (var user in await _users.Users.ToListAsync())
            resultado.Add(new UsuarioIdentity(user.Id, user.Email ?? string.Empty, (await _users.GetRolesAsync(user)).ToList()));

        return resultado;
    }

    public async Task<int> ContarAdminsAsync() =>
        (await _users.GetUsersInRoleAsync(Papeis.Admin)).Count;

    public async Task ExcluirAsync(string usuarioId)
    {
        var user = await _users.FindByIdAsync(usuarioId);

        if (user is null)
            return;

        var resultado = await _users.DeleteAsync(user);

        if (!resultado.Succeeded)
            throw new DomainException(resultado.Errors.First().Description);
    }
}
```

### `backend/src/CaronaAlvinegra.Application/Interfaces/IResponsavelVanRepository.cs` (novo)

```csharp
using CaronaAlvinegra.Domain.Entities;

namespace CaronaAlvinegra.Application.Interfaces;

public interface IResponsavelVanRepository
{
    Task<Guid?> GetParticipanteIdByUsuarioAsync(string usuarioId);
    Task<ResponsavelVan?> GetByUsuarioAsync(string usuarioId);
    Task<List<ResponsavelVan>> GetAllAsync();
    Task<bool> ExistePorParticipanteAsync(Guid participanteId);
    Task AddAsync(ResponsavelVan responsavelVan);
    void Remove(ResponsavelVan responsavelVan);
    Task SaveChangesAsync();
}
```

### `backend/src/CaronaAlvinegra.Infrastructure/Repositories/ResponsavelVanRepository.cs` (novo)

```csharp
using CaronaAlvinegra.Application.Interfaces;
using CaronaAlvinegra.Domain.Entities;
using CaronaAlvinegra.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace CaronaAlvinegra.Infrastructure.Repositories;

public class ResponsavelVanRepository : IResponsavelVanRepository
{
    private readonly ApplicationDbContext _context;

    public ResponsavelVanRepository(ApplicationDbContext context)
    {
        _context = context;
    }

    public Task<Guid?> GetParticipanteIdByUsuarioAsync(string usuarioId) =>
        _context.ResponsaveisVan
            .Where(r => r.UsuarioId == usuarioId)
            .Select(r => (Guid?)r.ParticipanteId)
            .FirstOrDefaultAsync();

    public Task<ResponsavelVan?> GetByUsuarioAsync(string usuarioId) =>
        _context.ResponsaveisVan.FirstOrDefaultAsync(r => r.UsuarioId == usuarioId);

    public Task<List<ResponsavelVan>> GetAllAsync() =>
        _context.ResponsaveisVan.ToListAsync();

    public Task<bool> ExistePorParticipanteAsync(Guid participanteId) =>
        _context.ResponsaveisVan.AnyAsync(r => r.ParticipanteId == participanteId);

    public async Task AddAsync(ResponsavelVan responsavelVan) =>
        await _context.ResponsaveisVan.AddAsync(responsavelVan);

    public void Remove(ResponsavelVan responsavelVan) =>
        _context.ResponsaveisVan.Remove(responsavelVan);

    public Task SaveChangesAsync() => _context.SaveChangesAsync();
}
```

### `backend/src/CaronaAlvinegra.Application/Services/UsuarioService.cs` (novo)

```csharp
using System.Net.Mail;
using CaronaAlvinegra.Application.Dtos;
using CaronaAlvinegra.Application.Interfaces;
using CaronaAlvinegra.Domain.Entities;
using CaronaAlvinegra.Domain.Exceptions;

namespace CaronaAlvinegra.Application.Services;

public class UsuarioService
{
    private readonly IUsuariosIdentity _identity;
    private readonly IResponsavelVanRepository _responsaveis;
    private readonly IParticipanteRepository _participantes;

    public UsuarioService(
        IUsuariosIdentity identity,
        IResponsavelVanRepository responsaveis,
        IParticipanteRepository participantes)
    {
        _identity = identity;
        _responsaveis = responsaveis;
        _participantes = participantes;
    }

    public async Task<List<UsuarioResponse>> ListarAsync()
    {
        var usuarios = await _identity.ListarAsync();
        var vinculos = await _responsaveis.GetAllAsync();
        var ids = vinculos.Select(v => v.ParticipanteId).ToList();
        var participantes = ids.Count == 0
            ? new List<Participante>()
            : await _participantes.GetByIdsAsync(ids);
        var nomes = participantes.ToDictionary(p => p.Id, p => p.Nome);
        var porUsuario = vinculos.ToDictionary(v => v.UsuarioId, v => v.ParticipanteId);

        var resultado = new List<UsuarioResponse>();

        foreach (var usuario in usuarios)
        {
            var perfil = usuario.Papeis.Contains(Papeis.Admin)
                ? Papeis.Admin
                : usuario.Papeis.Contains(Papeis.Responsavel) ? Papeis.Responsavel : null;

            if (perfil is null)
                continue;

            Guid? participanteId = null;
            string? participanteNome = null;

            if (perfil == Papeis.Responsavel &&
                porUsuario.TryGetValue(usuario.Id, out var vinculado) &&
                nomes.TryGetValue(vinculado, out var nome))
            {
                participanteId = vinculado;
                participanteNome = nome;
            }

            resultado.Add(new UsuarioResponse(usuario.Id, usuario.Email, perfil, participanteId, participanteNome));
        }

        return resultado.OrderBy(u => u.Email, StringComparer.OrdinalIgnoreCase).ToList();
    }

    public async Task<UsuarioResponse> CriarAsync(CriarUsuarioRequest request)
    {
        var email = (request.Email ?? string.Empty).Trim();

        if (email.Length == 0 || !MailAddress.TryCreate(email, out _))
            throw new DomainException("Informe um e-mail válido.");

        if (request.Perfil != Papeis.Admin && request.Perfil != Papeis.Responsavel)
            throw new DomainException("Perfil inválido.");

        if ((request.Senha ?? string.Empty).Length < 6)
            throw new DomainException("A senha deve ter ao menos 6 caracteres.");

        Participante? participante = null;

        if (request.Perfil == Papeis.Responsavel)
        {
            if (request.ParticipanteId is null)
                throw new DomainException("Selecione o participante responsável.");

            participante = await _participantes.GetByIdAsync(request.ParticipanteId.Value)
                ?? throw new DomainException("Participante não encontrado.");

            if (await _responsaveis.ExistePorParticipanteAsync(participante.Id))
                throw new DomainException("Este participante já possui um acesso.");
        }

        if (await _identity.EmailExisteAsync(email))
            throw new DomainException("E-mail já cadastrado.");

        var usuarioId = await _identity.CriarAsync(email, request.Senha!);

        try
        {
            await _identity.AdicionarPapelAsync(usuarioId, request.Perfil);

            if (request.Perfil == Papeis.Responsavel)
            {
                await _responsaveis.AddAsync(new ResponsavelVan(usuarioId, participante!.Id));
                await _responsaveis.SaveChangesAsync();
            }
        }
        catch
        {
            await _identity.ExcluirAsync(usuarioId);
            throw;
        }

        return new UsuarioResponse(
            usuarioId,
            email,
            request.Perfil,
            request.Perfil == Papeis.Responsavel ? participante!.Id : null,
            request.Perfil == Papeis.Responsavel ? participante!.Nome : null);
    }

    public async Task<bool> ExcluirAsync(string usuarioId, string usuarioAtualId)
    {
        var usuario = await _identity.ObterAsync(usuarioId);

        if (usuario is null)
            return false;

        if (usuarioId == usuarioAtualId)
            throw new DomainException("Não é possível excluir o próprio usuário.");

        if (usuario.Papeis.Contains(Papeis.Admin) && await _identity.ContarAdminsAsync() <= 1)
            throw new DomainException("Não é possível excluir o último administrador.");

        var vinculo = await _responsaveis.GetByUsuarioAsync(usuarioId);

        if (vinculo is not null)
        {
            _responsaveis.Remove(vinculo);
            await _responsaveis.SaveChangesAsync();
        }

        await _identity.ExcluirAsync(usuarioId);
        return true;
    }
}
```

### `backend/src/CaronaAlvinegra.Api/Controllers/UsuariosController.cs` (novo)

```csharp
using CaronaAlvinegra.Api.Extensions;
using CaronaAlvinegra.Application.Dtos;
using CaronaAlvinegra.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CaronaAlvinegra.Api.Controllers;

[ApiController]
[Route("api/usuarios")]
[Authorize]
public class UsuariosController : ControllerBase
{
    private readonly UsuarioService _service;

    public UsuariosController(UsuarioService service)
    {
        _service = service;
    }

    [HttpGet]
    public async Task<ActionResult<List<UsuarioResponse>>> Listar()
    {
        return Ok(await _service.ListarAsync());
    }

    [HttpPost]
    public async Task<ActionResult<UsuarioResponse>> Criar(CriarUsuarioRequest request)
    {
        var usuario = await _service.CriarAsync(request);
        return StatusCode(StatusCodes.Status201Created, usuario);
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> Excluir(string id)
    {
        var excluiu = await _service.ExcluirAsync(id, User.UsuarioId());
        return excluiu ? NoContent() : NotFound();
    }
}
```

### `backend/src/CaronaAlvinegra.Application/Dtos/ResponsavelDtos.cs` (novo)

```csharp
using CaronaAlvinegra.Domain.Enums;

namespace CaronaAlvinegra.Application.Dtos;

public record ResponsavelPessoaResponse(Guid ParticipanteId, string Nome);

public record ResponsavelJogoResponse(
    Guid JogoId,
    Guid VanId,
    Rota Rota,
    Guid ResponsavelParticipanteId,
    bool Finalizado,
    List<ResponsavelPessoaResponse> Pessoas);
```

### `backend/src/CaronaAlvinegra.Application/Interfaces/IAlocacaoRepository.cs` / `AlocacaoRepository.cs` (modificados)

```csharp
// interface
Task<List<Guid>> GetJogoIdsPorResponsavelAsync(Guid participanteId);
```

```csharp
// implementação
public Task<List<Guid>> GetJogoIdsPorResponsavelAsync(Guid participanteId) =>
    _context.Alocacoes
        .Where(a => a.Vans.Any(v => v.ResponsavelId == participanteId))
        .Select(a => a.JogoId)
        .Distinct()
        .ToListAsync();
```

### `backend/src/CaronaAlvinegra.Application/Services/JogoService.cs` (modificado — 1 linha)

`private static JogoResponse ParaResponse(...)` → `internal static JogoResponse ParaResponse(...)`.

### `backend/src/CaronaAlvinegra.Application/Services/ResponsavelVanService.cs` (novo)

```csharp
using System.Globalization;
using CaronaAlvinegra.Application.Dtos;
using CaronaAlvinegra.Application.Interfaces;
using CaronaAlvinegra.Domain.Entities;

namespace CaronaAlvinegra.Application.Services;

public class ResponsavelVanService
{
    private static readonly StringComparer ComparadorNome =
        StringComparer.Create(CultureInfo.GetCultureInfo("pt-BR"), ignoreCase: true);

    private readonly IResponsavelVanRepository _responsaveis;
    private readonly IJogoRepository _jogos;
    private readonly IAlocacaoRepository _alocacoes;
    private readonly IParticipanteRepository _participantes;

    public ResponsavelVanService(
        IResponsavelVanRepository responsaveis,
        IJogoRepository jogos,
        IAlocacaoRepository alocacoes,
        IParticipanteRepository participantes)
    {
        _responsaveis = responsaveis;
        _jogos = jogos;
        _alocacoes = alocacoes;
        _participantes = participantes;
    }

    public async Task<List<JogoResponse>> ListarJogosAsync(string usuarioId)
    {
        var participanteId = await _responsaveis.GetParticipanteIdByUsuarioAsync(usuarioId);

        if (participanteId is null)
            return new List<JogoResponse>();

        var jogoIds = (await _alocacoes.GetJogoIdsPorResponsavelAsync(participanteId.Value)).ToHashSet();

        return (await _jogos.GetAllAsync())
            .Where(jogo => jogoIds.Contains(jogo.Id))
            .Select(jogo => JogoService.ParaResponse(jogo, jogo.Competicao, jogo.Adversario))
            .ToList();
    }

    public async Task<ResponsavelJogoResponse?> ObterJogoAsync(string usuarioId, Guid jogoId)
    {
        var (alocacao, van) = await ObterVanAsync(usuarioId, jogoId);

        if (alocacao is null || van is null)
            return null;

        var jogo = await _jogos.GetByIdAsync(jogoId);

        if (jogo is null)
            return null;

        var participantes = await _participantes.GetByIdsAsync(van.ParticipanteIds);
        var pessoas = participantes
            .OrderBy(p => p.Nome, ComparadorNome)
            .Select(p => new ResponsavelPessoaResponse(p.Id, p.Nome))
            .ToList();

        return new ResponsavelJogoResponse(
            jogo.Id,
            van.Id,
            alocacao.Rota,
            van.ResponsavelId,
            jogo.Finalizado,
            pessoas);
    }

    public async Task<List<Guid>?> ObterParticipantesDaVanAsync(string usuarioId, Guid jogoId)
    {
        var (_, van) = await ObterVanAsync(usuarioId, jogoId);
        return van?.ParticipanteIds.ToList();
    }

    private async Task<(Alocacao? alocacao, VanAlocada? van)> ObterVanAsync(string usuarioId, Guid jogoId)
    {
        var participanteId = await _responsaveis.GetParticipanteIdByUsuarioAsync(usuarioId);

        if (participanteId is null)
            return (null, null);

        if (await _jogos.GetByIdAsync(jogoId) is null)
            return (null, null);

        var alocacoes = await _alocacoes.GetByJogoAsync(jogoId);

        foreach (var alocacao in alocacoes)
        {
            var van = alocacao.Vans.FirstOrDefault(v => v.ResponsavelId == participanteId.Value);

            if (van is not null)
                return (alocacao, van);
        }

        return (null, null);
    }
}
```

### `backend/src/CaronaAlvinegra.Api/Controllers/ResponsavelController.cs` (novo)

```csharp
using CaronaAlvinegra.Api.Extensions;
using CaronaAlvinegra.Application;
using CaronaAlvinegra.Application.Dtos;
using CaronaAlvinegra.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CaronaAlvinegra.Api.Controllers;

[ApiController]
[Route("api/responsavel")]
[Authorize(Roles = Papeis.Responsavel)]
public class ResponsavelController : ControllerBase
{
    private readonly ResponsavelVanService _service;

    public ResponsavelController(ResponsavelVanService service)
    {
        _service = service;
    }

    [HttpGet("jogos")]
    public async Task<ActionResult<List<JogoResponse>>> ListarJogos()
    {
        return Ok(await _service.ListarJogosAsync(User.UsuarioId()));
    }

    [HttpGet("jogos/{jogoId:guid}")]
    public async Task<ActionResult<ResponsavelJogoResponse>> ObterJogo(Guid jogoId)
    {
        var jogo = await _service.ObterJogoAsync(User.UsuarioId(), jogoId);
        return jogo is null ? NotFound() : Ok(jogo);
    }
}
```

### `backend/src/CaronaAlvinegra.Api/Controllers/CheckinsController.cs` (modificado)

> Usings novos no `CheckinsController.cs`: `CaronaAlvinegra.Application` (para `Papeis`) e
> `CaronaAlvinegra.Api.Extensions` (para `User.UsuarioId()`).

```csharp
[ApiController]
[Route("api/jogos/{jogoId}/checkins")]
[Authorize(Roles = Papeis.AdminOuResponsavel)]
public class CheckinsController : ControllerBase
{
    private readonly CheckinService _service;

    public CheckinsController(CheckinService service)
    {
        _service = service;
    }

    private bool SomenteResponsavel =>
        User.IsInRole(Papeis.Responsavel) && !User.IsInRole(Papeis.Admin);

    [HttpGet]
    public async Task<ActionResult<List<CheckinResponse>>> Listar(Guid jogoId)
    {
        var resultado = SomenteResponsavel
            ? await _service.ListarDoResponsavelAsync(jogoId, User.UsuarioId())
            : await _service.ListarAsync(jogoId);

        return resultado is null ? NotFound() : Ok(resultado);
    }

    [HttpPost("{participanteId}/embarcar/{sentido}")]
    public async Task<ActionResult<CheckinResponse>> Embarcar(
        Guid jogoId, Guid participanteId, SentidoEmbarque sentido)
    {
        var resultado = SomenteResponsavel
            ? await _service.MarcarEmbarqueDoResponsavelAsync(jogoId, User.UsuarioId(), participanteId, sentido)
            : await _service.MarcarEmbarqueAsync(jogoId, participanteId, sentido);

        return resultado is null ? NotFound() : Ok(resultado);
    }

    [HttpPost("{participanteId}/desembarcar/{sentido}")]
    public async Task<ActionResult<CheckinResponse>> Desembarcar(
        Guid jogoId, Guid participanteId, SentidoEmbarque sentido)
    {
        var resultado = SomenteResponsavel
            ? await _service.DesmarcarEmbarqueDoResponsavelAsync(jogoId, User.UsuarioId(), participanteId, sentido)
            : await _service.DesmarcarEmbarqueAsync(jogoId, participanteId, sentido);

        return resultado is null ? NotFound() : Ok(resultado);
    }
}
```

### `backend/src/CaronaAlvinegra.Application/Services/CheckinService.cs` (modificado)

Construtor ganha `ResponsavelVanService responsavelVan` como último parâmetro (campo
`_responsavelVan`). Corpos atuais de `MarcarEmbarqueAsync`/`DesmarcarEmbarqueAsync` viram
`MarcarEmbarqueCoreAsync`/`DesmarcarEmbarqueCoreAsync` (idênticos). Adições:

```csharp
public Task<CheckinResponse?> MarcarEmbarqueAsync(
    Guid jogoId, Guid participanteId, SentidoEmbarque sentido) =>
    MarcarEmbarqueCoreAsync(jogoId, participanteId, sentido);

public Task<CheckinResponse?> DesmarcarEmbarqueAsync(
    Guid jogoId, Guid participanteId, SentidoEmbarque sentido) =>
    DesmarcarEmbarqueCoreAsync(jogoId, participanteId, sentido);

public async Task<List<CheckinResponse>?> ListarDoResponsavelAsync(Guid jogoId, string usuarioId)
{
    var permitidos = await _responsavelVan.ObterParticipantesDaVanAsync(usuarioId, jogoId);

    if (permitidos is null)
        return null;

    var ids = permitidos.ToHashSet();
    var checkins = await _checkins.GetByJogoAsync(jogoId);

    return checkins
        .Where(c => ids.Contains(c.ParticipanteId))
        .OrderBy(c => c.ParticipanteId)
        .Select(ParaResponse)
        .ToList();
}

public async Task<CheckinResponse?> MarcarEmbarqueDoResponsavelAsync(
    Guid jogoId, string usuarioId, Guid participanteId, SentidoEmbarque sentido)
{
    var permitidos = await _responsavelVan.ObterParticipantesDaVanAsync(usuarioId, jogoId);

    if (permitidos is null)
        return null;

    if (!permitidos.Contains(participanteId))
        throw new DomainException("Participante não está na sua van.");

    return await MarcarEmbarqueCoreAsync(jogoId, participanteId, sentido);
}

public async Task<CheckinResponse?> DesmarcarEmbarqueDoResponsavelAsync(
    Guid jogoId, string usuarioId, Guid participanteId, SentidoEmbarque sentido)
{
    var permitidos = await _responsavelVan.ObterParticipantesDaVanAsync(usuarioId, jogoId);

    if (permitidos is null)
        return null;

    if (!permitidos.Contains(participanteId))
        throw new DomainException("Participante não está na sua van.");

    return await DesmarcarEmbarqueCoreAsync(jogoId, participanteId, sentido);
}
```

### `backend/src/CaronaAlvinegra.Infrastructure/Services/JwtTokenService.cs` (modificado)

```csharp
public string GenerateToken(IdentityUser user, IEnumerable<string> papeis)
{
    var key = _configuration["Jwt:Key"]
        ?? throw new InvalidOperationException(
            "Jwt:Key não configurada. Defina Jwt:Key (appsettings.Development.json) ou a variável de ambiente Jwt__Key.");

    var claims = new List<Claim>
    {
        new(JwtRegisteredClaimNames.Sub, user.Id),
        new(JwtRegisteredClaimNames.Email, user.Email ?? string.Empty)
    };

    claims.AddRange(papeis.Select(papel => new Claim(ClaimTypes.Role, papel)));

    // ... resto igual: signingKey, credentials, expiração e WriteToken ...
}
```

### `backend/src/CaronaAlvinegra.Api/Contracts/LoginResponse.cs` (modificado)

```csharp
public record LoginResponse(string Token, string Perfil, string UsuarioId);
```

### `backend/src/CaronaAlvinegra.Api/Controllers/AuthController.cs` (modificado)

> Usings novos no `AuthController.cs`: `CaronaAlvinegra.Application` (para `Papeis`).

```csharp
[HttpPost("login")]
public async Task<IActionResult> Login(LoginRequest request)
{
    var user = await _userManager.FindByEmailAsync(request.Email);

    if (user is null || !await _userManager.CheckPasswordAsync(user, request.Password))
        return Unauthorized();

    var papeis = await _userManager.GetRolesAsync(user);

    if (papeis.Count == 0)
        return StatusCode(StatusCodes.Status403Forbidden, new { message = "Usuário sem perfil de acesso." });

    var perfil = papeis.Contains(Papeis.Admin) ? Papeis.Admin : Papeis.Responsavel;
    var token = _jwtTokenService.GenerateToken(user, papeis);

    return Ok(new LoginResponse(token, perfil, user.Id));
}
```

### `backend/src/CaronaAlvinegra.Api/Extensions/ClaimsPrincipalExtensions.cs` (novo)

```csharp
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

namespace CaronaAlvinegra.Api.Extensions;

public static class ClaimsPrincipalExtensions
{
    public static string UsuarioId(this ClaimsPrincipal principal) =>
        principal.FindFirstValue(JwtRegisteredClaimNames.Sub) ?? string.Empty;
}
```

### `backend/src/CaronaAlvinegra.Api/AdminSeeder.cs` (modificado)

> Usings novos no `AdminSeeder.cs`: `CaronaAlvinegra.Application` (para `Papeis`).

```csharp
public static async Task SeedAdminUserAsync(this IServiceProvider services)
{
    using var scope = services.CreateScope();
    var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger(nameof(AdminSeeder));
    var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();

    foreach (var papel in new[] { Papeis.Admin, Papeis.Responsavel })
    {
        if (await roleManager.RoleExistsAsync(papel))
            continue;

        var criacao = await roleManager.CreateAsync(new IdentityRole(papel));

        if (!criacao.Succeeded)
            logger.LogError(
                "Falha ao criar o papel {Papel}: {Errors}",
                papel,
                string.Join("; ", criacao.Errors.Select(error => error.Description)));
    }

    var configuration = scope.ServiceProvider.GetRequiredService<IConfiguration>();
    var email = configuration["SeedAdmin:Email"];
    var password = configuration["SeedAdmin:Password"];

    if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        return;

    var userManager = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
    var user = await userManager.FindByEmailAsync(email);

    if (user is null)
    {
        user = new IdentityUser { UserName = email, Email = email };
        var criacao = await userManager.CreateAsync(user, password);

        if (!criacao.Succeeded)
        {
            logger.LogError(
                "Falha ao semear o usuário admin {Email}: {Errors}",
                email,
                string.Join("; ", criacao.Errors.Select(error => error.Description)));
            return;
        }
    }

    if (await userManager.IsInRoleAsync(user, Papeis.Admin))
        return;

    var atribuicao = await userManager.AddToRoleAsync(user, Papeis.Admin);

    if (!atribuicao.Succeeded)
        logger.LogError(
            "Falha ao atribuir o papel Admin a {Email}: {Errors}",
            email,
            string.Join("; ", atribuicao.Errors.Select(error => error.Description)));
}
```

### `backend/src/CaronaAlvinegra.Api/Program.cs` (modificado)

```csharp
builder.Services.AddIdentityCore<IdentityUser>(options =>
    {
        options.Password.RequiredLength = 6;
        options.Password.RequireNonAlphanumeric = false;
        options.Password.RequireUppercase = false;
        options.Password.RequireLowercase = false;
        options.Password.RequireDigit = false;
    })
    .AddRoles<IdentityRole>()
    .AddEntityFrameworkStores<ApplicationDbContext>();

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = builder.Configuration["Jwt:Issuer"],
            ValidAudience = builder.Configuration["Jwt:Audience"],
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey))
        };
        options.Events = new JwtBearerEvents
        {
            OnTokenValidated = async context =>
            {
                var usuarioId = context.Principal?.FindFirstValue(JwtRegisteredClaimNames.Sub);
                var users = context.HttpContext.RequestServices
                    .GetRequiredService<UserManager<IdentityUser>>();

                if (string.IsNullOrWhiteSpace(usuarioId) ||
                    await users.FindByIdAsync(usuarioId) is null)
                {
                    context.Fail("Usuário não existe mais.");
                }
            }
        };
    });

builder.Services.AddAuthorization(options =>
{
    options.DefaultPolicy = new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .RequireRole(Papeis.Admin)
        .Build();
});

builder.Services.AddScoped<IResponsavelVanRepository, ResponsavelVanRepository>();
builder.Services.AddScoped<IUsuariosIdentity, IdentityUsuarios>();
builder.Services.AddScoped<UsuarioService>();
builder.Services.AddScoped<ResponsavelVanService>();
```

> Usings novos no `Program.cs`: `System.IdentityModel.Tokens.Jwt`, `System.Security.Claims`,
> `Microsoft.AspNetCore.Authentication.JwtBearer` (já presente), `Microsoft.AspNetCore.Authorization`,
> `CaronaAlvinegra.Application`, `CaronaAlvinegra.Application.Interfaces`,
> `CaronaAlvinegra.Infrastructure.Repositories`, `CaronaAlvinegra.Infrastructure.Services`. O bloco
> `AddAuthorization(options => ...)` **substitui** a linha atual `builder.Services.AddAuthorization();`.
>
> `app.MapControllers()` deixa de usar `.RequireAuthorization()`: `RequireAuthorization()` sem
> parâmetros aplicaria a política padrão (`Admin`) também por endpoint, anulando os
> `[Authorize(Roles = ...)]` do responsável e de check-ins. Todos os controllers já têm
> `[Authorize]`/`[Authorize(Roles = ...)]` (ou `[AllowAnonymous]` no login), então a política padrão
> continua valendo por atributo. `options.Password.RequireLowercase = false` mantém a política do
> Spec 30 (só mínimo de 6 caracteres, sem regras complexas).

### `frontend/src/types/index.ts` (modificado)

```ts
export type Perfil = 'Admin' | 'Responsavel';

export interface LoginResponse {
  token: string;
  perfil: Perfil;
  usuarioId: string;
}

export interface Usuario {
  id: string;
  email: string;
  perfil: Perfil;
  participanteId: string | null;
  participanteNome: string | null;
}

export interface CriarUsuarioRequest {
  email: string;
  senha: string;
  perfil: Perfil;
  participanteId: string | null;
}

export interface ResponsavelPessoa {
  participanteId: string;
  nome: string;
}

export interface ResponsavelJogo {
  jogoId: string;
  vanId: string;
  rota: Rota;
  responsavelParticipanteId: string;
  finalizado: boolean;
  pessoas: ResponsavelPessoa[];
}
```

### `frontend/src/api/client.ts` (modificado)

```ts
const TOKEN_KEY = 'carona.token';
const PERFIL_KEY = 'carona.perfil';
const USUARIO_ID_KEY = 'carona.usuarioId';

export function getPerfil(): string | null {
  return localStorage.getItem(PERFIL_KEY);
}

export function getUsuarioId(): string | null {
  return localStorage.getItem(USUARIO_ID_KEY);
}

export function salvarSessao(token: string, perfil: string, usuarioId: string): void {
  localStorage.setItem(TOKEN_KEY, token);
  localStorage.setItem(PERFIL_KEY, perfil);
  localStorage.setItem(USUARIO_ID_KEY, usuarioId);
}

export function clearToken(): void {
  localStorage.removeItem(TOKEN_KEY);
  localStorage.removeItem(PERFIL_KEY);
  localStorage.removeItem(USUARIO_ID_KEY);
}

export function obterResponsavelJogos(): Promise<Jogo[]> {
  return api.get<Jogo[]>('/api/responsavel/jogos').then((response) => response.data);
}

export function obterResponsavelJogo(jogoId: string): Promise<ResponsavelJogo> {
  return api
    .get<ResponsavelJogo>(`/api/responsavel/jogos/${jogoId}`)
    .then((response) => response.data);
}

export function listarUsuarios(): Promise<Usuario[]> {
  return api.get<Usuario[]>('/api/usuarios').then((response) => response.data);
}

export function criarUsuario(request: CriarUsuarioRequest): Promise<Usuario> {
  return api.post<Usuario>('/api/usuarios', request).then((response) => response.data);
}

export function excluirUsuario(id: string): Promise<void> {
  return api.delete(`/api/usuarios/${id}`).then(() => undefined);
}
```

> `setToken` existente pode ser removido se ficar sem uso (o `AuthContext` passa a usar
> `salvarSessao`); não deixar código morto.

### `frontend/src/auth/AuthContext.tsx` (modificado)

```tsx
interface AuthContextValue {
  token: string | null;
  perfil: Perfil | null;
  usuarioId: string | null;
  login: (email: string, senha: string) => Promise<Perfil>;
  logout: () => void;
}

export function AuthProvider({ children }: { children: ReactNode }) {
  const [token, setToken] = useState<string | null>(() => {
    if (getToken() && !getPerfil()) {
      clearToken(); // sessão legada sem perfil: força novo login
      return null;
    }
    return getToken();
  });
  const [perfil, setPerfil] = useState<Perfil | null>(() => getPerfil() as Perfil | null);
  const [usuarioId, setUsuarioId] = useState<string | null>(() => getUsuarioId());

  const login = useCallback(async (email: string, senha: string) => {
    const { data } = await api.post<LoginResponse>('/api/auth/login', { email, password: senha });
    salvarSessao(data.token, data.perfil, data.usuarioId);
    setToken(data.token);
    setPerfil(data.perfil);
    setUsuarioId(data.usuarioId);
    void sincronizarFila();
    return data.perfil;
  }, []);

  const logout = useCallback(() => {
    clearToken();
    setToken(null);
    setPerfil(null);
    setUsuarioId(null);
  }, []);

  const value = useMemo(
    () => ({ token, perfil, usuarioId, login, logout }),
    [token, perfil, usuarioId, login, logout],
  );

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
}
```

### `frontend/src/pages/LoginPage.tsx` (modificado)

```tsx
const { token, perfil, login } = useAuth();

if (token) {
  return <Navigate to={perfil === 'Responsavel' ? '/dia-do-jogo' : '/inicio'} replace />;
}

// no submit:
const perfilEntrou = await login(email, senha);
navigate(perfilEntrou === 'Responsavel' ? '/dia-do-jogo' : '/inicio', { replace: true });
```

Subtítulo: `<p className="subtitulo">Acesso ao sistema</p>`.

### `frontend/src/App.tsx` (modificado)

```tsx
export default function App() {
  const { perfil } = useAuth();
  const ehResponsavel = perfil === 'Responsavel';

  if (ehResponsavel) {
    return (
      <Routes>
        <Route path="/login" element={<LoginPage />} />
        <Route
          element={
            <ProtectedRoute>
              <Layout />
            </ProtectedRoute>
          }
        >
          <Route path="/dia-do-jogo" element={<DiaDoJogoPage />} />
          <Route path="*" element={<Navigate to="/dia-do-jogo" replace />} />
        </Route>
      </Routes>
    );
  }

  return (
    <Routes>
      {/* rotas atuais + <Route path="/usuarios" element={<UsuariosPage />} /> */}
    </Routes>
  );
}
```

### `frontend/src/components/Layout.tsx` (modificado)

```tsx
const { logout, perfil } = useAuth();
const ehResponsavel = perfil === 'Responsavel';

// no JSX:
// - <nav>...</nav> só quando !ehResponsavel
// - marca e botão "Sair" sempre
// - <BarraInferior> e <FolhaMais> só quando !ehResponsavel
```

### `frontend/src/lib/navegacao.ts` / `components/Icone.tsx` (modificados)

```ts
// CADASTROS ganha, no fim:
{ para: '/usuarios', label: 'Acessos', icone: 'acessos' },

// ORDEM_MAIS ganha, depois de '/estadios' (menu "Mais" do celular):
'/usuarios',
```

```ts
// Icone.tsx
| 'acessos'   // em NomeIcone

acessos:
  'M21 2l-2 2m-7.61 7.61a5.5 5.5 0 1 1-7.778 7.778 5.5 5.5 0 0 1 7.777-7.777zm0 0L15.5 7.5m0 0l3 3L22 7l-3-3m-3.5 3.5L19 4',
```

### `frontend/src/pages/DiaDoJogoPage.tsx` (modificado)

```tsx
const { perfil } = useAuth();
const ehResponsavel = perfil === 'Responsavel';

// carregarJogos:
const dados = ehResponsavel
  ? await obterResponsavelJogos()
  : (await api.get<Jogo[]>('/api/jogos')).data;
setJogos(dados);

// carregarJogo (ramo do responsável):
if (ehResponsavel) {
  const [van, checkinsRes] = await Promise.all([
    obterResponsavelJogo(alvo),
    obterCheckins(alvo),
  ]);

  if (jogoAtualRef.current !== alvo) return;

  setAlocacoes([{
    id: `${alvo}:${van.vanId}`,
    jogoId: alvo,
    rota: van.rota,
    vans: [{
      id: van.vanId,
      motorista: '',
      responsavelId: van.responsavelParticipanteId,
      participanteIds: van.pessoas.map((p) => p.participanteId),
      ocupacao: van.pessoas.length,
    }],
    spin: null,
    participantesEscalados: [],
    participantesPendentes: [],
  }]);
  setParticipantes(van.pessoas.map((p) => ({
    id: p.participanteId,
    nome: p.nome,
    whatsApp: '',
    cpf: null,
    rota: van.rota,
    grupoId: null,
  })));
  setCheckins(Object.fromEntries(checkinsRes.map((c) => [c.participanteId, c])));
  return;
}
// Admin: caminho atual (obterAlocacao + /api/participantes + obterCheckins)

// cabeçalho do jogo: selo Finalizado para os dois perfis; botão só para Admin:
{finalizado ? (
  <span className="selo selo-finalizado">Finalizado</span>
) : (
  !ehResponsavel && (
    <button type="button" onClick={() => void finalizarJogoSelecionado()}>
      Finalizar jogo
    </button>
  )
)}

// estados de lista vazia:
{ehResponsavel && jogos.length === 0 ? (
  <p className="vazio">Nenhum jogo em que você é responsável de van.</p>
) : (
  /* cadeia atual: carregando → !jogoId → carregandoJogo → rotas → conteúdo */
)}
```

> Marcar/desmarcar (`renderBotao`/`alternar`) e a fila offline não mudam. `ocultar`/`disabled`
> já usam `ocupado || finalizado`.

### `frontend/src/pages/UsuariosPage.tsx` (novo)

> O `CampoBusca` ganha a prop opcional `autoFocus` (repassada ao `<input type="search">`), usada
> no modal do seletor de participante.

```tsx
import { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import type { FormEvent } from 'react';
import {
  api,
  apiErrorMessage,
  criarUsuario,
  excluirUsuario,
  listarUsuarios,
} from '../api/client';
import { useAuth } from '../auth/AuthContext';
import CabecalhoPagina from '../components/CabecalhoPagina';
import CampoBusca from '../components/CampoBusca';
import TabelaRolavel from '../components/TabelaRolavel';
import { useBusca } from '../hooks/useBusca';
import type { Participante, Perfil, Usuario } from '../types';

const LIMITE_VISIVEIS = 40;
const textosDoParticipante = (p: Participante) => [p.nome];

function rotuloPerfil(perfil: Perfil): string {
  return perfil === 'Admin' ? 'Administrador' : 'Responsável';
}

export default function UsuariosPage() {
  const { usuarioId } = useAuth();
  const [usuarios, setUsuarios] = useState<Usuario[]>([]);
  const [participantes, setParticipantes] = useState<Participante[]>([]);
  const [carregando, setCarregando] = useState(true);
  const [erro, setErro] = useState('');
  const [enviando, setEnviando] = useState(false);
  const [perfil, setPerfil] = useState<Perfil>('Admin');
  const [email, setEmail] = useState('');
  const [senha, setSenha] = useState('');
  const [busca, setBusca] = useState('');
  const [participanteId, setParticipanteId] = useState<string | null>(null);
  const [modalAberto, setModalAberto] = useState(false);
  const refBotaoSeletor = useRef<HTMLButtonElement>(null);

  const carregar = useCallback(async () => {
    setCarregando(true);
    try {
      const [lista, todos] = await Promise.all([
        listarUsuarios(),
        api.get<Participante[]>('/api/participantes').then((r) => r.data),
      ]);
      setUsuarios(lista);
      setParticipantes(
        [...todos].sort((a, b) => a.nome.localeCompare(b.nome, 'pt-BR', { sensitivity: 'base' })),
      );
      setErro('');
    } catch (error) {
      setErro(apiErrorMessage(error));
    } finally {
      setCarregando(false);
    }
  }, []);

  useEffect(() => { void carregar(); }, [carregar]);

  const visiveis = useBusca(participantes, busca, textosDoParticipante);
  const selecionado = useMemo(
    () => participantes.find((p) => p.id === participanteId) ?? null,
    [participantes, participanteId],
  );

  const abrirSeletor = useCallback(() => {
    setBusca('');
    setModalAberto(true);
  }, []);

  const fecharSeletor = useCallback(() => {
    setModalAberto(false);
    refBotaoSeletor.current?.focus();
  }, []);

  useEffect(() => {
    if (!modalAberto) return;

    function aoTeclar(event: KeyboardEvent) {
      if (event.key === 'Escape') fecharSeletor();
    }

    window.addEventListener('keydown', aoTeclar);
    return () => window.removeEventListener('keydown', aoTeclar);
  }, [modalAberto, fecharSeletor]);

  function escolher(id: string) {
    setParticipanteId(id);
    fecharSeletor();
  }

  async function criar(event: FormEvent) {
    event.preventDefault();
    setEnviando(true);
    setErro('');
    try {
      await criarUsuario({
        email,
        senha,
        perfil,
        participanteId: perfil === 'Responsavel' ? participanteId : null,
      });
      setEmail('');
      setSenha('');
      setBusca('');
      setParticipanteId(null);
      await carregar();
    } catch (error) {
      setErro(apiErrorMessage(error));
    } finally {
      setEnviando(false);
    }
  }

  async function excluir(usuario: Usuario) {
    if (!window.confirm(`Excluir o acesso de "${usuario.email}"?`)) return;
    try {
      await excluirUsuario(usuario.id);
      await carregar();
    } catch (error) {
      setErro(apiErrorMessage(error));
    }
  }

  return (
    <>
      <CabecalhoPagina titulo="Acessos" subtitulo="Administradores e responsáveis de van." />
      {erro && <p className="erro">{erro}</p>}

      <form className="cartao formulario" onSubmit={(e) => void criar(e)}>
        <h2>Novo acesso</h2>
        <label>
          Perfil
          <select value={perfil} onChange={(e) => setPerfil(e.target.value as Perfil)}>
            <option value="Admin">Administrador</option>
            <option value="Responsavel">Responsável</option>
          </select>
        </label>
        <label>
          E-mail
          <input type="email" value={email} onChange={(e) => setEmail(e.target.value)}
                 autoComplete="off" required />
        </label>
        <label>
          Senha
          <input type="password" value={senha} onChange={(e) => setSenha(e.target.value)}
                 autoComplete="new-password" minLength={6} required />
        </label>

        {perfil === 'Responsavel' && (
          <div className="campo-seletor">
            <span className="campo-seletor-rotulo">Participante responsável</span>
            <div className="seletor-linha">
              <span className={selecionado ? 'seletor-nome' : 'seletor-nome vazio-nome'}>
                {selecionado ? selecionado.nome : 'Nenhum participante selecionado'}
              </span>
              {selecionado && <span className="selo selo-rota">{selecionado.rota}</span>}
              <button type="button" ref={refBotaoSeletor} onClick={abrirSeletor}>
                {selecionado ? 'Trocar' : 'Escolher'}
              </button>
            </div>
            <p className="vazio">
              O responsável vê apenas a van em que este participante é o responsável.
            </p>
          </div>
        )}

        <button type="submit" disabled={enviando || (perfil === 'Responsavel' && !participanteId)}>
          {enviando ? 'Criando…' : 'Criar acesso'}
        </button>
      </form>

      {modalAberto && (
        <>
          <button
            type="button"
            className="modal-fundo"
            aria-label="Fechar escolha de participante"
            onClick={fecharSeletor}
          />

          <div className="modal" role="dialog" aria-modal="true" aria-label="Escolher participante">
            <div className="modal-topo">
              <h2>Escolher participante</h2>
              <button type="button" onClick={fecharSeletor}>
                Fechar
              </button>
            </div>

            <CampoBusca
              valor={busca}
              onChange={setBusca}
              placeholder="Pesquisar por nome"
              autoFocus
            />

            {visiveis.length === 0 ? (
              <p className="vazio">Nenhum participante encontrado.</p>
            ) : (
              <ul className="escolher-lista">
                {visiveis.slice(0, LIMITE_VISIVEIS).map((p) => (
                  <li key={p.id}>
                    <button
                      type="button"
                      className={p.id === participanteId ? 'ativo' : undefined}
                      onClick={() => escolher(p.id)}
                    >
                      <span className="seletor-nome">{p.nome}</span>
                      <span className="selo selo-rota">{p.rota}</span>
                    </button>
                  </li>
                ))}
              </ul>
            )}

            {visiveis.length > LIMITE_VISIVEIS && (
              <p className="vazio">
                Mostrando {LIMITE_VISIVEIS} de {visiveis.length}. Refine a busca para ver outros.
              </p>
            )}

            <div className="acoes">
              <button type="button" onClick={fecharSeletor}>
                Fechar
              </button>
            </div>
          </div>
        </>
      )}

      {carregando ? (
        <p className="carregando">Carregando…</p>
      ) : usuarios.length === 0 ? (
        <p className="vazio">Nenhum acesso cadastrado.</p>
      ) : (
        <TabelaRolavel>
          <thead><tr><th>Perfil</th><th>E-mail</th><th>Participante</th><th>Ações</th></tr></thead>
          <tbody>
            {usuarios.map((usuario) => (
              <tr key={usuario.id}>
                <td data-label="Perfil">{rotuloPerfil(usuario.perfil)}</td>
                <td data-label="E-mail">{usuario.email}</td>
                <td data-label="Participante">{usuario.participanteNome ?? '—'}</td>
                <td data-label="Ações">
                  <button
                    type="button"
                    className="perigo"
                    disabled={usuario.id === usuarioId}
                    onClick={() => void excluir(usuario)}
                  >
                    Excluir
                  </button>
                </td>
              </tr>
            ))}
          </tbody>
        </TabelaRolavel>
      )}
    </>
  );
}
```

## Data Flow

```
Login (Admin/Responsável)
  LoginPage → POST /api/auth/login → AuthController
    → UserManager (senha + GetRolesAsync) → JwtTokenService(user, papeis) [sub, email, Role...]
    → { token, perfil, usuarioId } → salvarSessao → redireciona por perfil

Requisição autenticada
  JWT (MapInboundClaims=false) → OnTokenValidated (usuário existe?) → DefaultPolicy (Admin)
    ├─ /api/** (exceto allowlist) → 403 se só Responsavel
    ├─ /api/responsavel/** → ResponsavelController → ResponsavelVanService → van do participante
    └─ /api/jogos/{id}/checkins/** → CheckinsController → CheckinService
          ├─ Admin → Listar/Marcar/Desmarcar (atual)
          └─ Responsavel → escopo por ObterParticipantesDaVanAsync → só a van dele

Acessos (Admin)
  UsuariosPage → GET/POST/DELETE /api/usuarios → UsuarioService
    → IUsuariosIdentity (UserManager/RoleManager) + IResponsavelVanRepository

Dia do Jogo (Responsável)
  DiaDoJogoPage → GET /api/responsavel/jogos (seletor)
    → GET /api/responsavel/jogos/{id} (van + nomes) + GET /api/jogos/{id}/checkins (van)
    → Alocacao/Participante sintéticos → render atual → POST embarcar/desembarcar (escopo no backend)
```

## Data Structures

| Camada | Estrutura |
|---|---|
| Domínio | `ResponsavelVan { UsuarioId (string, PK), ParticipanteId (Guid, FK cascade), Participante }` |
| Banco | tabela `ResponsaveisVan` (`UsuarioId text PK`, `ParticipanteId uuid unique FK`) |
| Identity | papéis `Admin`, `Responsavel` em `AspNetRoles`/`AspNetUserRoles` (tabelas já existentes) |
| JWT | claims `sub`, `email`, `ClaimTypes.Role` × papel |
| API login | `POST /api/auth/login` → `LoginResponse(Token, Perfil, UsuarioId)` |
| API acessos | `GET /api/usuarios` → `UsuarioResponse[]` · `POST /api/usuarios` (`CriarUsuarioRequest`) → 201 · `DELETE /api/usuarios/{id}` → 204/404 |
| API responsável | `GET /api/responsavel/jogos` → `JogoResponse[]` · `GET /api/responsavel/jogos/{id}` → `ResponsavelJogoResponse` |
| API check-in | `GET/POST /api/jogos/{id}/checkins...` (mesmo contrato; escopo por papel) |
| TS | `Perfil`, `LoginResponse {token, perfil, usuarioId}`, `Usuario`, `CriarUsuarioRequest`, `ResponsavelJogo`, `ResponsavelPessoa` |

## File / Module Layout

**Novos (backend):** `Application/Papeis.cs`, `Domain/Entities/ResponsavelVan.cs`,
`Infrastructure/Data/Configurations/ResponsavelVanConfiguration.cs`,
`Infrastructure/Migrations/<ts>_AddResponsavelVan.cs` (+ `.Designer.cs`),
`Application/Dtos/UsuarioDtos.cs`, `Application/Interfaces/IUsuariosIdentity.cs`,
`Infrastructure/Services/IdentityUsuarios.cs`, `Application/Interfaces/IResponsavelVanRepository.cs`,
`Infrastructure/Repositories/ResponsavelVanRepository.cs`, `Application/Services/UsuarioService.cs`,
`Api/Controllers/UsuariosController.cs`, `Application/Dtos/ResponsavelDtos.cs`,
`Application/Services/ResponsavelVanService.cs`, `Api/Controllers/ResponsavelController.cs`,
`Api/Extensions/ClaimsPrincipalExtensions.cs`; testes `ResponsavelVanTests.cs`,
`ResponsavelVanServiceTests.cs`, `UsuarioServiceTests.cs`.

**Modificados (backend):** `Infrastructure/Data/ApplicationDbContext.cs`,
`Infrastructure/Migrations/ApplicationDbContextModelSnapshot.cs`,
`Application/Interfaces/IAlocacaoRepository.cs`, `Infrastructure/Repositories/AlocacaoRepository.cs`,
`Application/Services/JogoService.cs` (visibilidade de `ParaResponse`),
`Application/Services/CheckinService.cs`, `Api/Controllers/CheckinsController.cs`,
`Infrastructure/Services/JwtTokenService.cs`, `Api/Contracts/LoginResponse.cs`,
`Api/Controllers/AuthController.cs`, `Api/AdminSeeder.cs`, `Api/Program.cs`; testes
`JwtTokenServiceTests.cs`, `CheckinServiceTests.cs`, `TestFakes.cs`,
`AlocacaoResponsavelTests.cs`, `ListaOficialServiceTests.cs` (fakes de `IAlocacaoRepository`).

**Novos (frontend):** `src/pages/UsuariosPage.tsx`.

**Modificados (frontend):** `src/types/index.ts`, `src/api/client.ts`,
`src/auth/AuthContext.tsx`, `src/pages/LoginPage.tsx`, `src/App.tsx`,
`src/components/Layout.tsx`, `src/lib/navegacao.ts`, `src/components/Icone.tsx`,
`src/components/CampoBusca.tsx` (prop opcional `autoFocus`), `src/pages/DiaDoJogoPage.tsx`,
`src/index.css` (bloco `Acessos: seletor de participante`).

**Modificados (docs):** `management/vision.md` (V24), `management/roadmap.md` (linha + grafo).

**Não modificados:** `Alocador`, `ListaOficialService`, `PreListaService`, `VansPdfService`,
`QuestPdfVansRenderer`, `PrevisaoDemandaService`, `CopilotoService`, `ExplicacaoAlocacaoService`,
`Pseudonimizador`, `predictor/**`, `frontend/src/pwa/**`, e os demais controllers (protegidos pela
política padrão `Admin`).

## Error Handling

| Situação | Comportamento |
|---|---|
| Login com usuário sem papel | `403` `{ "message": "Usuário sem perfil de acesso." }` |
| Token de usuário excluído | `401` (`OnTokenValidated` → `Fail`) |
| Token válido de `Responsavel` em rota Admin | `403` (política padrão) |
| Sem token / token expirado | `401` (interceptor leva a `/login`) |
| `POST /api/usuarios` com e-mail inválido | `400` `"Informe um e-mail válido."` |
| `POST /api/usuarios` com perfil desconhecido | `400` `"Perfil inválido."` |
| `POST /api/usuarios` com senha < 6 | `400` `"A senha deve ter ao menos 6 caracteres."` |
| Responsável sem participante | `400` `"Selecione o participante responsável."` |
| Participante inexistente | `400` `"Participante não encontrado."` |
| Participante já com acesso | `400` `"Este participante já possui um acesso."` |
| E-mail repetido | `400` `"E-mail já cadastrado."` |
| Excluir a si mesmo | `400` `"Não é possível excluir o próprio usuário."` |
| Excluir o último admin | `400` `"Não é possível excluir o último administrador."` |
| Excluir usuário inexistente | `404` |
| Responsável em jogo sem van dele / jogo inexistente | `404` |
| Marcar/desmarcar pessoa fora da van | `400` `"Participante não está na sua van."` |
| Marcar/desmarcar em jogo finalizado | `400` `"Jogo finalizado. Não é possível alterar."` |
| Tela de acessos sem permissão | rota não existe para `Responsavel`; API responde `403` |

## Testing Strategy

1. `dotnet build` (L1) → 0 erros / 0 avisos; `dotnet test` → 100% (`ResponsavelVanTests`,
   `ResponsavelVanServiceTests`, `UsuarioServiceTests`, `CheckinServiceTests`, `JwtTokenServiceTests`
   e os 412 atuais).
2. `npm run build` em `frontend/` → exit 0; `index.css` ganha só o bloco do seletor de participante;
   CSS `28.466` bytes / `6.218` gzip (≤ 28.672 / ≤ 7.168).
3. **Smoke local** (`docker compose up -d --build backend frontend`):
   - `\d "ResponsaveisVan"` e papéis em `AspNetRoles`/`AspNetUserRoles` (admin);
   - criar Responsável por `POST /api/usuarios` em um participante que é `ResponsavelId` de uma van
     de um jogo; logar com ele e conferir as 5 rotas abertas, o `403` nas demais, o recorte da van
     (sem outras vans/spins, sem CPF/WhatsApp), o `400 "Participante não está na sua van."` e o
     `400 "Jogo finalizado. Não é possível alterar."`;
   - criar e excluir admin; auto-exclusão e último admin bloqueados; token do usuário excluído
     passa a `401`;
   - no frontend: login do responsável em `/dia-do-jogo` sem menu, redirecionamento de `/jogos` e
     `/inicio` para `/dia-do-jogo`, botões de ida/volta funcionando; login do admin com `Acessos`
     em Cadastros, criar/excluir acesso e busca de participante.

## Migration / Rollback

- **Up:** cria `ResponsaveisVan` (tabela nova, vazia) com PK `UsuarioId`, índice único
  `ParticipanteId` e FK cascade para `Participantes`. Nada nas tabelas existentes muda (os papéis
  usam as tabelas do Identity já existentes). O primeiro startup cria os papéis e atribui `Admin` ao
  usuário semeado (`SeedAdmin:Email`).
- **Down:** `DropTable("ResponsaveisVan")`. Papéis criados no `AspNetRoles` podem permanecer (não
  atrapalham a versão anterior, que ignora papéis).
- **Rollback operacional:** redeploy do build anterior; tokens emitidos com a claim de papel
  continuam válidos para a versão antiga (que ignora a claim) e os novos exigem novo login.
