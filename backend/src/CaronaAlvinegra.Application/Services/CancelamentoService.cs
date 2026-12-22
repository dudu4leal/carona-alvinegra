using CaronaAlvinegra.Application.Dtos;
using CaronaAlvinegra.Application.Interfaces;
using CaronaAlvinegra.Domain.Entities;
using CaronaAlvinegra.Domain.Exceptions;

namespace CaronaAlvinegra.Application.Services;

public class CancelamentoService
{
    private readonly IJogoRepository _jogos;
    private readonly IParticipanteJogoRepository _convocacoes;
    private readonly IPagamentoRepository _pagamentos;
    private readonly ICheckinEmbarqueRepository _checkins;
    private readonly IAlocacaoRepository _alocacoes;
    private readonly ICreditoParticipanteRepository _creditos;
    private readonly TimeProvider _relogio;

    public CancelamentoService(
        IJogoRepository jogos,
        IParticipanteJogoRepository convocacoes,
        IPagamentoRepository pagamentos,
        ICheckinEmbarqueRepository checkins,
        IAlocacaoRepository alocacoes,
        ICreditoParticipanteRepository creditos,
        TimeProvider relogio)
    {
        _jogos = jogos;
        _convocacoes = convocacoes;
        _pagamentos = pagamentos;
        _checkins = checkins;
        _alocacoes = alocacoes;
        _creditos = creditos;
        _relogio = relogio;
    }

    /// <summary>
    /// Cancela a participação do participante no jogo: sai da convocação, do check-in e das alocações.
    /// Se estava pago: <paramref name="gerarCredito"/> = true mantém o pagamento (receita fica no jogo)
    /// e cria 1 crédito; false remove o pagamento (dinheiro devolvido).
    /// </summary>
    public async Task<CancelamentoResponse?> CancelarAsync(Guid jogoId, Guid participanteId, bool gerarCredito)
    {
        var jogo = await _jogos.GetByIdAsync(jogoId);

        if (jogo is null)
            return null;

        jogo.GarantirAberto();

        var convocacao = await _convocacoes.GetAsync(jogoId, participanteId);

        if (convocacao is null)
            return null;

        var pagamento = await _pagamentos.GetByParticipanteJogoAsync(participanteId, jogoId);
        var creditoGerado = false;

        if (pagamento is not null && pagamento.Pago && gerarCredito)
        {
            var creditos = await _creditos.GetByParticipanteAsync(participanteId);

            if (creditos.Any(c => c.JogoOrigemId == jogoId))
                throw new DomainException("Este participante já tem crédito deste jogo.");

            await _creditos.AddAsync(new CreditoParticipante(
                participanteId,
                jogoId,
                _relogio.GetUtcNow().UtcDateTime));
            creditoGerado = true;
        }
        else if (pagamento is not null)
        {
            // Pago com "dinheiro devolvido" ou não pago: o pagamento do par sai.
            _pagamentos.Remove(pagamento);
        }

        var checkin = await _checkins.GetByParticipanteJogoAsync(participanteId, jogoId);

        if (checkin is not null)
            _checkins.Remove(checkin);

        _convocacoes.Remove(convocacao);

        foreach (var alocacao in await _alocacoes.GetByJogoAsync(jogoId))
            alocacao.RemoverParticipantes(new[] { participanteId });

        await _convocacoes.SaveChangesAsync();

        var disponiveis = (await _creditos.GetDisponiveisAsync(new[] { participanteId })).Count;

        return new CancelamentoResponse(creditoGerado, disponiveis);
    }
}
