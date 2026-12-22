namespace CaronaAlvinegra.Application.Dtos;

public record JogoPainelResponse(
    Guid Id,
    Guid CompeticaoId,
    string CompeticaoNome,
    string CompeticaoCodigo,
    Guid AdversarioId,
    string AdversarioNome,
    string? AdversarioLogo,
    DateTime Data,
    TimeOnly HorarioSaida,
    string PontoEmbarque,
    Guid? EstadioId,
    string? EstadioNome,
    string? EstadioCidade);

public record PainelConvocacaoResponse(int Total, int Pagos, int NaoPagos);

public record PainelCadastrosResponse(int Participantes, int Grupos, int Adversarios, int Competicoes, int Estadios);

public record PainelResponse(
    DateTime AgoraUtc,
    DateOnly HojeBrasilia,
    JogoPainelResponse? ProximoJogo,
    bool EhDiaDoJogo,
    int? DiasAteProximoJogo,
    int JogosFuturos,
    List<JogoPainelResponse> ProximosJogos,
    List<RotaResumoResponse> Rotas,
    PainelConvocacaoResponse Convocacao,
    PainelCadastrosResponse Cadastros);
