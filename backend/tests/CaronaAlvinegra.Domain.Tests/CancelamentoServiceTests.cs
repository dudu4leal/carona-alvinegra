using CaronaAlvinegra.Application.Services;
using CaronaAlvinegra.Domain.Entities;
using CaronaAlvinegra.Domain.Enums;
using CaronaAlvinegra.Domain.Exceptions;

namespace CaronaAlvinegra.Domain.Tests;

/// <summary>Cenário dos testes de cancelamento: fakes compartilhados + relógio fixo + fábricas.</summary>
internal sealed class CenarioCancelamento
{
    public CenarioAlocacao Base { get; } = new();
    public DateTime AgoraUtc { get; set; } = new(2026, 12, 20, 15, 0, 0, DateTimeKind.Utc);

    public CancelamentoService Service => new(
        Base.Jogos,
        Base.Convocacoes,
        Base.Pagamentos,
        Base.Checkins,
        Base.Alocacoes,
        Base.Creditos,
        new RelogioFixo(AgoraUtc));

    public Alocacao CriarAlocacaoComVan(
        Jogo jogo, IReadOnlyList<Guid> participantes, Guid? responsavelId = null, Rota rota = Rota.Quitandinha)
    {
        var alocacao = new Alocacao(jogo.Id, rota);
        alocacao.AdicionarVan(new VanAlocada("Motorista", responsavelId ?? Guid.Empty, participantes));
        Base.Alocacoes.Itens.Add(alocacao);
        return alocacao;
    }

    public void AdicionarCheckin(Jogo jogo, Guid participanteId) =>
        Base.Checkins.Checkins.Add(new CheckinEmbarque(participanteId, jogo.Id, AgoraUtc));
}

public class CancelamentoServiceTests
{
    [Fact]
    public async Task CancelarAsync_NaoPago_RemoveConvocacaoAlocacaoECheckin_SemGerarCredito()
    {
        var cenario = new CenarioCancelamento();
        var jogo = cenario.Base.CriarJogo();
        var participante = cenario.Base.CriarSolo();
        cenario.Base.Convocar(jogo, participante);
        cenario.CriarAlocacaoComVan(jogo, new[] { participante.Id });
        cenario.AdicionarCheckin(jogo, participante.Id);

        var resultado = await cenario.Service.CancelarAsync(jogo.Id, participante.Id, gerarCredito: true);

        Assert.NotNull(resultado);
        Assert.False(resultado!.CreditoGerado);
        Assert.Equal(0, resultado.CreditosDisponiveis);
        Assert.Empty(cenario.Base.Creditos.Itens);
        Assert.Null(await cenario.Base.Convocacoes.GetAsync(jogo.Id, participante.Id));
        Assert.Empty(cenario.Base.Checkins.Checkins);
        Assert.Empty(cenario.Base.Alocacoes.Itens[0].Vans[0].ParticipanteIds);
        Assert.Empty(cenario.Base.Pagamentos.Pagamentos);
    }

    [Fact]
    public async Task CancelarAsync_PagoComCredito_MantemPagamentoECriaCredito()
    {
        var cenario = new CenarioCancelamento();
        var jogo = cenario.Base.CriarJogo();
        var participante = cenario.Base.CriarSolo();
        cenario.Base.Pagar(jogo, participante);
        cenario.CriarAlocacaoComVan(jogo, new[] { participante.Id });
        cenario.AdicionarCheckin(jogo, participante.Id);

        var resultado = await cenario.Service.CancelarAsync(jogo.Id, participante.Id, gerarCredito: true);

        Assert.NotNull(resultado);
        Assert.True(resultado!.CreditoGerado);
        Assert.Equal(1, resultado.CreditosDisponiveis);

        var pagamento = Assert.Single(cenario.Base.Pagamentos.Pagamentos);
        Assert.True(pagamento.Pago);
        Assert.Equal(OrigemPagamento.Dinheiro, pagamento.Origem);

        var credito = Assert.Single(cenario.Base.Creditos.Itens);
        Assert.Equal(participante.Id, credito.ParticipanteId);
        Assert.Equal(jogo.Id, credito.JogoOrigemId);
        Assert.Null(credito.JogoUsoId);
        Assert.Equal(cenario.AgoraUtc, credito.CriadoEm);

        Assert.Null(await cenario.Base.Convocacoes.GetAsync(jogo.Id, participante.Id));
        Assert.Empty(cenario.Base.Checkins.Checkins);
        Assert.Empty(cenario.Base.Alocacoes.Itens[0].Vans[0].ParticipanteIds);
    }

    [Fact]
    public async Task CancelarAsync_PagoComDinheiroDevolvido_RemovePagamentoENaoCriaCredito()
    {
        var cenario = new CenarioCancelamento();
        var jogo = cenario.Base.CriarJogo();
        var participante = cenario.Base.CriarSolo();
        cenario.Base.Pagar(jogo, participante);

        var resultado = await cenario.Service.CancelarAsync(jogo.Id, participante.Id, gerarCredito: false);

        Assert.NotNull(resultado);
        Assert.False(resultado!.CreditoGerado);
        Assert.Empty(cenario.Base.Pagamentos.Pagamentos);
        Assert.Empty(cenario.Base.Creditos.Itens);
        Assert.Null(await cenario.Base.Convocacoes.GetAsync(jogo.Id, participante.Id));
    }

    [Fact]
    public async Task CancelarAsync_CreditoDuplicadoNoMesmoJogo_LancaMensagemExata()
    {
        var cenario = new CenarioCancelamento();
        var jogo = cenario.Base.CriarJogo();
        var participante = cenario.Base.CriarSolo();
        cenario.Base.Pagar(jogo, participante);
        cenario.Base.Creditos.Itens.Add(new CreditoParticipante(participante.Id, jogo.Id, cenario.AgoraUtc));

        var erro = await Assert.ThrowsAsync<DomainException>(
            () => cenario.Service.CancelarAsync(jogo.Id, participante.Id, gerarCredito: true));

        Assert.Equal("Este participante já tem crédito deste jogo.", erro.Message);
        Assert.Single(cenario.Base.Creditos.Itens);
    }

    [Fact]
    public async Task CancelarAsync_JogoFinalizado_LancaMensagemExata()
    {
        var cenario = new CenarioCancelamento();
        var jogo = cenario.Base.CriarJogo();
        var participante = cenario.Base.CriarSolo();
        cenario.Base.Convocar(jogo, participante);
        JogoDeTeste.Finalizar(jogo);

        var erro = await Assert.ThrowsAsync<DomainException>(
            () => cenario.Service.CancelarAsync(jogo.Id, participante.Id, gerarCredito: false));

        Assert.Equal("Jogo finalizado. Não é possível alterar.", erro.Message);
        Assert.NotNull(await cenario.Base.Convocacoes.GetAsync(jogo.Id, participante.Id));
    }

    [Fact]
    public async Task CancelarAsync_JogoInexistente_RetornaNull()
    {
        var cenario = new CenarioCancelamento();

        Assert.Null(await cenario.Service.CancelarAsync(Guid.NewGuid(), Guid.NewGuid(), gerarCredito: false));
    }

    [Fact]
    public async Task CancelarAsync_ConvocacaoInexistente_RetornaNull()
    {
        var cenario = new CenarioCancelamento();
        var jogo = cenario.Base.CriarJogo();

        Assert.Null(await cenario.Service.CancelarAsync(jogo.Id, Guid.NewGuid(), gerarCredito: false));
        Assert.Empty(cenario.Base.Creditos.Itens);
    }

    [Fact]
    public async Task CancelarAsync_ResponsavelDaVan_LiberaVagaEZeraOResponsavel()
    {
        var cenario = new CenarioCancelamento();
        var jogo = cenario.Base.CriarJogo();
        var responsavel = cenario.Base.CriarSolo();
        var outro = cenario.Base.CriarSolo();
        cenario.Base.Pagar(jogo, responsavel);
        cenario.Base.Pagar(jogo, outro);
        cenario.CriarAlocacaoComVan(jogo, new[] { responsavel.Id, outro.Id }, responsavel.Id);

        var resultado = await cenario.Service.CancelarAsync(jogo.Id, responsavel.Id, gerarCredito: true);

        Assert.NotNull(resultado);
        Assert.True(resultado!.CreditoGerado);

        var van = cenario.Base.Alocacoes.Itens[0].Vans[0];
        Assert.Equal(new[] { outro.Id }, van.ParticipanteIds);
        Assert.Equal(Guid.Empty, van.ResponsavelId);
    }
}
