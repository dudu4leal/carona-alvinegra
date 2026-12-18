using CaronaAlvinegra.Application.Dtos;
using CaronaAlvinegra.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CaronaAlvinegra.Api.Controllers;

[ApiController]
[Route("api/painel")]
[Authorize]
public class PainelController : ControllerBase
{
    private readonly PainelService _service;

    public PainelController(PainelService service)
    {
        _service = service;
    }

    [HttpGet]
    public async Task<ActionResult<PainelResponse>> Obter()
    {
        return Ok(await _service.ObterAsync());
    }
}
