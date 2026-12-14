using CaronaAlvinegra.Application.Dtos;
using CaronaAlvinegra.Application.Interfaces;
using CaronaAlvinegra.Domain.Entities;
using CaronaAlvinegra.Domain.Exceptions;

namespace CaronaAlvinegra.Application.Services;

public class CompeticaoService
{
    private readonly ICompeticaoRepository _competicoes;
    private readonly IJogoRepository _jogos;

    public CompeticaoService(ICompeticaoRepository competicoes, IJogoRepository jogos)
    {
        _competicoes = competicoes;
        _jogos = jogos;
    }

    public async Task<CompeticaoResponse> CriarAsync(CompeticaoRequest request)
    {
        var nome = (request.Nome ?? string.Empty).Trim();
        var codigo = (request.Codigo ?? string.Empty).Trim();

        if (await _competicoes.ExistsByNomeAsync(nome))
            throw new DomainException("Já existe uma competição com este nome.");

        if (await _competicoes.ExistsByCodigoAsync(codigo))
            throw new DomainException("Já existe uma competição com este código.");

        var competicao = new Competicao(nome, codigo);

        await _competicoes.AddAsync(competicao);
        await _competicoes.SaveChangesAsync();

        return ParaResponse(competicao);
    }

    public async Task<List<CompeticaoResponse>> ListarAsync()
    {
        var competicoes = await _competicoes.GetAllAsync();
        return competicoes.Select(ParaResponse).ToList();
    }

    public async Task<CompeticaoResponse?> ObterAsync(Guid id)
    {
        var competicao = await _competicoes.GetByIdAsync(id);
        return competicao is null ? null : ParaResponse(competicao);
    }

    public async Task<CompeticaoResponse?> AtualizarAsync(Guid id, CompeticaoRequest request)
    {
        var competicao = await _competicoes.GetByIdAsync(id);

        if (competicao is null)
            return null;

        var nome = (request.Nome ?? string.Empty).Trim();
        var codigo = (request.Codigo ?? string.Empty).Trim();

        if (await _competicoes.ExistsByNomeAsync(nome, id))
            throw new DomainException("Já existe uma competição com este nome.");

        if (await _competicoes.ExistsByCodigoAsync(codigo, id))
            throw new DomainException("Já existe uma competição com este código.");

        competicao.Atualizar(nome, codigo);
        _competicoes.Update(competicao);
        await _competicoes.SaveChangesAsync();

        return ParaResponse(competicao);
    }

    public async Task<ExclusaoResult> ExcluirAsync(Guid id)
    {
        var competicao = await _competicoes.GetByIdAsync(id);

        if (competicao is null)
            return ExclusaoResult.NotFound;

        if (await _jogos.ExistsByCompeticaoAsync(id))
            return ExclusaoResult.Conflito;

        _competicoes.Remove(competicao);
        await _competicoes.SaveChangesAsync();

        return ExclusaoResult.Ok;
    }

    private static CompeticaoResponse ParaResponse(Competicao competicao) =>
        new(competicao.Id, competicao.Nome, competicao.Codigo);
}
