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
