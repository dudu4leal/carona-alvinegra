using CaronaAlvinegra.Application.Dtos;
using CaronaAlvinegra.Application.Services;
using CaronaAlvinegra.Domain.Entities;
using CaronaAlvinegra.Domain.Enums;
using CaronaAlvinegra.Domain.Exceptions;

namespace CaronaAlvinegra.Domain.Tests;

/// <summary>Cenário dos testes de crédito: fakes compartilhados + relógio fixo + fábricas.</summary>
internal sealed class CenarioCredito
{
    public CenarioAlocacao Base { get; } = new();
    public DateTime AgoraUtc { get; set; } = new(2026, 12, 20, 15, 0, 0, DateTimeKind.Utc);

    public CreditoService Service => new(
        Base.Jogos,
        Base.Participantes,
        Base.Convocacoes,
        Base.Pagamentos,
        Base.Alocacoes,
        Base.Creditos,
        new RelogioFixo(AgoraUtc));

    public CreditoParticipante AdicionarCredito(
        Guid participanteId, Guid? jogoOrigemId = null, DateTime? criadoEm = null)
    {
        var credito = new CreditoParticipante(
            participanteId, jogoOrigemId ?? Guid.NewGuid(), criadoEm ?? AgoraUtc.AddDays(-5));
        Base.Creditos.Itens.Add(credito);
        return credito;
    }

    public Alocacao CriarAlocacaoComVan(
        Jogo jogo, IReadOnlyList<Guid> participantes, Guid? responsavelId = null)
    {
        var alocacao = new Alocacao(jogo.Id, Rota.Quitandinha);
        alocacao.AdicionarVan(new VanAlocada("Motorista", responsavelId ?? Guid.Empty, participantes));
        Base.Alocacoes.Itens.Add(alocacao);
        return alocacao;
    }
}

public class CreditoServiceTests
{
    [Fact]
    public async Task UsarAsync_Feliz_MarcaPagoComCreditoEConsomeOMaisAntigo()
    {
        var cenario = new CenarioCredito();
        var jogo = cenario.Base.CriarJogo();
        var participante = cenario.Base.CriarSolo();
        cenario.Base.Convocar(jogo, participante);
        var novo = cenario.AdicionarCredito(participante.Id, criadoEm: cenario.AgoraUtc.AddDays(-1));
        var antigo = cenario.AdicionarCredito(participante.Id, criadoEm: cenario.AgoraUtc.AddDays(-10));

        var resultado = await cenario.Service.UsarAsync(jogo.Id, participante.Id);

        Assert.NotNull(resultado);
        Assert.Equal(1, resultado!.CreditosDisponiveis);

        var pagamento = Assert.Single(cenario.Base.Pagamentos.Pagamentos);
        Assert.Equal(resultado.PagamentoId, pagamento.Id);
        Assert.True(pagamento.Pago);
        Assert.Equal(OrigemPagamento.Credito, pagamento.Origem);
        Assert.Equal(cenario.AgoraUtc, pagamento.PagoEm);

        Assert.False(antigo.Disponivel);
        Assert.Equal(jogo.Id, antigo.JogoUsoId);
        Assert.True(novo.Disponivel);
    }

    [Fact]
    public async Task UsarAsync_NaoConvocado_LancaMensagemExata()
    {
        var cenario = new CenarioCredito();
        var jogo = cenario.Base.CriarJogo();
        var participante = cenario.Base.CriarSolo();
        cenario.AdicionarCredito(participante.Id);

        var erro = await Assert.ThrowsAsync<DomainException>(
            () => cenario.Service.UsarAsync(jogo.Id, participante.Id));

        Assert.Equal("Participante não está convocado para este jogo.", erro.Message);
    }

    [Fact]
    public async Task UsarAsync_JaPagoEmDinheiro_LancaMensagemExata()
    {
        var cenario = new CenarioCredito();
        var jogo = cenario.Base.CriarJogo();
        var participante = cenario.Base.CriarSolo();
        cenario.Base.Convocar(jogo, participante);
        cenario.Base.Pagar(jogo, participante);
        cenario.AdicionarCredito(participante.Id);

        var erro = await Assert.ThrowsAsync<DomainException>(
            () => cenario.Service.UsarAsync(jogo.Id, participante.Id));

        Assert.Equal("Pagamento já foi marcado como pago.", erro.Message);
        Assert.True(cenario.Base.Creditos.Itens[0].Disponivel);
    }

    [Fact]
    public async Task UsarAsync_ResponsavelIsento_LancaMensagemExata()
    {
        var cenario = new CenarioCredito();
        var jogo = cenario.Base.CriarJogo();
        var participante = cenario.Base.CriarSolo();
        cenario.Base.Convocar(jogo, participante);
        cenario.AdicionarCredito(participante.Id);
        cenario.CriarAlocacaoComVan(jogo, new[] { participante.Id }, participante.Id);

        var erro = await Assert.ThrowsAsync<DomainException>(
            () => cenario.Service.UsarAsync(jogo.Id, participante.Id));

        Assert.Equal("Responsável de van é isento neste jogo; não é preciso usar crédito.", erro.Message);
        Assert.True(cenario.Base.Creditos.Itens[0].Disponivel);
    }

    [Fact]
    public async Task UsarAsync_SemCredito_LancaMensagemExata()
    {
        var cenario = new CenarioCredito();
        var jogo = cenario.Base.CriarJogo();
        var participante = cenario.Base.CriarSolo();
        cenario.Base.Convocar(jogo, participante);

        var erro = await Assert.ThrowsAsync<DomainException>(
            () => cenario.Service.UsarAsync(jogo.Id, participante.Id));

        Assert.Equal("Participante não tem crédito disponível.", erro.Message);
    }

    [Fact]
    public async Task UsarAsync_JogoFinalizado_LancaMensagemExata()
    {
        var cenario = new CenarioCredito();
        var jogo = cenario.Base.CriarJogo();
        var participante = cenario.Base.CriarSolo();
        cenario.Base.Convocar(jogo, participante);
        cenario.AdicionarCredito(participante.Id);
        JogoDeTeste.Finalizar(jogo);

        var erro = await Assert.ThrowsAsync<DomainException>(
            () => cenario.Service.UsarAsync(jogo.Id, participante.Id));

        Assert.Equal("Jogo finalizado. Não é possível alterar.", erro.Message);
    }

    [Fact]
    public async Task UsarAsync_JogoInexistente_RetornaNull()
    {
        var cenario = new CenarioCredito();

        Assert.Null(await cenario.Service.UsarAsync(Guid.NewGuid(), Guid.NewGuid()));
    }

    [Fact]
    public async Task UsarAsync_JaPagoComCredito_IdempotenteENaoConsomeOutro()
    {
        var cenario = new CenarioCredito();
        var jogo = cenario.Base.CriarJogo();
        var participante = cenario.Base.CriarSolo();
        cenario.Base.Convocar(jogo, participante);

        var usado = cenario.AdicionarCredito(participante.Id, jogo.Id, cenario.AgoraUtc.AddDays(-20));
        var disponivel = cenario.AdicionarCredito(participante.Id, criadoEm: cenario.AgoraUtc.AddDays(-1));
        usado.Usar(jogo.Id);
        var pagamento = new Pagamento(participante.Id, jogo.Id);
        pagamento.MarcarPagoComCredito(cenario.AgoraUtc.AddDays(-20));
        cenario.Base.Pagamentos.Pagamentos.Add(pagamento);

        var resultado = await cenario.Service.UsarAsync(jogo.Id, participante.Id);

        Assert.NotNull(resultado);
        Assert.Equal(pagamento.Id, resultado!.PagamentoId);
        Assert.Equal(1, resultado.CreditosDisponiveis);
        Assert.True(disponivel.Disponivel);
        Assert.Equal(jogo.Id, usado.JogoUsoId);
    }

    [Fact]
    public async Task CancelarCreditoAsync_Disponivel_RemoveESalva()
    {
        var cenario = new CenarioCredito();
        var credito = cenario.AdicionarCredito(Guid.NewGuid());

        Assert.True(await cenario.Service.CancelarCreditoAsync(credito.Id));
        Assert.Empty(cenario.Base.Creditos.Itens);
    }

    [Fact]
    public async Task CancelarCreditoAsync_Inexistente_RetornaFalse()
    {
        var cenario = new CenarioCredito();

        Assert.False(await cenario.Service.CancelarCreditoAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task CancelarCreditoAsync_Usado_LancaMensagemExata()
    {
        var cenario = new CenarioCredito();
        var credito = cenario.AdicionarCredito(Guid.NewGuid());
        credito.Usar(Guid.NewGuid());

        var erro = await Assert.ThrowsAsync<DomainException>(
            () => cenario.Service.CancelarCreditoAsync(credito.Id));

        Assert.Equal("Crédito já utilizado.", erro.Message);
        Assert.Single(cenario.Base.Creditos.Itens);
    }

    [Fact]
    public async Task ListarDoParticipanteAsync_ParticipanteInexistente_RetornaNull()
    {
        var cenario = new CenarioCredito();

        Assert.Null(await cenario.Service.ListarDoParticipanteAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task ListarDoParticipanteAsync_MostraSaldoOrdemENomesDosJogos()
    {
        var cenario = new CenarioCredito();
        var origem = cenario.Base.CriarJogo();
        var uso = cenario.Base.CriarJogo();
        var grupo = cenario.Base.CriarGrupo(1);
        var participante = grupo.Participantes.First();

        var disponivel = cenario.AdicionarCredito(participante.Id, origem.Id, cenario.AgoraUtc.AddDays(-10));
        var usado = cenario.AdicionarCredito(participante.Id, origem.Id, cenario.AgoraUtc.AddDays(-5));
        usado.Usar(uso.Id);

        var resultado = await cenario.Service.ListarDoParticipanteAsync(participante.Id);

        Assert.NotNull(resultado);
        Assert.Equal(participante.Nome, resultado!.Nome);
        Assert.Equal(1, resultado.Saldo);
        Assert.Equal(new[] { disponivel.Id, usado.Id }, resultado.Creditos.Select(c => c.Id).ToArray());

        var itemDisponivel = resultado.Creditos[0];
        Assert.Equal("BR-26 x Vasco", itemDisponivel.JogoOrigem);
        Assert.Null(itemDisponivel.JogoUso);
        Assert.True(itemDisponivel.Disponivel);
        Assert.Equal(cenario.AgoraUtc.AddDays(-10), itemDisponivel.CriadoEm);

        var itemUsado = resultado.Creditos[1];
        Assert.Equal("BR-26 x Vasco", itemUsado.JogoOrigem);
        Assert.Equal("BR-26 x Vasco", itemUsado.JogoUso);
        Assert.False(itemUsado.Disponivel);
    }

    [Fact]
    public async Task ListarDoParticipanteAsync_JogoExcluido_NomesFicamNulos()
    {
        var cenario = new CenarioCredito();
        var origem = cenario.Base.CriarJogo();
        var uso = cenario.Base.CriarJogo();
        var participante = cenario.Base.CriarSolo();
        cenario.AdicionarCredito(participante.Id, origem.Id);
        var usado = cenario.AdicionarCredito(participante.Id, origem.Id, cenario.AgoraUtc.AddDays(-1));
        usado.Usar(uso.Id);
        cenario.Base.Jogos.Jogos.Clear();

        var resultado = await cenario.Service.ListarDoParticipanteAsync(participante.Id);

        Assert.NotNull(resultado);
        Assert.All(resultado!.Creditos, c =>
        {
            Assert.Null(c.JogoOrigem);
            Assert.Null(c.JogoUso);
        });
    }

    [Fact]
    public async Task ListarDisponiveisAsync_OrdenaPorNomeEDadas()
    {
        var cenario = new CenarioCredito();
        var grupo = cenario.Base.CriarGrupo(2);
        var pessoas = grupo.Participantes.ToList();
        var creditoP0 = cenario.AdicionarCredito(pessoas[0].Id, criadoEm: cenario.AgoraUtc.AddDays(-1));
        var creditoP1 = cenario.AdicionarCredito(pessoas[1].Id, criadoEm: cenario.AgoraUtc.AddDays(-2));
        var usado = cenario.AdicionarCredito(pessoas[0].Id, criadoEm: cenario.AgoraUtc.AddDays(-3));
        usado.Usar(Guid.NewGuid());

        var lista = await cenario.Service.ListarDisponiveisAsync();

        Assert.Equal(new[] { "P0", "P1" }, lista.Select(c => c.Nome).ToArray());
        Assert.Equal(creditoP0.Id, lista[0].CreditoId);
        Assert.Equal(creditoP1.Id, lista[1].CreditoId);
    }

    [Fact]
    public void FormatarTexto_Vazio_RetornaTextoFixo()
    {
        Assert.Equal(
            "Nenhum crédito disponível.",
            CreditoService.FormatarTexto(new List<CreditoDisponivelResponse>()));
    }

    [Fact]
    public void FormatarTexto_UmCredito_UsaDisponivelNoSingular()
    {
        var credito = new CreditoDisponivelResponse(
            Guid.NewGuid(), "Fulano", Guid.NewGuid(), "BR-26 x Vasco",
            new DateTime(2026, 12, 20, 15, 0, 0, DateTimeKind.Utc));

        var texto = CreditoService.FormatarTexto(new List<CreditoDisponivelResponse> { credito });

        Assert.Equal("Créditos — 1 disponível:\n- Fulano: BR-26 x Vasco (20/12/2026)", texto);
    }

    [Fact]
    public void FormatarTexto_DoisCreditos_UsaDisponiveisNoPluralEOrigemRemovida()
    {
        var data = new DateTime(2026, 12, 20, 15, 0, 0, DateTimeKind.Utc);
        var lista = new List<CreditoDisponivelResponse>
        {
            new(Guid.NewGuid(), "Ana", Guid.NewGuid(), "BR-26 x Vasco", data),
            new(Guid.NewGuid(), "Bruno", Guid.NewGuid(), null, data.AddDays(-3))
        };

        var texto = CreditoService.FormatarTexto(lista);

        Assert.Equal(
            "Créditos — 2 disponíveis:\n- Ana: BR-26 x Vasco (20/12/2026)\n- Bruno: origem removida (17/12/2026)",
            texto);
    }
}
