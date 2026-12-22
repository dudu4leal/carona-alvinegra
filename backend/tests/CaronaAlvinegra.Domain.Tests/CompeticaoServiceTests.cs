using CaronaAlvinegra.Application.Dtos;
using CaronaAlvinegra.Application.Services;
using CaronaAlvinegra.Domain.Entities;
using CaronaAlvinegra.Domain.Exceptions;

namespace CaronaAlvinegra.Domain.Tests;

public class CompeticaoServiceTests
{
    private static (
        CompeticaoService Service,
        FakeCompeticaoRepository Competicoes,
        FakeJogoRepository Jogos) CriarServico()
    {
        var competicoes = new FakeCompeticaoRepository();
        var jogos = new FakeJogoRepository();

        return (new CompeticaoService(competicoes, jogos), competicoes, jogos);
    }

    private static Jogo CriarJogoComCompeticao(
        FakeJogoRepository jogos, Competicao competicao)
    {
        var jogo = new Jogo(
            competicao,
            new Adversario("Vasco"),
            EstadioDeTeste.Criar(),
            new DateTime(2026, 10, 7),
            new TimeOnly(17, 0),
            "Praça 14 bis");

        jogos.Jogos.Add(jogo);
        return jogo;
    }

    [Fact]
    public async Task CriarAsync_Persiste()
    {
        var (service, competicoes, _) = CriarServico();

        var response = await service.CriarAsync(new CompeticaoRequest("  Brasileirão 2026  ", " BR-26 "));

        Assert.Single(competicoes.Competicoes);
        Assert.Equal("Brasileirão 2026", response.Nome);
        Assert.Equal("BR-26", response.Codigo);
    }

    [Fact]
    public async Task CriarAsync_NomeDuplicado_LancaDomainException()
    {
        var (service, competicoes, _) = CriarServico();
        competicoes.Competicoes.Add(new Competicao("Brasileirão 2026", "BR-26"));

        var ex = await Assert.ThrowsAsync<DomainException>(() =>
            service.CriarAsync(new CompeticaoRequest("brasileirão 2026", "BR-99")));

        Assert.Contains("Já existe uma competição com este nome", ex.Message);
    }

    [Fact]
    public async Task CriarAsync_CodigoDuplicado_LancaDomainException()
    {
        var (service, competicoes, _) = CriarServico();
        competicoes.Competicoes.Add(new Competicao("Brasileirão 2026", "BR-26"));

        var ex = await Assert.ThrowsAsync<DomainException>(() =>
            service.CriarAsync(new CompeticaoRequest("Copa do Brasil 2026", "br-26")));

        Assert.Contains("Já existe uma competição com este código", ex.Message);
    }

    [Fact]
    public async Task AtualizarAsync_Renomeia()
    {
        var (service, competicoes, _) = CriarServico();
        var competicao = new Competicao("Brasileirão 2026", "BR-26");
        competicoes.Competicoes.Add(competicao);

        var response = await service.AtualizarAsync(
            competicao.Id, new CompeticaoRequest("Brasileirão Série A 2026", "BR-26"));

        Assert.NotNull(response);
        Assert.Equal("Brasileirão Série A 2026", response!.Nome);
        Assert.Equal("BR-26", response.Codigo);
    }

    [Fact]
    public async Task AtualizarAsync_Inexistente_RetornaNull()
    {
        var (service, _, _) = CriarServico();

        Assert.Null(await service.AtualizarAsync(
            Guid.NewGuid(), new CompeticaoRequest("Brasileirão 2026", "BR-26")));
    }

    [Fact]
    public async Task AtualizarAsync_MesmoCodigo_NaoEhDuplicidade()
    {
        var (service, competicoes, _) = CriarServico();
        var competicao = new Competicao("Brasileirão 2026", "BR-26");
        competicoes.Competicoes.Add(competicao);

        var response = await service.AtualizarAsync(
            competicao.Id, new CompeticaoRequest("Brasileirão 2026", "BR-26"));

        Assert.NotNull(response);
        Assert.Equal("BR-26", response!.Codigo);
    }

    [Fact]
    public async Task ExcluirAsync_Ok()
    {
        var (service, competicoes, _) = CriarServico();
        var competicao = new Competicao("Brasileirão 2026", "BR-26");
        competicoes.Competicoes.Add(competicao);

        var resultado = await service.ExcluirAsync(competicao.Id);

        Assert.Equal(ExclusaoResult.Ok, resultado);
        Assert.Empty(competicoes.Competicoes);
    }

    [Fact]
    public async Task ExcluirAsync_Conflito()
    {
        var (service, competicoes, jogos) = CriarServico();
        var competicao = new Competicao("Brasileirão 2026", "BR-26");
        competicoes.Competicoes.Add(competicao);
        CriarJogoComCompeticao(jogos, competicao);

        var resultado = await service.ExcluirAsync(competicao.Id);

        Assert.Equal(ExclusaoResult.Conflito, resultado);
        Assert.Single(competicoes.Competicoes);
    }
}
