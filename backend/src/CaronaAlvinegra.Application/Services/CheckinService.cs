using CaronaAlvinegra.Application.Dtos;
using CaronaAlvinegra.Application.Interfaces;
using CaronaAlvinegra.Domain.Entities;
using CaronaAlvinegra.Domain.Exceptions;

namespace CaronaAlvinegra.Application.Services;

public class CheckinService
{
    private readonly ICheckinEmbarqueRepository _checkins;
    private readonly IJogoRepository _jogos;
    private readonly IParticipanteRepository _participantes;
    private readonly IParticipanteJogoRepository _convocacoes;

    public CheckinService(
        ICheckinEmbarqueRepository checkins,
        IJogoRepository jogos,
        IParticipanteRepository participantes,
        IParticipanteJogoRepository convocacoes)
    {
        _checkins = checkins;
        _jogos = jogos;
        _participantes = participantes;
        _convocacoes = convocacoes;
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

    public async Task<CheckinResponse?> MarcarEmbarqueAsync(Guid jogoId, Guid participanteId)
    {
        if (await _jogos.GetByIdAsync(jogoId) is null)
            return null;

        if (await _participantes.GetByIdAsync(participanteId) is null)
            return null;

        if (!await _convocacoes.ExistsAsync(jogoId, participanteId))
            throw new DomainException("Participante não está convocado para este jogo.");

        var checkin = await _checkins.GetByParticipanteJogoAsync(participanteId, jogoId);
        var agora = DateTime.UtcNow;

        if (checkin is null)
        {
            checkin = new CheckinEmbarque(participanteId, jogoId, agora);
            await _checkins.AddAsync(checkin);
        }
        else
        {
            checkin.Embarcar(agora);
            _checkins.Update(checkin);
        }

        await _checkins.SaveChangesAsync();

        return ParaResponse(checkin);
    }

    public async Task<CheckinResponse?> DesmarcarEmbarqueAsync(Guid jogoId, Guid participanteId)
    {
        if (await _jogos.GetByIdAsync(jogoId) is null)
            return null;

        if (await _participantes.GetByIdAsync(participanteId) is null)
            return null;

        var checkin = await _checkins.GetByParticipanteJogoAsync(participanteId, jogoId);

        if (checkin is null)
            return new CheckinResponse(participanteId, jogoId, false, null);

        checkin.Desembarcar();
        _checkins.Update(checkin);
        await _checkins.SaveChangesAsync();

        return ParaResponse(checkin);
    }

    private static CheckinResponse ParaResponse(CheckinEmbarque checkin) =>
        new(checkin.ParticipanteId, checkin.JogoId, checkin.Embarcou, checkin.HorarioCheckin);
}
