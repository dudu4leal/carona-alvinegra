using CaronaAlvinegra.Application.Dtos;
using CaronaAlvinegra.Application.Interfaces;
using CaronaAlvinegra.Domain.Entities;
using CaronaAlvinegra.Domain.Exceptions;

namespace CaronaAlvinegra.Application.Services;

public class EstadioService
{
    private const string Duplicado = "Já existe um estádio com este nome nesta cidade.";

    private readonly IEstadioRepository _estadios;
    private readonly IJogoRepository _jogos;

    public EstadioService(IEstadioRepository estadios, IJogoRepository jogos)
    {
        _estadios = estadios;
        _jogos = jogos;
    }

    public async Task<EstadioResponse> CriarAsync(EstadioRequest request)
    {
        var nome = (request.Nome ?? string.Empty).Trim();
        var cidade = (request.Cidade ?? string.Empty).Trim();

        if (await _estadios.ExistsByNomeCidadeAsync(nome, cidade))
            throw new DomainException(Duplicado);

        var estadio = new Estadio(nome, cidade);

        await _estadios.AddAsync(estadio);
        await _estadios.SaveChangesAsync();

        return ParaResponse(estadio);
    }

    public async Task<List<EstadioResponse>> ListarAsync()
    {
        var estadios = await _estadios.GetAllAsync();
        return estadios.Select(ParaResponse).ToList();
    }

    public async Task<EstadioResponse?> ObterAsync(Guid id)
    {
        var estadio = await _estadios.GetByIdAsync(id);
        return estadio is null ? null : ParaResponse(estadio);
    }

    public async Task<EstadioResponse?> AtualizarAsync(Guid id, EstadioRequest request)
    {
        var estadio = await _estadios.GetByIdAsync(id);

        if (estadio is null)
            return null;

        var nome = (request.Nome ?? string.Empty).Trim();
        var cidade = (request.Cidade ?? string.Empty).Trim();

        if (await _estadios.ExistsByNomeCidadeAsync(nome, cidade, id))
            throw new DomainException(Duplicado);

        estadio.Atualizar(nome, cidade);
        _estadios.Update(estadio);
        await _estadios.SaveChangesAsync();

        return ParaResponse(estadio);
    }

    public async Task<ExclusaoResult> ExcluirAsync(Guid id)
    {
        var estadio = await _estadios.GetByIdAsync(id);

        if (estadio is null)
            return ExclusaoResult.NotFound;

        if (await _jogos.ExistsByEstadioAsync(id))
            return ExclusaoResult.Conflito;

        _estadios.Remove(estadio);
        await _estadios.SaveChangesAsync();

        return ExclusaoResult.Ok;
    }

    private static EstadioResponse ParaResponse(Estadio estadio) =>
        new(estadio.Id, estadio.Nome, estadio.Cidade);
}
