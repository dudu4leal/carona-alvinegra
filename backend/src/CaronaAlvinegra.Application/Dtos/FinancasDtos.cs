using CaronaAlvinegra.Domain.Enums;

namespace CaronaAlvinegra.Application.Dtos;

public record CustoJogoRequest(string Nome, decimal Valor);

public record CustoJogoResponse(Guid Id, string Nome, decimal Valor);

public record ParametroFinanceiroRequest(decimal ValorParticipante, decimal ValorVan, decimal ValorSpin);

public record ParametroFinanceiroResponse(decimal ValorParticipante, decimal ValorVan, decimal ValorSpin);

public record FinancasVeiculoResponse(
    Guid Id,
    TipoVeiculo Tipo,
    Rota Rota,
    int? Numero,
    string? Responsavel,
    int Ocupacao,
    int Pagantes,
    int PagantesComCredito,
    decimal Receita,
    decimal Custo,
    decimal Lucro);

public record FinancasJogoResponse(
    Guid JogoId,
    string CompeticaoNome,
    string CompeticaoCodigo,
    string AdversarioNome,
    DateTime Data,
    bool Finalizado,
    decimal ValorParticipante,
    decimal ValorVan,
    decimal ValorSpin,
    int ParticipantesPagos,
    int ResponsaveisIsentos,
    int PagantesComReceita,
    int PagantesComCredito,
    int CreditosGerados,
    int CreditosUsados,
    decimal Receita,
    decimal CustoFixo,
    decimal CustosVariaveis,
    decimal Lucro,
    decimal? MargemPercentual,
    decimal ReceitaNaoAlocada,
    int Vans,
    int Spins,
    List<FinancasVeiculoResponse> Veiculos,
    List<CustoJogoResponse> Custos);

public record FinancasJogoResumoResponse(
    Guid JogoId,
    string CompeticaoNome,
    string CompeticaoCodigo,
    string AdversarioNome,
    DateTime Data,
    bool Finalizado,
    int Vans,
    int Spins,
    decimal Receita,
    decimal CustoFixo,
    decimal CustosVariaveis,
    decimal Lucro);

public record FinancasTotaisResponse(
    int Jogos,
    int JogosFinalizados,
    int Vans,
    int Spins,
    decimal Receita,
    decimal CustoFixo,
    decimal CustosVariaveis,
    decimal Lucro,
    decimal? MargemPercentual,
    decimal LucroVeiculos,
    decimal? LucroMedioPorVeiculo,
    int PagantesComCredito,
    int CreditosGerados,
    int CreditosUsados,
    int CreditosEmAberto);

public record FinancasGeralResponse(
    int? Ano,
    List<int> Anos,
    FinancasTotaisResponse Totais,
    List<FinancasJogoResumoResponse> Jogos);
