using CaronaAlvinegra.Application.Dtos;
using CaronaAlvinegra.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CaronaAlvinegra.Api.Controllers;

[ApiController]
[Route("api/jogos/{jogoId}/participantes")]
[Authorize]
public class JogoParticipantesController : ControllerBase
{
    private readonly ConvocacaoService _service;
    private readonly CancelamentoService _cancelamento;

    public JogoParticipantesController(ConvocacaoService service, CancelamentoService cancelamento)
    {
        _service = service;
        _cancelamento = cancelamento;
    }

    [HttpGet]
    public async Task<ActionResult<List<ConvocadoResponse>>> Listar(Guid jogoId)
    {
        var resultado = await _service.ListarAsync(jogoId);
        return resultado is null ? NotFound() : Ok(resultado);
    }

    [HttpPost]
    public async Task<ActionResult<List<ConvocadoResponse>>> Convocar(
        Guid jogoId, [FromBody] ConvocarParticipantesRequest request)
    {
        var resultado = await _service.AdicionarAsync(jogoId, request.ParticipanteIds);
        return resultado is null ? NotFound() : Ok(resultado);
    }

    [HttpDelete("{participanteId}")]
    public async Task<IActionResult> Remover(Guid jogoId, Guid participanteId)
    {
        var resultado = await _service.RemoverAsync(jogoId, participanteId);

        if (resultado is null || resultado == false)
            return NotFound();

        return NoContent();
    }

    [HttpPost("remover")]
    public async Task<ActionResult<RemoverParticipantesResponse>> RemoverVarios(
        Guid jogoId, [FromBody] RemoverParticipantesRequest request)
    {
        var resultado = await _service.RemoverVariosAsync(jogoId, request.ParticipanteIds);
        return resultado is null ? NotFound() : Ok(resultado);
    }

    [HttpPost("{participanteId}/cancelar")]
    public async Task<ActionResult<CancelamentoResponse>> Cancelar(
        Guid jogoId, Guid participanteId, [FromBody] CancelarParticipacaoRequest request)
    {
        var resultado = await _cancelamento.CancelarAsync(jogoId, participanteId, request.Credito);
        return resultado is null ? NotFound() : Ok(resultado);
    }
}
