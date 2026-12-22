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
    private readonly IEstadioRepository _estadios;
    private readonly IParametroFinanceiroRepository _parametros;
    private readonly TimeProvider _relogio;

    public JogoService(
        IJogoRepository jogos,
        ICompeticaoRepository competicoes,
        IAdversarioRepository adversarios,
        IEstadioRepository estadios,
        IParametroFinanceiroRepository parametros,
        TimeProvider relogio)
    {
        _jogos = jogos;
        _competicoes = competicoes;
        _adversarios = adversarios;
        _estadios = estadios;
        _parametros = parametros;
        _relogio = relogio;
    }

    public async Task<JogoResponse> CriarAsync(JogoCreateRequest request)
    {
        var competicao = await _competicoes.GetByIdAsync(request.CompeticaoId)
            ?? throw new DomainException("Competição não encontrada.");
        var adversario = await _adversarios.GetByIdAsync(request.AdversarioId)
            ?? throw new DomainException("Adversário não encontrado.");
        var estadio = await _estadios.GetByIdAsync(request.EstadioId)
            ?? throw new DomainException("Estádio não encontrado.");

        var parametro = await _parametros.GetAsync() ?? ParametroFinanceiro.Padrao();

        var jogo = new Jogo(
            competicao,
            adversario,
            estadio,
            NormalizarData(request.Data),
            request.HorarioSaida,
            request.PontoEmbarque,
            parametro.ValorParticipante,
            parametro.ValorVan,
            parametro.ValorSpin);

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

        jogo.GarantirAberto();

        var competicao = await _competicoes.GetByIdAsync(request.CompeticaoId)
            ?? throw new DomainException("Competição não encontrada.");
        var adversario = await _adversarios.GetByIdAsync(request.AdversarioId)
            ?? throw new DomainException("Adversário não encontrado.");
        var estadio = await _estadios.GetByIdAsync(request.EstadioId)
            ?? throw new DomainException("Estádio não encontrado.");

        jogo.Atualizar(
            competicao,
            adversario,
            estadio,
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

        jogo.GarantirAberto();

        _jogos.Remove(jogo);
        await _jogos.SaveChangesAsync();

        return true;
    }

    public async Task<JogoResponse?> FinalizarAsync(Guid id)
    {
        var jogo = await _jogos.GetByIdAsync(id);

        if (jogo is null)
            return null;

        // Postgres guarda timestamptz com precisão de microssegundos: truncar aqui garante que a
        // resposta da 1ª finalização e a de uma repetição (lida do banco) tenham o mesmo valor.
        var agoraUtc = _relogio.GetUtcNow().UtcDateTime;
        jogo.Finalizar(new DateTime(agoraUtc.Ticks - (agoraUtc.Ticks % 10), DateTimeKind.Utc));

        _jogos.Update(jogo);
        await _jogos.SaveChangesAsync();

        return ParaResponse(jogo, jogo.Competicao, jogo.Adversario);
    }

    // Npgsql mapeia DateTime para "timestamp with time zone", que só aceita UTC.
    private static DateTime NormalizarData(DateTime data) =>
        data.Kind switch
        {
            DateTimeKind.Utc => data,
            DateTimeKind.Local => data.ToUniversalTime(),
            _ => DateTime.SpecifyKind(data, DateTimeKind.Utc)
        };

    internal static JogoResponse ParaResponse(Jogo jogo, Competicao competicao, Adversario adversario) =>
        new(
            jogo.Id,
            competicao.Id,
            competicao.Nome,
            competicao.Codigo,
            adversario.Id,
            adversario.Nome,
            jogo.Estadio?.Id,
            jogo.Estadio?.Nome,
            jogo.Estadio?.Cidade,
            jogo.Data,
            jogo.HorarioSaida,
            jogo.PontoEmbarque,
            jogo.Finalizado,
            jogo.FinalizadoEm);
}
