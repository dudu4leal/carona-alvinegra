using CaronaAlvinegra.Application.Dtos;
using CaronaAlvinegra.Application.Interfaces;
using CaronaAlvinegra.Domain.Entities;
using CaronaAlvinegra.Domain.Enums;
using CaronaAlvinegra.Domain.Exceptions;

namespace CaronaAlvinegra.Application.Services;

public class CheckinService
{
    private readonly ICheckinEmbarqueRepository _checkins;
    private readonly IJogoRepository _jogos;
    private readonly IParticipanteRepository _participantes;
    private readonly IParticipanteJogoRepository _convocacoes;
    private readonly ResponsavelVanService _responsavelVan;

    public CheckinService(
        ICheckinEmbarqueRepository checkins,
        IJogoRepository jogos,
        IParticipanteRepository participantes,
        IParticipanteJogoRepository convocacoes,
        ResponsavelVanService responsavelVan)
    {
        _checkins = checkins;
        _jogos = jogos;
        _participantes = participantes;
        _convocacoes = convocacoes;
        _responsavelVan = responsavelVan;
    }

    public async Task<List<CheckinResponse>?> ListarAsync(Guid jogoId)
    {
        if (await _jogos.GetByIdAsync(jogoId) is null)
            return null;

        var checkins = await _checkins.GetByJogoAsync(jogoId);

        return checkins
            .OrderBy(c => c.ParticipanteId)
            .Select(ParaResponse)
            .ToList();
    }

    public async Task<List<CheckinResponse>?> ListarDoResponsavelAsync(Guid jogoId, string usuarioId)
    {
        var permitidos = await _responsavelVan.ObterParticipantesDaVanAsync(usuarioId, jogoId);

        if (permitidos is null)
            return null;

        var ids = permitidos.ToHashSet();
        var checkins = await _checkins.GetByJogoAsync(jogoId);

        return checkins
            .Where(c => ids.Contains(c.ParticipanteId))
            .OrderBy(c => c.ParticipanteId)
            .Select(ParaResponse)
            .ToList();
    }

    public Task<CheckinResponse?> MarcarEmbarqueAsync(
        Guid jogoId, Guid participanteId, SentidoEmbarque sentido) =>
        MarcarEmbarqueCoreAsync(jogoId, participanteId, sentido);

    public async Task<CheckinResponse?> MarcarEmbarqueDoResponsavelAsync(
        Guid jogoId, string usuarioId, Guid participanteId, SentidoEmbarque sentido)
    {
        var permitidos = await _responsavelVan.ObterParticipantesDaVanAsync(usuarioId, jogoId);

        if (permitidos is null)
            return null;

        if (!permitidos.Contains(participanteId))
            throw new DomainException("Participante não está na sua van.");

        return await MarcarEmbarqueCoreAsync(jogoId, participanteId, sentido);
    }

    private async Task<CheckinResponse?> MarcarEmbarqueCoreAsync(
        Guid jogoId, Guid participanteId, SentidoEmbarque sentido)
    {
        var jogo = await _jogos.GetByIdAsync(jogoId);

        if (jogo is null)
            return null;

        jogo.GarantirAberto();

        if (await _participantes.GetByIdAsync(participanteId) is null)
            return null;

        if (!await _convocacoes.ExistsAsync(jogoId, participanteId))
            throw new DomainException("Participante não está convocado para este jogo.");

        var checkin = await _checkins.GetByParticipanteJogoAsync(participanteId, jogoId);
        var agora = DateTime.UtcNow;

        if (checkin is null)
        {
            checkin = new CheckinEmbarque(participanteId, jogoId);
            await _checkins.AddAsync(checkin);
        }
        else
        {
            _checkins.Update(checkin);
        }

        if (sentido == SentidoEmbarque.Ida)
            checkin.EmbarcarIda(agora);
        else
            checkin.EmbarcarVolta(agora);

        await _checkins.SaveChangesAsync();

        return ParaResponse(checkin);
    }

    public Task<CheckinResponse?> DesmarcarEmbarqueAsync(
        Guid jogoId, Guid participanteId, SentidoEmbarque sentido) =>
        DesmarcarEmbarqueCoreAsync(jogoId, participanteId, sentido);

    public async Task<CheckinResponse?> DesmarcarEmbarqueDoResponsavelAsync(
        Guid jogoId, string usuarioId, Guid participanteId, SentidoEmbarque sentido)
    {
        var permitidos = await _responsavelVan.ObterParticipantesDaVanAsync(usuarioId, jogoId);

        if (permitidos is null)
            return null;

        if (!permitidos.Contains(participanteId))
            throw new DomainException("Participante não está na sua van.");

        return await DesmarcarEmbarqueCoreAsync(jogoId, participanteId, sentido);
    }

    private async Task<CheckinResponse?> DesmarcarEmbarqueCoreAsync(
        Guid jogoId, Guid participanteId, SentidoEmbarque sentido)
    {
        var jogo = await _jogos.GetByIdAsync(jogoId);

        if (jogo is null)
            return null;

        jogo.GarantirAberto();

        if (await _participantes.GetByIdAsync(participanteId) is null)
            return null;

        var checkin = await _checkins.GetByParticipanteJogoAsync(participanteId, jogoId);

        if (checkin is null)
            return new CheckinResponse(participanteId, jogoId, false, null, false, null);

        if (sentido == SentidoEmbarque.Ida)
            checkin.DesembarcarIda();
        else
            checkin.DesembarcarVolta();

        _checkins.Update(checkin);
        await _checkins.SaveChangesAsync();

        return ParaResponse(checkin);
    }

    private static CheckinResponse ParaResponse(CheckinEmbarque checkin) =>
        new(
            checkin.ParticipanteId,
            checkin.JogoId,
            checkin.EmbarcouIda,
            checkin.HorarioIda,
            checkin.EmbarcouVolta,
            checkin.HorarioVolta);
}
