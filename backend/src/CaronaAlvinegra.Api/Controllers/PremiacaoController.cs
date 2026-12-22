using CaronaAlvinegra.Application.Dtos;
using CaronaAlvinegra.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CaronaAlvinegra.Api.Controllers;

[ApiController]
[Route("api/premiacao")]
[Authorize]
public class PremiacaoController : ControllerBase
{
    private readonly PremiacaoService _service;

    public PremiacaoController(PremiacaoService service)
    {
        _service = service;
    }

    [HttpGet]
    public async Task<ActionResult<PremiacaoResponse>> Obter([FromQuery] int? ano)
    {
        return Ok(await _service.ObterAsync(ano));
    }
}
