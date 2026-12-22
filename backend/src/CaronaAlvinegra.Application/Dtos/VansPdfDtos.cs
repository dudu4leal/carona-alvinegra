using CaronaAlvinegra.Domain.Enums;

namespace CaronaAlvinegra.Application.Dtos;

public record VansPdfPessoa(string Nome, string Cpf);

public record VansPdfVan(int Numero, IReadOnlyList<VansPdfPessoa> Pessoas);

public record VansPdfRota(Rota Rota, IReadOnlyList<VansPdfVan> Vans);

public record VansPdfModelo(string Partida, string Data, string? Estadio, IReadOnlyList<VansPdfRota> Rotas);

public record VansPdfResultado(byte[] Conteudo, string NomeArquivo);
