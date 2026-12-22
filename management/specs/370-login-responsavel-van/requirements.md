---
name: login-responsavel-van
status: audited
references: V24
---

# Spec 370: Acessos — login de responsável de van e novos administradores

## Value Delivery

> **V24: Acessos: responsável de van e novos administradores**
>
> O sistema ganha **perfis de acesso**. Além do **Jones** (perfil **Admin**), existe o perfil
> **Responsável**: um login criado pelo Admin e vinculado a um participante. Ao entrar, o
> responsável cai direto na tela **Dia do jogo**, escolhe um jogo em que aquele participante é o
> responsável de uma van e vê **apenas a van dele** (nomes e contadores de ida e volta), podendo
> marcar/desmarcar ida e volta somente das pessoas da sua van — sem acesso a nenhuma outra tela ou
> endpoint (qualquer outra rota da API responde 403 e a navegação mostra só o Dia do jogo e Sair).
> O isolamento é garantido no backend: a política padrão de autorização exige o papel Admin, e só
> ficam abertos ao papel Responsavel a lista dos jogos em que ele é responsável, o recorte da van e
> os check-ins da sua van; cada escrita valida que o participante pertence à van do responsável, e
> excluir o usuário invalida o token na hora. O Admin ganha a tela **Acessos** (em Cadastros) para
> criar e excluir logins de Administrador e de Responsável (escolhendo o participante vinculado, com
> busca), sem poder excluir a si mesmo nem o último admin. A sessão do login passa a carregar o
> perfil e o usuário; token antigo sem papel é descartado e exige novo login.

## Supersessions

| Spec | O que muda |
|---|---|
| 30 (autenticacao) | O login passa a devolver `perfil` e `usuarioId`; o JWT ganha as claims de papel (`Admin` / `Responsavel`); usuário sem papel recebe `403`; guarda do token valida que o usuário ainda existe; a política padrão de autorização passa a exigir o papel `Admin`. |
| 211 (checkin-embarque) / 212 (pwa-offline) / 320 (checkin-ida-volta) | Os endpoints de check-in (`/api/jogos/{id}/checkins`) ficam abertos a `Admin` e `Responsavel`; para o `Responsavel` a leitura é restrita à van dele e a escrita só aceita participante da van dele. A fila offline do PWA continua igual (mesmos endpoints). |
| 270 (painel-inicial-e-mobile) | A navegação passa a depender do perfil: o `Responsavel` vê só o Dia do jogo (sem menu superior, sem barra inferior, sem Cadastros) e é redirecionado para `/dia-do-jogo` ao logar e em qualquer rota. |
| 360 (finalizar-jogo-premiacao) | O botão `Finalizar jogo` do Dia do jogo **não** é renderizado para o `Responsavel` (o selo `Finalizado` continua aparecendo e o backend responde `403` no endpoint de finalizar, que é Admin-only). |
| 150 (design-system-ui) | `CADASTROS` ganha o item `Acessos` (`/usuarios`); `Icone` ganha o ícone `acessos`. |

## Dependencies

| Spec | O que usa |
|---|---|
| 30 (autenticacao) | `IdentityUser`, `AuthController`, `JwtTokenService`, `AdminSeeder`, `Jwt:Key/Issuer/Audience` |
| 40 (crud-participantes-grupos) | `Participante`, `IParticipanteRepository.GetByIdAsync/GetByIdsAsync` |
| 110 / 120 (alocacao) | `VanAlocada.ResponsavelId` (o responsável da van é sempre um participante) |
| 150 (design-system-ui) | `.formulario`, `.cartao`, `.tabela-rolavel`, `.acoes`, `.aviso`, `.erro`, `.carregando`, `.vazio`, `CabecalhoPagina`, `Icone`, `CampoBusca`, `TabelaRolavel`, `useBusca` |
| 211 / 320 (checkin-ida-volta) | `CheckinsController`, `CheckinService`, `CheckinEmbarque`, `SentidoEmbarque` |
| 212 (pwa-offline) | `filaCheckins` (mesmos endpoints de embarcar/desembarcar) |
| 270 (painel-inicial-e-mobile) | `Layout`, `BarraInferior`, `FolhaMais`, `NAVEGACAO_PRINCIPAL`, `CADASTROS` |
| 360 (finalizar-jogo-premiacao) | `Jogo.Finalizado`, `DiaDoJogoPage` (selo `Finalizado`, botão `Finalizar jogo`), guarda `GarantirAberto()` |
| 220 / 350 | `JogoResponse` (campos do jogo: `competicao`, `adversario`, `estadio`, `finalizado`) |

## Functional Requirements

### FR-001: Papéis, vínculo e migração

- [ ] Novo `backend/src/CaronaAlvinegra.Application/Papeis.cs` (namespace `CaronaAlvinegra.Application`):
      - `public const string Admin = "Admin";`
      - `public const string Responsavel = "Responsavel";`
      - `public const string AdminOuResponsavel = Admin + "," + Responsavel;`
- [ ] Nova entidade `backend/src/CaronaAlvinegra.Domain/Entities/ResponsavelVan.cs`:
      - `public string UsuarioId { get; private set; } = string.Empty;` (PK);
      - `public Guid ParticipanteId { get; private set; }` (FK para `Participantes`);
      - `public Participante Participante { get; private set; } = null!;`
      - construtor `ResponsavelVan(string usuarioId, Guid participanteId)`: `usuarioId`
        nulo/branco → `DomainException("Usuário é obrigatório.")`; `participanteId == Guid.Empty` →
        `DomainException("Participante é obrigatório.")`; grava `UsuarioId = usuarioId.Trim()` e
        `ParticipanteId`.
      - construtor privado vazio para o EF.
- [ ] Novo `backend/src/CaronaAlvinegra.Infrastructure/Data/Configurations/ResponsavelVanConfiguration.cs`:
      - `ToTable("ResponsaveisVan")`; `HasKey(r => r.UsuarioId)`; `Property(r => r.UsuarioId).IsRequired()`;
      - `HasOne(r => r.Participante).WithMany().HasForeignKey(r => r.ParticipanteId).OnDelete(DeleteBehavior.Cascade);`
      - `HasIndex(r => r.ParticipanteId).IsUnique();`
- [ ] `ApplicationDbContext` ganha `public DbSet<ResponsavelVan> ResponsaveisVan => Set<ResponsavelVan>();`.
- [ ] Migração EF `AddResponsavelVan` (prefixo da Lição **L1**): cria a tabela `ResponsaveisVan`
      (`UsuarioId text NOT NULL` PK, `ParticipanteId uuid NOT NULL`), o índice único
      `IX_ResponsaveisVan_ParticipanteId`, a FK `FK_ResponsaveisVan_Participantes_ParticipanteId`
      (`ON DELETE CASCADE`) e o `Down` derruba a tabela. `.Designer.cs` e
      `ApplicationDbContextModelSnapshot.cs` no mesmo commit. **Sem** criação de tabelas de papel (as
      tabelas `AspNetRoles`/`AspNetUserRoles` já existem desde a migração `AddIdentity`).
- [ ] Em `Program.cs`, `AddIdentityCore<IdentityUser>(...)` ganha `.AddRoles<IdentityRole>()` antes
      de `.AddEntityFrameworkStores<ApplicationDbContext>()`.

### FR-002: Seeder de papéis e admin

- [ ] `backend/src/CaronaAlvinegra.Api/AdminSeeder.cs` passa a:
      - garantir os papéis `Papeis.Admin` e `Papeis.Responsavel` via `RoleManager<IdentityRole>`
        (`RoleExistsAsync` → `CreateAsync(new IdentityRole(papel))` quando ausente; falha → log de
        erro e continua);
      - ler `SeedAdmin:Email` / `SeedAdmin:Password`; se ausentes, retorna (os papéis já foram
        garantidos);
      - procurar o usuário por e-mail (`FindByEmailAsync`): se **não** existe, cria
        (`CreateAsync(new IdentityUser { UserName = email, Email = email }, password)`; falha → log
        de erro e retorna);
      - se o usuário existe (ou foi criado) e **não** está no papel `Admin` (`IsInRoleAsync`),
        chama `AddToRoleAsync(user, Papeis.Admin)` (falha → log de erro).
      - a operação é idempotente: rodar duas vezes não duplica papéis nem usuário.
- [ ] O admin semeado antes desta spec (usuário já existente) passa a ter o papel `Admin` no
      primeiro startup com a nova versão.

### FR-003: Login e JWT com perfil

- [ ] `LoginResponse` (`backend/src/CaronaAlvinegra.Api/Contracts/LoginResponse.cs`) passa a ser
      `public record LoginResponse(string Token, string Perfil, string UsuarioId);`.
- [ ] `JwtTokenService.GenerateToken(IdentityUser user, IEnumerable<string> papeis)`:
      - assinatura muda para receber os papéis;
      - claims: `JwtRegisteredClaimNames.Sub` (`user.Id`), `JwtRegisteredClaimNames.Email`
        (`user.Email ?? string.Empty`) e uma claim `ClaimTypes.Role` por papel da lista;
      - `Jwt:Key` ausente continua lançando `InvalidOperationException` com a mesma mensagem.
- [ ] `AuthController.Login`:
      - `FindByEmailAsync` + `CheckPasswordAsync` falhando → `401` (sem mudança);
      - `papeis = await _userManager.GetRolesAsync(user)`; se `papeis.Count == 0` →
        `403` com corpo `{ "message": "Usuário sem perfil de acesso." }`
        (`StatusCode(StatusCodes.Status403Forbidden, new { message = ... })`);
      - `perfil = papeis.Contains(Papeis.Admin) ? Papeis.Admin : Papeis.Responsavel`;
      - token gerado com `papeis`; devolve `Ok(new LoginResponse(token, perfil, user.Id))`.
- [ ] `Program.cs` (`AddJwtBearer`):
      - `options.MapInboundClaims = false;` (as claims ficam exatamente como emitidas: `sub`,
        `email` e `ClaimTypes.Role`);
      - `options.Events = new JwtBearerEvents { OnTokenValidated = async context => { ... } }`:
        lê `sub` do `context.Principal`; resolve
        `context.HttpContext.RequestServices.GetRequiredService<UserManager<IdentityUser>>()`;
        se o id for vazio ou `FindByIdAsync(usuarioId)` for `null` → `context.Fail("Usuário não existe mais.")`
        (token de usuário excluído passa a responder `401` na hora, sem esperar expirar).
- [ ] Novo `backend/src/CaronaAlvinegra.Api/Extensions/ClaimsPrincipalExtensions.cs`:
      `public static string UsuarioId(this ClaimsPrincipal principal) => principal.FindFirstValue(JwtRegisteredClaimNames.Sub) ?? string.Empty;`.

### FR-004: Política padrão de autorização (Admin) e allowlist do Responsável

- [ ] `Program.cs`:
      ```csharp
      builder.Services.AddAuthorization(options =>
      {
          options.DefaultPolicy = new AuthorizationPolicyBuilder()
              .RequireAuthenticatedUser()
              .RequireRole(Papeis.Admin)
              .Build();
      });
      ```
- [ ] Consequência obrigatória: **todo** controller/endpoint com `[Authorize]` existente passa a
      exigir o papel `Admin` (sem alterar os arquivos desses controllers). `AuthController`
      permanece `[AllowAnonymous]`.
- [ ] São as **únicas** exceções abertas ao `Responsavel`:
      - `GET /api/responsavel/jogos` e `GET /api/responsavel/jogos/{jogoId}` (`[Authorize(Roles = Papeis.Responsavel)]`);
      - `GET /api/jogos/{jogoId}/checkins`,
        `POST /api/jogos/{jogoId}/checkins/{participanteId}/embarcar/{sentido}` e
        `POST /api/jogos/{jogoId}/checkins/{participanteId}/desembarcar/{sentido}`
        (`CheckinsController` com `[Authorize(Roles = Papeis.AdminOuResponsavel)]`).
- [ ] Qualquer outra rota chamada com um token só de `Responsavel` responde `403` (ex.:
      `/api/jogos`, `/api/participantes`, `/api/painel`, `/api/jogos/{id}/alocar`,
      `/api/jogos/{id}/finalizar`, `/api/usuarios`).
- [ ] Usuário com os dois papéis é tratado como `Admin` (acesso completo); o fluxo normal nunca
      cria um usuário com dois papéis.

### FR-005: Gestão de acessos — API (Admin)

- [ ] Novo `Application/Dtos/UsuarioDtos.cs`:
      - `public record UsuarioResponse(string Id, string Email, string Perfil, Guid? ParticipanteId, string? ParticipanteNome);`
      - `public record CriarUsuarioRequest(string Email, string Senha, string Perfil, Guid? ParticipanteId);`
      - `public record UsuarioIdentity(string Id, string Email, IList<string> Papeis);`
- [ ] Novo `Application/Interfaces/IUsuariosIdentity.cs` (implementado na Infrastructure sobre o
      Identity):
      - `Task<bool> EmailExisteAsync(string email);`
      - `Task<string> CriarAsync(string email, string senha);` — devolve o `UserId`; falha de
        duplicidade (`DuplicateUserName`/`DuplicateEmail`) → `DomainException("E-mail já cadastrado.")`;
        qualquer erro de senha (`Code` começando por `Password`) →
        `DomainException("A senha deve ter ao menos 6 caracteres.")`; outro erro → primeira
        `Description` do Identity;
      - `Task AdicionarPapelAsync(string usuarioId, string papel);`
      - `Task<UsuarioIdentity?> ObterAsync(string usuarioId);`
      - `Task<List<UsuarioIdentity>> ListarAsync();`
      - `Task<int> ContarAdminsAsync();` (`GetUsersInRoleAsync(Papeis.Admin).Count`)
      - `Task ExcluirAsync(string usuarioId);` (inexistente → no-op)
- [ ] Novo `Application/Interfaces/IResponsavelVanRepository.cs`:
      - `Task<Guid?> GetParticipanteIdByUsuarioAsync(string usuarioId);`
      - `Task<ResponsavelVan?> GetByUsuarioAsync(string usuarioId);`
      - `Task<List<ResponsavelVan>> GetAllAsync();`
      - `Task<bool> ExistePorParticipanteAsync(Guid participanteId);`
      - `Task AddAsync(ResponsavelVan responsavelVan);`
      - `void Remove(ResponsavelVan responsavelVan);`
      - `Task SaveChangesAsync();`
- [ ] Novos `Infrastructure/Services/IdentityUsuarios.cs` (implementa `IUsuariosIdentity` com
      `UserManager<IdentityUser>` + `RoleManager<IdentityRole>`) e
      `Infrastructure/Repositories/ResponsavelVanRepository.cs` (implementa
      `IResponsavelVanRepository` sobre `ApplicationDbContext.ResponsaveisVan`).
- [ ] Novo `Application/Services/UsuarioService.cs` (injeta `IUsuariosIdentity`,
      `IResponsavelVanRepository`, `IParticipanteRepository`):
      - `ListarAsync()`: usuários do Identity com papel `Admin` ou `Responsavel` (sem papel →
        ignorados); `Perfil` = `Admin` se tem o papel `Admin`, senão `Responsavel`; para
        `Responsavel` preenche `ParticipanteId`/`ParticipanteNome` pelo vínculo (sem vínculo ou
        participante inexistente → ambos `null`); resultado ordenado por `Email` asc
        (`StringComparer.OrdinalIgnoreCase`).
      - `CriarAsync(CriarUsuarioRequest request)` com validações nesta ordem e mensagens exatas:
        1. `email = (request.Email ?? "").Trim()`; vazio ou `!MailAddress.TryCreate(email, out _)` →
           `DomainException("Informe um e-mail válido.")`;
        2. `Perfil` diferente de `Papeis.Admin`/`Papeis.Responsavel` → `DomainException("Perfil inválido.")`;
        3. `(request.Senha ?? "").Length < 6` → `DomainException("A senha deve ter ao menos 6 caracteres.")`;
        4. se `Responsavel`: `ParticipanteId is null` → `DomainException("Selecione o participante responsável.")`;
           `_participantes.GetByIdAsync(id) is null` → `DomainException("Participante não encontrado.")`;
           `ExistePorParticipanteAsync(id)` → `DomainException("Este participante já possui um acesso.")`;
        5. `EmailExisteAsync(email)` → `DomainException("E-mail já cadastrado.")`;
        6. cria o usuário no Identity (`_identity.CriarAsync(email, senha)`), adiciona o papel
           (`_identity.AdicionarPapelAsync(userId, perfil)`) e, se `Responsavel`, insere o
           `ResponsavelVan` (`AddAsync` + `SaveChangesAsync`); falha em qualquer passo após a criação
           do usuário → `_identity.ExcluirAsync(userId)` e relança;
        7. retorna `UsuarioResponse(userId, email, perfil, participante?.Id, participante?.Nome)`.
      - `ExcluirAsync(string usuarioId, string usuarioAtualId)` → `Task<bool>`:
        1. `_identity.ObterAsync(usuarioId) is null` → `false`;
        2. `usuarioId == usuarioAtualId` → `DomainException("Não é possível excluir o próprio usuário.")`;
        3. o alvo tem papel `Admin` e `ContarAdminsAsync() <= 1` →
           `DomainException("Não é possível excluir o último administrador.")`;
        4. vínculo existente (`GetByUsuarioAsync`) → `Remove` + `SaveChangesAsync`;
        5. `_identity.ExcluirAsync(usuarioId)`; retorna `true`.
- [ ] Novo `Api/Controllers/UsuariosController.cs` (`[ApiController]`, `[Route("api/usuarios")]`,
      `[Authorize]` — Admin pela política padrão):
      - `[HttpGet]` → `Ok(await _service.ListarAsync())`;
      - `[HttpPost]` → `201` com o `UsuarioResponse` (`StatusCode(StatusCodes.Status201Created, usuario)`);
      - `[HttpDelete("{id}")]` → `204` ou `404` (`await _service.ExcluirAsync(id, User.UsuarioId())`).
- [ ] `Program.cs` registra: `IResponsavelVanRepository`→`ResponsavelVanRepository`,
      `IUsuariosIdentity`→`IdentityUsuarios`, `UsuarioService`, `ResponsavelVanService`.

### FR-006: Endpoints do responsável (API)

- [ ] Novo `Application/Dtos/ResponsavelDtos.cs`:
      - `public record ResponsavelPessoaResponse(Guid ParticipanteId, string Nome);`
      - `public record ResponsavelJogoResponse(Guid JogoId, Guid VanId, Rota Rota, Guid ResponsavelParticipanteId, bool Finalizado, List<ResponsavelPessoaResponse> Pessoas);`
- [ ] `IAlocacaoRepository` ganha
      `Task<List<Guid>> GetJogoIdsPorResponsavelAsync(Guid participanteId);` implementado em
      `AlocacaoRepository` como
      `_context.Alocacoes.Where(a => a.Vans.Any(v => v.ResponsavelId == participanteId)).Select(a => a.JogoId).Distinct().ToListAsync()`.
- [ ] `JogoService.ParaResponse` passa de `private static` para `internal static` (reuso pelo
      `ResponsavelVanService`, sem duplicar o mapeamento).
- [ ] Novo `Application/Services/ResponsavelVanService.cs` (injeta `IResponsavelVanRepository`,
      `IJogoRepository`, `IAlocacaoRepository`, `IParticipanteRepository`):
      - `ListarJogosAsync(string usuarioId)` → `List<JogoResponse>`:
        - sem vínculo (`GetParticipanteIdByUsuarioAsync` → `null`) → lista vazia (não lança);
        - `GetJogoIdsPorResponsavelAsync(participanteId)`;
        - `(await _jogos.GetAllAsync()).Where(j => ids.Contains(j.Id)).Select(j => JogoService.ParaResponse(j, j.Competicao, j.Adversario)).ToList()`
          (preserva a ordem de `GetAllAsync`: `Data` asc).
      - `ObterJogoAsync(string usuarioId, Guid jogoId)` → `ResponsavelJogoResponse?`:
        - `null` se não há vínculo, se o jogo não existe ou se o participante não é `ResponsavelId`
          de nenhuma van do jogo;
        - senão: van encontrada (`alocacao.Rota`, `van.Id`, `van.ResponsavelId`), `jogo.Finalizado`
          e `Pessoas` = participantes de `van.ParticipanteIds` (`GetByIdsAsync`), ordenados por
          `Nome` asc com comparador pt-BR case-insensitive
          (`StringComparer.Create(CultureInfo.GetCultureInfo("pt-BR"), ignoreCase: true)`).
      - `ObterParticipantesDaVanAsync(string usuarioId, Guid jogoId)` → `List<Guid>?`: `null` nas
        mesmas condições de "não responsável/não encontrado"; senão `van.ParticipanteIds.ToList()`.
      - helper privado `ObterVanAsync(usuarioId, jogoId)` → `(Alocacao?, VanAlocada?)` usado pelos
        dois métodos acima (DRY).
      - **Nunca** expõe spin: só a `VanAlocada` cujo `ResponsavelId` é o participante vinculado.
- [ ] Novo `Api/Controllers/ResponsavelController.cs` (`[ApiController]`,
      `[Route("api/responsavel")]`, `[Authorize(Roles = Papeis.Responsavel)]`):
      - `[HttpGet("jogos")]` → `Ok(await _service.ListarJogosAsync(User.UsuarioId()))`;
      - `[HttpGet("jogos/{jogoId:guid}")]` → `Ok` ou `404`.
- [ ] `Program.cs` registra `AddScoped<ResponsavelVanService>()`.

### FR-007: Check-in com escopo de van para o responsável

- [ ] `Api/Controllers/CheckinsController.cs`:
      - atributo de classe passa a `[Authorize(Roles = Papeis.AdminOuResponsavel)]`;
      - `private bool SomenteResponsavel => User.IsInRole(Papeis.Responsavel) && !User.IsInRole(Papeis.Admin);`
      - `[HttpGet]`: `SomenteResponsavel` → `_service.ListarDoResponsavelAsync(jogoId, User.UsuarioId())`;
        senão `_service.ListarAsync(jogoId)`; `null` → `404`;
      - `[HttpPost .../embarcar/{sentido}]`: `SomenteResponsavel` →
        `_service.MarcarEmbarqueDoResponsavelAsync(jogoId, User.UsuarioId(), participanteId, sentido)`;
        senão `_service.MarcarEmbarqueAsync(jogoId, participanteId, sentido)`;
      - `[HttpPost .../desembarcar/{sentido}]`: idem com
        `DesmarcarEmbarqueDoResponsavelAsync` / `DesmarcarEmbarqueAsync`.
- [ ] `Application/Services/CheckinService.cs` (injeta `ResponsavelVanService` como **último**
      parâmetro do construtor):
      - `ListarAsync`, `MarcarEmbarqueAsync` e `DesmarcarEmbarqueAsync` mantêm comportamento de Admin
        (mesmas validações, mensagens e ordem);
      - novo `ListarDoResponsavelAsync(Guid jogoId, string usuarioId)`:
        - `permitidos = await _responsavelVan.ObterParticipantesDaVanAsync(usuarioId, jogoId)`;
          `null` → devolve `null` (`404`);
        - devolve os check-ins do jogo filtrados por `permitidos`, ordenados por
          `ParticipanteId` e mapeados com `ParaResponse` (mesmo formato de `ListarAsync`);
      - novos `MarcarEmbarqueDoResponsavelAsync(Guid jogoId, string usuarioId, Guid participanteId, SentidoEmbarque sentido)`
        e `DesmarcarEmbarqueDoResponsavelAsync(...)`:
        - `permitidos` `null` → devolve `null` (`404`);
        - `!permitidos.Contains(participanteId)` → `DomainException("Participante não está na sua van.")`;
        - senão delega ao núcleo compartilhado (mesma lógica do Admin: `GarantirAberto`, convocação,
          upsert do check-in, `PararResponse`);
      - o corpo atual de `MarcarEmbarqueAsync`/`DesmarcarEmbarqueAsync` é extraído para helpers
        privados (`MarcarEmbarqueCoreAsync`/`DesmarcarEmbarqueCoreAsync`) usados pelos dois perfis
        (DRY — nenhuma regra duplicada);
      - jogo finalizado continua lançando `DomainException("Jogo finalizado. Não é possível alterar.")`
        para os dois perfis (via `GarantirAberto()` no núcleo).

### FR-008: Frontend — sessão com perfil e roteamento

- [ ] `frontend/src/types/index.ts`:
      - `export type Perfil = 'Admin' | 'Responsavel';`
      - `LoginResponse` passa a `{ token: string; perfil: Perfil; usuarioId: string }`;
      - novos:
        - `export interface Usuario { id: string; email: string; perfil: Perfil; participanteId: string | null; participanteNome: string | null; }`
        - `export interface CriarUsuarioRequest { email: string; senha: string; perfil: Perfil; participanteId: string | null; }`
        - `export interface ResponsavelPessoa { participanteId: string; nome: string; }`
        - `export interface ResponsavelJogo { jogoId: string; vanId: string; rota: Rota; responsavelParticipanteId: string; finalizado: boolean; pessoas: ResponsavelPessoa[]; }`
- [ ] `frontend/src/api/client.ts`:
      - chaves `carona.perfil` e `carona.usuarioId` ao lado de `carona.token`;
      - `getPerfil(): string | null`, `getUsuarioId(): string | null`,
        `salvarSessao(token: string, perfil: string, usuarioId: string): void`;
      - `clearToken()` passa a remover também `carona.perfil` e `carona.usuarioId`;
      - novos: `obterResponsavelJogos(): Promise<Jogo[]>` (`GET /api/responsavel/jogos`),
        `obterResponsavelJogo(jogoId: string): Promise<ResponsavelJogo>` (`GET /api/responsavel/jogos/{jogoId}`),
        `listarUsuarios(): Promise<Usuario[]>` (`GET /api/usuarios`),
        `criarUsuario(request: CriarUsuarioRequest): Promise<Usuario>` (`POST /api/usuarios`),
        `excluirUsuario(id: string): Promise<void>` (`DELETE /api/usuarios/{id}`).
- [ ] `frontend/src/auth/AuthContext.tsx`:
      - estado `token`, `perfil`, `usuarioId`; na inicialização, se `getToken()` existe e
        `getPerfil()` é `null` (sessão legada sem papel) → `clearToken()` e estado vazio (força novo
        login);
      - `login(email, senha): Promise<Perfil>` → `POST /api/auth/login`,
        `salvarSessao(data.token, data.perfil, data.usuarioId)`, atualiza o estado, dispara
        `void sincronizarFila()` e devolve `data.perfil`; `logout()` limpa a sessão;
      - valor do contexto expõe `token`, `perfil`, `usuarioId`, `login`, `logout`.
- [ ] `frontend/src/pages/LoginPage.tsx`:
      - com `token` presente → `<Navigate to={perfil === 'Responsavel' ? '/dia-do-jogo' : '/inicio'} replace />`;
      - após `await login(email, senha)` → navega para `/dia-do-jogo` quando o perfil é
        `Responsavel`, senão `/inicio`;
      - subtítulo do cartão de login passa a `Acesso ao sistema`.
- [ ] `frontend/src/App.tsx`:
      - para `perfil === 'Responsavel'`: apenas `/login`, a rota protegida com `<Layout>` contendo
        `/dia-do-jogo` e `path="*"` → `<Navigate to="/dia-do-jogo" replace />`;
      - para `Admin` (e `perfil === null`): todas as rotas atuais mais a rota `/usuarios` da tela de
        Acessos (`<Route path="/usuarios" element={<UsuariosPage />} />`, ver FR-010).
- [ ] `frontend/src/components/Layout.tsx`:
      - `const ehResponsavel = perfil === 'Responsavel';`
      - quando `ehResponsavel`: não renderiza `<nav>` (nem o menu Cadastros) nem
        `<BarraInferior>`/`<FolhaMais>`; mantém marca e botão `Sair`.
- [ ] `frontend/src/lib/navegacao.ts`: `CADASTROS` ganha
      `{ para: '/usuarios', label: 'Acessos', icone: 'acessos' }` no fim (depois de `/estadios`);
      `ORDEM_MAIS` ganha `'/usuarios'` depois de `'/estadios'` (para o menu "Mais" do celular
      alcançar Acessos).
- [ ] `frontend/src/components/Icone.tsx`: `NomeIcone` ganha `'acessos'` e `CAMINHOS` ganha
      `acessos: 'M21 2l-2 2m-7.61 7.61a5.5 5.5 0 1 1-7.778 7.778 5.5 5.5 0 0 1 7.777-7.777zm0 0L15.5 7.5m0 0l3 3L22 7l-3-3m-3.5 3.5L19 4'`.

### FR-009: Frontend — Dia do Jogo para o responsável

- [ ] `frontend/src/pages/DiaDoJogoPage.tsx`:
      - `const { perfil } = useAuth();` e `const ehResponsavel = perfil === 'Responsavel';`
        (além dos imports já existentes);
      - carregar a lista de jogos: `ehResponsavel ? await obterResponsavelJogos() : (await api.get<Jogo[]>('/api/jogos')).data`;
      - ao selecionar o jogo, quando `ehResponsavel`:
        - `const van = await obterResponsavelJogo(alvo);` + `obterCheckins(alvo)` em `Promise.all`;
        - monta `alocacoes` sintética com **uma** rota e **uma** van (a do responsável), sem spin e
          sem escalados/pendentes:
          ```ts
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
          ```
        - `setCheckins(Object.fromEntries(checkinsRes.map((c) => [c.participanteId, c])))`
          (mesmo padrão atual); Admin continua com `obterAlocacao` + `/api/participantes` +
          `obterCheckins`;
      - o botão `Finalizar jogo` do cabeçalho do jogo **não** é renderizado quando `ehResponsavel`
        (o selo `<span className="selo selo-finalizado">Finalizado</span>` continua para os dois
        perfis quando o jogo está finalizado);
      - quando `ehResponsavel && !carregando && jogos.length === 0` → `<p className="vazio">Nenhum jogo em que você é responsável de van.</p>`
        (antes do caso `!jogoId`); para Admin, o comportamento atual permanece
        (`Selecione um jogo para começar.`);
      - marcar/desmarcar e a fila offline (`embarcar`/`desembarcar`/`filaCheckins`) **não mudam de
        código**: usam os mesmos endpoints, com o escopo de van validado no backend;
      - com jogo finalizado o responsável continua vendo a van dele em modo somente leitura
        (`disabled={ocupado || finalizado}` e aviso `Jogo finalizado. Não é possível alterar.` já
        existentes).

### FR-010: Frontend — tela de Acessos (Admin)

- [ ] Novo `frontend/src/pages/UsuariosPage.tsx`:
      - `CabecalhoPagina titulo="Acessos" subtitulo="Administradores e responsáveis de van."`;
      - primeiro load: `listarUsuarios()` (estado `carregando`); a rota `/usuarios` não existe para o
        perfil `Responsavel` (FR-008) — a tela é sempre Admin;
      - **lista** em `TabelaRolavel` com `<thead>` (`Perfil`, `E-mail`, `Participante`, `Ações`):
        - `Perfil`: `Admin` → `Administrador`, `Responsavel` → `Responsável`;
        - `Participante`: `usuario.participanteNome ?? '—'`;
        - `Ações`: botão `Excluir` com `disabled={usuario.id === usuarioIdAtual}`
          (`usuarioIdAtual` de `useAuth()`), com `window.confirm(`Excluir o acesso de "${usuario.email}"?`)`,
          `await excluirUsuario(usuario.id)` → recarrega a lista; erro →
          `setErro(apiErrorMessage(error))`;
      - **formulário de novo acesso** (`<form className="formulario">` ou `cartao`), campos:
        - select `Perfil` com `<option value="Admin">Administrador</option>` e
          `<option value="Responsavel">Responsável</option>`;
        - input `E-mail` (`type="email"`, `required`, `autoComplete="off"`);
        - input `Senha` (`type="password"`, `required`, `minLength={6}`, `autoComplete="new-password"`);
        - quando `perfil === 'Responsavel'` (estado `perfil`/`setPerfil` do formulário), campo
          compacto `.campo-seletor` (rótulo `Participante responsável`) com `.seletor-linha`:
          - sem seleção: texto `Nenhum participante selecionado` + botão `Escolher`; com seleção:
            nome + selo da rota (`.selo.selo-rota`) + botão `Trocar` (reabre o modal);
          - abre um **modal** (`.modal-fundo`/`.modal`/`.modal-topo`/`.acoes`, mesmo padrão do
            `ModalPreLista`) com `CampoBusca` (`placeholder="Pesquisar por nome"`, `autoFocus`) +
            `useBusca(participantes, busca, textosDoParticipante)` com
            `textosDoParticipante = (p: Participante) => [p.nome]`;
          - resultados em `<ul className="escolher-lista">` (rolável, `max-height: 46vh`) com um
            `<button>` por participante (nome + `.selo.selo-rota` da rota; o selecionado recebe a
            classe `ativo`), limitado a **40** itens exibidos; quando há mais, mostra
            `Mostrando 40 de {total}. Refine a busca para ver outros.`;
          - `Escolher` abre com `busca` vazia e foco no campo de busca (`CampoBusca` ganha a prop
            opcional `autoFocus`); clicar num resultado define `participanteId` e fecha o modal;
            `Escape`, o backdrop e os botões `Fechar` fecham o modal e devolvem o foco ao botão
            `Escolher`/`Trocar`;
          - estado vazio da busca: `Nenhum participante encontrado.`;
          - a lista de participantes vem de `api.get<Participante[]>('/api/participantes')` (Admin);
            ordenada por nome (`localeCompare(..., 'pt-BR', { sensitivity: 'base' })`);
          - aviso abaixo do campo: `O responsável vê apenas a van em que este participante é o responsável.`
        - botão `Criar acesso` (`disabled={enviando}`); exige participante escolhido quando
          `Responsavel` (backend também valida);
        - submit: `criarUsuario({ email, senha, perfil, participanteId: perfil === 'Responsavel' ? participanteId : null })`;
          sucesso → limpa e-mail, senha, busca e participante, mantém o perfil selecionado e recarrega
          a lista; erro → `setErro(apiErrorMessage(error))`;
      - estados: `carregando` → `<p className="carregando">Carregando…</p>`;
        erro → `<p className="erro">{erro}</p>`;
        `usuarios.length === 0` → `<p className="vazio">Nenhum acesso cadastrado.</p>`;
      - reusa as classes existentes (`.pagina-topo`, `.formulario`, `.cartao`, `.tabela-rolavel`,
        `.acoes`, `.selo.selo-rota`, `.modal*`, `.vazio`, `.erro`, `.carregando`); o CSS novo se
        limita ao bloco `Acessos: seletor de participante` (`.campo-seletor*`, `.seletor-*`,
        `.escolher-lista*`, `.modal .formulario`).
- [ ] `frontend/src/App.tsx`: rota `/usuarios` (apenas no bloco Admin).

### FR-011: Testes (backend)

- [ ] Novo `ResponsavelVanTests.cs`: construtor com `usuarioId` vazio → `"Usuário é obrigatório."`;
      `participanteId` vazio → `"Participante é obrigatório."`; construtor válido grava campos.
- [ ] Novo `ResponsavelVanServiceTests.cs` (fakes de `IResponsavelVanRepository`, `IJogoRepository`,
      `IAlocacaoRepository`, `IParticipanteRepository`):
      - `ListarJogosAsync`: sem vínculo → lista vazia; com vínculo → só os jogos em que uma van tem
        `ResponsavelId == participanteId`, com os campos do `JogoResponse`;
      - `ObterJogoAsync`: jogo inexistente → `null`; sem vínculo → `null`; participante não é
        responsável de van no jogo → `null`; responsável → `vanId`, `rota`,
        `responsavelParticipanteId`, `finalizado` e `Pessoas` ordenadas por nome pt-BR (ignorando
        caixa/acento);
      - `ObterParticipantesDaVanAsync`: `null` sem vínculo / sem van / jogo inexistente; lista de ids
        da sua van quando é responsável; nunca inclui pessoas de outra van nem de spin.
- [ ] `CheckinServiceTests` (atualizar `CriarServico` para injetar `ResponsavelVanService` com fakes
      + casos novos):
      - `ListarDoResponsavelAsync`: devolve só check-ins da van do responsável; jogo inexistente ou
        não responsável → `null`;
      - `MarcarEmbarqueDoResponsavelAsync`/`DesmarcarEmbarqueDoResponsavelAsync`: participante da van
        marca/desmarca; participante fora da van → `"Participante não está na sua van."`; jogo
        finalizado → `"Jogo finalizado. Não é possível alterar."`; não responsável/jogo inexistente
        → `null`;
      - os testes atuais do Admin continuam passando sem mudança de expectativa.
- [ ] Novo `UsuarioServiceTests.cs` (fakes de `IUsuariosIdentity`, `IResponsavelVanRepository`,
      `IParticipanteRepository`):
      - `ListarAsync`: Admin e Responsável listados com perfil/nome; usuário sem papel ignorado;
        responsável sem vínculo/participante inexistente → `ParticipanteId`/`ParticipanteNome` `null`;
        ordenado por e-mail;
      - `CriarAsync`: e-mail inválido → `"Informe um e-mail válido."`; perfil inválido →
        `"Perfil inválido."`; senha curta → `"A senha deve ter ao menos 6 caracteres."`; responsável
        sem participante → `"Selecione o participante responsável."`; participante inexistente →
        `"Participante não encontrado."`; participante já com acesso → `"Este participante já possui um acesso."`;
        e-mail repetido → `"E-mail já cadastrado."`; cria Admin sem vínculo; cria Responsável com
        vínculo; falha ao adicionar papel/vínculo → usuário é excluído (compensação);
      - `ExcluirAsync`: inexistente → `false`; excluir a si mesmo →
        `"Não é possível excluir o próprio usuário."`; excluir o último admin →
        `"Não é possível excluir o último administrador."`; excluir outro admin quando há ≥ 2 →
        `true`; excluir responsável remove o vínculo e devolve `true`.
- [ ] `JwtTokenServiceTests`: atualizar para a nova assinatura (`GenerateToken(user, papeis)`) e
      cobrir: token contém `sub`, `email` e uma claim `ClaimTypes.Role` por papel; sem papéis, nenhuma
      claim de papel; `Jwt:Key` ausente continua lançando `InvalidOperationException`.
- [ ] Fakes atualizados: os 3 fakes de `IAlocacaoRepository` existentes
      (`TestFakes.FakeAlocacaoRepository`, `AlocacaoResponsavelTests`, `ListaOficialServiceTests`)
      ganham `GetJogoIdsPorResponsavelAsync`; `TestFakes` ganha `FakeResponsavelVanRepository` e
      `FakeUsuariosIdentity`.

## Non-Functional Requirements

### NFR-001: Backend — build e testes

- [ ] `dotnet build backend/CaronaAlvinegra.sln` (prefixo da **L1**) com **0 erros e 0 avisos**.
- [ ] `dotnet test` com **100%** dos testes passando (incluindo os 412 atuais).

### NFR-002: Frontend — build e CSS

- [ ] `npm run build` (= `tsc --noEmit && vite build`) com exit 0.
- [ ] `frontend/src/index.css` ganha apenas o bloco `Acessos: seletor de participante`; CSS
      compilado `28.466` bytes / `6.218` gzip (tetos 28.672 / 7.168).

### NFR-003: Migração aditiva e reversível

- [ ] `AddResponsavelVan` só cria a tabela `ResponsaveisVan`, o índice único
      `IX_ResponsaveisVan_ParticipanteId` e a FK cascade para `Participantes`; `Down` derruba a
      tabela. **Não** cria/derruba tabelas do Identity.
- [ ] `docker compose up -d --build backend frontend` aplica a migração; `\d "ResponsaveisVan"`
      mostra as colunas e a FK; as tabelas de papel do Identity continuam intactas.

### NFR-004: Smoke

- [ ] Startup: papéis `Admin` e `Responsavel` existem em `AspNetRoles`; o usuário semeado está em
      `AspNetUserRoles` com o papel `Admin`.
- [ ] Login admin → `200 { token, perfil: "Admin", usuarioId }`; chamadas admin continuam `200`.
- [ ] `POST /api/usuarios` cria um `Responsavel` vinculado a um participante → `201`; repetir o
      mesmo participante → `400 "Este participante já possui um acesso."`; mesmo e-mail →
      `400 "E-mail já cadastrado."`.
- [ ] Login do responsável → `200` com `perfil: "Responsavel"`.
- [ ] Responsável: `GET /api/responsavel/jogos` → só jogos em que ele é responsável de van;
      `GET /api/responsavel/jogos/{id}` → `200` com a van dele e as pessoas; `GET /api/jogos/{id}/checkins`
      → só check-ins da van dele; `POST .../embarcar/ida` em pessoa da van → `200`; em pessoa de
      outra van/spin → `400 "Participante não está na sua van."`; em jogo em que não é responsável →
      `404`.
- [ ] Responsável recebe `403` em: `GET /api/jogos`, `GET /api/participantes`, `GET /api/painel`,
      `POST /api/jogos/{id}/finalizar`, `POST /api/jogos/{id}/alocar`, `GET /api/usuarios`,
      `GET /api/premiacao`.
- [ ] `GET /api/usuarios` (admin) lista o admin (sem participante) e o responsável (com nome).
- [ ] Excluir o responsável → `204`; o token do responsável deixa de funcionar (`401`) na chamada
      seguinte; excluir a si mesmo → `400 "Não é possível excluir o próprio usuário."`; excluir o
      único admin → `400 "Não é possível excluir o último administrador."`.
- [ ] No frontend: login do responsável cai em `/dia-do-jogo`, sem menu superior/barra inferior,
      só com o seletor de jogos dele, a van dele e os botões de ida/volta (sem `Finalizar jogo`);
      digitar `/jogos` na URL redireciona para `/dia-do-jogo`; login do admin mostra a navegação
      completa e `Acessos` em Cadastros; a tela cria/exclui acessos e a busca de participante filtra
      ignorando acento/caixa.

## Constraints

- Sem dependência nova (backend ou frontend).
- `frontend/src/index.css` ganha apenas o bloco `Acessos: seletor de participante`
  (`.campo-seletor*`, `.seletor-*`, `.escolher-lista*`, `.modal .formulario`).
- Papéis e perfis: `"Admin"` e `"Responsavel"` (sem acento) no banco, no JWT e na API; rótulos da
  UI: `Administrador` e `Responsável`.
- Mensagens exatas: `"Usuário sem perfil de acesso."`, `"Usuário não existe mais."`,
  `"Usuário é obrigatório."`, `"Participante é obrigatório."`, `"Informe um e-mail válido."`,
  `"Perfil inválido."`, `"A senha deve ter ao menos 6 caracteres."`,
  `"Selecione o participante responsável."`, `"Participante não encontrado."`,
  `"Este participante já possui um acesso."`, `"E-mail já cadastrado."`,
  `"Não é possível excluir o próprio usuário."`,
  `"Não é possível excluir o último administrador."`, `"Participante não está na sua van."`.
- O responsável **somente** acessa: `/dia-do-jogo` no frontend e, no backend, os endpoints
  `api/responsavel/**` e os check-ins do jogo (`GET`/`POST embarcar`/`desembarcar`).
- Nenhuma resposta do responsável expõe CPF, WhatsApp ou dados de outras vans/spins.
- Um login de responsável ↔ um participante (índice único em `ParticipantesId`); mais de um login
  para o mesmo participante é rejeitado.
- Sem alteração de comportamento para o Admin além do novo perfil na sessão/JWT e da tela Acessos.
- Arquivos intocados: `Alocador`, `ListaOficialService`, `PreListaService`, `VansPdfService`,
  `QuestPdfVansRenderer`, `PrevisaoDemandaService`, `CopilotoService`, `ExplicacaoAlocacaoService`,
  `Pseudonimizador`, `predictor/**`, `frontend/src/pwa/**` e os demais
  controllers (a política padrão Admin já os protege sem editá-los).

## Out of Scope

- Redefinir senha, alterar e-mail ou editar um acesso (o Admin exclui e cria de novo).
- Auto-inscrição, cadastro público ou "esqueci a senha".
- O responsável ser ligado a mais de uma van, a um spin ou a uma rota; ser responsável de van em
  jogos diferentes (o vínculo é ao participante: em cada jogo vale a van em que aquele participante
  é `ResponsavelId`).
- Refresh token, revogação manual de sessão ou logout forçado (a exclusão já invalida o token na
  próxima requisição).
- Mostrar o responsável na lista oficial, PDF, pré-lista, Biriba ou painel.
- Múltiplos administradores com permissões diferentes; papéis além de `Admin`/`Responsavel`.

## Edge Cases & Error States

- **Usuário existente sem papel** (ex.: criado manualmente fora do fluxo): login → `403`
  `"Usuário sem perfil de acesso."`.
- **Token legado (emitido antes desta spec, sem papel)**: os endpoints respondem `403` e o frontend
  descarta a sessão sem perfil no load, levando a `/login`.
- **Usuário excluído com token válido**: a próxima requisição → `401` (guarda `OnTokenValidated`);
  o interceptor do frontend limpa a sessão e volta para `/login`.
- **Responsável sem vínculo / participante removido**: `GET /api/responsavel/jogos` → `[]`; as
  demais rotas do responsável → `404`; a tela mostra `Nenhum jogo em que você é responsável de van.`.
- **Participante responsável removido da van** (`VanAlocada.RemoverParticipantes` zera o
  `ResponsavelId`): o jogo deixa de aparecer para aquele responsável.
- **Van de outra rota ou spin**: o responsável nunca vê nem marca (só a van com
  `ResponsavelId` igual ao participante vinculado).
- **Jogo finalizado**: o responsável vê a van em modo somente leitura (aviso + botões
  desabilitados); `POST` → `400 "Jogo finalizado. Não é possível alterar."`; não há botão
  `Finalizar jogo`.
- **Check-in offline sincronizando**: os itens da fila do PWA do responsável usam os mesmos
  endpoints; itens de pessoas fora da sua van recebem `400` e saem da fila com a mensagem (fluxo
  atual de `filaCheckins`).
- **Participante com CPF/WhatsApp**: nunca aparecem para o responsável (DTO só tem `id` e `nome`).
- **Excluir participante vinculado**: o vínculo cai por cascade; o login fica sem vínculo (lista
  vazia, aparece em Acessos com participante `—`) e o Admin pode excluí-lo.
- **Admin com o mesmo e-mail**: `400 "E-mail já cadastrado."` (comparação normalizada do Identity).
- **Tentar excluir a si mesmo**: `400 "Não é possível excluir o próprio usuário."`.
- **Tentar excluir o último admin**: `400 "Não é possível excluir o último administrador."`.
- **SeedAdmin sem configuração**: os papéis são criados, nenhum usuário é semeado/promovido.
- **Sem token / expirado**: `401` (interceptor leva a `/login`).
