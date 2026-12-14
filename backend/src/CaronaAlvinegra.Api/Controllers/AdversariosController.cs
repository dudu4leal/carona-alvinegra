using CaronaAlvinegra.Application.Dtos;
using CaronaAlvinegra.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CaronaAlvinegra.Api.Controllers;

[ApiController]
[Route("api/adversarios")]
[Authorize]
public class AdversariosController : ControllerBase
{
    private readonly AdversarioService _service;

    public AdversariosController(AdversarioService service)
    {
        _service = service;
    }

    [HttpPost]
    public async Task<ActionResult<AdversarioResponse>> Criar(AdversarioRequest request)
    {
        var adversario = await _service.CriarAsync(request);
        return CreatedAtAction(nameof(Obter), new { id = adversario.Id }, adversario);
    }

    [HttpGet]
    public async Task<ActionResult<List<AdversarioResponse>>> Listar()
    {
        return Ok(await _service.ListarAsync());
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<AdversarioResponse>> Obter(Guid id)
    {
        var adversario = await _service.ObterAsync(id);
        return adversario is null ? NotFound() : Ok(adversario);
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<AdversarioResponse>> Atualizar(Guid id, AdversarioRequest request)
    {
        var adversario = await _service.AtualizarAsync(id, request);
        return adversario is null ? NotFound() : Ok(adversario);
    }

    [HttpPut("{id:guid}/logo")]
    public async Task<ActionResult<AdversarioResponse>> DefinirLogo(Guid id, AdversarioLogoRequest request)
    {
        var adversario = await _service.DefinirLogoAsync(id, request);
        return adversario is null ? NotFound() : Ok(adversario);
    }

    [HttpDelete("{id:guid}/logo")]
    public async Task<ActionResult<AdversarioResponse>> RemoverLogo(Guid id)
    {
        var adversario = await _service.RemoverLogoAsync(id);
        return adversario is null ? NotFound() : Ok(adversario);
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
