using CaronaAlvinegra.Api.Extensions;
using CaronaAlvinegra.Application.Dtos;
using CaronaAlvinegra.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CaronaAlvinegra.Api.Controllers;

[ApiController]
[Route("api/usuarios")]
[Authorize]
public class UsuariosController : ControllerBase
{
    private readonly UsuarioService _service;

    public UsuariosController(UsuarioService service)
    {
        _service = service;
    }

    [HttpGet]
    public async Task<ActionResult<List<UsuarioResponse>>> Listar()
    {
        return Ok(await _service.ListarAsync());
    }

    [HttpPost]
    public async Task<ActionResult<UsuarioResponse>> Criar(CriarUsuarioRequest request)
    {
        var usuario = await _service.CriarAsync(request);
        return StatusCode(StatusCodes.Status201Created, usuario);
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> Excluir(string id)
    {
        var excluiu = await _service.ExcluirAsync(id, User.UsuarioId());
        return excluiu ? NoContent() : NotFound();
    }
}
