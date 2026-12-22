namespace CaronaAlvinegra.Application.Dtos;

public record PagamentoResponse(Guid Id, Guid ParticipanteId, Guid JogoId, bool Pago, bool PagoComCredito);
public record DesmarcarPagamentoResponse(bool ReembolsoDevido);
public record MarcarPagamentosRequest(List<Guid> ParticipanteIds);
public record MarcarPagamentosResponse(int Marcados);
public record DesmarcarPagamentosRequest(List<Guid> ParticipanteIds);
public record DesmarcarPagamentosResponse(int Desmarcados, bool ReembolsoDevido);
