namespace CaronaAlvinegra.Application.Dtos;

public record CancelarParticipacaoRequest(bool Credito);

public record CancelamentoResponse(bool CreditoGerado, int CreditosDisponiveis);

public record UsarCreditoResponse(Guid PagamentoId, int CreditosDisponiveis);

public record CreditoItemResponse(Guid Id, string? JogoOrigem, string? JogoUso, DateTime CriadoEm, bool Disponivel);

public record CreditoDoParticipanteResponse(
    Guid ParticipanteId,
    string Nome,
    int Saldo,
    List<CreditoItemResponse> Creditos);

public record CreditoDisponivelResponse(
    Guid ParticipanteId,
    string Nome,
    Guid CreditoId,
    string? JogoOrigem,
    DateTime CriadoEm);
