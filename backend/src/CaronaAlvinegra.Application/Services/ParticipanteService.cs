using CaronaAlvinegra.Application.Dtos;
using CaronaAlvinegra.Application.Interfaces;
using CaronaAlvinegra.Domain.Entities;
using CaronaAlvinegra.Domain.Enums;
using CaronaAlvinegra.Domain.Exceptions;

namespace CaronaAlvinegra.Application.Services;

public class ParticipanteService
{
    private readonly IParticipanteRepository _participantes;
    private readonly IGrupoRepository _grupos;

    public ParticipanteService(IParticipanteRepository participantes, IGrupoRepository grupos)
    {
        _participantes = participantes;
        _grupos = grupos;
    }

    public async Task<ParticipanteResponse> CriarAsync(ParticipanteCreateRequest request)
    {
        await ValidarGrupoAsync(request.Rota, request.GrupoId, participanteAtual: null);

        var participante = new Participante(request.Nome, request.WhatsApp, request.Cpf, request.Rota, request.GrupoId);

        if (await _participantes.ExistsByCpfAsync(participante.Cpf!, ignorarId: null))
            throw new DomainException("CPF já cadastrado.");

        await _participantes.AddAsync(participante);
        await _participantes.SaveChangesAsync();

        return ParaResponse(participante);
    }

    public async Task<List<ParticipanteResponse>> ListarAsync(Guid? grupoId = null)
    {
        var participantes = await _participantes.GetAllAsync(grupoId);
        return participantes.Select(ParaResponse).ToList();
    }

    public async Task<ParticipanteResponse?> ObterAsync(Guid id)
    {
        var participante = await _participantes.GetByIdAsync(id);
        return participante is null ? null : ParaResponse(participante);
    }

    public async Task<ParticipanteResponse?> AtualizarAsync(Guid id, ParticipanteUpdateRequest request)
    {
        var participante = await _participantes.GetByIdAsync(id);

        if (participante is null)
            return null;

        await ValidarGrupoAsync(request.Rota, request.GrupoId, participanteAtual: participante);

        participante.Atualizar(request.Nome, request.WhatsApp, request.Cpf, request.Rota, request.GrupoId);

        if (await _participantes.ExistsByCpfAsync(participante.Cpf!, ignorarId: participante.Id))
            throw new DomainException("CPF já cadastrado.");

        _participantes.Update(participante);
        await _participantes.SaveChangesAsync();

        return ParaResponse(participante);
    }

    public async Task<bool> ExcluirAsync(Guid id)
    {
        var participante = await _participantes.GetByIdAsync(id);

        if (participante is null)
            return false;

        _participantes.Remove(participante);
        await _participantes.SaveChangesAsync();

        return true;
    }

    private async Task ValidarGrupoAsync(Rota rota, Guid? grupoId, Participante? participanteAtual)
    {
        if (grupoId is null)
            return;

        var grupo = await _grupos.GetByIdAsync(grupoId.Value);

        if (grupo is null)
            throw new DomainException("Grupo não encontrado.");

        if (grupo.Rota != rota)
            throw new DomainException("Rota do participante deve ser a mesma do grupo.");

        var total = await _participantes.CountByGrupoAsync(grupoId.Value);

        // Ao salvar o próprio participante no mesmo grupo, ele não conta como novo ocupante.
        if (participanteAtual is not null && participanteAtual.GrupoId == grupoId)
            total--;

        if (total >= Grupo.CapacidadeMaxima)
            throw new DomainException(
                $"Grupo já atingiu a capacidade máxima de {Grupo.CapacidadeMaxima} participantes.");
    }

    private static ParticipanteResponse ParaResponse(Participante participante) =>
        new(participante.Id, participante.Nome, participante.WhatsApp, participante.Rota, participante.GrupoId, participante.Cpf);
}
