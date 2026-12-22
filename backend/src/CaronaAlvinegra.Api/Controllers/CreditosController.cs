using CaronaAlvinegra.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CaronaAlvinegra.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/creditos")]
public class CreditosController : ControllerBase
{
    private readonly CreditoService _creditos;

    public CreditosController(CreditoService creditos)
    {
        _creditos = creditos;
    }

    [HttpDelete("{creditoId:guid}")]
    public async Task<IActionResult> Cancelar(Guid creditoId)
    {
        return await _creditos.CancelarCreditoAsync(creditoId) ? NoContent() : NotFound();
    }
}
