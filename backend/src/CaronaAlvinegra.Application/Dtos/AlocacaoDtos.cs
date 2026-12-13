using CaronaAlvinegra.Domain.Enums;

namespace CaronaAlvinegra.Application.Dtos;

public record VanAlocadaResponse(
    Guid Id,
    string Motorista,
    Guid ResponsavelId,
    List<Guid> ParticipanteIds,
    int Ocupacao);

public record SpinAlocadoResponse(
    Guid Id,
    List<Guid> ParticipanteIds,
    int Ocupacao);

public record AlocacaoResponse(
    Guid Id,
    Guid JogoId,
    Rota Rota,
    List<VanAlocadaResponse> Vans,
    SpinAlocadoResponse? Spin,
    List<Guid> ParticipantesEscalados,
    List<Guid> ParticipantesPendentes);

public record RotaResumoResponse(
    Rota Rota,
    int Confirmados,
    int Pendentes,
    int CapacidadeVan,
    int OcupacaoMinimaVan,
    int CapacidadeSpin,
    bool VanPossivel,
    int FaltamParaVan,
    string Mensagem);

public record DefinirResponsavelVanRequest(string Motorista, Guid ResponsavelId);

public enum DestinoAlocacao
{
    Van,
    Spin,
    Fora
}

public record MoverParticipantesRequest(
    List<Guid> ParticipanteIds,
    DestinoAlocacao Destino,
    Guid? DestinoId);

public record CriarVanRequest(Rota Rota);

public record CriarSpinRequest(Rota Rota);
