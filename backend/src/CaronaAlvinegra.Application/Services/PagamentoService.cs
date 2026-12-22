using CaronaAlvinegra.Application.Dtos;
using CaronaAlvinegra.Application.Interfaces;
using CaronaAlvinegra.Domain.Entities;
using CaronaAlvinegra.Domain.Enums;
using CaronaAlvinegra.Domain.Exceptions;

namespace CaronaAlvinegra.Application.Services;

public class PagamentoService
{
    private readonly IPagamentoRepository _pagamentos;
    private readonly IJogoRepository _jogos;
    private readonly IParticipanteRepository _participantes;
    private readonly IParticipanteJogoRepository _convocacoes;
    private readonly ICreditoParticipanteRepository _creditos;
    private readonly TimeProvider _relogio;

    // Horário de Brasília (UTC-3, sem horário de verão desde 2019).
    private static readonly TimeSpan FusoBrasilia = TimeSpan.FromHours(-3);

    public PagamentoService(
        IPagamentoRepository pagamentos,
        IJogoRepository jogos,
        IParticipanteRepository participantes,
        IParticipanteJogoRepository convocacoes,
        ICreditoParticipanteRepository creditos,
        TimeProvider relogio)
    {
        _pagamentos = pagamentos;
        _jogos = jogos;
        _participantes = participantes;
        _convocacoes = convocacoes;
        _creditos = creditos;
        _relogio = relogio;
    }

    public async Task<PagamentoResponse?> MarcarPagoAsync(Guid jogoId, Guid participanteId)
    {
        var jogo = await _jogos.GetByIdAsync(jogoId);

        if (jogo is null)
            return null;

        jogo.GarantirAberto();

        if (await _participantes.GetByIdAsync(participanteId) is null)
            return null;

        if (!await _convocacoes.ExistsAsync(jogoId, participanteId))
            throw new DomainException("Participante não está convocado para este jogo.");

        var pagamento = await _pagamentos.GetByParticipanteJogoAsync(participanteId, jogoId);

        if (pagamento is null)
        {
            pagamento = new Pagamento(participanteId, jogoId);
            pagamento.MarcarPago(_relogio.GetUtcNow().UtcDateTime);
            await _pagamentos.AddAsync(pagamento);
        }
        else
        {
            pagamento.MarcarPago(_relogio.GetUtcNow().UtcDateTime);
            _pagamentos.Update(pagamento);
        }

        await _pagamentos.SaveChangesAsync();

        return ParaResponse(pagamento);
    }

    public async Task<DesmarcarPagamentoResponse?> DesmarcarPagoAsync(Guid jogoId, Guid participanteId)
    {
        var jogo = await _jogos.GetByIdAsync(jogoId);

        if (jogo is null)
            return null;

        jogo.GarantirAberto();

        var pagamento = await _pagamentos.GetByParticipanteJogoAsync(participanteId, jogoId);

        if (pagamento is null)
            return new DesmarcarPagamentoResponse(ReembolsoDevido: false);

        var eraCredito = pagamento.Origem == OrigemPagamento.Credito;

        pagamento.DesmarcarPago();
        _pagamentos.Update(pagamento);

        if (eraCredito)
            await LiberarCreditoAsync(participanteId, jogoId);

        await _pagamentos.SaveChangesAsync();

        // "Horário de saída" é horário de Brasília; converte o momento do jogo para UTC.
        var momentoJogoUtc = DateTime.SpecifyKind(
            jogo.Data.Date.Add(jogo.HorarioSaida.ToTimeSpan()).Subtract(FusoBrasilia),
            DateTimeKind.Utc);
        var reembolsoDevido = DateTime.UtcNow <= momentoJogoUtc.AddHours(-48);

        return new DesmarcarPagamentoResponse(reembolsoDevido);
    }

    public async Task<MarcarPagamentosResponse?> MarcarPagoVariosAsync(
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

        var convocados = (await _convocacoes.GetParticipanteIdsAsync(jogoId)).ToHashSet();

        if (ids.Any(id => !convocados.Contains(id)))
            throw new DomainException("Participante não está convocado para este jogo.");

        var pagamentos = await _pagamentos.GetByJogoAsync(jogoId);
        var agora = _relogio.GetUtcNow().UtcDateTime;

        foreach (var id in ids)
        {
            var pagamento = pagamentos.FirstOrDefault(p => p.ParticipanteId == id);

            if (pagamento is null)
            {
                pagamento = new Pagamento(id, jogoId);
                pagamento.MarcarPago(agora);
                await _pagamentos.AddAsync(pagamento);
            }
            else
            {
                pagamento.MarcarPago(agora);
                _pagamentos.Update(pagamento);
            }
        }

        await _pagamentos.SaveChangesAsync();

        return new MarcarPagamentosResponse(ids.Count);
    }

    public async Task<DesmarcarPagamentosResponse?> DesmarcarPagoVariosAsync(
        Guid jogoId, List<Guid> participanteIds)
    {
        var jogo = await _jogos.GetByIdAsync(jogoId);

        if (jogo is null)
            return null;

        jogo.GarantirAberto();

        var ids = (participanteIds ?? new List<Guid>()).Distinct().ToList();

        if (ids.Count == 0)
            throw new DomainException("Informe ao menos um participante.");

        var pagamentos = await _pagamentos.GetByJogoAsync(jogoId);

        var desmarcados = 0;

        foreach (var id in ids)
        {
            var pagamento = pagamentos.FirstOrDefault(p => p.ParticipanteId == id);

            if (pagamento is null || !pagamento.Pago)
                continue;

            var eraCredito = pagamento.Origem == OrigemPagamento.Credito;

            pagamento.DesmarcarPago();
            _pagamentos.Update(pagamento);

            if (eraCredito)
                await LiberarCreditoAsync(id, jogoId);

            desmarcados++;
        }

        if (desmarcados > 0)
            await _pagamentos.SaveChangesAsync();

        // "Horário de saída" é horário de Brasília; converte o momento do jogo para UTC.
        var momentoJogoUtc = DateTime.SpecifyKind(
            jogo.Data.Date.Add(jogo.HorarioSaida.ToTimeSpan()).Subtract(FusoBrasilia),
            DateTimeKind.Utc);
        var reembolsoDevido = desmarcados > 0 && DateTime.UtcNow <= momentoJogoUtc.AddHours(-48);

        return new DesmarcarPagamentosResponse(desmarcados, reembolsoDevido);
    }

    public async Task<List<PagamentoResponse>> ListarPorJogoAsync(Guid jogoId)
    {
        var pagamentos = await _pagamentos.GetByJogoAsync(jogoId);
        return pagamentos.Select(ParaResponse).ToList();
    }

    private async Task LiberarCreditoAsync(Guid participanteId, Guid jogoId)
    {
        var credito = await _creditos.GetUsadoAsync(participanteId, jogoId);

        if (credito is null)
            return;

        credito.Liberar();
        _creditos.Update(credito);
    }

    private static PagamentoResponse ParaResponse(Pagamento pagamento) =>
        new(pagamento.Id, pagamento.ParticipanteId, pagamento.JogoId, pagamento.Pago,
            pagamento.Origem == OrigemPagamento.Credito);
}
