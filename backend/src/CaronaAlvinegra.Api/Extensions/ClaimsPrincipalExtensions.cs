using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

namespace CaronaAlvinegra.Api.Extensions;

public static class ClaimsPrincipalExtensions
{
    public static string UsuarioId(this ClaimsPrincipal principal) =>
        principal.FindFirstValue(JwtRegisteredClaimNames.Sub) ?? string.Empty;
}
