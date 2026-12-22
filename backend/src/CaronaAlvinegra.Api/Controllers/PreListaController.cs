using CaronaAlvinegra.Application.Dtos;
using CaronaAlvinegra.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CaronaAlvinegra.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/jogos/{jogoId}/pre-lista")]
public class PreListaController : ControllerBase
{
    private readonly PreListaService _service;

    public PreListaController(PreListaService service)
    {
        _service = service;
    }

    [HttpGet]
    public async Task<ActionResult<PreListaResponse>> Gerar(Guid jogoId)
    {
        var lista = await _service.GerarAsync(jogoId);

        return lista is null ? NotFound() : Ok(lista);
    }
}
