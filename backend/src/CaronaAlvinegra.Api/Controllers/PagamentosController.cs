using CaronaAlvinegra.Application.Dtos;
using CaronaAlvinegra.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CaronaAlvinegra.Api.Controllers;

[ApiController]
[Route("api/jogos/{jogoId}/pagamentos")]
[Authorize]
public class PagamentosController : ControllerBase
{
    private readonly PagamentoService _service;
    private readonly CreditoService _creditos;

    public PagamentosController(PagamentoService service, CreditoService creditos)
    {
        _service = service;
        _creditos = creditos;
    }

    [HttpGet]
    public async Task<ActionResult<List<PagamentoResponse>>> Listar(Guid jogoId)
    {
        return Ok(await _service.ListarPorJogoAsync(jogoId));
    }

    [HttpPost("{participanteId}/usar-credito")]
    public async Task<ActionResult<UsarCreditoResponse>> UsarCredito(Guid jogoId, Guid participanteId)
    {
        var resultado = await _creditos.UsarAsync(jogoId, participanteId);
        return resultado is null ? NotFound() : Ok(resultado);
    }

    [HttpPost("{participanteId}/marcar-pago")]
    public async Task<ActionResult<PagamentoResponse>> MarcarPago(Guid jogoId, Guid participanteId)
    {
        var pagamento = await _service.MarcarPagoAsync(jogoId, participanteId);
        return pagamento is null ? NotFound() : Ok(pagamento);
    }

    [HttpPost("{participanteId}/desmarcar-pago")]
    public async Task<ActionResult<DesmarcarPagamentoResponse>> DesmarcarPago(Guid jogoId, Guid participanteId)
    {
        var resultado = await _service.DesmarcarPagoAsync(jogoId, participanteId);
        return resultado is null ? NotFound() : Ok(resultado);
    }

    [HttpPost("marcar-pago")]
    public async Task<ActionResult<MarcarPagamentosResponse>> MarcarPagoVarios(
        Guid jogoId, [FromBody] MarcarPagamentosRequest request)
    {
        var resultado = await _service.MarcarPagoVariosAsync(jogoId, request.ParticipanteIds);
        return resultado is null ? NotFound() : Ok(resultado);
    }

    [HttpPost("desmarcar-pago")]
    public async Task<ActionResult<DesmarcarPagamentosResponse>> DesmarcarPagoVarios(
        Guid jogoId, [FromBody] DesmarcarPagamentosRequest request)
    {
        var resultado = await _service.DesmarcarPagoVariosAsync(jogoId, request.ParticipanteIds);
        return resultado is null ? NotFound() : Ok(resultado);
    }
}
