using CaronaAlvinegra.Application.Dtos;
using CaronaAlvinegra.Application.Services;
using CaronaAlvinegra.Domain.Entities;
using CaronaAlvinegra.Domain.Enums;
using CaronaAlvinegra.Domain.Exceptions;

namespace CaronaAlvinegra.Domain.Tests;

/// <summary>Cenário compartilhado dos testes de finanças: fakes + relógio fixo + fábricas.</summary>
internal sealed class CenarioFinancas
{
    public CenarioAlocacao Base { get; } = new();
    public FakeCustoJogoRepository Custos { get; } = new();
    public FakeParametroFinanceiroRepository Parametros { get; } = new();
    public DateTime AgoraUtc { get; set; } = new(2026, 10, 7, 15, 0, 0, DateTimeKind.Utc);

    public FinancasService Service => new(
        Base.Jogos,
        Base.Pagamentos,
        Base.Alocacoes,
        Base.Participantes,
        Custos,
        Parametros,
        Base.Creditos,
        new RelogioFixo(AgoraUtc));

    public Jogo CriarJogo(
        DateTime? data = null,
        decimal? valorParticipante = null,
        decimal? valorVan = null,
        decimal? valorSpin = null)
    {
        var jogo = new Jogo(
            Base.Competicao,
            Base.Adversario,
            Base.Estadio,
            data ?? new DateTime(2026, 10, 7),
            new TimeOnly(17, 0),
            "Praça 14 bis",
            valorParticipante,
            valorVan,
            valorSpin);

        Base.Jogos.Jogos.Add(jogo);
        return jogo;
    }

    public Grupo CriarGrupo(int quantidade, Rota rota = Rota.Quitandinha) =>
        Base.CriarGrupo(quantidade, rota);

    public Alocacao CriarAlocacao(Jogo jogo, Rota rota)
    {
        var alocacao = new Alocacao(jogo.Id, rota);
        Base.Alocacoes.Itens.Add(alocacao);
        return alocacao;
    }

    public VanAlocada AdicionarVan(Alocacao alocacao, IEnumerable<Guid> participantes, Guid? responsavelId = null)
    {
        var van = new VanAlocada("Motorista", responsavelId ?? Guid.Empty, participantes.ToList());
        alocacao.AdicionarVan(van);
        return van;
    }

    public SpinAlocado AdicionarSpin(Alocacao alocacao, IEnumerable<Guid> participantes)
    {
        var spin = new SpinAlocado(participantes.ToList());
        alocacao.DefinirSpin(spin);
        return spin;
    }

    public CustoJogo AdicionarCusto(Jogo jogo, string nome, decimal valor)
    {
        var custo = new CustoJogo(jogo.Id, nome, valor);
        Custos.Itens.Add(custo);
        return custo;
    }

    /// <summary>Troca o pagamento em dinheiro do par por um pagamento com crédito (consome 1 crédito).</summary>
    public void PagarComCredito(Jogo jogo, Participante participante)
    {
        Base.Pagamentos.Pagamentos.RemoveAll(p =>
            p.ParticipanteId == participante.Id && p.JogoId == jogo.Id);

        var pagamento = new Pagamento(participante.Id, jogo.Id);
        pagamento.MarcarPagoComCredito(new DateTime(2026, 12, 20, 15, 0, 0, DateTimeKind.Utc));
        Base.Pagamentos.Pagamentos.Add(pagamento);

        var credito = new CreditoParticipante(
            participante.Id,
            Guid.NewGuid(),
            new DateTime(2026, 12, 1, 15, 0, 0, DateTimeKind.Utc));
        credito.Usar(jogo.Id);
        Base.Creditos.Itens.Add(credito);
    }

    /// <summary>Crédito disponível gerado neste jogo (não consumido).</summary>
    public CreditoParticipante GerarCredito(Jogo jogo, Participante participante)
    {
        var credito = new CreditoParticipante(
            participante.Id,
            jogo.Id,
            new DateTime(2026, 12, 20, 15, 0, 0, DateTimeKind.Utc));
        Base.Creditos.Itens.Add(credito);
        return credito;
    }
}

public class FinancasServiceTests
{
    private static DateTime Data(int ano, int mes, int dia) => new(ano, mes, dia);

    // ---------- contas do jogo ----------

    [Fact]
    public async Task ObterDoJogoAsync_JogoInexistente_DevolveNull()
    {
        var cenario = new CenarioFinancas();

        Assert.Null(await cenario.Service.ObterDoJogoAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task ObterDoJogoAsync_SemVeiculos_ReceitaDosPagos()
    {
        var cenario = new CenarioFinancas();
        var jogo = cenario.CriarJogo();
        var grupo = cenario.CriarGrupo(3);
        cenario.Base.Pagar(jogo, grupo);

        var financas = await cenario.Service.ObterDoJogoAsync(jogo.Id);

        Assert.NotNull(financas);
        Assert.Equal(3, financas!.ParticipantesPagos);
        Assert.Equal(0, financas.ResponsaveisIsentos);
        Assert.Equal(3, financas.PagantesComReceita);
        Assert.Equal(195m, financas.Receita);
        Assert.Equal(0m, financas.CustoFixo);
        Assert.Equal(0m, financas.CustosVariaveis);
        Assert.Equal(195m, financas.Lucro);
        Assert.Equal(100m, financas.MargemPercentual);
        Assert.Equal(195m, financas.ReceitaNaoAlocada);
        Assert.Equal(0, financas.Vans);
        Assert.Equal(0, financas.Spins);
        Assert.Empty(financas.Veiculos);
        Assert.Empty(financas.Custos);
        Assert.Equal(65m, financas.ValorParticipante);
        Assert.Equal(800m, financas.ValorVan);
        Assert.Equal(460m, financas.ValorSpin);
    }

    [Fact]
    public async Task ObterDoJogoAsync_VanComResponsavelPago_ResponsavelIsento()
    {
        var cenario = new CenarioFinancas();
        var jogo = cenario.CriarJogo();
        var grupo = cenario.CriarGrupo(10);
        cenario.Base.Pagar(jogo, grupo);
        var responsavel = grupo.Participantes.First();
        var alocacao = cenario.CriarAlocacao(jogo, Rota.Quitandinha);
        cenario.AdicionarVan(alocacao, grupo.Participantes.Select(p => p.Id), responsavel.Id);

        var financas = await cenario.Service.ObterDoJogoAsync(jogo.Id);

        Assert.NotNull(financas);
        Assert.Equal(10, financas!.ParticipantesPagos);
        Assert.Equal(1, financas.ResponsaveisIsentos);
        Assert.Equal(9, financas.PagantesComReceita);
        Assert.Equal(585m, financas.Receita);
        Assert.Equal(800m, financas.CustoFixo);
        Assert.Equal(-215m, financas.Lucro);
        Assert.Equal(-36.8m, financas.MargemPercentual);
        Assert.Equal(0m, financas.ReceitaNaoAlocada);
        Assert.Equal(1, financas.Vans);

        var veiculo = Assert.Single(financas.Veiculos);
        Assert.Equal(TipoVeiculo.Van, veiculo.Tipo);
        Assert.Equal(10, veiculo.Ocupacao);
        Assert.Equal(9, veiculo.Pagantes);
        Assert.Equal(585m, veiculo.Receita);
        Assert.Equal(800m, veiculo.Custo);
        Assert.Equal(-215m, veiculo.Lucro);
        Assert.Equal(responsavel.Nome, veiculo.Responsavel);
    }

    [Fact]
    public async Task ObterDoJogoAsync_VanSemResponsavel_NaoHaIsencao()
    {
        var cenario = new CenarioFinancas();
        var jogo = cenario.CriarJogo();
        var grupo = cenario.CriarGrupo(3);
        cenario.Base.Pagar(jogo, grupo);
        var alocacao = cenario.CriarAlocacao(jogo, Rota.Quitandinha);
        cenario.AdicionarVan(alocacao, grupo.Participantes.Select(p => p.Id));

        var financas = await cenario.Service.ObterDoJogoAsync(jogo.Id);

        Assert.NotNull(financas);
        Assert.Equal(0, financas!.ResponsaveisIsentos);
        Assert.Equal(3, financas.PagantesComReceita);
        Assert.Equal(195m, financas.Receita);

        var veiculo = Assert.Single(financas.Veiculos);
        Assert.Equal(3, veiculo.Pagantes);
        Assert.Equal(195m, veiculo.Receita);
        Assert.Equal(-605m, veiculo.Lucro);
        Assert.Null(veiculo.Responsavel);
    }

    [Fact]
    public async Task ObterDoJogoAsync_Spin_CustoDe460()
    {
        var cenario = new CenarioFinancas();
        var jogo = cenario.CriarJogo();
        var grupo = cenario.CriarGrupo(6, Rota.Bingen);
        cenario.Base.Pagar(jogo, grupo);
        var alocacao = cenario.CriarAlocacao(jogo, Rota.Bingen);
        cenario.AdicionarSpin(alocacao, grupo.Participantes.Select(p => p.Id));

        var financas = await cenario.Service.ObterDoJogoAsync(jogo.Id);

        Assert.NotNull(financas);
        Assert.Equal(390m, financas!.Receita);
        Assert.Equal(460m, financas.CustoFixo);
        Assert.Equal(-70m, financas.Lucro);
        Assert.Equal(0, financas.Vans);
        Assert.Equal(1, financas.Spins);

        var veiculo = Assert.Single(financas.Veiculos);
        Assert.Equal(TipoVeiculo.Spin, veiculo.Tipo);
        Assert.Null(veiculo.Numero);
        Assert.Null(veiculo.Responsavel);
        Assert.Equal(6, veiculo.Pagantes);
        Assert.Equal(390m, veiculo.Receita);
        Assert.Equal(460m, veiculo.Custo);
        Assert.Equal(-70m, veiculo.Lucro);
    }

    [Fact]
    public async Task ObterDoJogoAsync_CustosVariaveis_NaoSaoRateados()
    {
        var cenario = new CenarioFinancas();
        var jogo = cenario.CriarJogo();
        var grupoVan = cenario.CriarGrupo(2);
        var grupoSpin = cenario.CriarGrupo(2, Rota.Bingen);
        cenario.Base.Pagar(jogo, grupoVan);
        cenario.Base.Pagar(jogo, grupoSpin);

        var alocacaoVan = cenario.CriarAlocacao(jogo, Rota.Quitandinha);
        cenario.AdicionarVan(alocacaoVan, grupoVan.Participantes.Select(p => p.Id));
        var alocacaoSpin = cenario.CriarAlocacao(jogo, Rota.Bingen);
        cenario.AdicionarSpin(alocacaoSpin, grupoSpin.Participantes.Select(p => p.Id));

        cenario.AdicionarCusto(jogo, "Pedágio", 42m);
        cenario.AdicionarCusto(jogo, "Combustível", 150m);

        var financas = await cenario.Service.ObterDoJogoAsync(jogo.Id);

        Assert.NotNull(financas);
        Assert.Equal(260m, financas!.Receita);
        Assert.Equal(1260m, financas.CustoFixo);
        Assert.Equal(192m, financas.CustosVariaveis);
        Assert.Equal(-1192m, financas.Lucro);
        Assert.Equal(0m, financas.ReceitaNaoAlocada);
        Assert.Equal(new[] { "Combustível", "Pedágio" }, financas.Custos.Select(c => c.Nome));

        var van = financas.Veiculos.Single(v => v.Tipo == TipoVeiculo.Van);
        Assert.Equal(130m, van.Receita);
        Assert.Equal(800m, van.Custo);
        Assert.Equal(-670m, van.Lucro);

        var spin = financas.Veiculos.Single(v => v.Tipo == TipoVeiculo.Spin);
        Assert.Equal(130m, spin.Receita);
        Assert.Equal(460m, spin.Custo);
        Assert.Equal(-330m, spin.Lucro);
    }

    [Fact]
    public async Task ObterDoJogoAsync_SnapshotDoJogo_TemPrioridadeSobreVigente()
    {
        var cenario = new CenarioFinancas();
        cenario.Parametros.Itens.Add(new ParametroFinanceiro(65m, 800m, 460m));
        var jogo = cenario.CriarJogo(valorParticipante: 70m, valorVan: 900m, valorSpin: 500m);
        var grupo = cenario.CriarGrupo(1);
        cenario.Base.Pagar(jogo, grupo);
        var alocacao = cenario.CriarAlocacao(jogo, Rota.Quitandinha);
        cenario.AdicionarVan(alocacao, grupo.Participantes.Select(p => p.Id));

        var financas = await cenario.Service.ObterDoJogoAsync(jogo.Id);

        Assert.NotNull(financas);
        Assert.Equal(70m, financas!.ValorParticipante);
        Assert.Equal(900m, financas.ValorVan);
        Assert.Equal(500m, financas.ValorSpin);
        Assert.Equal(70m, financas.Receita);
        Assert.Equal(900m, financas.CustoFixo);
        Assert.Equal(-830m, financas.Lucro);
    }

    [Fact]
    public async Task ObterDoJogoAsync_JogoLegado_SemSnapshot_UsaVigente()
    {
        var cenario = new CenarioFinancas();
        cenario.Parametros.Itens.Add(new ParametroFinanceiro(70m, 900m, 500m));
        var jogo = cenario.CriarJogo();
        var grupo = cenario.CriarGrupo(1);
        cenario.Base.Pagar(jogo, grupo);
        var alocacao = cenario.CriarAlocacao(jogo, Rota.Quitandinha);
        cenario.AdicionarVan(alocacao, grupo.Participantes.Select(p => p.Id));

        var financas = await cenario.Service.ObterDoJogoAsync(jogo.Id);

        Assert.NotNull(financas);
        Assert.Equal(70m, financas!.ValorParticipante);
        Assert.Equal(900m, financas.ValorVan);
        Assert.Equal(500m, financas.ValorSpin);
        Assert.Equal(70m, financas.Receita);
        Assert.Equal(900m, financas.CustoFixo);
        Assert.Equal(-830m, financas.Lucro);
    }

    [Fact]
    public async Task ObterDoJogoAsync_PagoForaDeVeiculo_ReceitaNaoAlocada()
    {
        var cenario = new CenarioFinancas();
        var jogo = cenario.CriarJogo();
        var grupo = cenario.CriarGrupo(2);
        cenario.Base.Pagar(jogo, grupo);
        var alocacao = cenario.CriarAlocacao(jogo, Rota.Quitandinha);
        cenario.AdicionarVan(alocacao, new[] { grupo.Participantes.First().Id });

        var financas = await cenario.Service.ObterDoJogoAsync(jogo.Id);

        Assert.NotNull(financas);
        Assert.Equal(130m, financas!.Receita);
        Assert.Equal(65m, financas.ReceitaNaoAlocada);
        Assert.Equal(65m, financas.Veiculos.Single().Receita);
    }

    [Fact]
    public async Task ObterDoJogoAsync_Margem_ArredondadaAUmaCasa()
    {
        var cenario = new CenarioFinancas();
        var jogo = cenario.CriarJogo();
        var grupo = cenario.CriarGrupo(3);
        cenario.Base.Pagar(jogo, grupo);
        cenario.AdicionarCusto(jogo, "Pedágio", 100m);

        var financas = await cenario.Service.ObterDoJogoAsync(jogo.Id);

        Assert.NotNull(financas);
        Assert.Equal(195m, financas!.Receita);
        Assert.Equal(95m, financas.Lucro);
        Assert.Equal(48.7m, financas.MargemPercentual);
    }

    [Fact]
    public async Task ObterDoJogoAsync_SemPagos_MargemNula()
    {
        var cenario = new CenarioFinancas();
        var jogo = cenario.CriarJogo();

        var financas = await cenario.Service.ObterDoJogoAsync(jogo.Id);

        Assert.NotNull(financas);
        Assert.Equal(0m, financas!.Receita);
        Assert.Equal(0m, financas.Lucro);
        Assert.Null(financas.MargemPercentual);
    }

    [Fact]
    public async Task ObterDoJogoAsync_Veiculos_OrdenadosPorRotaENumerados()
    {
        var cenario = new CenarioFinancas();
        var jogo = cenario.CriarJogo();
        var a = cenario.Base.CriarSolo();
        var b = cenario.Base.CriarSolo();
        var c = cenario.Base.CriarSolo();
        var d = cenario.Base.CriarSolo(Rota.Bingen);
        var e = cenario.Base.CriarSolo(Rota.Bingen);
        var f = cenario.Base.CriarSolo(Rota.Bingen);

        // Bingen é adicionada antes de propósito: a ordem da resposta é pela rota.
        var bingen = cenario.CriarAlocacao(jogo, Rota.Bingen);
        cenario.AdicionarVan(bingen, new[] { d.Id });
        cenario.AdicionarSpin(bingen, new[] { e.Id, f.Id });

        var quitandinha = cenario.CriarAlocacao(jogo, Rota.Quitandinha);
        cenario.AdicionarVan(quitandinha, new[] { a.Id, b.Id });
        cenario.AdicionarVan(quitandinha, new[] { c.Id });
        cenario.AdicionarSpin(quitandinha, new[] { a.Id, c.Id });

        var financas = await cenario.Service.ObterDoJogoAsync(jogo.Id);

        Assert.NotNull(financas);
        Assert.Equal(
            new[]
            {
                (TipoVeiculo.Van, Rota.Quitandinha, (int?)1),
                (TipoVeiculo.Van, Rota.Quitandinha, (int?)2),
                (TipoVeiculo.Spin, Rota.Quitandinha, (int?)null),
                (TipoVeiculo.Van, Rota.Bingen, (int?)1),
                (TipoVeiculo.Spin, Rota.Bingen, (int?)null)
            },
            financas!.Veiculos.Select(v => (v.Tipo, v.Rota, v.Numero)).ToList());
    }

    // ---------- custos variáveis ----------

    [Fact]
    public async Task CriarCustoAsync_PersisteEDevolve()
    {
        var cenario = new CenarioFinancas();
        var jogo = cenario.CriarJogo();

        var custo = await cenario.Service.CriarCustoAsync(jogo.Id, new CustoJogoRequest("  Pedágio  ", 42.005m));

        Assert.NotNull(custo);
        Assert.NotEqual(Guid.Empty, custo!.Id);
        Assert.Equal("Pedágio", custo.Nome);
        Assert.Equal(42.01m, custo.Valor);
        Assert.Single(cenario.Custos.Itens);
        Assert.Equal(jogo.Id, cenario.Custos.Itens[0].JogoId);
    }

    [Fact]
    public async Task CriarCustoAsync_JogoInexistente_DevolveNull()
    {
        var cenario = new CenarioFinancas();

        var custo = await cenario.Service.CriarCustoAsync(Guid.NewGuid(), new CustoJogoRequest("Pedágio", 42m));

        Assert.Null(custo);
    }

    [Fact]
    public async Task CriarCustoAsync_JogoFinalizado_LancaMensagemExata()
    {
        var cenario = new CenarioFinancas();
        var jogo = cenario.CriarJogo();
        JogoDeTeste.Finalizar(jogo);

        var ex = await Assert.ThrowsAsync<DomainException>(
            () => cenario.Service.CriarCustoAsync(jogo.Id, new CustoJogoRequest("Pedágio", 42m)));

        Assert.Equal("Jogo finalizado. Não é possível alterar.", ex.Message);
        Assert.Empty(cenario.Custos.Itens);
    }

    [Fact]
    public async Task AtualizarCustoAsync_AlteraNomeEValor()
    {
        var cenario = new CenarioFinancas();
        var jogo = cenario.CriarJogo();
        var custo = cenario.AdicionarCusto(jogo, "Pedágio", 42m);

        var atualizado = await cenario.Service.AtualizarCustoAsync(
            jogo.Id,
            custo.Id,
            new CustoJogoRequest("Combustível", 150m));

        Assert.NotNull(atualizado);
        Assert.Equal("Combustível", atualizado!.Nome);
        Assert.Equal(150m, atualizado.Valor);
        Assert.Equal("Combustível", cenario.Custos.Itens[0].Nome);
    }

    [Fact]
    public async Task AtualizarCustoAsync_DeOutroJogoOuInexistente_DevolveNull()
    {
        var cenario = new CenarioFinancas();
        var jogo = cenario.CriarJogo();
        var outroJogo = cenario.CriarJogo();
        var custo = cenario.AdicionarCusto(jogo, "Pedágio", 42m);

        Assert.Null(await cenario.Service.AtualizarCustoAsync(
            outroJogo.Id,
            custo.Id,
            new CustoJogoRequest("Combustível", 150m)));
        Assert.Null(await cenario.Service.AtualizarCustoAsync(
            jogo.Id,
            Guid.NewGuid(),
            new CustoJogoRequest("Combustível", 150m)));
        Assert.Equal("Pedágio", cenario.Custos.Itens[0].Nome);
    }

    [Fact]
    public async Task AtualizarCustoAsync_JogoFinalizado_LancaMensagemExata()
    {
        var cenario = new CenarioFinancas();
        var jogo = cenario.CriarJogo();
        var custo = cenario.AdicionarCusto(jogo, "Pedágio", 42m);
        JogoDeTeste.Finalizar(jogo);

        var ex = await Assert.ThrowsAsync<DomainException>(
            () => cenario.Service.AtualizarCustoAsync(jogo.Id, custo.Id, new CustoJogoRequest("Combustível", 150m)));

        Assert.Equal("Jogo finalizado. Não é possível alterar.", ex.Message);
    }

    [Fact]
    public async Task ExcluirCustoAsync_RemoveERetornaTrue()
    {
        var cenario = new CenarioFinancas();
        var jogo = cenario.CriarJogo();
        var custo = cenario.AdicionarCusto(jogo, "Pedágio", 42m);

        var excluiu = await cenario.Service.ExcluirCustoAsync(jogo.Id, custo.Id);

        Assert.True(excluiu);
        Assert.Empty(cenario.Custos.Itens);
    }

    [Fact]
    public async Task ExcluirCustoAsync_InexistenteOuDeOutroJogo_RetornaFalse()
    {
        var cenario = new CenarioFinancas();
        var jogo = cenario.CriarJogo();
        var outroJogo = cenario.CriarJogo();
        var custo = cenario.AdicionarCusto(jogo, "Pedágio", 42m);

        Assert.False(await cenario.Service.ExcluirCustoAsync(outroJogo.Id, custo.Id));
        Assert.False(await cenario.Service.ExcluirCustoAsync(jogo.Id, Guid.NewGuid()));
        Assert.Single(cenario.Custos.Itens);
    }

    [Fact]
    public async Task ExcluirCustoAsync_JogoFinalizado_LancaMensagemExata()
    {
        var cenario = new CenarioFinancas();
        var jogo = cenario.CriarJogo();
        var custo = cenario.AdicionarCusto(jogo, "Pedágio", 42m);
        JogoDeTeste.Finalizar(jogo);

        var ex = await Assert.ThrowsAsync<DomainException>(
            () => cenario.Service.ExcluirCustoAsync(jogo.Id, custo.Id));

        Assert.Equal("Jogo finalizado. Não é possível alterar.", ex.Message);
        Assert.Single(cenario.Custos.Itens);
    }

    // ---------- geral ----------

    private static (CenarioFinancas Cenario, Jogo A, Jogo B, Jogo C) CriarCenarioGeral()
    {
        var cenario = new CenarioFinancas();

        // Jogo A (2026, finalizado): 3 pagos, van com os 3, responsável isento → receita 130, lucro -670.
        var jogoA = cenario.CriarJogo(Data(2026, 10, 7));
        var grupoA = cenario.CriarGrupo(3);
        cenario.Base.Pagar(jogoA, grupoA);
        var alocacaoA = cenario.CriarAlocacao(jogoA, Rota.Quitandinha);
        cenario.AdicionarVan(alocacaoA, grupoA.Participantes.Select(p => p.Id), grupoA.Participantes.First().Id);
        JogoDeTeste.Finalizar(jogoA);

        // Jogo B (2026): 2 pagos sem veículos e 1 custo variável de 10 → receita 130, lucro 120.
        var jogoB = cenario.CriarJogo(Data(2026, 11, 7));
        var grupoB = cenario.CriarGrupo(2);
        cenario.Base.Pagar(jogoB, grupoB);
        cenario.AdicionarCusto(jogoB, "Estacionamento", 10m);

        // Jogo C (2025): 1 pago sem veículos → receita 65, lucro 65.
        var jogoC = cenario.CriarJogo(Data(2025, 5, 1));
        var grupoC = cenario.CriarGrupo(1);
        cenario.Base.Pagar(jogoC, grupoC);

        return (cenario, jogoA, jogoB, jogoC);
    }

    [Fact]
    public async Task ObterGeralAsync_HistoriaToda_SomaTudo()
    {
        var (cenario, jogoA, jogoB, jogoC) = CriarCenarioGeral();

        var geral = await cenario.Service.ObterGeralAsync(null);

        Assert.Null(geral.Ano);
        Assert.Equal(new[] { 2026, 2025 }, geral.Anos);
        Assert.Equal(new[] { jogoB.Id, jogoA.Id, jogoC.Id }, geral.Jogos.Select(j => j.JogoId));

        Assert.Equal(3, geral.Totais.Jogos);
        Assert.Equal(1, geral.Totais.JogosFinalizados);
        Assert.Equal(1, geral.Totais.Vans);
        Assert.Equal(0, geral.Totais.Spins);
        Assert.Equal(325m, geral.Totais.Receita);
        Assert.Equal(800m, geral.Totais.CustoFixo);
        Assert.Equal(10m, geral.Totais.CustosVariaveis);
        Assert.Equal(-485m, geral.Totais.Lucro);
        Assert.Equal(-149.2m, geral.Totais.MargemPercentual);
        Assert.Equal(-670m, geral.Totais.LucroVeiculos);
        Assert.Equal(-670m, geral.Totais.LucroMedioPorVeiculo);
    }

    [Fact]
    public async Task ObterGeralAsync_PorAno_FiltraOsJogos()
    {
        var (cenario, jogoA, jogoB, _) = CriarCenarioGeral();

        var geral = await cenario.Service.ObterGeralAsync(2026);

        Assert.Equal(2026, geral.Ano);
        Assert.Equal(new[] { 2026, 2025 }, geral.Anos);
        Assert.Equal(new[] { jogoB.Id, jogoA.Id }, geral.Jogos.Select(j => j.JogoId));
        Assert.Equal(2, geral.Totais.Jogos);
        Assert.Equal(1, geral.Totais.JogosFinalizados);
        Assert.Equal(260m, geral.Totais.Receita);
        Assert.Equal(800m, geral.Totais.CustoFixo);
        Assert.Equal(10m, geral.Totais.CustosVariaveis);
        Assert.Equal(-550m, geral.Totais.Lucro);
        Assert.Equal(-670m, geral.Totais.LucroMedioPorVeiculo);
    }

    [Fact]
    public async Task ObterGeralAsync_AnoSemJogos_ZeraTotaisEIncluiOAnoEmAnos()
    {
        var (cenario, _, _, _) = CriarCenarioGeral();

        var geral = await cenario.Service.ObterGeralAsync(2030);

        Assert.Equal(2030, geral.Ano);
        Assert.Equal(new[] { 2030, 2026, 2025 }, geral.Anos);
        Assert.Empty(geral.Jogos);
        Assert.Equal(0, geral.Totais.Jogos);
        Assert.Equal(0, geral.Totais.Vans);
        Assert.Equal(0m, geral.Totais.Receita);
        Assert.Equal(0m, geral.Totais.Lucro);
        Assert.Null(geral.Totais.MargemPercentual);
        Assert.Null(geral.Totais.LucroMedioPorVeiculo);
    }

    [Fact]
    public async Task ObterGeralAsync_SemVeiculos_LucroMedioPorVeiculoNulo()
    {
        var cenario = new CenarioFinancas();
        var jogo = cenario.CriarJogo();
        var grupo = cenario.CriarGrupo(2);
        cenario.Base.Pagar(jogo, grupo);

        var geral = await cenario.Service.ObterGeralAsync(null);

        Assert.Equal(0m, geral.Totais.LucroVeiculos);
        Assert.Null(geral.Totais.LucroMedioPorVeiculo);
        Assert.Equal(130m, geral.Totais.Lucro);
    }

    [Theory]
    [InlineData(1999)]
    [InlineData(2101)]
    public async Task ObterGeralAsync_AnoInvalido_LancaMensagemExata(int ano)
    {
        var cenario = new CenarioFinancas();

        var ex = await Assert.ThrowsAsync<DomainException>(() => cenario.Service.ObterGeralAsync(ano));

        Assert.Equal("Ano inválido.", ex.Message);
    }

    // ---------- parâmetros ----------

    [Fact]
    public async Task ObterParametrosAsync_SemLinha_DevolvePadrao()
    {
        var cenario = new CenarioFinancas();

        var parametros = await cenario.Service.ObterParametrosAsync();

        Assert.Equal(65m, parametros.ValorParticipante);
        Assert.Equal(800m, parametros.ValorVan);
        Assert.Equal(460m, parametros.ValorSpin);
        Assert.Empty(cenario.Parametros.Itens);
    }

    [Fact]
    public async Task AtualizarParametrosAsync_SemLinha_CriaLinha()
    {
        var cenario = new CenarioFinancas();

        var parametros = await cenario.Service.AtualizarParametrosAsync(new ParametroFinanceiroRequest(70m, 900m, 500m));

        Assert.Equal(70m, parametros.ValorParticipante);
        Assert.Equal(900m, parametros.ValorVan);
        Assert.Equal(500m, parametros.ValorSpin);
        Assert.Single(cenario.Parametros.Itens);
    }

    [Fact]
    public async Task AtualizarParametrosAsync_ComLinha_AtualizaSemDuplicar()
    {
        var cenario = new CenarioFinancas();
        cenario.Parametros.Itens.Add(new ParametroFinanceiro(70m, 900m, 500m));

        var parametros = await cenario.Service.AtualizarParametrosAsync(new ParametroFinanceiroRequest(80m, 950m, 520m));

        Assert.Equal(80m, parametros.ValorParticipante);
        Assert.Equal(950m, parametros.ValorVan);
        Assert.Equal(520m, parametros.ValorSpin);
        Assert.Single(cenario.Parametros.Itens);
        Assert.Equal(80m, cenario.Parametros.Itens[0].ValorParticipante);
    }

    [Fact]
    public async Task AtualizarParametrosAsync_ValorInvalido_LancaENaoGrava()
    {
        var cenario = new CenarioFinancas();

        var ex = await Assert.ThrowsAsync<DomainException>(
            () => cenario.Service.AtualizarParametrosAsync(new ParametroFinanceiroRequest(70m, 900m, 0m)));

        Assert.Equal("Custo do spin deve ser maior que zero.", ex.Message);
        Assert.Empty(cenario.Parametros.Itens);
    }

    // ---------- formatação ----------

    [Theory]
    [InlineData(0, "R$ 0,00")]
    [InlineData(65, "R$ 65,00")]
    [InlineData(1234.5, "R$ 1.234,50")]
    [InlineData(-1234.5, "-R$ 1.234,50")]
    public void FormatarMoeda_TextoExato(double valor, string esperado)
    {
        Assert.Equal(esperado, FinancasService.FormatarMoeda((decimal)valor));
    }

    [Theory]
    [InlineData(0, "0,0%")]
    [InlineData(62.5, "62,5%")]
    [InlineData(-68.4, "-68,4%")]
    [InlineData(-400.8, "-400,8%")]
    public void FormatarPercentual_TextoExato(double valor, string esperado)
    {
        Assert.Equal(esperado, FinancasService.FormatarPercentual((decimal)valor));
    }

    [Fact]
    public async Task FormatarTexto_ComVeiculos_IsencaoECustos()
    {
        var cenario = new CenarioFinancas();
        var jogo = cenario.CriarJogo();
        var grupoVan = cenario.CriarGrupo(3);
        var grupoSpin = cenario.CriarGrupo(2, Rota.Bingen);
        cenario.Base.Pagar(jogo, grupoVan);
        cenario.Base.Pagar(jogo, grupoSpin);

        var alocacaoVan = cenario.CriarAlocacao(jogo, Rota.Quitandinha);
        cenario.AdicionarVan(alocacaoVan, grupoVan.Participantes.Select(p => p.Id), grupoVan.Participantes.First().Id);
        var alocacaoSpin = cenario.CriarAlocacao(jogo, Rota.Bingen);
        cenario.AdicionarSpin(alocacaoSpin, grupoSpin.Participantes.Select(p => p.Id));
        cenario.AdicionarCusto(jogo, "Pedágio", 42m);

        var financas = await cenario.Service.ObterDoJogoAsync(jogo.Id);
        var texto = FinancasService.FormatarTexto(financas!);

        Assert.Equal(
            "Financeiro — BR-26 — Botafogo x Vasco (07/10/2026)\n" +
            "Receita: R$ 260,00 — 4 pagantes × R$ 65,00 (1 responsável isento)\n" +
            "Custo fixo: R$ 1.260,00 — 1 van × R$ 800,00 + 1 spin × R$ 460,00\n" +
            "Custos variáveis: R$ 42,00 — 1 lançamento\n" +
            "Lucro do jogo: -R$ 1.042,00 — margem -400,8%\n" +
            "Veículos:\n" +
            "- Van 1 (Quitandinha) — 3 pessoas, responsável P0, 2 pagantes — receita R$ 130,00, custo R$ 800,00, lucro -R$ 670,00\n" +
            "- Spin (Bingen) — 2 pessoas, 2 pagantes — receita R$ 130,00, custo R$ 460,00, lucro -R$ 330,00",
            texto);
    }

    [Fact]
    public async Task FormatarTexto_SemVeiculos_ReceitaNaoAlocada()
    {
        var cenario = new CenarioFinancas();
        var jogo = cenario.CriarJogo();
        var grupo = cenario.CriarGrupo(1);
        cenario.Base.Pagar(jogo, grupo);

        var financas = await cenario.Service.ObterDoJogoAsync(jogo.Id);
        var texto = FinancasService.FormatarTexto(financas!);

        Assert.Equal(
            "Financeiro — BR-26 — Botafogo x Vasco (07/10/2026)\n" +
            "Receita: R$ 65,00 — 1 pagante × R$ 65,00\n" +
            "Custo fixo: R$ 0,00 — 0 vans × R$ 800,00 + 0 spins × R$ 460,00\n" +
            "Custos variáveis: R$ 0,00 — 0 lançamentos\n" +
            "Lucro do jogo: R$ 65,00 — margem 100,0%\n" +
            "Veículos: nenhum veículo alocado.\n" +
            "Não alocados: R$ 65,00 de pagantes fora de veículo.",
            texto);
    }

    [Fact]
    public async Task FormatarTexto_SemReceita_MargemNula()
    {
        var cenario = new CenarioFinancas();
        var jogo = cenario.CriarJogo();

        var financas = await cenario.Service.ObterDoJogoAsync(jogo.Id);
        var texto = FinancasService.FormatarTexto(financas!);

        Assert.Equal(
            "Financeiro — BR-26 — Botafogo x Vasco (07/10/2026)\n" +
            "Receita: R$ 0,00 — 0 pagantes × R$ 65,00\n" +
            "Custo fixo: R$ 0,00 — 0 vans × R$ 800,00 + 0 spins × R$ 460,00\n" +
            "Custos variáveis: R$ 0,00 — 0 lançamentos\n" +
            "Lucro do jogo: R$ 0,00 (sem receita)\n" +
            "Veículos: nenhum veículo alocado.",
            texto);
    }

    // ---------- créditos (Spec 390) ----------

    [Fact]
    public async Task ObterDoJogoAsync_PagamentoComCredito_NaoGeraReceita()
    {
        var cenario = new CenarioFinancas();
        var jogo = cenario.CriarJogo();
        var grupo = cenario.CriarGrupo(3);
        cenario.Base.Pagar(jogo, grupo);
        cenario.PagarComCredito(jogo, grupo.Participantes.First());

        var financas = await cenario.Service.ObterDoJogoAsync(jogo.Id);

        Assert.NotNull(financas);
        Assert.Equal(3, financas!.ParticipantesPagos);
        Assert.Equal(0, financas.ResponsaveisIsentos);
        Assert.Equal(2, financas.PagantesComReceita);
        Assert.Equal(1, financas.PagantesComCredito);
        Assert.Equal(130m, financas.Receita);
        Assert.Equal(1, financas.CreditosUsados);
        Assert.Equal(0, financas.CreditosGerados);
        Assert.Equal(130m, financas.ReceitaNaoAlocada);
    }

    [Fact]
    public async Task ObterDoJogoAsync_13Pagos_UmIsentoEUmComCredito_Receita715()
    {
        var cenario = new CenarioFinancas();
        var jogo = cenario.CriarJogo();
        var grupo = cenario.CriarGrupo(13);
        cenario.Base.Pagar(jogo, grupo);
        var pessoas = grupo.Participantes.ToList();
        cenario.PagarComCredito(jogo, pessoas[1]);
        var alocacao = cenario.CriarAlocacao(jogo, Rota.Quitandinha);
        cenario.AdicionarVan(alocacao, pessoas.Select(p => p.Id), pessoas[0].Id);

        var financas = await cenario.Service.ObterDoJogoAsync(jogo.Id);

        Assert.NotNull(financas);
        Assert.Equal(13, financas!.ParticipantesPagos);
        Assert.Equal(1, financas.ResponsaveisIsentos);
        Assert.Equal(11, financas.PagantesComReceita);
        Assert.Equal(1, financas.PagantesComCredito);
        Assert.Equal(715m, financas.Receita);
        Assert.Equal(1, financas.CreditosUsados);
        Assert.Equal(0, financas.CreditosGerados);
        Assert.Equal(0m, financas.ReceitaNaoAlocada);

        var van = Assert.Single(financas.Veiculos);
        Assert.Equal(11, van.Pagantes);
        Assert.Equal(1, van.PagantesComCredito);
        Assert.Equal(715m, van.Receita);
    }

    [Fact]
    public async Task ObterDoJogoAsync_ReceitaNaoAlocada_NaoContaQuemVirouCredito()
    {
        var cenario = new CenarioFinancas();
        var jogo = cenario.CriarJogo();
        var grupo = cenario.CriarGrupo(2);
        cenario.Base.Pagar(jogo, grupo);
        cenario.GerarCredito(jogo, grupo.Participantes.First());

        var financas = await cenario.Service.ObterDoJogoAsync(jogo.Id);

        Assert.NotNull(financas);
        Assert.Equal(130m, financas!.Receita);
        Assert.Equal(1, financas.CreditosGerados);
        Assert.Equal(65m, financas.ReceitaNaoAlocada);
    }

    [Fact]
    public async Task ObterGeralAsync_SomaCreditosECreditosEmAbertoIndependeDoAno()
    {
        var cenario = new CenarioFinancas();
        var jogoA = cenario.CriarJogo(Data(2026, 10, 7));
        var jogoB = cenario.CriarJogo(Data(2026, 11, 7));
        var grupoA = cenario.CriarGrupo(2);
        var grupoB = cenario.CriarGrupo(2);

        cenario.Base.Pagar(jogoA, grupoA);
        cenario.PagarComCredito(jogoA, grupoA.Participantes.First());
        cenario.Base.Pagar(jogoB, grupoB);
        cenario.GerarCredito(jogoB, grupoB.Participantes.First());
        cenario.Base.Creditos.Itens.Add(new CreditoParticipante(
            cenario.Base.CriarSolo().Id,
            Guid.NewGuid(),
            new DateTime(2026, 1, 1, 15, 0, 0, DateTimeKind.Utc)));

        var geral = await cenario.Service.ObterGeralAsync(null);

        Assert.Equal(1, geral.Totais.PagantesComCredito);
        Assert.Equal(1, geral.Totais.CreditosGerados);
        Assert.Equal(1, geral.Totais.CreditosUsados);
        Assert.Equal(2, geral.Totais.CreditosEmAberto);

        var semJogos = await cenario.Service.ObterGeralAsync(2025);

        Assert.Equal(0, semJogos.Totais.PagantesComCredito);
        Assert.Equal(0, semJogos.Totais.CreditosGerados);
        Assert.Equal(0, semJogos.Totais.CreditosUsados);
        Assert.Equal(2, semJogos.Totais.CreditosEmAberto);
    }

    [Fact]
    public async Task FormatarTexto_ComCreditos_IncluiLinhasDepoisDoLucro()
    {
        var cenario = new CenarioFinancas();
        var jogo = cenario.CriarJogo();
        var grupo = cenario.CriarGrupo(2);
        cenario.Base.Pagar(jogo, grupo);
        cenario.PagarComCredito(jogo, grupo.Participantes.First());
        cenario.GerarCredito(jogo, grupo.Participantes.Last());

        var financas = await cenario.Service.ObterDoJogoAsync(jogo.Id);
        var texto = FinancasService.FormatarTexto(financas!);

        Assert.Contains("Receita: R$ 65,00 — 1 pagante × R$ 65,00", texto);
        Assert.Contains(
            "Lucro do jogo: R$ 65,00 — margem 100,0%\n" +
            "Créditos usados: 1\n" +
            "Créditos gerados: 1\n" +
            "Veículos: nenhum veículo alocado.",
            texto);
    }

    [Fact]
    public async Task FormatarTexto_SemCreditos_NaoIncluiLinhasDeCredito()
    {
        var cenario = new CenarioFinancas();
        var jogo = cenario.CriarJogo();
        var grupo = cenario.CriarGrupo(1);
        cenario.Base.Pagar(jogo, grupo);

        var financas = await cenario.Service.ObterDoJogoAsync(jogo.Id);
        var texto = FinancasService.FormatarTexto(financas!);

        Assert.DoesNotContain("Créditos usados", texto);
        Assert.DoesNotContain("Créditos gerados", texto);
    }
}
