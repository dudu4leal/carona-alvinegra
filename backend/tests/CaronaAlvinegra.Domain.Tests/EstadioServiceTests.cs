using CaronaAlvinegra.Application.Dtos;
using CaronaAlvinegra.Application.Services;
using CaronaAlvinegra.Domain.Entities;
using CaronaAlvinegra.Domain.Exceptions;

namespace CaronaAlvinegra.Domain.Tests;

public class EstadioServiceTests
{
    private static (
        EstadioService Service,
        FakeEstadioRepository Estadios,
        FakeJogoRepository Jogos) CriarServico()
    {
        var estadios = new FakeEstadioRepository();
        var jogos = new FakeJogoRepository();

        return (new EstadioService(estadios, jogos), estadios, jogos);
    }

    [Fact]
    public async Task CriarAsync_PersisteComTrim()
    {
        var (service, estadios, _) = CriarServico();

        var response = await service.CriarAsync(new EstadioRequest("  Maracanã  ", "  Rio de Janeiro  "));

        Assert.Equal("Maracanã", response.Nome);
        Assert.Equal("Rio de Janeiro", response.Cidade);
        Assert.Single(estadios.Estadios);
        Assert.Equal(response.Id, estadios.Estadios[0].Id);
    }

    [Fact]
    public async Task CriarAsync_NomeECidadeDuplicadosIgnorandoCaixa_LancaDomainException()
    {
        var (service, estadios, _) = CriarServico();
        estadios.Estadios.Add(new Estadio("Maracanã", "Rio de Janeiro"));

        var ex = await Assert.ThrowsAsync<DomainException>(() =>
            service.CriarAsync(new EstadioRequest("MARACANÃ", "rio de janeiro")));

        Assert.Equal("Já existe um estádio com este nome nesta cidade.", ex.Message);
        Assert.Single(estadios.Estadios);
    }

    [Fact]
    public async Task CriarAsync_MesmoNomeEmOutraCidade_Permite()
    {
        var (service, estadios, _) = CriarServico();
        estadios.Estadios.Add(new Estadio("Maracanã", "Rio de Janeiro"));

        var response = await service.CriarAsync(new EstadioRequest("Maracanã", "Niterói"));

        Assert.Equal("Niterói", response.Cidade);
        Assert.Equal(2, estadios.Estadios.Count);
    }

    [Fact]
    public async Task CriarAsync_NomeVazio_LancaNomeObrigatorio()
    {
        var (service, estadios, _) = CriarServico();

        var ex = await Assert.ThrowsAsync<DomainException>(() =>
            service.CriarAsync(new EstadioRequest("   ", "Rio de Janeiro")));

        Assert.Equal("Nome do estádio é obrigatório.", ex.Message);
        Assert.Empty(estadios.Estadios);
    }

    [Fact]
    public async Task CriarAsync_CidadeVazia_LancaCidadeObrigatoria()
    {
        var (service, estadios, _) = CriarServico();

        var ex = await Assert.ThrowsAsync<DomainException>(() =>
            service.CriarAsync(new EstadioRequest("Maracanã", "   ")));

        Assert.Equal("Cidade do estádio é obrigatória.", ex.Message);
        Assert.Empty(estadios.Estadios);
    }

    [Fact]
    public async Task ListarAsync_OrdenaPorNomeECidade()
    {
        var (service, estadios, _) = CriarServico();
        estadios.Estadios.Add(new Estadio("São Januário", "Rio de Janeiro"));
        estadios.Estadios.Add(new Estadio("Maracanã", "Niterói"));
        estadios.Estadios.Add(new Estadio("Maracanã", "Rio de Janeiro"));

        var lista = await service.ListarAsync();

        Assert.Equal(
            new[] { ("Maracanã", "Niterói"), ("Maracanã", "Rio de Janeiro"), ("São Januário", "Rio de Janeiro") },
            lista.Select(e => (e.Nome, e.Cidade)));
    }

    [Fact]
    public async Task ObterAsync_Inexistente_RetornaNull()
    {
        var (service, _, _) = CriarServico();

        Assert.Null(await service.ObterAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task AtualizarAsync_AlteraNomeECidade()
    {
        var (service, estadios, _) = CriarServico();
        var estadio = new Estadio("Maracanã", "Rio de Janeiro");
        estadios.Estadios.Add(estadio);

        var response = await service.AtualizarAsync(estadio.Id, new EstadioRequest("Engenhão", "Rio de Janeiro"));

        Assert.NotNull(response);
        Assert.Equal("Engenhão", response!.Nome);
        Assert.Equal("Engenhão", estadio.Nome);
    }

    [Fact]
    public async Task AtualizarAsync_MantendoProprioNomeECidade_Salva()
    {
        var (service, estadios, _) = CriarServico();
        var estadio = new Estadio("Maracanã", "Rio de Janeiro");
        estadios.Estadios.Add(estadio);

        var response = await service.AtualizarAsync(estadio.Id, new EstadioRequest("Maracanã", "Rio de Janeiro"));

        Assert.NotNull(response);
        Assert.Equal("Maracanã", response!.Nome);
    }

    [Fact]
    public async Task AtualizarAsync_DuplicadoComOutro_LancaDomainException()
    {
        var (service, estadios, _) = CriarServico();
        var estadio = new Estadio("Maracanã", "Rio de Janeiro");
        estadios.Estadios.Add(estadio);
        estadios.Estadios.Add(new Estadio("Engenhão", "Rio de Janeiro"));

        var ex = await Assert.ThrowsAsync<DomainException>(() =>
            service.AtualizarAsync(estadio.Id, new EstadioRequest("Engenhão", "Rio de Janeiro")));

        Assert.Equal("Já existe um estádio com este nome nesta cidade.", ex.Message);
    }

    [Fact]
    public async Task AtualizarAsync_Inexistente_RetornaNull()
    {
        var (service, _, _) = CriarServico();

        Assert.Null(await service.AtualizarAsync(Guid.NewGuid(), new EstadioRequest("Maracanã", "Rio de Janeiro")));
    }

    [Fact]
    public async Task ExcluirAsync_RemoveEstadio()
    {
        var (service, estadios, _) = CriarServico();
        var estadio = new Estadio("Maracanã", "Rio de Janeiro");
        estadios.Estadios.Add(estadio);

        var resultado = await service.ExcluirAsync(estadio.Id);

        Assert.Equal(ExclusaoResult.Ok, resultado);
        Assert.Empty(estadios.Estadios);
    }

    [Fact]
    public async Task ExcluirAsync_Inexistente_RetornaNotFound()
    {
        var (service, _, _) = CriarServico();

        Assert.Equal(ExclusaoResult.NotFound, await service.ExcluirAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task ExcluirAsync_EstadioEmUsoPorJogo_RetornaConflito()
    {
        var (service, estadios, jogos) = CriarServico();
        var estadio = new Estadio("Maracanã", "Rio de Janeiro");
        estadios.Estadios.Add(estadio);
        jogos.Jogos.Add(new Jogo(
            new Competicao("Brasileirão 2026", "BR-26"),
            new Adversario("Vasco"),
            estadio,
            new DateTime(2026, 10, 7),
            new TimeOnly(17, 0),
            "Praça 14 bis"));

        var resultado = await service.ExcluirAsync(estadio.Id);

        Assert.Equal(ExclusaoResult.Conflito, resultado);
        Assert.Single(estadios.Estadios);
    }
}
