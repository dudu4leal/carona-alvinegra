using CaronaAlvinegra.Domain.Entities;
using CaronaAlvinegra.Domain.Exceptions;

namespace CaronaAlvinegra.Domain.Tests;

public class AdversarioCompeticaoTests
{
    [Fact]
    public void Adversario_RejeitaNomeVazio()
    {
        Assert.Throws<DomainException>(() => new Adversario("   "));
    }

    [Fact]
    public void Adversario_AplicaTrimNoNome()
    {
        var adversario = new Adversario("  Vasco  ");

        Assert.Equal("Vasco", adversario.Nome);
    }

    [Fact]
    public void Adversario_DefinirERemoverLogo()
    {
        var adversario = new Adversario("Vasco");
        var bytes = new byte[] { 1, 2, 3 };

        adversario.DefinirLogo(bytes, "image/png");

        Assert.Equal(bytes, adversario.Logo);
        Assert.Equal("image/png", adversario.LogoContentType);

        adversario.RemoverLogo();

        Assert.Null(adversario.Logo);
        Assert.Null(adversario.LogoContentType);
    }

    [Fact]
    public void Competicao_RejeitaNomeVazio()
    {
        Assert.Throws<DomainException>(() => new Competicao(" ", "BR-26"));
    }

    [Fact]
    public void Competicao_RejeitaCodigoVazio()
    {
        Assert.Throws<DomainException>(() => new Competicao("Brasileirão 2026", " "));
    }

    [Fact]
    public void Jogo_RejeitaPontoEmbarqueVazio()
    {
        var competicao = new Competicao("Brasileirão 2026", "BR-26");
        var adversario = new Adversario("Vasco");

        Assert.Throws<DomainException>(() =>
            new Jogo(competicao, adversario, EstadioDeTeste.Criar(), new DateTime(2026, 10, 20), new TimeOnly(18, 30), " "));
    }
}
