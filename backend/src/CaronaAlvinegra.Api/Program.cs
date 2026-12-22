using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using System.Text.Json.Serialization;
using CaronaAlvinegra.Api;
using CaronaAlvinegra.Api.Middleware;
using CaronaAlvinegra.Application;
using CaronaAlvinegra.Application.Interfaces;
using CaronaAlvinegra.Application.Options;
using CaronaAlvinegra.Application.Services;
using CaronaAlvinegra.Domain.Services;
using CaronaAlvinegra.Infrastructure.Data;
using CaronaAlvinegra.Infrastructure.Pdf;
using CaronaAlvinegra.Infrastructure.Repositories;
using CaronaAlvinegra.Infrastructure.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers()
    .AddJsonOptions(options =>
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder.Services.AddCors(options => options.AddDefaultPolicy(policy =>
    policy.AllowAnyOrigin().AllowAnyMethod().AllowAnyHeader()));

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException(
        "Connection string 'DefaultConnection' não configurada. Defina ConnectionStrings:DefaultConnection (appsettings.Development.json) ou a variável de ambiente ConnectionStrings__DefaultConnection.");

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseNpgsql(connectionString));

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

var jwtKey = builder.Configuration["Jwt:Key"]
    ?? throw new InvalidOperationException(
        "Jwt:Key não configurada. Defina Jwt:Key (appsettings.Development.json) ou a variável de ambiente Jwt__Key.");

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
builder.Services.AddScoped<JwtTokenService>();
builder.Services.AddScoped<IResponsavelVanRepository, ResponsavelVanRepository>();
builder.Services.AddScoped<IUsuariosIdentity, IdentityUsuarios>();
builder.Services.AddScoped<UsuarioService>();
builder.Services.AddScoped<ResponsavelVanService>();
builder.Services.AddScoped<IGrupoRepository, GrupoRepository>();
builder.Services.AddScoped<IParticipanteRepository, ParticipanteRepository>();
builder.Services.AddScoped<GrupoService>();
builder.Services.AddScoped<ParticipanteService>();
builder.Services.AddScoped<IJogoRepository, JogoRepository>();
builder.Services.AddScoped<IAdversarioRepository, AdversarioRepository>();
builder.Services.AddScoped<AdversarioService>();
builder.Services.AddScoped<ICompeticaoRepository, CompeticaoRepository>();
builder.Services.AddScoped<CompeticaoService>();
builder.Services.AddScoped<IEstadioRepository, EstadioRepository>();
builder.Services.AddScoped<EstadioService>();
builder.Services.AddScoped<JogoService>();
builder.Services.AddScoped<IPagamentoRepository, PagamentoRepository>();
builder.Services.AddScoped<IParticipanteJogoRepository, ParticipanteJogoRepository>();
builder.Services.AddScoped<PagamentoService>();
builder.Services.AddScoped<ConvocacaoService>();
builder.Services.AddScoped<IAlocacaoRepository, AlocacaoRepository>();
builder.Services.AddScoped<IListaEsperaRepository, ListaEsperaRepository>();
builder.Services.AddScoped<Alocador>();
builder.Services.AddScoped<AlocacaoService>();
builder.Services.AddScoped<ListaOficialService>();
builder.Services.AddScoped<PreListaService>();
builder.Services.AddScoped<IVansPdfRenderer, QuestPdfVansRenderer>();
builder.Services.AddScoped<VansPdfService>();
builder.Services.AddScoped<IParametroFinanceiroRepository, ParametroFinanceiroRepository>();
builder.Services.AddScoped<ICustoJogoRepository, CustoJogoRepository>();
builder.Services.AddScoped<FinancasService>();
builder.Services.AddScoped<ICreditoParticipanteRepository, CreditoParticipanteRepository>();
builder.Services.AddScoped<CancelamentoService>();
builder.Services.AddScoped<CreditoService>();
builder.Services.Configure<LlmOptions>(builder.Configuration.GetSection("Llm"));
builder.Services.AddHttpClient<ILlmProvider, OpenAiCompativelLlmProvider>();
builder.Services.AddScoped<Pseudonimizador>();
builder.Services.AddScoped<ExplicacaoAlocacaoService>();
builder.Services.AddScoped<CopilotoService>();
builder.Services.AddScoped<ICheckinEmbarqueRepository, CheckinEmbarqueRepository>();
builder.Services.AddScoped<CheckinService>();
builder.Services.AddSingleton<TimeProvider>(TimeProvider.System);
builder.Services.AddScoped<PainelService>();
builder.Services.AddScoped<PremiacaoService>();
builder.Services.Configure<PrevisaoOptions>(builder.Configuration.GetSection("Previsao"));
builder.Services.AddHttpClient<IPrevisorDemanda, PrevisorDemandaPythonClient>();
builder.Services.AddScoped<PrevisaoDemandaService>();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    const int maxAttempts = 10;
    for (var attempt = 1; attempt <= maxAttempts; attempt++)
    {
        try
        {
            db.Database.Migrate();
            break;
        }
        catch (Exception ex) when (attempt < maxAttempts)
        {
            app.Logger.LogWarning(ex,
                "Migration attempt {Attempt}/{Max} failed; retrying in 3s.",
                attempt, maxAttempts);
            Thread.Sleep(TimeSpan.FromSeconds(3));
        }
    }
}

await app.Services.SeedAdminUserAsync();

app.UseMiddleware<DomainExceptionMiddleware>();

app.UseCors();
app.UseAuthentication();
app.UseAuthorization();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.MapGet("/health", () => Results.Ok("Healthy"));
// Sem RequireAuthorization() global: a política padrão (Admin) já vale para cada [Authorize];
// [Authorize(Roles = ...)] e [AllowAnonymous] precisam sobrepor a política padrão.
app.MapControllers();

app.Run();
