using CaronaAlvinegra.Application.Dtos;
using CaronaAlvinegra.Domain.Entities;
using CaronaAlvinegra.Domain.Enums;
using CaronaAlvinegra.Domain.Exceptions;

namespace CaronaAlvinegra.Domain.Tests;

public class AlocacaoMovimentacaoTests
{
    private static (CenarioAlocacao C, Jogo Jogo, Alocacao Alocacao) CriarCenario(
        Rota rota = Rota.Bingen)
    {
        var c = new CenarioAlocacao();
        var jogo = c.CriarJogo();
        var alocacao = new Alocacao(jogo.Id, rota);
        c.Alocacoes.Itens.Add(alocacao);

        return (c, jogo, alocacao);
    }

    private static VanAlocada AdicionarVan(Alocacao alocacao, IEnumerable<Guid> participanteIds)
    {
        var van = new VanAlocada(string.Empty, Guid.Empty, participanteIds.ToList());
        alocacao.AdicionarVan(van);
        return van;
    }

    [Fact]
    public async Task CriarVanAsync_CriaVanVaziaNaRota()
    {
        var c = new CenarioAlocacao();
        var jogo = c.CriarJogo();

        var response = await c.Service.CriarVanAsync(jogo.Id, Rota.Bingen);

        Assert.NotNull(response);
        Assert.Equal(0, response!.Ocupacao);
        Assert.Single(c.Alocacoes.Itens);
        Assert.Single(c.Alocacoes.Itens[0].Vans);
    }

    [Fact]
    public async Task CriarVanAsync_JogoInexistente_RetornaNull()
    {
        var c = new CenarioAlocacao();

        Assert.Null(await c.Service.CriarVanAsync(Guid.NewGuid(), Rota.Bingen));
    }

    [Fact]
    public async Task RemoverVanAsync_RemoveVanERetornaTrue()
    {
        var (c, jogo, alocacao) = CriarCenario();
        var grupo = c.CriarGrupo(2, Rota.Bingen);
        var van = AdicionarVan(alocacao, grupo.Participantes.Select(p => p.Id));

        var resultado = await c.Service.RemoverVanAsync(jogo.Id, van.Id);

        Assert.True(resultado);
        Assert.Empty(alocacao.Vans);
    }

    [Fact]
    public async Task RemoverVanAsync_VanInexistente_RetornaFalse()
    {
        var (c, jogo, _) = CriarCenario();

        Assert.False(await c.Service.RemoverVanAsync(jogo.Id, Guid.NewGuid()));
    }

    [Fact]
    public async Task CriarSpinAsync_CriaSpinVazia()
    {
        var c = new CenarioAlocacao();
        var jogo = c.CriarJogo();

        var response = await c.Service.CriarSpinAsync(jogo.Id, Rota.Bingen);

        Assert.NotNull(response);
        Assert.Equal(0, response!.Ocupacao);
        Assert.NotNull(c.Alocacoes.Itens[0].Spin);
    }

    [Fact]
    public async Task CriarSpinAsync_JaExiste_LancaDomainException()
    {
        var c = new CenarioAlocacao();
        var jogo = c.CriarJogo();
        await c.Service.CriarSpinAsync(jogo.Id, Rota.Bingen);

        var ex = await Assert.ThrowsAsync<DomainException>(() =>
            c.Service.CriarSpinAsync(jogo.Id, Rota.Bingen));

        Assert.Contains("Já existe uma spin", ex.Message);
    }

    [Fact]
    public async Task RemoverSpinAsync_RemoveSpinERetornaTrue()
    {
        var (c, jogo, alocacao) = CriarCenario();
        var spin = new SpinAlocado(Array.Empty<Guid>());
        alocacao.DefinirSpin(spin);

        var resultado = await c.Service.RemoverSpinAsync(jogo.Id, spin.Id);

        Assert.True(resultado);
        Assert.Null(alocacao.Spin);
    }

    [Fact]
    public async Task RemoverSpinAsync_SpinInexistente_RetornaFalse()
    {
        var (c, jogo, _) = CriarCenario();

        Assert.False(await c.Service.RemoverSpinAsync(jogo.Id, Guid.NewGuid()));
    }

    [Fact]
    public async Task MoverAsync_ParaVan_AdicionaParticipantes()
    {
        var (c, jogo, alocacao) = CriarCenario();
        var grupo = c.CriarGrupo(2, Rota.Bingen);
        var van = AdicionarVan(alocacao, Array.Empty<Guid>());
        var ids = grupo.Participantes.Select(p => p.Id).ToList();

        var resultado = await c.Service.MoverAsync(
            jogo.Id,
            new MoverParticipantesRequest(ids, DestinoAlocacao.Van, van.Id));

        Assert.NotNull(resultado);
        Assert.Equal(ids, van.ParticipanteIds);
        Assert.Equal(2, van.Ocupacao);
    }

    [Fact]
    public async Task MoverAsync_VanLotada_LancaDomainException()
    {
        var (c, jogo, alocacao) = CriarCenario();
        var grupo = c.CriarGrupo(15, Rota.Bingen);
        var van = AdicionarVan(alocacao, grupo.Participantes.Select(p => p.Id));
        var solo = c.CriarSolo(Rota.Bingen);

        var ex = await Assert.ThrowsAsync<DomainException>(() =>
            c.Service.MoverAsync(
                jogo.Id,
                new MoverParticipantesRequest(new List<Guid> { solo.Id }, DestinoAlocacao.Van, van.Id)));

        Assert.Contains("Van lotada", ex.Message);
    }

    [Fact]
    public async Task MoverAsync_ParticipanteDeOutraRota_EntraNaVanDeDestino()
    {
        var (c, jogo, alocacaoBingen) = CriarCenario(Rota.Bingen);
        var alocacaoQuitandinha = new Alocacao(jogo.Id, Rota.Quitandinha);
        c.Alocacoes.Itens.Add(alocacaoQuitandinha);
        var vanQuitandinha = AdicionarVan(alocacaoQuitandinha, Array.Empty<Guid>());
        var solo = c.CriarSolo(Rota.Bingen);
        alocacaoBingen.Escalar(new[] { solo.Id });

        var resultado = await c.Service.MoverAsync(
            jogo.Id,
            new MoverParticipantesRequest(
                new List<Guid> { solo.Id }, DestinoAlocacao.Van, vanQuitandinha.Id));

        Assert.NotNull(resultado);
        Assert.Contains(solo.Id, vanQuitandinha.ParticipanteIds);
        Assert.DoesNotContain(solo.Id, alocacaoBingen.ParticipantesEscalados);
    }

    [Fact]
    public async Task MoverAsync_ParticipanteDeOutraRota_EntraNaSpinDeDestino()
    {
        var (c, jogo, alocacaoBingen) = CriarCenario(Rota.Bingen);
        var solo = c.CriarSolo(Rota.Bingen);
        alocacaoBingen.Escalar(new[] { solo.Id });
        var alocacaoQuitandinha = new Alocacao(jogo.Id, Rota.Quitandinha);
        c.Alocacoes.Itens.Add(alocacaoQuitandinha);
        var spin = new SpinAlocado(Array.Empty<Guid>());
        alocacaoQuitandinha.DefinirSpin(spin);

        var resultado = await c.Service.MoverAsync(
            jogo.Id,
            new MoverParticipantesRequest(new List<Guid> { solo.Id }, DestinoAlocacao.Spin, spin.Id));

        Assert.NotNull(resultado);
        Assert.Contains(solo.Id, spin.ParticipanteIds);
        Assert.DoesNotContain(solo.Id, alocacaoBingen.ParticipantesEscalados);
    }

    [Fact]
    public async Task MoverAsync_ParticipantesDeRotasDiferentesParaFora_LancaDomainException()
    {
        var (c, jogo, _) = CriarCenario(Rota.Bingen);
        var bingen = c.CriarSolo(Rota.Bingen);
        var quitandinha = c.CriarSolo(Rota.Quitandinha);

        var ex = await Assert.ThrowsAsync<DomainException>(() =>
            c.Service.MoverAsync(
                jogo.Id,
                new MoverParticipantesRequest(
                    new List<Guid> { bingen.Id, quitandinha.Id }, DestinoAlocacao.Fora, null)));

        Assert.Contains("rotas diferentes", ex.Message);
    }

    [Fact]
    public async Task MoverAsync_ParaFora_AdicionaParticipantesEscalados()
    {
        var (c, jogo, alocacao) = CriarCenario();
        var grupo = c.CriarGrupo(2, Rota.Bingen);
        var ids = grupo.Participantes.Select(p => p.Id).ToList();
        AdicionarVan(alocacao, ids);

        var resultado = await c.Service.MoverAsync(
            jogo.Id,
            new MoverParticipantesRequest(ids, DestinoAlocacao.Fora, null));

        Assert.NotNull(resultado);
        Assert.Empty(alocacao.Vans[0].ParticipanteIds);
        Assert.Equal(ids.OrderBy(id => id), alocacao.ParticipantesEscalados.OrderBy(id => id));
    }

    [Fact]
    public async Task MoverAsync_RemoveResponsavelQueSaiuDavan()
    {
        var (c, jogo, alocacao) = CriarCenario();
        var grupo = c.CriarGrupo(2, Rota.Bingen);
        var ids = grupo.Participantes.Select(p => p.Id).ToList();
        var van = AdicionarVan(alocacao, ids);
        van.DefinirResponsavel("Seu Zé", ids[0]);

        await c.Service.MoverAsync(
            jogo.Id,
            new MoverParticipantesRequest(new List<Guid> { ids[0] }, DestinoAlocacao.Fora, null));

        Assert.Equal(Guid.Empty, van.ResponsavelId);
        Assert.Single(van.ParticipanteIds);
    }

    [Fact]
    public async Task MoverAsync_ParticipanteInexistente_LancaDomainException()
    {
        var (c, jogo, alocacao) = CriarCenario();
        var van = AdicionarVan(alocacao, Array.Empty<Guid>());

        var ex = await Assert.ThrowsAsync<DomainException>(() =>
            c.Service.MoverAsync(
                jogo.Id,
                new MoverParticipantesRequest(
                    new List<Guid> { Guid.NewGuid() }, DestinoAlocacao.Van, van.Id)));

        Assert.Contains("não encontrado", ex.Message);
    }

    [Fact]
    public async Task MoverAsync_DestinoInexistente_LancaDomainException()
    {
        var (c, jogo, _) = CriarCenario();
        var solo = c.CriarSolo(Rota.Bingen);

        var ex = await Assert.ThrowsAsync<DomainException>(() =>
            c.Service.MoverAsync(
                jogo.Id,
                new MoverParticipantesRequest(
                    new List<Guid> { solo.Id }, DestinoAlocacao.Van, Guid.NewGuid())));

        Assert.Contains("Destino não encontrado", ex.Message);
    }

    [Fact]
    public async Task MoverAsync_JogoInexistente_RetornaNull()
    {
        var c = new CenarioAlocacao();

        Assert.Null(await c.Service.MoverAsync(
            Guid.NewGuid(),
            new MoverParticipantesRequest(
                new List<Guid> { Guid.NewGuid() }, DestinoAlocacao.Fora, null)));
    }

    [Fact]
    public async Task MoverAsync_ParaForaComDestinoId_LancaDomainException()
    {
        var (c, jogo, _) = CriarCenario();
        var solo = c.CriarSolo(Rota.Bingen);

        var ex = await Assert.ThrowsAsync<DomainException>(() =>
            c.Service.MoverAsync(
                jogo.Id,
                new MoverParticipantesRequest(
                    new List<Guid> { solo.Id }, DestinoAlocacao.Fora, Guid.NewGuid())));

        Assert.Contains("não aceita destinoId", ex.Message);
    }
}
