using CaronaAlvinegra.Application.Dtos;
using CaronaAlvinegra.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CaronaAlvinegra.Api.Controllers;

[ApiController]
[Route("api/jogos/{jogoId}")]
[Authorize]
public class AlocacoesController : ControllerBase
{
    private readonly AlocacaoService _service;

    public AlocacoesController(AlocacaoService service)
    {
        _service = service;
    }

    [HttpPost("alocar")]
    public async Task<ActionResult<List<AlocacaoResponse>>> Alocar(Guid jogoId)
    {
        var resultado = await _service.AlocarJogoAsync(jogoId);
        return resultado is null ? NotFound() : Ok(resultado);
    }

    [HttpGet("alocacao")]
    public async Task<ActionResult<List<AlocacaoResponse>>> Obter(Guid jogoId)
    {
        var resultado = await _service.ObterAsync(jogoId);
        return resultado is null ? NotFound() : Ok(resultado);
    }

    [HttpGet("alocacao/resumo")]
    public async Task<ActionResult<List<RotaResumoResponse>>> ObterResumo(Guid jogoId)
    {
        var resultado = await _service.ObterResumoAsync(jogoId);
        return resultado is null ? NotFound() : Ok(resultado);
    }

    [HttpPost("alocacao/vans")]
    public async Task<ActionResult<VanAlocadaResponse>> CriarVan(Guid jogoId, [FromBody] CriarVanRequest request)
    {
        var response = await _service.CriarVanAsync(jogoId, request.Rota);
        return response is null ? NotFound() : StatusCode(StatusCodes.Status201Created, response);
    }

    [HttpDelete("alocacao/vans/{vanId}")]
    public async Task<IActionResult> RemoverVan(Guid jogoId, Guid vanId)
    {
        var resultado = await _service.RemoverVanAsync(jogoId, vanId);

        if (resultado is null || resultado == false)
            return NotFound();

        return NoContent();
    }

    [HttpPut("alocacao/vans/{vanId}")]
    public async Task<ActionResult<VanAlocadaResponse>> DefinirResponsavelVan(
        Guid jogoId, Guid vanId, [FromBody] DefinirResponsavelVanRequest request)
    {
        var response = await _service.DefinirResponsavelVanAsync(
            jogoId, vanId, request.Motorista, request.ResponsavelId);

        return response is null ? NotFound() : Ok(response);
    }

    [HttpPost("alocacao/spins")]
    public async Task<ActionResult<SpinAlocadoResponse>> CriarSpin(Guid jogoId, [FromBody] CriarSpinRequest request)
    {
        var response = await _service.CriarSpinAsync(jogoId, request.Rota);
        return response is null ? NotFound() : StatusCode(StatusCodes.Status201Created, response);
    }

    [HttpDelete("alocacao/spins/{spinId}")]
    public async Task<IActionResult> RemoverSpin(Guid jogoId, Guid spinId)
    {
        var resultado = await _service.RemoverSpinAsync(jogoId, spinId);

        if (resultado is null || resultado == false)
            return NotFound();

        return NoContent();
    }

    [HttpPost("alocacao/mover")]
    public async Task<ActionResult<List<AlocacaoResponse>>> Mover(
        Guid jogoId, [FromBody] MoverParticipantesRequest request)
    {
        var resultado = await _service.MoverAsync(jogoId, request);
        return resultado is null ? NotFound() : Ok(resultado);
    }
}
