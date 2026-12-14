using CaronaAlvinegra.Application.Dtos;
using CaronaAlvinegra.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CaronaAlvinegra.Api.Controllers;

[ApiController]
[Route("api/jogos/{jogoId}/previsao-demanda")]
[Authorize]
public class PrevisaoDemandaController : ControllerBase
{
    private readonly PrevisaoDemandaService _service;

    public PrevisaoDemandaController(PrevisaoDemandaService service)
    {
        _service = service;
    }

    [HttpGet]
    public async Task<ActionResult<PrevisaoDemandaResponse>> Obter(Guid jogoId, CancellationToken cancellationToken)
    {
        var previsao = await _service.PreverAsync(jogoId, cancellationToken);
        return previsao is null ? NotFound() : Ok(previsao);
    }
}
