using CaronaAlvinegra.Application.Dtos;
using CaronaAlvinegra.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CaronaAlvinegra.Api.Controllers;

[ApiController]
[Route("api/competicoes")]
[Authorize]
public class CompeticoesController : ControllerBase
{
    private readonly CompeticaoService _service;

    public CompeticoesController(CompeticaoService service)
    {
        _service = service;
    }

    [HttpPost]
    public async Task<ActionResult<CompeticaoResponse>> Criar(CompeticaoRequest request)
    {
        var competicao = await _service.CriarAsync(request);
        return CreatedAtAction(nameof(Obter), new { id = competicao.Id }, competicao);
    }

    [HttpGet]
    public async Task<ActionResult<List<CompeticaoResponse>>> Listar()
    {
        return Ok(await _service.ListarAsync());
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<CompeticaoResponse>> Obter(Guid id)
    {
        var competicao = await _service.ObterAsync(id);
        return competicao is null ? NotFound() : Ok(competicao);
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<CompeticaoResponse>> Atualizar(Guid id, CompeticaoRequest request)
    {
        var competicao = await _service.AtualizarAsync(id, request);
        return competicao is null ? NotFound() : Ok(competicao);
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
