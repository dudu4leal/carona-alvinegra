using CaronaAlvinegra.Application.Services;
using CaronaAlvinegra.Domain.Entities;
using CaronaAlvinegra.Domain.Enums;
using CaronaAlvinegra.Domain.Exceptions;

namespace CaronaAlvinegra.Domain.Tests;

public class PreListaServiceTests
{
    private static readonly DateTime InstanteBase = new(2026, 12, 20, 15, 0, 0, DateTimeKind.Utc);

    private static (
        PreListaService Service,
        FakeJogoRepository Jogos,
        FakePagamentoRepository Pagamentos,
        FakeParticipanteRepository Participantes) CriarServico()
    {
        var jogos = new FakeJogoRepository();
        var pagamentos = new FakePagamentoRepository();
        var participantes = new FakeParticipanteRepository();

        return (new PreListaService(jogos, pagamentos, participantes), jogos, pagamentos, participantes);
    }

    private static Jogo CriarJogo(FakeJogoRepository jogos)
    {
        var jogo = new Jogo(
            new Competicao("Brasileirão 2026", "BR-26"),
            new Adversario("Vasco"),
            EstadioDeTeste.Criar(),
            new DateTime(2026, 12, 24),
            new TimeOnly(17, 0),
            "Praça 14 bis");

        jogos.Jogos.Add(jogo);
        return jogo;
    }

    private static Participante CriarParticipante(FakeParticipanteRepository participantes, string nome)
    {
        var participante = new Participante(nome, "24999999999", CpfDeTeste.Valido, Rota.Bingen);
        participantes.Participantes.Add(participante);
        return participante;
    }

    private static void Pagar(
        FakePagamentoRepository pagamentos, Jogo jogo, Participante participante, DateTime? pagoEm)
    {
        var pagamento = new Pagamento(participante.Id, jogo.Id);

        if (pagoEm is not null)
            pagamento.MarcarPago(pagoEm.Value);

        pagamentos.Pagamentos.Add(pagamento);
    }

    /// <summary>
    /// Reproduz a linha legada gravada antes da migração: Pago = true e PagoEm = null
    /// (a coluna nasceu nullable e sem backfill). Só o EF consegue produzir esse estado
    /// pela API pública do domínio.
    /// </summary>
    private static Pagamento CriarPagamentoLegado(Guid participanteId, Guid jogoId)
    {
        var pagamento = new Pagamento(participanteId, jogoId);
        typeof(Pagamento).GetProperty(nameof(Pagamento.Pago))!.SetValue(pagamento, true);
        return pagamento;
    }

    [Fact]
    public async Task GerarAsync_UmPago_TextoCompletoExato()
    {
        var (service, jogos, pagamentos, participantes) = CriarServico();
        var jogo = CriarJogo(jogos);
        Pagar(pagamentos, jogo, CriarParticipante(participantes, "Ana"), InstanteBase);

        var resposta = await service.GerarAsync(jogo.Id);

        Assert.NotNull(resposta);
        Assert.Equal(
            "PRÉ-LISTA\n" +
            "BR-26 · Brasileirão 2026\n" +
            "Data: 24-12, Quinta\n" +
            "Saída, 17:00\n" +
            "Embarque: Praça 14 bis ✈️\n" +
            "Estádio: Maracanã (Rio de Janeiro)\n" +
            "Botafogo x Vasco\n" +
            "\n" +
            "1 pago · 1 van · 14 vagas restantes\n" +
            "\n" +
            "Van 1\n" +
            "1- ✅ Ana",
            resposta!.Texto);
    }

    [Fact]
    public async Task GerarAsync_JogoLegadoSemEstadio_SemLinhaDeEstadio()
    {
        var (service, jogos, pagamentos, participantes) = CriarServico();
        var jogo = CriarJogo(jogos);
        EstadioDeTeste.RemoverDoJogo(jogo);
        Pagar(pagamentos, jogo, CriarParticipante(participantes, "Ana"), InstanteBase);

        var resposta = await service.GerarAsync(jogo.Id);

        Assert.NotNull(resposta);
        Assert.DoesNotContain("Estádio:", resposta!.Texto);
        Assert.Contains("Embarque: Praça 14 bis ✈️\nBotafogo x Vasco", resposta.Texto);
    }

    [Fact]
    public async Task GerarAsync_QuinzePagos_UmBlocoESemVagas()
    {
        var (service, jogos, pagamentos, participantes) = CriarServico();
        var jogo = CriarJogo(jogos);

        for (var i = 1; i <= 15; i++)
            Pagar(pagamentos, jogo, CriarParticipante(participantes, $"A{i:D2}"), InstanteBase.AddMinutes(i));

        var resposta = await service.GerarAsync(jogo.Id);

        Assert.NotNull(resposta);
        Assert.Contains("15 pagos · 1 van · 0 vagas restantes", resposta!.Texto);
        Assert.Contains("15- ✅ A15", resposta.Texto);
        Assert.DoesNotContain("Van 2", resposta.Texto);
    }

    [Fact]
    public async Task GerarAsync_DezesseisPagos_DoisBlocosComNumeracaoReiniciada()
    {
        var (service, jogos, pagamentos, participantes) = CriarServico();
        var jogo = CriarJogo(jogos);

        for (var i = 1; i <= 16; i++)
            Pagar(pagamentos, jogo, CriarParticipante(participantes, $"A{i:D2}"), InstanteBase.AddMinutes(i));

        var resposta = await service.GerarAsync(jogo.Id);

        Assert.NotNull(resposta);
        Assert.Contains("16 pagos · 2 vans · 14 vagas restantes", resposta!.Texto);
        Assert.Contains("Van 1\n1- ✅ A01", resposta.Texto);
        Assert.Contains("15- ✅ A15", resposta.Texto);
        Assert.Contains("Van 2\n1- ✅ A16", resposta.Texto);
        Assert.DoesNotContain("16- ✅", resposta.Texto);
    }

    [Fact]
    public async Task GerarAsync_OrdenaPorPagoEmAscendente()
    {
        var (service, jogos, pagamentos, participantes) = CriarServico();
        var jogo = CriarJogo(jogos);
        Pagar(pagamentos, jogo, CriarParticipante(participantes, "Ana"), InstanteBase.AddMinutes(10));
        Pagar(pagamentos, jogo, CriarParticipante(participantes, "Bruno"), InstanteBase.AddMinutes(1));

        var resposta = await service.GerarAsync(jogo.Id);

        Assert.NotNull(resposta);
        Assert.Contains("Van 1\n1- ✅ Bruno\n2- ✅ Ana", resposta!.Texto);
    }

    [Fact]
    public async Task GerarAsync_LegadoSemPagoEm_VemPrimeiro()
    {
        var (service, jogos, pagamentos, participantes) = CriarServico();
        var jogo = CriarJogo(jogos);
        Pagar(pagamentos, jogo, CriarParticipante(participantes, "Ana"), InstanteBase);
        pagamentos.Pagamentos.Add(CriarPagamentoLegado(CriarParticipante(participantes, "Zé").Id, jogo.Id));

        var resposta = await service.GerarAsync(jogo.Id);

        Assert.NotNull(resposta);
        Assert.Contains("2 pagos · 1 van · 13 vagas restantes", resposta!.Texto);
        Assert.Contains("Van 1\n1- ✅ Zé\n2- ✅ Ana", resposta.Texto);
    }

    [Fact]
    public async Task GerarAsync_EmpateDePagoEm_DesempataPorNomePtBrIgnoreCase()
    {
        var (service, jogos, pagamentos, participantes) = CriarServico();
        var jogo = CriarJogo(jogos);
        Pagar(pagamentos, jogo, CriarParticipante(participantes, "bruno"), InstanteBase);
        Pagar(pagamentos, jogo, CriarParticipante(participantes, "Ana"), InstanteBase);

        var resposta = await service.GerarAsync(jogo.Id);

        Assert.NotNull(resposta);
        Assert.Contains("Van 1\n1- ✅ Ana\n2- ✅ bruno", resposta!.Texto);
    }

    [Fact]
    public async Task GerarAsync_NaoPagosFicamDeFora()
    {
        var (service, jogos, pagamentos, participantes) = CriarServico();
        var jogo = CriarJogo(jogos);
        Pagar(pagamentos, jogo, CriarParticipante(participantes, "Ana"), InstanteBase);
        Pagar(pagamentos, jogo, CriarParticipante(participantes, "Bruno"), pagoEm: null);

        var resposta = await service.GerarAsync(jogo.Id);

        Assert.NotNull(resposta);
        Assert.Contains("1 pago · 1 van · 14 vagas restantes", resposta!.Texto);
        Assert.Contains("1- ✅ Ana", resposta.Texto);
        Assert.DoesNotContain("Bruno", resposta.Texto);
    }

    [Fact]
    public async Task GerarAsync_PagamentoSemParticipante_Ignorado()
    {
        var (service, jogos, pagamentos, participantes) = CriarServico();
        var jogo = CriarJogo(jogos);
        Pagar(pagamentos, jogo, CriarParticipante(participantes, "Ana"), InstanteBase);

        var pagamento = new Pagamento(Guid.NewGuid(), jogo.Id);
        pagamento.MarcarPago(InstanteBase.AddMinutes(1));
        pagamentos.Pagamentos.Add(pagamento);

        var resposta = await service.GerarAsync(jogo.Id);

        Assert.NotNull(resposta);
        Assert.Contains("1 pago · 1 van · 14 vagas restantes", resposta!.Texto);
        Assert.DoesNotContain("Van 2", resposta.Texto);
    }

    [Fact]
    public async Task GerarAsync_SemPagamentos_LancaDomainException()
    {
        var (service, jogos, _, _) = CriarServico();
        var jogo = CriarJogo(jogos);

        var erro = await Assert.ThrowsAsync<DomainException>(() => service.GerarAsync(jogo.Id));
        Assert.Equal("Nenhum pagamento marcado neste jogo ainda.", erro.Message);
    }

    [Fact]
    public async Task GerarAsync_JogoInexistente_RetornaNull()
    {
        var (service, _, _, _) = CriarServico();

        Assert.Null(await service.GerarAsync(Guid.NewGuid()));
    }
}
