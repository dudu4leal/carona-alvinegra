using CaronaAlvinegra.Domain.Enums;

namespace CaronaAlvinegra.Application.Dtos;

public record HistoricoChatRequest(string? Autor, string? Texto);

public record InterpretarComandoRequest(string? Comando, List<HistoricoChatRequest>? Historico);

public record CopilotoRespostaResponse(
    string Tipo,
    string Resumo,
    string Texto,
    List<CopilotoAcao> Acoes);

public record CopilotoAcao(
    string Tipo,
    Rota? Rota = null,
    string? Ref = null,
    List<Guid>? ParticipanteIds = null,
    DestinoAlocacao? Destino = null,
    Guid? DestinoId = null,
    string? DestinoRef = null,
    string? Motorista = null);
