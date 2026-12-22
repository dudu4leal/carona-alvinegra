using CaronaAlvinegra.Application.Dtos;
using CaronaAlvinegra.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CaronaAlvinegra.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/financas")]
public class FinancasController : ControllerBase
{
    private readonly FinancasService _service;

    public FinancasController(FinancasService service)
    {
        _service = service;
    }

    [HttpGet]
    public async Task<ActionResult<FinancasGeralResponse>> Geral([FromQuery] int? ano)
    {
        return Ok(await _service.ObterGeralAsync(ano));
    }

    [HttpGet("parametros")]
    public async Task<ActionResult<ParametroFinanceiroResponse>> Parametros()
    {
        return Ok(await _service.ObterParametrosAsync());
    }

    [HttpPut("parametros")]
    public async Task<ActionResult<ParametroFinanceiroResponse>> AtualizarParametros(
        [FromBody] ParametroFinanceiroRequest request)
    {
        return Ok(await _service.AtualizarParametrosAsync(request));
    }
}
