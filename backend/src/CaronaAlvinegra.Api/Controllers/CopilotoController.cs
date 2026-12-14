using CaronaAlvinegra.Application.Dtos;
using CaronaAlvinegra.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace CaronaAlvinegra.Api.Controllers;

[ApiController]
[Route("api/jogos/{jogoId}/copiloto")]
[Authorize]
public class CopilotoController : ControllerBase
{
    private readonly CopilotoService _service;

    public CopilotoController(CopilotoService service)
    {
        _service = service;
    }

    [HttpPost("interpretar")]
    public async Task<ActionResult<CopilotoRespostaResponse>> Interpretar(
        Guid jogoId,
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] InterpretarComandoRequest? request,
        CancellationToken cancellationToken)
    {
        var resultado = await _service.InterpretarAsync(
            jogoId,
            request?.Comando,
            request?.Historico,
            cancellationToken);
        return resultado is null ? NotFound() : Ok(resultado);
    }
}
