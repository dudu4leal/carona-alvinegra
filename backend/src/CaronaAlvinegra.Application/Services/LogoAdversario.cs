using CaronaAlvinegra.Domain.Entities;

namespace CaronaAlvinegra.Application.Services;

public static class LogoAdversario
{
    public static string? DataUrl(Adversario adversario) =>
        adversario.Logo is null || adversario.LogoContentType is null
            ? null
            : $"data:{adversario.LogoContentType};base64,{Convert.ToBase64String(adversario.Logo)}";
}
