using System.Text.Json.Serialization;
using CaronaAlvinegra.Domain.Enums;

namespace CaronaAlvinegra.Application.Dtos;

public record ParticipanteCreateRequest(
    string Nome,
    string WhatsApp,
    [property: JsonRequired] Rota Rota,
    Guid? GrupoId);

public record ParticipanteUpdateRequest(
    string Nome,
    string WhatsApp,
    [property: JsonRequired] Rota Rota,
    Guid? GrupoId);

public record ParticipanteResponse(Guid Id, string Nome, string WhatsApp, Rota Rota, Guid? GrupoId);
