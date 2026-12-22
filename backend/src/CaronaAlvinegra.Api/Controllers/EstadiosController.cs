using CaronaAlvinegra.Application.Dtos;
using CaronaAlvinegra.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CaronaAlvinegra.Api.Controllers;

[ApiController]
[Route("api/estadios")]
[Authorize]
public class EstadiosController : ControllerBase
{
    private readonly EstadioService _service;

    public EstadiosController(EstadioService service)
    {
        _service = service;
    }

    [HttpPost]
    public async Task<ActionResult<EstadioResponse>> Criar(EstadioRequest request)
    {
        var estadio = await _service.CriarAsync(request);
        return CreatedAtAction(nameof(Obter), new { id = estadio.Id }, estadio);
    }

    [HttpGet]
    public async Task<ActionResult<List<EstadioResponse>>> Listar()
    {
        return Ok(await _service.ListarAsync());
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<EstadioResponse>> Obter(Guid id)
    {
        var estadio = await _service.ObterAsync(id);
        return estadio is null ? NotFound() : Ok(estadio);
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<EstadioResponse>> Atualizar(Guid id, EstadioRequest request)
    {
        var estadio = await _service.AtualizarAsync(id, request);
        return estadio is null ? NotFound() : Ok(estadio);
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Excluir(Guid id)
    {
        var resultado = await _service.ExcluirAsync(id);

        return resultado switch
        {
            ExclusaoResult.Ok => NoContent(),
            ExclusaoResult.NotFound => NotFound(),
            ExclusaoResult.Conflito => Conflict(),
            _ => StatusCode(StatusCodes.Status500InternalServerError)
        };
    }
}
