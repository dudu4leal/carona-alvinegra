using CaronaAlvinegra.Application.Dtos;
using CaronaAlvinegra.Application.Services;
using CaronaAlvinegra.Domain.Enums;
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

    [HttpPost("{participanteId}/embarcar/{sentido}")]
    public async Task<ActionResult<CheckinResponse>> Embarcar(
        Guid jogoId, Guid participanteId, SentidoEmbarque sentido)
    {
        var resultado = await _service.MarcarEmbarqueAsync(jogoId, participanteId, sentido);
        return resultado is null ? NotFound() : Ok(resultado);
    }

    [HttpPost("{participanteId}/desembarcar/{sentido}")]
    public async Task<ActionResult<CheckinResponse>> Desembarcar(
        Guid jogoId, Guid participanteId, SentidoEmbarque sentido)
    {
        var resultado = await _service.DesmarcarEmbarqueAsync(jogoId, participanteId, sentido);
        return resultado is null ? NotFound() : Ok(resultado);
    }
}
