using CaronaAlvinegra.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CaronaAlvinegra.Api.Controllers;

[ApiController]
[Route("api/jogos/{jogoId}/vans/pdf")]
[Authorize]
public class VansPdfController : ControllerBase
{
    private readonly VansPdfService _service;

    public VansPdfController(VansPdfService service)
    {
        _service = service;
    }

    [HttpGet]
    public async Task<IActionResult> Gerar(Guid jogoId)
    {
        var resultado = await _service.GerarAsync(jogoId);

        return resultado is null
            ? NotFound()
            : File(resultado.Conteudo, "application/pdf", resultado.NomeArquivo);
    }
}
