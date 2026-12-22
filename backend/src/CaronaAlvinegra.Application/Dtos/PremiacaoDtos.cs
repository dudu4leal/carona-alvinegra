namespace CaronaAlvinegra.Application.Dtos;

public record PartidaContagem(Guid ParticipanteId, int Partidas);

public record PremiacaoItemResponse(Guid ParticipanteId, string Nome, int Partidas);

public record PremiacaoResponse(int Ano, List<PremiacaoItemResponse> Itens, List<int> Anos);
