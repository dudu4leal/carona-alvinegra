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
        FakeCheckinEmbarqueRepository Checkins) CriarServico()
    {
        var jogos = new FakeJogoRepository();
        var participantes = new FakeParticipanteRepository();
        var pagamentos = new FakePagamentoRepository();
        var convocacoes = new FakeParticipanteJogoRepository();
        var checkins = new FakeCheckinEmbarqueRepository();

        return (
            new ConvocacaoService(jogos, participantes, pagamentos, convocacoes, checkins),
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
        var participante = new Participante(nome, "24999999999", Rota.Quitandinha);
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
        pagamento.MarcarPago();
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
        pagamento.MarcarPago();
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
}
