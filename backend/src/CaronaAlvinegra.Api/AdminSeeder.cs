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

        if (!string.IsNullOrWhiteSpace(email) && !string.IsNullOrWhiteSpace(password))
            await SemearAdminAsync(scope, logger, email, password);

        // Repara instalações anteriores aos papéis (Spec 370): sem nenhum Admin, ninguém consegue entrar.
        var usuarios = scope.ServiceProvider.GetRequiredService<UsuarioService>();
        var promovido = await usuarios.GarantirAdministradorAsync(email);

        if (promovido is not null)
            logger.LogWarning("Papel Admin atribuído ao administrador legado {Email}.", promovido);
        else if (await scope.ServiceProvider.GetRequiredService<IUsuariosIdentity>().ContarAdminsAsync() == 0)
            logger.LogError(
                "Nenhum usuário com papel Admin: defina SeedAdmin__Email com o e-mail do administrador.");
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
