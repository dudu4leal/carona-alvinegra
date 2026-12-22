using System.Globalization;
using CaronaAlvinegra.Application.Dtos;
using CaronaAlvinegra.Application.Interfaces;
using CaronaAlvinegra.Domain.Entities;
using CaronaAlvinegra.Domain.Enums;
using CaronaAlvinegra.Domain.Exceptions;

namespace CaronaAlvinegra.Application.Services;

public class CreditoService
{
    private static readonly StringComparer ComparadorNome =
        StringComparer.Create(CultureInfo.GetCultureInfo("pt-BR"), ignoreCase: true);

    private readonly IJogoRepository _jogos;
    private readonly IParticipanteRepository _participantes;
    private readonly IParticipanteJogoRepository _convocacoes;
    private readonly IPagamentoRepository _pagamentos;
    private readonly IAlocacaoRepository _alocacoes;
    private readonly ICreditoParticipanteRepository _creditos;
    private readonly TimeProvider _relogio;

    public CreditoService(
        IJogoRepository jogos,
        IParticipanteRepository participantes,
        IParticipanteJogoRepository convocacoes,
        IPagamentoRepository pagamentos,
        IAlocacaoRepository alocacoes,
        ICreditoParticipanteRepository creditos,
        TimeProvider relogio)
    {
        _jogos = jogos;
        _participantes = participantes;
        _convocacoes = convocacoes;
        _pagamentos = pagamentos;
        _alocacoes = alocacoes;
        _creditos = creditos;
        _relogio = relogio;
    }

    /// <summary>Marca o participante como pago com crédito no jogo (1 crédito mais antigo é consumido).</summary>
    public async Task<UsarCreditoResponse?> UsarAsync(Guid jogoId, Guid participanteId)
    {
        var jogo = await _jogos.GetByIdAsync(jogoId);

        if (jogo is null)
            return null;

        jogo.GarantirAberto();

        if (!(await _convocacoes.GetParticipanteIdsAsync(jogoId)).Contains(participanteId))
            throw new DomainException("Participante não está convocado para este jogo.");

        var pagamento = await _pagamentos.GetByParticipanteJogoAsync(participanteId, jogoId);

        if (pagamento is not null && pagamento.Pago && pagamento.Origem == OrigemPagamento.Dinheiro)
            throw new DomainException("Pagamento já foi marcado como pago.");

        if (pagamento is not null && pagamento.Pago && pagamento.Origem == OrigemPagamento.Credito)
        {
            var saldoAtual = (await _creditos.GetDisponiveisAsync(new[] { participanteId })).Count;
            return new UsarCreditoResponse(pagamento.Id, saldoAtual);
        }

        if (await EhResponsavelIsentoAsync(jogoId, participanteId))
            throw new DomainException("Responsável de van é isento neste jogo; não é preciso usar crédito.");

        var disponiveis = await _creditos.GetDisponiveisAsync(new[] { participanteId });

        if (disponiveis.Count == 0)
            throw new DomainException("Participante não tem crédito disponível.");

        var credito = disponiveis[0];
        credito.Usar(jogoId);
        _creditos.Update(credito);

        var agora = _relogio.GetUtcNow().UtcDateTime;

        if (pagamento is null)
        {
            pagamento = new Pagamento(participanteId, jogoId);
            pagamento.MarcarPagoComCredito(agora);
            await _pagamentos.AddAsync(pagamento);
        }
        else
        {
            pagamento.MarcarPagoComCredito(agora);
            _pagamentos.Update(pagamento);
        }

        await _creditos.SaveChangesAsync();

        return new UsarCreditoResponse(pagamento.Id, disponiveis.Count - 1);
    }

    public async Task<bool> CancelarCreditoAsync(Guid creditoId)
    {
        var credito = await _creditos.GetByIdAsync(creditoId);

        if (credito is null)
            return false;

        if (!credito.Disponivel)
            throw new DomainException("Crédito já utilizado.");

        _creditos.Remove(credito);
        await _creditos.SaveChangesAsync();

        return true;
    }

    public async Task<CreditoDoParticipanteResponse?> ListarDoParticipanteAsync(Guid participanteId)
    {
        var participante = await _participantes.GetByIdAsync(participanteId);

        if (participante is null)
            return null;

        var creditos = await _creditos.GetByParticipanteAsync(participanteId);
        var nomesDosJogos = await NomesDosJogosAsync();

        var itens = creditos
            .Select(c => new CreditoItemResponse(
                c.Id,
                NomeDoJogo(nomesDosJogos, c.JogoOrigemId),
                NomeDoJogo(nomesDosJogos, c.JogoUsoId),
                c.CriadoEm,
                c.Disponivel))
            .ToList();

        return new CreditoDoParticipanteResponse(
            participante.Id,
            participante.Nome,
            creditos.Count(c => c.Disponivel),
            itens);
    }

    public async Task<List<CreditoDisponivelResponse>> ListarDisponiveisAsync()
    {
        var disponiveis = await _creditos.GetTodosDisponiveisAsync();

        if (disponiveis.Count == 0)
            return new List<CreditoDisponivelResponse>();

        var pessoas = await _participantes.GetByIdsAsync(disponiveis.Select(c => c.ParticipanteId).Distinct());
        var nomes = pessoas.ToDictionary(p => p.Id, p => p.Nome);
        var nomesDosJogos = await NomesDosJogosAsync();

        return disponiveis
            .Where(c => nomes.ContainsKey(c.ParticipanteId))
            .Select(c => new CreditoDisponivelResponse(
                c.ParticipanteId,
                nomes[c.ParticipanteId],
                c.Id,
                NomeDoJogo(nomesDosJogos, c.JogoOrigemId),
                c.CriadoEm))
            .OrderBy(c => c.Nome, ComparadorNome)
            .ThenBy(c => c.CriadoEm)
            .ThenBy(c => c.CreditoId)
            .ToList();
    }

    /// <summary>Texto determinístico do Biriba (nomes reais; sem ICU).</summary>
    public static string FormatarTexto(IReadOnlyList<CreditoDisponivelResponse> creditos)
    {
        if (creditos.Count == 0)
            return "Nenhum crédito disponível.";

        var linhas = new List<string>
        {
            creditos.Count == 1 ? "Créditos — 1 disponível:" : $"Créditos — {creditos.Count} disponíveis:"
        };

        foreach (var credito in creditos)
        {
            var origem = credito.JogoOrigem ?? "origem removida";
            var data = credito.CriadoEm.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);

            linhas.Add($"- {credito.Nome}: {origem} ({data})");
        }

        return string.Join("\n", linhas);
    }

    private async Task<bool> EhResponsavelIsentoAsync(Guid jogoId, Guid participanteId) =>
        (await _alocacoes.GetByJogoAsync(jogoId))
            .SelectMany(a => a.Vans)
            .Any(v => v.ResponsavelId == participanteId && v.ParticipanteIds.Contains(participanteId));

    private async Task<Dictionary<Guid, string>> NomesDosJogosAsync() =>
        (await _jogos.GetAllAsync()).ToDictionary(j => j.Id, j => $"{j.Competicao.Codigo} x {j.Adversario.Nome}");

    private static string? NomeDoJogo(Dictionary<Guid, string> nomes, Guid? jogoId) =>
        jogoId is { } id && nomes.TryGetValue(id, out var nome) ? nome : null;
}
