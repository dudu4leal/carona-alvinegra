using CaronaAlvinegra.Application.Dtos;
using CaronaAlvinegra.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CaronaAlvinegra.Api.Controllers;

[ApiController]
[Route("api/jogos/{jogoId}/checkins")]
[Authorize]
public class CheckinsController : ControllerBase
{
    private readonly CheckinService _service;

    public CheckinsController(CheckinService service)
    {
        _service = service;
    }

    [HttpGet]
    public async Task<ActionResult<List<CheckinResponse>>> Listar(Guid jogoId)
    {
        var resultado = await _service.ListarAsync(jogoId);
        return resultado is null ? NotFound() : Ok(resultado);
    }

    [HttpPost("{participanteId}/embarcar")]
    public async Task<ActionResult<CheckinResponse>> Embarcar(Guid jogoId, Guid participanteId)
    {
        var resultado = await _service.MarcarEmbarqueAsync(jogoId, participanteId);
        return resultado is null ? NotFound() : Ok(resultado);
    }

    [HttpPost("{participanteId}/desembarcar")]
    public async Task<ActionResult<CheckinResponse>> Desembarcar(Guid jogoId, Guid participanteId)
    {
        var resultado = await _service.DesmarcarEmbarqueAsync(jogoId, participanteId);
        return resultado is null ? NotFound() : Ok(resultado);
    }
}
