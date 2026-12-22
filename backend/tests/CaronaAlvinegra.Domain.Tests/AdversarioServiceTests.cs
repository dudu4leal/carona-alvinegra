using CaronaAlvinegra.Application.Dtos;
using CaronaAlvinegra.Application.Services;
using CaronaAlvinegra.Domain.Entities;
using CaronaAlvinegra.Domain.Exceptions;

namespace CaronaAlvinegra.Domain.Tests;

public class AdversarioServiceTests
{
    private const string LogoPngBase64 =
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII=";

    private static (
        AdversarioService Service,
        FakeAdversarioRepository Adversarios,
        FakeJogoRepository Jogos) CriarServico()
    {
        var adversarios = new FakeAdversarioRepository();
        var jogos = new FakeJogoRepository();

        return (new AdversarioService(adversarios, jogos), adversarios, jogos);
    }

    private static Jogo CriarJogoComAdversario(
        FakeJogoRepository jogos, Adversario adversario)
    {
        var jogo = new Jogo(
            new Competicao("Brasileirão 2026", "BR-26"),
            adversario,
            EstadioDeTeste.Criar(),
            new DateTime(2026, 10, 7),
            new TimeOnly(17, 0),
            "Praça 14 bis");

        jogos.Jogos.Add(jogo);
        return jogo;
    }

    [Fact]
    public async Task CriarAsync_PersisteAdversario()
    {
        var (service, adversarios, _) = CriarServico();

        var response = await service.CriarAsync(new AdversarioRequest("  Vasco  "));

        Assert.Single(adversarios.Adversarios);
        Assert.Equal("Vasco", response.Nome);
        Assert.NotEqual(Guid.Empty, response.Id);
    }

    [Fact]
    public async Task CriarAsync_NomeDuplicado_LancaDomainException()
    {
        var (service, adversarios, _) = CriarServico();
        adversarios.Adversarios.Add(new Adversario("Vasco"));

        var ex = await Assert.ThrowsAsync<DomainException>(() =>
            service.CriarAsync(new AdversarioRequest("vasco")));

        Assert.Contains("Já existe um adversário", ex.Message);
    }

    [Fact]
    public async Task AtualizarAsync_Renomeia()
    {
        var (service, adversarios, _) = CriarServico();
        var adversario = new Adversario("Vasco");
        adversarios.Adversarios.Add(adversario);

        var response = await service.AtualizarAsync(adversario.Id, new AdversarioRequest("Vasco da Gama"));

        Assert.NotNull(response);
        Assert.Equal("Vasco da Gama", response!.Nome);
    }

    [Fact]
    public async Task AtualizarAsync_Inexistente_RetornaNull()
    {
        var (service, _, _) = CriarServico();

        Assert.Null(await service.AtualizarAsync(Guid.NewGuid(), new AdversarioRequest("Vasco")));
    }

    [Fact]
    public async Task AtualizarAsync_MesmoNome_NaoEhDuplicidade()
    {
        var (service, adversarios, _) = CriarServico();
        var adversario = new Adversario("Vasco");
        adversarios.Adversarios.Add(adversario);

        var response = await service.AtualizarAsync(adversario.Id, new AdversarioRequest("Vasco"));

        Assert.NotNull(response);
        Assert.Equal("Vasco", response!.Nome);
    }

    [Fact]
    public async Task DefinirLogoAsync_DefineLogo()
    {
        var (service, adversarios, _) = CriarServico();
        var adversario = new Adversario("Vasco");
        adversarios.Adversarios.Add(adversario);

        var response = await service.DefinirLogoAsync(
            adversario.Id, new AdversarioLogoRequest($"data:image/png;base64,{LogoPngBase64}"));

        Assert.NotNull(response);
        Assert.StartsWith("data:image/png;base64,", response!.Logo);
    }

    [Fact]
    public async Task DefinirLogoAsync_Inexistente_RetornaNull()
    {
        var (service, _, _) = CriarServico();

        Assert.Null(await service.DefinirLogoAsync(
            Guid.NewGuid(), new AdversarioLogoRequest($"data:image/png;base64,{LogoPngBase64}")));
    }

    [Fact]
    public async Task DefinirLogoAsync_FormatoInvalido_LancaDomainException()
    {
        var (service, adversarios, _) = CriarServico();
        var adversario = new Adversario("Vasco");
        adversarios.Adversarios.Add(adversario);

        var ex = await Assert.ThrowsAsync<DomainException>(() =>
            service.DefinirLogoAsync(adversario.Id, new AdversarioLogoRequest("nao-e-data-url")));

        Assert.Contains("Logo inválida", ex.Message);
    }

    [Fact]
    public async Task DefinirLogoAsync_TipoNaoPermitido_LancaDomainException()
    {
        var (service, adversarios, _) = CriarServico();
        var adversario = new Adversario("Vasco");
        adversarios.Adversarios.Add(adversario);

        var ex = await Assert.ThrowsAsync<DomainException>(() =>
            service.DefinirLogoAsync(
                adversario.Id, new AdversarioLogoRequest($"data:image/gif;base64,{LogoPngBase64}")));

        Assert.Contains("Tipo de logo não permitido", ex.Message);
    }

    [Fact]
    public async Task DefinirLogoAsync_MuitoGrande_LancaDomainException()
    {
        var (service, adversarios, _) = CriarServico();
        var adversario = new Adversario("Vasco");
        adversarios.Adversarios.Add(adversario);
        var grande = Convert.ToBase64String(new byte[512 * 1024 + 1]);

        var ex = await Assert.ThrowsAsync<DomainException>(() =>
            service.DefinirLogoAsync(
                adversario.Id, new AdversarioLogoRequest($"data:image/png;base64,{grande}")));

        Assert.Contains("no máximo 512 KB", ex.Message);
    }

    [Fact]
    public async Task RemoverLogoAsync_RemoveLogo()
    {
        var (service, adversarios, _) = CriarServico();
        var adversario = new Adversario("Vasco");
        adversario.DefinirLogo(new byte[] { 1, 2, 3 }, "image/png");
        adversarios.Adversarios.Add(adversario);

        var response = await service.RemoverLogoAsync(adversario.Id);

        Assert.NotNull(response);
        Assert.Null(response!.Logo);
        Assert.Null(adversario.Logo);
    }

    [Fact]
    public async Task RemoverLogoAsync_Inexistente_RetornaNull()
    {
        var (service, _, _) = CriarServico();

        Assert.Null(await service.RemoverLogoAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task ExcluirAsync_Ok()
    {
        var (service, adversarios, _) = CriarServico();
        var adversario = new Adversario("Vasco");
        adversarios.Adversarios.Add(adversario);

        var resultado = await service.ExcluirAsync(adversario.Id);

        Assert.Equal(ExclusaoResult.Ok, resultado);
        Assert.Empty(adversarios.Adversarios);
    }

    [Fact]
    public async Task ExcluirAsync_NotFound()
    {
        var (service, _, _) = CriarServico();

        Assert.Equal(ExclusaoResult.NotFound, await service.ExcluirAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task ExcluirAsync_Conflito()
    {
        var (service, adversarios, jogos) = CriarServico();
        var adversario = new Adversario("Vasco");
        adversarios.Adversarios.Add(adversario);
        CriarJogoComAdversario(jogos, adversario);

        var resultado = await service.ExcluirAsync(adversario.Id);

        Assert.Equal(ExclusaoResult.Conflito, resultado);
        Assert.Single(adversarios.Adversarios);
    }
}
