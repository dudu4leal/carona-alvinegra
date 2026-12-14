using System.Globalization;
using CaronaAlvinegra.Application.Dtos;
using CaronaAlvinegra.Application.Interfaces;
using CaronaAlvinegra.Domain.Entities;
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

    public ConvocacaoService(
        IJogoRepository jogos,
        IParticipanteRepository participantes,
        IPagamentoRepository pagamentos,
        IParticipanteJogoRepository convocacoes,
        ICheckinEmbarqueRepository checkins)
    {
        _jogos = jogos;
        _participantes = participantes;
        _pagamentos = pagamentos;
        _convocacoes = convocacoes;
        _checkins = checkins;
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

        return participantes
            .OrderBy(p => p.Nome, ComparadorNome)
            .Select(p => new ConvocadoResponse(p.Id, p.Nome, p.Rota, p.GrupoId, pagos.Contains(p.Id)))
            .ToList();
    }

    public async Task<List<ConvocadoResponse>?> AdicionarAsync(
        Guid jogoId, List<Guid> participanteIds)
    {
        if (await _jogos.GetByIdAsync(jogoId) is null)
            return null;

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
        if (await _jogos.GetByIdAsync(jogoId) is null)
            return null;

        var convocacao = await _convocacoes.GetAsync(jogoId, participanteId);

        if (convocacao is null)
            return false;

        var pagamento = await _pagamentos.GetByParticipanteJogoAsync(participanteId, jogoId);

        if (pagamento is not null && pagamento.Pago)
            throw new DomainException("Não é possível remover um participante que já pagou.");

        _convocacoes.Remove(convocacao);

        if (pagamento is not null)
            _pagamentos.Remove(pagamento);

        var checkin = await _checkins.GetByParticipanteJogoAsync(participanteId, jogoId);

        if (checkin is not null)
            _checkins.Remove(checkin);

        await _convocacoes.SaveChangesAsync();

        return true;
    }
}
