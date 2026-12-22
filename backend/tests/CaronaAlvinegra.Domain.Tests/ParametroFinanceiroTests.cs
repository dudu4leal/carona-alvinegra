using CaronaAlvinegra.Domain.Entities;
using CaronaAlvinegra.Domain.Exceptions;

namespace CaronaAlvinegra.Domain.Tests;

public class ParametroFinanceiroTests
{
    [Fact]
    public void Padrao_DevolveOsTresDefaults()
    {
        var padrao = ParametroFinanceiro.Padrao();

        Assert.Equal(65m, padrao.ValorParticipante);
        Assert.Equal(800m, padrao.ValorVan);
        Assert.Equal(460m, padrao.ValorSpin);
        Assert.NotEqual(Guid.Empty, padrao.Id);
    }

    [Fact]
    public void Padrao_DevolveInstanciasDistintas()
    {
        var primeiro = ParametroFinanceiro.Padrao();
        var segundo = ParametroFinanceiro.Padrao();

        Assert.NotSame(primeiro, segundo);
        Assert.NotEqual(primeiro.Id, segundo.Id);
    }

    [Fact]
    public void Construtor_ArredondaOsTresValoresParaDuasCasas()
    {
        var parametro = new ParametroFinanceiro(65.005m, 800.004m, 460.005m);

        Assert.Equal(65.01m, parametro.ValorParticipante);
        Assert.Equal(800m, parametro.ValorVan);
        Assert.Equal(460.01m, parametro.ValorSpin);
    }

    [Fact]
    public void Construtor_ValorParticipanteNaoPositivo_LancaMensagemExata()
    {
        var ex = Assert.Throws<DomainException>(() => new ParametroFinanceiro(0m, 800m, 460m));

        Assert.Equal("Valor do participante deve ser maior que zero.", ex.Message);
    }

    [Fact]
    public void Construtor_CustoVanNaoPositivo_LancaMensagemExata()
    {
        var ex = Assert.Throws<DomainException>(() => new ParametroFinanceiro(65m, -1m, 460m));

        Assert.Equal("Custo da van deve ser maior que zero.", ex.Message);
    }

    [Fact]
    public void Construtor_CustoSpinNaoPositivo_LancaMensagemExata()
    {
        var ex = Assert.Throws<DomainException>(() => new ParametroFinanceiro(65m, 800m, 0m));

        Assert.Equal("Custo do spin deve ser maior que zero.", ex.Message);
    }

    [Fact]
    public void Atualizar_AlteraOsTresValores()
    {
        var parametro = ParametroFinanceiro.Padrao();

        parametro.Atualizar(70m, 900m, 500m);

        Assert.Equal(70m, parametro.ValorParticipante);
        Assert.Equal(900m, parametro.ValorVan);
        Assert.Equal(500m, parametro.ValorSpin);
    }

    [Fact]
    public void Atualizar_ValorInvalido_LancaENaoAlteraNada()
    {
        var parametro = ParametroFinanceiro.Padrao();

        var ex = Assert.Throws<DomainException>(() => parametro.Atualizar(70m, 900m, 0m));

        Assert.Equal("Custo do spin deve ser maior que zero.", ex.Message);
        Assert.Equal(65m, parametro.ValorParticipante);
        Assert.Equal(800m, parametro.ValorVan);
        Assert.Equal(460m, parametro.ValorSpin);
    }
}
