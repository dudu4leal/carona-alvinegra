using CaronaAlvinegra.Domain.Entities;
using CaronaAlvinegra.Domain.Enums;
using CaronaAlvinegra.Domain.Exceptions;

namespace CaronaAlvinegra.Domain.Tests;

public class AlocacaoServiceTests
{
    [Fact]
    public async Task AlocarJogoAsync_GrupoTotalmentePago_EntraNaAlocacao()
    {
        var c = new CenarioAlocacao();
        var jogo = c.CriarJogo();
        var grupo = c.CriarGrupo(2);
        c.Pagar(jogo, grupo);

        var resultado = await c.Service.AlocarJogoAsync(jogo.Id);

        Assert.NotNull(resultado);
        var alocacao = Assert.Single(resultado!);
        Assert.Equal(Rota.Quitandinha, alocacao.Rota);
        Assert.NotNull(alocacao.Spin);
        Assert.Equal(2, alocacao.Spin!.ParticipanteIds.Count);
        Assert.Empty(alocacao.ParticipantesPendentes);
    }

    [Fact]
    public async Task AlocarJogoAsync_GrupoParcialmentePago_FicaPendente()
    {
        var c = new CenarioAlocacao();
        var jogo = c.CriarJogo();
        var grupo = c.CriarGrupo(2);
        c.Convocar(jogo, grupo);
        c.Pagar(jogo, new[] { grupo.Participantes.First().Id });

        var resultado = await c.Service.AlocarJogoAsync(jogo.Id);

        Assert.NotNull(resultado);
        var alocacao = Assert.Single(resultado!);
        Assert.Empty(alocacao.Vans);
        Assert.Null(alocacao.Spin);
        Assert.Equal(2, alocacao.ParticipantesPendentes.Count);
    }

    [Fact]
    public async Task AlocarJogoAsync_ParticipanteSemGrupoPago_EntraNaAlocacao()
    {
        var c = new CenarioAlocacao();
        var jogo = c.CriarJogo();
        var solo = c.CriarSolo();
        c.Pagar(jogo, solo);

        var resultado = await c.Service.AlocarJogoAsync(jogo.Id);

        Assert.NotNull(resultado);
        var alocacao = Assert.Single(resultado!);
        Assert.NotNull(alocacao.Spin);
        Assert.Contains(solo.Id, alocacao.Spin!.ParticipanteIds);
    }

    [Fact]
    public async Task AlocarJogoAsync_GrupoSemParticipantes_EhIgnorado()
    {
        var c = new CenarioAlocacao();
        var jogo = c.CriarJogo();
        var pago = c.CriarGrupo(2);
        c.CriarGrupo(0);
        c.Pagar(jogo, pago);

        var resultado = await c.Service.AlocarJogoAsync(jogo.Id);

        Assert.NotNull(resultado);
        var alocacao = Assert.Single(resultado!);
        Assert.NotNull(alocacao.Spin);
        Assert.Equal(2, alocacao.Spin!.Ocupacao);
        Assert.Empty(alocacao.ParticipantesPendentes);
    }

    [Fact]
    public async Task AlocarJogoAsync_SemGruposComParticipantes_RetornaVazioERemoveAlocacoes()
    {
        var c = new CenarioAlocacao();
        var jogo = c.CriarJogo();
        c.CriarGrupo(0);
        c.Alocacoes.Itens.Add(new Alocacao(jogo.Id, Rota.Quitandinha));

        var resultado = await c.Service.AlocarJogoAsync(jogo.Id);

        Assert.NotNull(resultado);
        Assert.Empty(resultado!);
        Assert.Empty(c.Alocacoes.Itens);
    }

    [Fact]
    public async Task ObterAsync_RecalculaParticipantesPendentes()
    {
        var c = new CenarioAlocacao();
        var jogo = c.CriarJogo();
        var pago = c.CriarGrupo(2);
        var pendente = c.CriarGrupo(2);
        c.Pagar(jogo, pago);

        await c.Service.AlocarJogoAsync(jogo.Id);

        c.Pagar(jogo, pendente);

        var resultado = await c.Service.ObterAsync(jogo.Id);

        Assert.NotNull(resultado);
        var alocacao = Assert.Single(resultado!);
        Assert.Empty(alocacao.ParticipantesPendentes);
    }

    [Fact]
    public async Task AlocarJogoAsync_Reexecutar_NaoDuplicaAlocacoes()
    {
        var c = new CenarioAlocacao();
        var jogo = c.CriarJogo();
        var grupo = c.CriarGrupo(2);
        c.Pagar(jogo, grupo);

        await c.Service.AlocarJogoAsync(jogo.Id);
        await c.Service.AlocarJogoAsync(jogo.Id);

        Assert.Single(c.Alocacoes.Itens);
    }

    [Fact]
    public async Task AlocarJogoAsync_JogoInexistente_RetornaNull()
    {
        var c = new CenarioAlocacao();

        Assert.Null(await c.Service.AlocarJogoAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task ObterAsync_JogoInexistente_RetornaNull()
    {
        var c = new CenarioAlocacao();

        Assert.Null(await c.Service.ObterAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task ObterResumoAsync_RotaComPendentes_MensagemSemConfirmados()
    {
        var c = new CenarioAlocacao();
        var jogo = c.CriarJogo();
        var grupo = c.CriarGrupo(2);
        c.Convocar(jogo, grupo);

        var resumo = await c.Service.ObterResumoAsync(jogo.Id);

        var rota = Assert.Single(resumo!);
        Assert.Equal(0, rota.Confirmados);
        Assert.Equal(2, rota.Pendentes);
        Assert.False(rota.VanPossivel);
        Assert.Equal(12, rota.FaltamParaVan);
        Assert.Equal("Sem confirmados nesta rota.", rota.Mensagem);
    }

    [Fact]
    public async Task ObterResumoAsync_AteSeisConfirmados_MensagemCabeNaSpin()
    {
        var c = new CenarioAlocacao();
        var jogo = c.CriarJogo();
        var grupo = c.CriarGrupo(5);
        c.Pagar(jogo, grupo);

        var resumo = await c.Service.ObterResumoAsync(jogo.Id);

        var rota = Assert.Single(resumo!);
        Assert.Equal(5, rota.Confirmados);
        Assert.False(rota.VanPossivel);
        Assert.Equal(7, rota.FaltamParaVan);
        Assert.Equal("5 confirmados: cabe na spin (6 lugares).", rota.Mensagem);
    }

    [Fact]
    public async Task ObterResumoAsync_EntreSeteEOnze_MensagemNaoCabeNaSpin()
    {
        var c = new CenarioAlocacao();
        var jogo = c.CriarJogo();
        var grupo = c.CriarGrupo(8);
        c.Pagar(jogo, grupo);

        var resumo = await c.Service.ObterResumoAsync(jogo.Id);

        var rota = Assert.Single(resumo!);
        Assert.Equal(8, rota.Confirmados);
        Assert.False(rota.VanPossivel);
        Assert.Equal(4, rota.FaltamParaVan);
        Assert.Equal("8 confirmados: faltam 4 para abrir van e não cabe na spin (6).", rota.Mensagem);
    }

    [Fact]
    public async Task ObterResumoAsync_DozeOuMais_MensagemVanPossivel()
    {
        var c = new CenarioAlocacao();
        var jogo = c.CriarJogo();
        var grupo = c.CriarGrupo(12);
        c.Pagar(jogo, grupo);

        var resumo = await c.Service.ObterResumoAsync(jogo.Id);

        var rota = Assert.Single(resumo!);
        Assert.Equal(12, rota.Confirmados);
        Assert.True(rota.VanPossivel);
        Assert.Equal(0, rota.FaltamParaVan);
        Assert.Equal("12 confirmados: van possível.", rota.Mensagem);
    }

    [Fact]
    public async Task ObterResumoAsync_JogoInexistente_RetornaNull()
    {
        var c = new CenarioAlocacao();

        Assert.Null(await c.Service.ObterResumoAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task AlocarJogoAsync_ParticipanteNaoConvocado_NaoEntraNaAlocacao()
    {
        var c = new CenarioAlocacao();
        var jogo = c.CriarJogo();
        var convocado = c.CriarGrupo(3);
        var fora = c.CriarGrupo(3);
        c.Convocar(jogo, convocado);
        c.Pagar(jogo, convocado);

        // Pago, mas fora da convocação: não pode entrar na alocação.
        var pagamentoFora = new Pagamento(fora.Participantes.First().Id, jogo.Id);
        pagamentoFora.MarcarPago(new DateTime(2026, 12, 20, 15, 0, 0, DateTimeKind.Utc));
        c.Pagamentos.Pagamentos.Add(pagamentoFora);

        var resultado = await c.Service.AlocarJogoAsync(jogo.Id);

        Assert.NotNull(resultado);
        var alocacao = Assert.Single(resultado!);
        Assert.NotNull(alocacao.Spin);
        Assert.Equal(3, alocacao.Spin!.Ocupacao);
        Assert.DoesNotContain(
            alocacao.Spin.ParticipanteIds,
            id => fora.Participantes.Any(p => p.Id == id));
    }

    [Fact]
    public async Task AlocarJogoAsync_GrupoParcialmenteConvocado_ViraUnidadeMenor()
    {
        var c = new CenarioAlocacao();
        var jogo = c.CriarJogo();
        var grupo = c.CriarGrupo(3);
        var convocados = grupo.Participantes.Take(2).ToList();
        c.Convocar(jogo, convocados.Select(p => p.Id));
        c.Pagar(jogo, convocados.Select(p => p.Id));

        var resultado = await c.Service.AlocarJogoAsync(jogo.Id);

        Assert.NotNull(resultado);
        var alocacao = Assert.Single(resultado!);
        Assert.NotNull(alocacao.Spin);
        Assert.Equal(2, alocacao.Spin!.Ocupacao);
    }

    [Fact]
    public async Task AlocarJogoAsync_JogoFinalizado_LancaDomainException()
    {
        var c = new CenarioAlocacao();
        var jogo = c.CriarJogo();
        var grupo = c.CriarGrupo(2);
        c.Pagar(jogo, grupo);
        JogoDeTeste.Finalizar(jogo);

        var ex = await Assert.ThrowsAsync<DomainException>(() => c.Service.AlocarJogoAsync(jogo.Id));

        Assert.Equal("Jogo finalizado. Não é possível alterar.", ex.Message);
        Assert.Empty(c.Alocacoes.Itens);
    }

    [Fact]
    public async Task ObterAsync_JogoFinalizado_ContinuaRetornandoAlocacao()
    {
        var c = new CenarioAlocacao();
        var jogo = c.CriarJogo();
        var grupo = c.CriarGrupo(2);
        c.Pagar(jogo, grupo);
        await c.Service.AlocarJogoAsync(jogo.Id);
        JogoDeTeste.Finalizar(jogo);

        var resultado = await c.Service.ObterAsync(jogo.Id);

        Assert.NotNull(resultado);
        Assert.Single(resultado!);
    }
}
