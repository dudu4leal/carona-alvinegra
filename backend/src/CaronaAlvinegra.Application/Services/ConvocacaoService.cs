using System.Globalization;
using CaronaAlvinegra.Application.Dtos;
using CaronaAlvinegra.Application.Interfaces;
using CaronaAlvinegra.Domain.Entities;
using CaronaAlvinegra.Domain.Enums;
using CaronaAlvinegra.Domain.Exceptions;

namespace CaronaAlvinegra.Application.Services;

public class ConvocacaoService
{
    private static readonly StringComparer ComparadorNome =
        StringComparer.Create(CultureInfo.GetCultureInfo("pt-BR"), ignoreCase: true);

    private readonly IJogoRepository _jogos;
    private readonly IParticipanteRepository _participantes;
    private readonly IPagamentoRepository _pagamentos;
    private readonly IParticipanteJogoRepository _convocacoes;
    private readonly ICheckinEmbarqueRepository _checkins;
    private readonly ICreditoParticipanteRepository _creditos;

    public ConvocacaoService(
        IJogoRepository jogos,
        IParticipanteRepository participantes,
        IPagamentoRepository pagamentos,
        IParticipanteJogoRepository convocacoes,
        ICheckinEmbarqueRepository checkins,
        ICreditoParticipanteRepository creditos)
    {
        _jogos = jogos;
        _participantes = participantes;
        _pagamentos = pagamentos;
        _convocacoes = convocacoes;
        _checkins = checkins;
        _creditos = creditos;
    }

    public async Task<List<ConvocadoResponse>?> ListarAsync(Guid jogoId)
    {
        if (await _jogos.GetByIdAsync(jogoId) is null)
            return null;

        var ids = await _convocacoes.GetParticipanteIdsAsync(jogoId);

        if (ids.Count == 0)
            return new List<ConvocadoResponse>();

        var participantes = await _participantes.GetByIdsAsync(ids);
        var pagamentos = await _pagamentos.GetByJogoAsync(jogoId);
        var pagos = pagamentos
            .Where(p => p.Pago)
            .Select(p => p.ParticipanteId)
            .ToHashSet();
        var pagosComCredito = pagamentos
            .Where(p => p.Pago && p.Origem == OrigemPagamento.Credito)
            .Select(p => p.ParticipanteId)
            .ToHashSet();
        var creditos = await _creditos.GetDisponiveisAsync(ids);

        return participantes
            .OrderBy(p => p.Nome, ComparadorNome)
            .Select(p => new ConvocadoResponse(
                p.Id,
                p.Nome,
                p.Rota,
                p.GrupoId,
                pagos.Contains(p.Id),
                creditos.Count(c => c.ParticipanteId == p.Id),
                pagosComCredito.Contains(p.Id)))
            .ToList();
    }

    public async Task<List<ConvocadoResponse>?> AdicionarAsync(
        Guid jogoId, List<Guid> participanteIds)
    {
        var jogo = await _jogos.GetByIdAsync(jogoId);

        if (jogo is null)
            return null;

        jogo.GarantirAberto();

        var ids = (participanteIds ?? new List<Guid>()).Distinct().ToList();

        if (ids.Count == 0)
            throw new DomainException("Informe ao menos um participante.");

        var participantes = await _participantes.GetByIdsAsync(ids);

        if (participantes.Count != ids.Count)
            throw new DomainException("Participante não encontrado.");

        var existentes = (await _convocacoes.GetParticipanteIdsAsync(jogoId)).ToHashSet();

        foreach (var id in ids.Where(id => !existentes.Contains(id)))
            await _convocacoes.AddAsync(new ParticipanteJogo(jogoId, id));

        await _convocacoes.SaveChangesAsync();

        return await ListarAsync(jogoId);
    }

    public async Task<bool?> RemoverAsync(Guid jogoId, Guid participanteId)
    {
        var jogo = await _jogos.GetByIdAsync(jogoId);

        if (jogo is null)
            return null;

        jogo.GarantirAberto();

        var convocacao = await _convocacoes.GetAsync(jogoId, participanteId);

        if (convocacao is null)
            return false;

        var pagamento = await _pagamentos.GetByParticipanteJogoAsync(participanteId, jogoId);

        if (pagamento is not null && pagamento.Pago)
            throw new DomainException("Não é possível remover um participante que já pagou.");

        var checkin = await _checkins.GetByParticipanteJogoAsync(participanteId, jogoId);

        RemoverRegistros(convocacao, pagamento, checkin);
        await _convocacoes.SaveChangesAsync();

        return true;
    }

    public async Task<RemoverParticipantesResponse?> RemoverVariosAsync(
        Guid jogoId, List<Guid> participanteIds)
    {
        var jogo = await _jogos.GetByIdAsync(jogoId);

        if (jogo is null)
            return null;

        jogo.GarantirAberto();

        var ids = (participanteIds ?? new List<Guid>()).Distinct().ToList();

        if (ids.Count == 0)
            throw new DomainException("Informe ao menos um participante.");

        var existentes = (await _convocacoes.GetParticipanteIdsAsync(jogoId)).ToHashSet();
        var pagamentos = await _pagamentos.GetByJogoAsync(jogoId);
        var checkins = await _checkins.GetByJogoAsync(jogoId);
        var pagos = pagamentos
            .Where(p => p.Pago)
            .Select(p => p.ParticipanteId)
            .ToHashSet();

        var removidos = 0;
        var mantidosPorPago = 0;

        foreach (var id in ids.Where(existentes.Contains))
        {
            if (pagos.Contains(id))
            {
                mantidosPorPago++;
                continue;
            }

            var convocacao = await _convocacoes.GetAsync(jogoId, id);

            if (convocacao is null)
                continue;

            var pagamento = pagamentos.FirstOrDefault(p => p.ParticipanteId == id);
            var checkin = checkins.FirstOrDefault(c => c.ParticipanteId == id);

            RemoverRegistros(convocacao, pagamento, checkin);
            removidos++;
        }

        await _convocacoes.SaveChangesAsync();

        return new RemoverParticipantesResponse(removidos, mantidosPorPago);
    }

    /// <summary>
    /// Cascata única de remoção da convocação: ParticipanteJogo + Pagamento do par (se recebido) +
    /// CheckinEmbarque do par (se recebido). Usada pelo DELETE individual e pelo lote.
    /// </summary>
    private void RemoverRegistros(
        ParticipanteJogo convocacao, Pagamento? pagamento, CheckinEmbarque? checkin)
    {
        _convocacoes.Remove(convocacao);

        if (pagamento is not null)
            _pagamentos.Remove(pagamento);

        if (checkin is not null)
            _checkins.Remove(checkin);
    }
}
