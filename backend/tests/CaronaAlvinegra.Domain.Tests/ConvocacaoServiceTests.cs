using CaronaAlvinegra.Application.Services;
using CaronaAlvinegra.Domain.Entities;
using CaronaAlvinegra.Domain.Enums;
using CaronaAlvinegra.Domain.Exceptions;

namespace CaronaAlvinegra.Domain.Tests;

public class ConvocacaoServiceTests
{
    private static (
        ConvocacaoService Service,
        FakeJogoRepository Jogos,
        FakeParticipanteRepository Participantes,
        FakePagamentoRepository Pagamentos,
        FakeParticipanteJogoRepository Convocacoes,
        FakeCheckinEmbarqueRepository Checkins) CriarServico(FakeCreditoParticipanteRepository? creditos = null)
    {
        var jogos = new FakeJogoRepository();
        var participantes = new FakeParticipanteRepository();
        var pagamentos = new FakePagamentoRepository();
        var convocacoes = new FakeParticipanteJogoRepository();
        var checkins = new FakeCheckinEmbarqueRepository();

        return (
            new ConvocacaoService(
                jogos,
                participantes,
                pagamentos,
                convocacoes,
                checkins,
                creditos ?? new FakeCreditoParticipanteRepository()),
            jogos,
            participantes,
            pagamentos,
            convocacoes,
            checkins);
    }

    private static Jogo CriarJogo(FakeJogoRepository jogos)
    {
        var jogo = new Jogo(
            new Competicao("Brasileirão 2026", "BR-26"),
            new Adversario("Vasco"),
            EstadioDeTeste.Criar(),
            new DateTime(2026, 10, 7),
            new TimeOnly(17, 0),
            "Praça 14 bis");

        jogos.Jogos.Add(jogo);
        return jogo;
    }

    private static Participante CriarParticipante(
        FakeParticipanteRepository participantes,
        string nome = "Jones")
    {
        var participante = new Participante(nome, "24999999999", CpfDeTeste.Valido, Rota.Quitandinha);
        participantes.Participantes.Add(participante);
        return participante;
    }

    [Fact]
    public async Task ListarAsync_JogoInexistente_RetornaNull()
    {
        var (service, _, _, _, _, _) = CriarServico();

        Assert.Null(await service.ListarAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task AdicionarAsync_ConvocaParticipantes_RetornaComStatusDePagamento()
    {
        var (service, jogos, participantes, pagamentos, _, _) = CriarServico();
        var jogo = CriarJogo(jogos);
        var pago = CriarParticipante(participantes, "Ana");
        var naoPago = CriarParticipante(participantes, "Bruno");

        var pagamento = new Pagamento(pago.Id, jogo.Id);
        pagamento.MarcarPago(new DateTime(2026, 12, 20, 15, 0, 0, DateTimeKind.Utc));
        pagamentos.Pagamentos.Add(pagamento);

        var resultado = await service.AdicionarAsync(
            jogo.Id, new List<Guid> { pago.Id, naoPago.Id });

        Assert.NotNull(resultado);
        Assert.Equal(2, resultado!.Count);
        Assert.True(resultado.Single(c => c.ParticipanteId == pago.Id).Pago);
        Assert.False(resultado.Single(c => c.ParticipanteId == naoPago.Id).Pago);
    }

    [Fact]
    public async Task AdicionarAsync_Idempotente_NaoDuplica()
    {
        var (service, jogos, participantes, _, convocacoes, _) = CriarServico();
        var jogo = CriarJogo(jogos);
        var participante = CriarParticipante(participantes);

        await service.AdicionarAsync(jogo.Id, new List<Guid> { participante.Id });
        await service.AdicionarAsync(jogo.Id, new List<Guid> { participante.Id });

        Assert.Single(convocacoes.Itens);
    }

    [Fact]
    public async Task AdicionarAsync_ListaVazia_LancaDomainException()
    {
        var (service, jogos, _, _, _, _) = CriarServico();
        var jogo = CriarJogo(jogos);

        var ex = await Assert.ThrowsAsync<DomainException>(() =>
            service.AdicionarAsync(jogo.Id, new List<Guid>()));

        Assert.Contains("ao menos um participante", ex.Message);
    }

    [Fact]
    public async Task AdicionarAsync_ParticipanteInexistente_LancaDomainException()
    {
        var (service, jogos, _, _, _, _) = CriarServico();
        var jogo = CriarJogo(jogos);

        var ex = await Assert.ThrowsAsync<DomainException>(() =>
            service.AdicionarAsync(jogo.Id, new List<Guid> { Guid.NewGuid() }));

        Assert.Contains("não encontrado", ex.Message);
    }

    [Fact]
    public async Task RemoverAsync_NaoConvocado_RetornaFalse()
    {
        var (service, jogos, participantes, _, _, _) = CriarServico();
        var jogo = CriarJogo(jogos);
        var participante = CriarParticipante(participantes);

        Assert.False(await service.RemoverAsync(jogo.Id, participante.Id));
    }

    [Fact]
    public async Task RemoverAsync_NaoPago_RemoveConvocacaoEPagamento()
    {
        var (service, jogos, participantes, pagamentos, convocacoes, _) = CriarServico();
        var jogo = CriarJogo(jogos);
        var participante = CriarParticipante(participantes);
        await service.AdicionarAsync(jogo.Id, new List<Guid> { participante.Id });
        pagamentos.Pagamentos.Add(new Pagamento(participante.Id, jogo.Id));

        var resultado = await service.RemoverAsync(jogo.Id, participante.Id);

        Assert.True(resultado);
        Assert.Empty(convocacoes.Itens);
        Assert.Empty(pagamentos.Pagamentos);
    }

    [Fact]
    public async Task RemoverAsync_Pago_LancaDomainException()
    {
        var (service, jogos, participantes, pagamentos, convocacoes, _) = CriarServico();
        var jogo = CriarJogo(jogos);
        var participante = CriarParticipante(participantes);
        await service.AdicionarAsync(jogo.Id, new List<Guid> { participante.Id });

        var pagamento = new Pagamento(participante.Id, jogo.Id);
        pagamento.MarcarPago(new DateTime(2026, 12, 20, 15, 0, 0, DateTimeKind.Utc));
        pagamentos.Pagamentos.Add(pagamento);

        var ex = await Assert.ThrowsAsync<DomainException>(() =>
            service.RemoverAsync(jogo.Id, participante.Id));

        Assert.Contains("já pagou", ex.Message);
        Assert.Single(convocacoes.Itens);
        Assert.Single(pagamentos.Pagamentos);
    }

    [Fact]
    public async Task ListarAsync_OrdenaPorNome()
    {
        var (service, jogos, participantes, _, _, _) = CriarServico();
        var jogo = CriarJogo(jogos);
        var zeca = CriarParticipante(participantes, "Zeca");
        var ana = CriarParticipante(participantes, "Ana");

        await service.AdicionarAsync(jogo.Id, new List<Guid> { zeca.Id, ana.Id });
        var resultado = await service.ListarAsync(jogo.Id);

        Assert.Equal(new[] { "Ana", "Zeca" }, resultado!.Select(c => c.Nome));
    }

    [Fact]
    public async Task RemoverAsync_RemoveCheckinDoParticipante()
    {
        var (service, jogos, participantes, _, _, checkins) = CriarServico();
        var jogo = CriarJogo(jogos);
        var participante = CriarParticipante(participantes);
        await service.AdicionarAsync(jogo.Id, new List<Guid> { participante.Id });
        checkins.Checkins.Add(new CheckinEmbarque(participante.Id, jogo.Id, DateTime.UtcNow));

        var resultado = await service.RemoverAsync(jogo.Id, participante.Id);

        Assert.True(resultado);
        Assert.Empty(checkins.Checkins);
    }

    [Fact]
    public async Task RemoverAsync_SemCheckin_ContinuaRemovendo()
    {
        var (service, jogos, participantes, pagamentos, convocacoes, _) = CriarServico();
        var jogo = CriarJogo(jogos);
        var participante = CriarParticipante(participantes);
        await service.AdicionarAsync(jogo.Id, new List<Guid> { participante.Id });
        pagamentos.Pagamentos.Add(new Pagamento(participante.Id, jogo.Id));

        var resultado = await service.RemoverAsync(jogo.Id, participante.Id);

        Assert.True(resultado);
        Assert.Empty(convocacoes.Itens);
        Assert.Empty(pagamentos.Pagamentos);
    }

    [Fact]
    public async Task RemoverVariosAsync_JogoInexistente_RetornaNull()
    {
        var (service, _, _, _, _, _) = CriarServico();

        var resultado = await service.RemoverVariosAsync(
            Guid.NewGuid(), new List<Guid> { Guid.NewGuid() });

        Assert.Null(resultado);
    }

    [Fact]
    public async Task RemoverVariosAsync_ListaVazia_LancaDomainException()
    {
        var (service, jogos, _, _, _, _) = CriarServico();
        var jogo = CriarJogo(jogos);

        var ex = await Assert.ThrowsAsync<DomainException>(() =>
            service.RemoverVariosAsync(jogo.Id, new List<Guid>()));

        Assert.Contains("ao menos um participante", ex.Message);
    }

    [Fact]
    public async Task RemoverVariosAsync_RemoveNaoPagos_EPreservaPago()
    {
        var (service, jogos, participantes, pagamentos, convocacoes, checkins) = CriarServico();
        var jogo = CriarJogo(jogos);
        var ana = CriarParticipante(participantes, "Ana");
        var bruno = CriarParticipante(participantes, "Bruno");
        var carla = CriarParticipante(participantes, "Carla");
        await service.AdicionarAsync(jogo.Id, new List<Guid> { ana.Id, bruno.Id, carla.Id });

        var pago = new Pagamento(ana.Id, jogo.Id);
        pago.MarcarPago(new DateTime(2026, 12, 20, 15, 0, 0, DateTimeKind.Utc));
        pagamentos.Pagamentos.Add(pago);
        pagamentos.Pagamentos.Add(new Pagamento(bruno.Id, jogo.Id));
        checkins.Checkins.Add(new CheckinEmbarque(bruno.Id, jogo.Id, DateTime.UtcNow));

        var resultado = await service.RemoverVariosAsync(
            jogo.Id, new List<Guid> { ana.Id, bruno.Id, carla.Id });

        Assert.NotNull(resultado);
        Assert.Equal(2, resultado!.Removidos);
        Assert.Equal(1, resultado.MantidosPorPago);
        Assert.Equal(ana.Id, Assert.Single(convocacoes.Itens).ParticipanteId);
        var restante = Assert.Single(pagamentos.Pagamentos);
        Assert.Equal(ana.Id, restante.ParticipanteId);
        Assert.True(restante.Pago);
        Assert.Empty(checkins.Checkins);
    }

    [Fact]
    public async Task RemoverVariosAsync_IgnoraNaoConvocadoERepetidos()
    {
        var (service, jogos, participantes, _, convocacoes, _) = CriarServico();
        var jogo = CriarJogo(jogos);
        var ana = CriarParticipante(participantes, "Ana");
        await service.AdicionarAsync(jogo.Id, new List<Guid> { ana.Id });

        var resultado = await service.RemoverVariosAsync(
            jogo.Id, new List<Guid> { ana.Id, Guid.NewGuid(), ana.Id });

        Assert.NotNull(resultado);
        Assert.Equal(1, resultado!.Removidos);
        Assert.Equal(0, resultado.MantidosPorPago);
        Assert.Empty(convocacoes.Itens);
    }

    [Fact]
    public async Task AdicionarAsync_JogoFinalizado_LancaDomainException()
    {
        var (service, jogos, participantes, _, convocacoes, _) = CriarServico();
        var jogo = CriarJogo(jogos);
        var ana = CriarParticipante(participantes, "Ana");
        JogoDeTeste.Finalizar(jogo);

        var ex = await Assert.ThrowsAsync<DomainException>(() =>
            service.AdicionarAsync(jogo.Id, new List<Guid> { ana.Id }));

        Assert.Equal("Jogo finalizado. Não é possível alterar.", ex.Message);
        Assert.Empty(convocacoes.Itens);
    }

    [Fact]
    public async Task ListarAsync_JogoFinalizado_ContinuaListando()
    {
        var (service, jogos, participantes, _, convocacoes, _) = CriarServico();
        var jogo = CriarJogo(jogos);
        var ana = CriarParticipante(participantes, "Ana");
        convocacoes.Itens.Add(new ParticipanteJogo(jogo.Id, ana.Id));
        JogoDeTeste.Finalizar(jogo);

        var resultado = await service.ListarAsync(jogo.Id);

        Assert.NotNull(resultado);
        Assert.Equal(ana.Id, Assert.Single(resultado!).ParticipanteId);
    }

    [Fact]
    public async Task ListarAsync_DevolveCreditosDisponiveisEPagoComCredito()
    {
        var creditos = new FakeCreditoParticipanteRepository();
        var (service, jogos, participantes, pagamentos, convocacoes, _) = CriarServico(creditos);
        var jogo = CriarJogo(jogos);
        var comCredito = CriarParticipante(participantes, "Ana");
        var semCredito = CriarParticipante(participantes, "Bruno");
        convocacoes.Itens.Add(new ParticipanteJogo(jogo.Id, comCredito.Id));
        convocacoes.Itens.Add(new ParticipanteJogo(jogo.Id, semCredito.Id));

        var pagamento = new Pagamento(comCredito.Id, jogo.Id);
        pagamento.MarcarPagoComCredito(new DateTime(2026, 12, 20, 15, 0, 0, DateTimeKind.Utc));
        pagamentos.Pagamentos.Add(pagamento);
        creditos.Itens.Add(new CreditoParticipante(comCredito.Id, Guid.NewGuid(),
            new DateTime(2026, 12, 20, 15, 0, 0, DateTimeKind.Utc)));
        creditos.Itens.Add(new CreditoParticipante(semCredito.Id, Guid.NewGuid(),
            new DateTime(2026, 12, 20, 15, 0, 0, DateTimeKind.Utc)));

        var resultado = await service.ListarAsync(jogo.Id);

        Assert.NotNull(resultado);
        var ana = resultado!.Single(c => c.ParticipanteId == comCredito.Id);
        Assert.True(ana.Pago);
        Assert.True(ana.PagoComCredito);
        Assert.Equal(1, ana.CreditosDisponiveis);

        var bruno = resultado!.Single(c => c.ParticipanteId == semCredito.Id);
        Assert.False(bruno.Pago);
        Assert.False(bruno.PagoComCredito);
        Assert.Equal(1, bruno.CreditosDisponiveis);
    }
}
