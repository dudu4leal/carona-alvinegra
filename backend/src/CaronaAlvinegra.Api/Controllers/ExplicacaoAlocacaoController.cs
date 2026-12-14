using CaronaAlvinegra.Application.Dtos;
using CaronaAlvinegra.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace CaronaAlvinegra.Api.Controllers;

[ApiController]
[Route("api/jogos/{jogoId}/alocacao/explicacao")]
[Authorize]
public class ExplicacaoAlocacaoController : ControllerBase
{
    private readonly ExplicacaoAlocacaoService _service;

    public ExplicacaoAlocacaoController(ExplicacaoAlocacaoService service)
    {
        _service = service;
    }

    [HttpPost]
    public async Task<ActionResult<ExplicacaoAlocacaoResponse>> Explicar(
        Guid jogoId,
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] ExplicarAlocacaoRequest? request,
        CancellationToken cancellationToken)
    {
        var resultado = await _service.ExplicarAsync(jogoId, request?.Rota, cancellationToken);
        return resultado is null ? NotFound() : Ok(resultado);
    }
}
