using CaronaAlvinegra.Domain.Entities;
using CaronaAlvinegra.Domain.Exceptions;

namespace CaronaAlvinegra.Domain.Tests;

public class EstadioTests
{
    [Fact]
    public void Construtor_AplicaTrimEmNomeECidade()
    {
        var estadio = new Estadio("  Maracanã  ", "  Rio de Janeiro  ");

        Assert.Equal("Maracanã", estadio.Nome);
        Assert.Equal("Rio de Janeiro", estadio.Cidade);
        Assert.NotEqual(Guid.Empty, estadio.Id);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Construtor_NomeVazio_LancaNomeObrigatorio(string nome)
    {
        var ex = Assert.Throws<DomainException>(() => new Estadio(nome, "Rio de Janeiro"));

        Assert.Equal("Nome do estádio é obrigatório.", ex.Message);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Construtor_CidadeVazia_LancaCidadeObrigatoria(string cidade)
    {
        var ex = Assert.Throws<DomainException>(() => new Estadio("Maracanã", cidade));

        Assert.Equal("Cidade do estádio é obrigatória.", ex.Message);
    }

    [Fact]
    public void Atualizar_AlteraNomeECidade()
    {
        var estadio = new Estadio("Maracanã", "Rio de Janeiro");

        estadio.Atualizar("  Engenhão  ", "  Rio de Janeiro  ");

        Assert.Equal("Engenhão", estadio.Nome);
        Assert.Equal("Rio de Janeiro", estadio.Cidade);
    }

    [Fact]
    public void Atualizar_CidadeInvalida_LancaENaoAlteraNenhumCampo()
    {
        var estadio = new Estadio("Maracanã", "Rio de Janeiro");

        var ex = Assert.Throws<DomainException>(() =>
            estadio.Atualizar("Engenhão", "   "));

        Assert.Equal("Cidade do estádio é obrigatória.", ex.Message);
        Assert.Equal("Maracanã", estadio.Nome);
        Assert.Equal("Rio de Janeiro", estadio.Cidade);
    }
}
