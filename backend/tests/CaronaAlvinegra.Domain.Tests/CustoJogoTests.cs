using CaronaAlvinegra.Domain.Entities;
using CaronaAlvinegra.Domain.Exceptions;

namespace CaronaAlvinegra.Domain.Tests;

public class CustoJogoTests
{
    [Fact]
    public void Construtor_AplicaTrimNoNome()
    {
        var custo = new CustoJogo(Guid.NewGuid(), "  Pedágio  ", 42m);

        Assert.Equal("Pedágio", custo.Nome);
        Assert.Equal(42m, custo.Valor);
        Assert.NotEqual(Guid.Empty, custo.Id);
    }

    [Fact]
    public void Construtor_ArredondaValorParaDuasCasas()
    {
        var custo = new CustoJogo(Guid.NewGuid(), "Pedágio", 10.005m);

        Assert.Equal(10.01m, custo.Valor);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Construtor_NomeVazio_LancaNomeObrigatorio(string nome)
    {
        var ex = Assert.Throws<DomainException>(() => new CustoJogo(Guid.NewGuid(), nome, 42m));

        Assert.Equal("Nome do custo é obrigatório.", ex.Message);
    }

    [Fact]
    public void Construtor_NomeCom101Caracteres_LancaMensagemExata()
    {
        var nome = new string('a', 101);

        var ex = Assert.Throws<DomainException>(() => new CustoJogo(Guid.NewGuid(), nome, 42m));

        Assert.Equal("Nome do custo deve ter no máximo 100 caracteres.", ex.Message);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(-0.01)]
    public void Construtor_ValorNaoPositivo_LancaValorObrigatorio(decimal valor)
    {
        var ex = Assert.Throws<DomainException>(() => new CustoJogo(Guid.NewGuid(), "Pedágio", valor));

        Assert.Equal("Valor do custo deve ser maior que zero.", ex.Message);
    }

    [Fact]
    public void Construtor_JogoVazio_LancaJogoObrigatorio()
    {
        var ex = Assert.Throws<DomainException>(() => new CustoJogo(Guid.Empty, "Pedágio", 42m));

        Assert.Equal("Jogo é obrigatório.", ex.Message);
    }

    [Fact]
    public void Atualizar_AlteraNomeEValor()
    {
        var custo = new CustoJogo(Guid.NewGuid(), "Pedágio", 42m);

        custo.Atualizar("  Combustível  ", 150m);

        Assert.Equal("Combustível", custo.Nome);
        Assert.Equal(150m, custo.Valor);
    }

    [Fact]
    public void Atualizar_ValorInvalido_LancaENaoAlteraNomeNemValor()
    {
        var custo = new CustoJogo(Guid.NewGuid(), "Pedágio", 42m);

        var ex = Assert.Throws<DomainException>(() => custo.Atualizar("Combustível", 0m));

        Assert.Equal("Valor do custo deve ser maior que zero.", ex.Message);
        Assert.Equal("Pedágio", custo.Nome);
        Assert.Equal(42m, custo.Valor);
    }

    [Fact]
    public void Atualizar_NomeInvalido_LancaENaoAlteraNomeNemValor()
    {
        var custo = new CustoJogo(Guid.NewGuid(), "Pedágio", 42m);

        var ex = Assert.Throws<DomainException>(() => custo.Atualizar("   ", 150m));

        Assert.Equal("Nome do custo é obrigatório.", ex.Message);
        Assert.Equal("Pedágio", custo.Nome);
        Assert.Equal(42m, custo.Valor);
    }
}
