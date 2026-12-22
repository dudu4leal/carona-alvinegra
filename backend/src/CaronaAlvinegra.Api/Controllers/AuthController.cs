using CaronaAlvinegra.Api.Contracts;
using CaronaAlvinegra.Application;
using CaronaAlvinegra.Infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace CaronaAlvinegra.Api.Controllers;

[ApiController]
[Route("api/auth")]
[AllowAnonymous]
public class AuthController : ControllerBase
{
    private readonly UserManager<IdentityUser> _userManager;
    private readonly JwtTokenService _jwtTokenService;

    public AuthController(UserManager<IdentityUser> userManager, JwtTokenService jwtTokenService)
    {
        _userManager = userManager;
        _jwtTokenService = jwtTokenService;
    }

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
}
