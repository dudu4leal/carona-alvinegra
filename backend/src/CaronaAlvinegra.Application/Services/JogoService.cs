using CaronaAlvinegra.Application.Dtos;
using CaronaAlvinegra.Application.Interfaces;
using CaronaAlvinegra.Domain.Entities;
using CaronaAlvinegra.Domain.Exceptions;

namespace CaronaAlvinegra.Application.Services;

public class JogoService
{
    private readonly IJogoRepository _jogos;
    private readonly ICompeticaoRepository _competicoes;
    private readonly IAdversarioRepository _adversarios;

    public JogoService(
        IJogoRepository jogos,
        ICompeticaoRepository competicoes,
        IAdversarioRepository adversarios)
    {
        _jogos = jogos;
        _competicoes = competicoes;
        _adversarios = adversarios;
    }

    public async Task<JogoResponse> CriarAsync(JogoCreateRequest request)
    {
        var competicao = await _competicoes.GetByIdAsync(request.CompeticaoId)
            ?? throw new DomainException("Competição não encontrada.");
        var adversario = await _adversarios.GetByIdAsync(request.AdversarioId)
            ?? throw new DomainException("Adversário não encontrado.");

        var jogo = new Jogo(
            competicao,
            adversario,
            NormalizarData(request.Data),
            request.HorarioSaida,
            request.PontoEmbarque);

        await _jogos.AddAsync(jogo);
        await _jogos.SaveChangesAsync();

        return ParaResponse(jogo, competicao, adversario);
    }

    public async Task<List<JogoResponse>> ListarAsync()
    {
        var jogos = await _jogos.GetAllAsync();
        return jogos.Select(jogo => ParaResponse(jogo, jogo.Competicao, jogo.Adversario)).ToList();
    }

    public async Task<JogoResponse?> ObterAsync(Guid id)
    {
        var jogo = await _jogos.GetByIdAsync(id);
        return jogo is null ? null : ParaResponse(jogo, jogo.Competicao, jogo.Adversario);
    }

    public async Task<JogoResponse?> AtualizarAsync(Guid id, JogoUpdateRequest request)
    {
        var jogo = await _jogos.GetByIdAsync(id);

        if (jogo is null)
            return null;

        var competicao = await _competicoes.GetByIdAsync(request.CompeticaoId)
            ?? throw new DomainException("Competição não encontrada.");
        var adversario = await _adversarios.GetByIdAsync(request.AdversarioId)
            ?? throw new DomainException("Adversário não encontrado.");

        jogo.Atualizar(
            competicao,
            adversario,
            NormalizarData(request.Data),
            request.HorarioSaida,
            request.PontoEmbarque);

        _jogos.Update(jogo);
        await _jogos.SaveChangesAsync();

        return ParaResponse(jogo, competicao, adversario);
    }

    public async Task<bool> ExcluirAsync(Guid id)
    {
        var jogo = await _jogos.GetByIdAsync(id);

        if (jogo is null)
            return false;

        _jogos.Remove(jogo);
        await _jogos.SaveChangesAsync();

        return true;
    }

    // Npgsql mapeia DateTime para "timestamp with time zone", que só aceita UTC.
    private static DateTime NormalizarData(DateTime data) =>
        data.Kind switch
        {
            DateTimeKind.Utc => data,
            DateTimeKind.Local => data.ToUniversalTime(),
            _ => DateTime.SpecifyKind(data, DateTimeKind.Utc)
        };

    private static JogoResponse ParaResponse(Jogo jogo, Competicao competicao, Adversario adversario) =>
        new(
            jogo.Id,
            competicao.Id,
            competicao.Nome,
            competicao.Codigo,
            adversario.Id,
            adversario.Nome,
            jogo.Data,
            jogo.HorarioSaida,
            jogo.PontoEmbarque);
}
