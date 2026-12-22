using CaronaAlvinegra.Application;
using CaronaAlvinegra.Application.Interfaces;
using CaronaAlvinegra.Application.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace CaronaAlvinegra.Api;

public static class AdminSeeder
{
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
        var identidade = scope.ServiceProvider.GetRequiredService<IUsuariosIdentity>();

        // 1. Repara instalações anteriores aos papéis (Spec 370): sem nenhum Admin, ninguém consegue entrar.
        var usuarios = scope.ServiceProvider.GetRequiredService<UsuarioService>();
        var promovido = await usuarios.GarantirAdministradorAsync(email);

        if (promovido is not null)
            logger.LogWarning("Papel Admin atribuído ao administrador legado {Email}.", promovido);

        // 2. Já existe Admin: o seed não mexe em mais nada — em especial, não recria a conta semeada
        //    (evita um "admin fantasma" com a senha antiga depois que o operador troca as credenciais).
        if (await identidade.ContarAdminsAsync() > 0)
            return;

        // 3. Instalação nova (nenhum usuário): cria a conta semeada com papel Admin.
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            logger.LogError(
                "Nenhum usuário com papel Admin: defina SeedAdmin__Email e SeedAdmin__Password.");
            return;
        }

        await SemearAdminAsync(scope, logger, email, password);
    }

    private static async Task SemearAdminAsync(
        IServiceScope scope, ILogger logger, string email, string password)
    {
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
}
