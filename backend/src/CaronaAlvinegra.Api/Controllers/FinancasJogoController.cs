using CaronaAlvinegra.Application.Dtos;
using CaronaAlvinegra.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CaronaAlvinegra.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/jogos/{jogoId}/financas")]
public class FinancasJogoController : ControllerBase
{
    private readonly FinancasService _service;

    public FinancasJogoController(FinancasService service)
    {
        _service = service;
    }

    [HttpGet]
    public async Task<ActionResult<FinancasJogoResponse>> Obter(Guid jogoId)
    {
        var financas = await _service.ObterDoJogoAsync(jogoId);
        return financas is null ? NotFound() : Ok(financas);
    }

    [HttpPost("custos")]
    public async Task<ActionResult<CustoJogoResponse>> CriarCusto(Guid jogoId, [FromBody] CustoJogoRequest request)
    {
        var custo = await _service.CriarCustoAsync(jogoId, request);
        return custo is null ? NotFound() : CreatedAtAction(nameof(Obter), new { jogoId }, custo);
    }

    [HttpPut("custos/{custoId:guid}")]
    public async Task<ActionResult<CustoJogoResponse>> AtualizarCusto(
        Guid jogoId, Guid custoId, [FromBody] CustoJogoRequest request)
    {
        var custo = await _service.AtualizarCustoAsync(jogoId, custoId, request);
        return custo is null ? NotFound() : Ok(custo);
    }

    [HttpDelete("custos/{custoId:guid}")]
    public async Task<IActionResult> ExcluirCusto(Guid jogoId, Guid custoId)
    {
        return await _service.ExcluirCustoAsync(jogoId, custoId) ? NoContent() : NotFound();
    }
}
