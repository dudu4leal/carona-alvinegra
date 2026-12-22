using System.Globalization;
using CaronaAlvinegra.Application.Dtos;
using CaronaAlvinegra.Application.Interfaces;
using CaronaAlvinegra.Domain.Entities;
using CaronaAlvinegra.Domain.Enums;
using CaronaAlvinegra.Domain.Exceptions;

namespace CaronaAlvinegra.Application.Services;

public class FinancasService
{
    // Horário de Brasília (UTC-3, sem horário de verão desde 2019) — Lição L4.
    private static readonly TimeSpan FusoBrasilia = TimeSpan.FromHours(-3);

    private readonly IJogoRepository _jogos;
    private readonly IPagamentoRepository _pagamentos;
    private readonly IAlocacaoRepository _alocacoes;
    private readonly IParticipanteRepository _participantes;
    private readonly ICustoJogoRepository _custos;
    private readonly IParametroFinanceiroRepository _parametros;
    private readonly ICreditoParticipanteRepository _creditos;
    private readonly TimeProvider _relogio;

    public FinancasService(
        IJogoRepository jogos,
        IPagamentoRepository pagamentos,
        IAlocacaoRepository alocacoes,
        IParticipanteRepository participantes,
        ICustoJogoRepository custos,
        IParametroFinanceiroRepository parametros,
        ICreditoParticipanteRepository creditos,
        TimeProvider relogio)
    {
        _jogos = jogos;
        _pagamentos = pagamentos;
        _alocacoes = alocacoes;
        _participantes = participantes;
        _custos = custos;
        _parametros = parametros;
        _creditos = creditos;
        _relogio = relogio;
    }

    public async Task<FinancasJogoResponse?> ObterDoJogoAsync(Guid jogoId)
    {
        var jogo = await _jogos.GetByIdAsync(jogoId);

        if (jogo is null)
            return null;

        var parametro = await ObterParametroEfetivoAsync();
        var pagamentos = await _pagamentos.GetByJogoAsync(jogoId);
        var alocacoes = await _alocacoes.GetByJogoAsync(jogoId);
        var custos = await _custos.GetByJogoAsync(jogoId);
        var creditosGerados = await _creditos.GetGeradosNoJogoAsync(jogoId);
        var creditosUsados = await _creditos.ContarUsadosNoJogoAsync(jogoId);
        var calculo = Calcular(jogo, parametro, pagamentos, alocacoes, custos, creditosGerados, creditosUsados);

        var responsavelIds = calculo.Veiculos
            .Where(v => v.ResponsavelId != Guid.Empty)
            .Select(v => v.ResponsavelId)
            .Distinct()
            .ToList();
        var nomes = responsavelIds.Count == 0
            ? new Dictionary<Guid, string>()
            : (await _participantes.GetByIdsAsync(responsavelIds)).ToDictionary(p => p.Id, p => p.Nome);

        var veiculos = calculo.Veiculos
            .Select(v => new FinancasVeiculoResponse(
                v.Id,
                v.Tipo,
                v.Rota,
                v.Numero,
                v.ResponsavelId != Guid.Empty && nomes.TryGetValue(v.ResponsavelId, out var nome) ? nome : null,
                v.Ocupacao,
                v.Pagantes,
                v.PagantesComCredito,
                v.Receita,
                v.Custo,
                v.Lucro))
            .ToList();

        return new FinancasJogoResponse(
            jogo.Id,
            jogo.Competicao.Nome,
            jogo.Competicao.Codigo,
            jogo.Adversario.Nome,
            jogo.Data,
            jogo.Finalizado,
            calculo.ValorParticipante,
            calculo.ValorVan,
            calculo.ValorSpin,
            calculo.ParticipantesPagos,
            calculo.ResponsaveisIsentos,
            calculo.PagantesComReceita,
            calculo.PagantesComCredito,
            calculo.CreditosGerados,
            calculo.CreditosUsados,
            calculo.Receita,
            calculo.CustoFixo,
            calculo.CustosVariaveis,
            calculo.Lucro,
            calculo.MargemPercentual,
            calculo.ReceitaNaoAlocada,
            calculo.Vans,
            calculo.Spins,
            veiculos,
            custos.Select(c => new CustoJogoResponse(c.Id, c.Nome, c.Valor)).ToList());
    }

    public async Task<FinancasGeralResponse> ObterGeralAsync(int? ano)
    {
        var agoraUtc = _relogio.GetUtcNow().UtcDateTime;
        var anoAtual = agoraUtc.Add(FusoBrasilia).Year;

        if (ano is not null && (ano < 2000 || ano > 2100))
            throw new DomainException("Ano inválido.");

        var todos = await _jogos.GetAllAsync();
        var anos = todos
            .Select(j => j.Data.Year)
            .Append(anoAtual)
            .Concat(ano is null ? Array.Empty<int>() : new[] { ano.Value })
            .Distinct()
            .OrderByDescending(a => a)
            .ToList();

        var jogos = todos
            .Where(j => ano is null || j.Data.Year == ano)
            .OrderByDescending(j => j.Data)
            .ThenBy(j => j.Id)
            .ToList();

        var parametro = await ObterParametroEfetivoAsync();
        var ids = jogos.Select(j => j.Id).ToList();
        var custos = ids.Count == 0 ? new List<CustoJogo>() : await _custos.GetByJogosAsync(ids);
        var custosPorJogo = custos.GroupBy(c => c.JogoId).ToDictionary(g => g.Key, g => g.ToList());

        var resumos = new List<FinancasJogoResumoResponse>();
        decimal receitaTotal = 0, custoFixoTotal = 0, variaveisTotal = 0, lucroTotal = 0, lucroVeiculos = 0;
        var vans = 0;
        var spins = 0;
        var finalizados = 0;
        var pagantesComCreditoTotal = 0;
        var creditosGeradosTotal = 0;
        var creditosUsadosTotal = 0;

        foreach (var jogo in jogos)
        {
            var creditosGerados = await _creditos.GetGeradosNoJogoAsync(jogo.Id);
            var creditosUsados = await _creditos.ContarUsadosNoJogoAsync(jogo.Id);
            var calculo = Calcular(
                jogo,
                parametro,
                await _pagamentos.GetByJogoAsync(jogo.Id),
                await _alocacoes.GetByJogoAsync(jogo.Id),
                custosPorJogo.TryGetValue(jogo.Id, out var lista) ? lista : new List<CustoJogo>(),
                creditosGerados,
                creditosUsados);

            resumos.Add(new FinancasJogoResumoResponse(
                jogo.Id,
                jogo.Competicao.Nome,
                jogo.Competicao.Codigo,
                jogo.Adversario.Nome,
                jogo.Data,
                jogo.Finalizado,
                calculo.Vans,
                calculo.Spins,
                calculo.Receita,
                calculo.CustoFixo,
                calculo.CustosVariaveis,
                calculo.Lucro));

            receitaTotal += calculo.Receita;
            custoFixoTotal += calculo.CustoFixo;
            variaveisTotal += calculo.CustosVariaveis;
            lucroTotal += calculo.Lucro;
            lucroVeiculos += calculo.Veiculos.Sum(v => v.Lucro);
            vans += calculo.Vans;
            spins += calculo.Spins;
            pagantesComCreditoTotal += calculo.PagantesComCredito;
            creditosGeradosTotal += calculo.CreditosGerados;
            creditosUsadosTotal += calculo.CreditosUsados;

            if (jogo.Finalizado)
                finalizados++;
        }

        var totalVeiculos = vans + spins;
        var creditosEmAberto = (await _creditos.GetTodosDisponiveisAsync()).Count;

        return new FinancasGeralResponse(
            ano,
            anos,
            new FinancasTotaisResponse(
                resumos.Count,
                finalizados,
                vans,
                spins,
                receitaTotal,
                custoFixoTotal,
                variaveisTotal,
                lucroTotal,
                Margem(lucroTotal, receitaTotal),
                lucroVeiculos,
                totalVeiculos == 0
                    ? null
                    : decimal.Round(lucroVeiculos / totalVeiculos, 2, MidpointRounding.AwayFromZero),
                pagantesComCreditoTotal,
                creditosGeradosTotal,
                creditosUsadosTotal,
                creditosEmAberto),
            resumos);
    }

    public async Task<CustoJogoResponse?> CriarCustoAsync(Guid jogoId, CustoJogoRequest request)
    {
        var jogo = await _jogos.GetByIdAsync(jogoId);

        if (jogo is null)
            return null;

        jogo.GarantirAberto();

        var custo = new CustoJogo(jogoId, request.Nome, request.Valor);
        await _custos.AddAsync(custo);
        await _custos.SaveChangesAsync();

        return new CustoJogoResponse(custo.Id, custo.Nome, custo.Valor);
    }

    public async Task<CustoJogoResponse?> AtualizarCustoAsync(Guid jogoId, Guid custoId, CustoJogoRequest request)
    {
        var jogo = await _jogos.GetByIdAsync(jogoId);

        if (jogo is null)
            return null;

        jogo.GarantirAberto();

        var custo = await _custos.GetByIdAsync(custoId);

        if (custo is null || custo.JogoId != jogoId)
            return null;

        custo.Atualizar(request.Nome, request.Valor);
        _custos.Update(custo);
        await _custos.SaveChangesAsync();

        return new CustoJogoResponse(custo.Id, custo.Nome, custo.Valor);
    }

    public async Task<bool> ExcluirCustoAsync(Guid jogoId, Guid custoId)
    {
        var jogo = await _jogos.GetByIdAsync(jogoId);

        if (jogo is null)
            return false;

        jogo.GarantirAberto();

        var custo = await _custos.GetByIdAsync(custoId);

        if (custo is null || custo.JogoId != jogoId)
            return false;

        _custos.Remove(custo);
        await _custos.SaveChangesAsync();

        return true;
    }

    public async Task<ParametroFinanceiroResponse> ObterParametrosAsync()
    {
        var parametro = await ObterParametroEfetivoAsync();
        return new ParametroFinanceiroResponse(parametro.ValorParticipante, parametro.ValorVan, parametro.ValorSpin);
    }

    public async Task<ParametroFinanceiroResponse> AtualizarParametrosAsync(ParametroFinanceiroRequest request)
    {
        var parametro = await _parametros.GetAsync();

        if (parametro is null)
        {
            parametro = new ParametroFinanceiro(request.ValorParticipante, request.ValorVan, request.ValorSpin);
            await _parametros.AddAsync(parametro);
        }
        else
        {
            parametro.Atualizar(request.ValorParticipante, request.ValorVan, request.ValorSpin);
            _parametros.Update(parametro);
        }

        await _parametros.SaveChangesAsync();

        return new ParametroFinanceiroResponse(parametro.ValorParticipante, parametro.ValorVan, parametro.ValorSpin);
    }

    private async Task<ParametroFinanceiro> ObterParametroEfetivoAsync() =>
        await _parametros.GetAsync() ?? ParametroFinanceiro.Padrao();

    private static decimal? Margem(decimal lucro, decimal receita) =>
        receita == 0 ? null : decimal.Round(lucro / receita * 100, 1, MidpointRounding.AwayFromZero);

    // ---------- o cálculo (único, usado pelo jogo, pelo geral e pelo texto do Biriba) ----------

    private sealed record VeiculoCalculo(
        Guid Id,
        TipoVeiculo Tipo,
        Rota Rota,
        int? Numero,
        Guid ResponsavelId,
        int Ocupacao,
        int Pagantes,
        int PagantesComCredito,
        decimal Receita,
        decimal Custo,
        decimal Lucro);

    private sealed record CalculoJogo(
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
        List<VeiculoCalculo> Veiculos);

    private static CalculoJogo Calcular(
        Jogo jogo,
        ParametroFinanceiro parametro,
        List<Pagamento> pagamentos,
        List<Alocacao> alocacoes,
        List<CustoJogo> custos,
        List<CreditoParticipante> creditosGerados,
        int creditosUsados)
    {
        var valorParticipante = jogo.ValorParticipante ?? parametro.ValorParticipante;
        var valorVan = jogo.ValorVan ?? parametro.ValorVan;
        var valorSpin = jogo.ValorSpin ?? parametro.ValorSpin;

        var pagosDinheiro = pagamentos
            .Where(p => p.Pago && p.Origem == OrigemPagamento.Dinheiro)
            .Select(p => p.ParticipanteId)
            .ToHashSet();
        var pagosCredito = pagamentos
            .Where(p => p.Pago && p.Origem == OrigemPagamento.Credito)
            .Select(p => p.ParticipanteId)
            .ToHashSet();

        // Responsável da van é isento (Spec 380/DA-003): só quando ainda está na van.
        var isentos = alocacoes
            .SelectMany(a => a.Vans)
            .Where(v => v.ResponsavelId != Guid.Empty && v.ParticipanteIds.Contains(v.ResponsavelId))
            .Select(v => v.ResponsavelId)
            .ToHashSet();

        var participantesPagos = pagosDinheiro.Concat(pagosCredito).ToHashSet();
        var responsaveisIsentos = participantesPagos.Count(isentos.Contains);
        var pagantesComReceita = pagosDinheiro.Count(id => !isentos.Contains(id));
        var pagantesComCredito = pagosCredito.Count(id => !isentos.Contains(id));
        var receita = valorParticipante * pagantesComReceita;

        var veiculos = new List<VeiculoCalculo>();
        var idsEmVeiculos = new HashSet<Guid>();
        var vans = 0;
        var spins = 0;

        foreach (var alocacao in alocacoes.OrderBy(a => a.Rota).ThenBy(a => a.Id))
        {
            for (var i = 0; i < alocacao.Vans.Count; i++)
            {
                var van = alocacao.Vans[i];
                vans++;
                var pagantes = van.ParticipanteIds.Count(id => pagosDinheiro.Contains(id) && !isentos.Contains(id));
                var pagantesCredito = van.ParticipanteIds.Count(id => pagosCredito.Contains(id) && !isentos.Contains(id));
                idsEmVeiculos.UnionWith(van.ParticipanteIds);
                var receitaVan = valorParticipante * pagantes;

                veiculos.Add(new VeiculoCalculo(
                    van.Id,
                    TipoVeiculo.Van,
                    alocacao.Rota,
                    i + 1,
                    van.ResponsavelId,
                    van.Ocupacao,
                    pagantes,
                    pagantesCredito,
                    receitaVan,
                    valorVan,
                    receitaVan - valorVan));
            }

            if (alocacao.Spin is not null)
            {
                var spin = alocacao.Spin;
                spins++;
                var pagantesSpin = spin.ParticipanteIds.Count(id => pagosDinheiro.Contains(id) && !isentos.Contains(id));
                var pagantesCreditoSpin = spin.ParticipanteIds.Count(id => pagosCredito.Contains(id) && !isentos.Contains(id));
                idsEmVeiculos.UnionWith(spin.ParticipanteIds);
                var receitaSpin = valorParticipante * pagantesSpin;

                veiculos.Add(new VeiculoCalculo(
                    spin.Id,
                    TipoVeiculo.Spin,
                    alocacao.Rota,
                    null,
                    Guid.Empty,
                    spin.Ocupacao,
                    pagantesSpin,
                    pagantesCreditoSpin,
                    receitaSpin,
                    valorSpin,
                    receitaSpin - valorSpin));
            }
        }

        var custoFixo = valorVan * vans + valorSpin * spins;
        var custosVariaveis = custos.Sum(c => c.Valor);
        var lucro = receita - custoFixo - custosVariaveis;

        // Pagantes em dinheiro fora de veículo que NÃO viraram crédito neste jogo.
        var creditados = creditosGerados.Select(c => c.ParticipanteId).ToHashSet();
        var naoAlocados = pagosDinheiro.Count(id =>
            !isentos.Contains(id) && !idsEmVeiculos.Contains(id) && !creditados.Contains(id));
        var receitaNaoAlocada = valorParticipante * naoAlocados;

        return new CalculoJogo(
            valorParticipante,
            valorVan,
            valorSpin,
            participantesPagos.Count,
            responsaveisIsentos,
            pagantesComReceita,
            pagantesComCredito,
            creditosGerados.Count,
            creditosUsados,
            receita,
            custoFixo,
            custosVariaveis,
            lucro,
            Margem(lucro, receita),
            receitaNaoAlocada,
            vans,
            spins,
            veiculos);
    }

    // ---------- texto determinístico do Biriba (sem ICU — ADR-009) ----------

    public static string FormatarTexto(FinancasJogoResponse financas)
    {
        var data = financas.Data.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);

        var linhas = new List<string>
        {
            $"Financeiro — {financas.CompeticaoCodigo} — Botafogo x {financas.AdversarioNome} ({data})",
            $"Receita: {FormatarMoeda(financas.Receita)} — {Plural(financas.PagantesComReceita, "pagante", "pagantes")} × " +
            $"{FormatarMoeda(financas.ValorParticipante)}" +
            (financas.ResponsaveisIsentos > 0
                ? $" ({Plural(financas.ResponsaveisIsentos, "responsável isento", "responsáveis isentos")})"
                : string.Empty),
            $"Custo fixo: {FormatarMoeda(financas.CustoFixo)} — {Plural(financas.Vans, "van", "vans")} × " +
            $"{FormatarMoeda(financas.ValorVan)} + {Plural(financas.Spins, "spin", "spins")} × {FormatarMoeda(financas.ValorSpin)}",
            $"Custos variáveis: {FormatarMoeda(financas.CustosVariaveis)} — " +
            $"{Plural(financas.Custos.Count, "lançamento", "lançamentos")}",
            $"Lucro do jogo: {FormatarMoeda(financas.Lucro)}" +
            (financas.MargemPercentual is null
                ? " (sem receita)"
                : $" — margem {FormatarPercentual(financas.MargemPercentual.Value)}")
        };

        if (financas.CreditosUsados > 0)
            linhas.Add($"Créditos usados: {financas.CreditosUsados}");

        if (financas.CreditosGerados > 0)
            linhas.Add($"Créditos gerados: {financas.CreditosGerados}");

        if (financas.Veiculos.Count == 0)
        {
            linhas.Add("Veículos: nenhum veículo alocado.");
        }
        else
        {
            linhas.Add("Veículos:");

            foreach (var veiculo in financas.Veiculos)
            {
                var nome = veiculo.Tipo == TipoVeiculo.Van ? $"Van {veiculo.Numero}" : "Spin";
                var responsavel = veiculo.Responsavel is null ? string.Empty : $", responsável {veiculo.Responsavel}";

                linhas.Add(
                    $"- {nome} ({veiculo.Rota}) — {Plural(veiculo.Ocupacao, "pessoa", "pessoas")}{responsavel}, " +
                    $"{Plural(veiculo.Pagantes, "pagante", "pagantes")} — receita {FormatarMoeda(veiculo.Receita)}, " +
                    $"custo {FormatarMoeda(veiculo.Custo)}, lucro {FormatarMoeda(veiculo.Lucro)}");
            }
        }

        if (financas.ReceitaNaoAlocada > 0)
            linhas.Add($"Não alocados: {FormatarMoeda(financas.ReceitaNaoAlocada)} de pagantes fora de veículo.");

        return string.Join("\n", linhas);
    }

    public static string FormatarMoeda(decimal valor) =>
        valor < 0 ? $"-R$ {Numero(valor, "N2")}" : $"R$ {Numero(valor, "N2")}";

    public static string FormatarPercentual(decimal valor) =>
        (valor < 0 ? "-" : string.Empty) + Numero(valor, "N1") + "%";

    // 1234.5 → "1.234,50" sem depender de cultura do servidor (sem ICU).
    private static string Numero(decimal valor, string formato) =>
        Math.Abs(valor).ToString(formato, CultureInfo.InvariantCulture)
            .Replace(",", "§")
            .Replace(".", ",")
            .Replace("§", ".");

    private static string Plural(int quantidade, string singular, string plural) =>
        $"{quantidade} {(quantidade == 1 ? singular : plural)}";
}
