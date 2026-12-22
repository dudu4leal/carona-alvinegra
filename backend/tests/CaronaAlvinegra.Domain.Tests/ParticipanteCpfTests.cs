using CaronaAlvinegra.Domain.Entities;
using CaronaAlvinegra.Domain.Enums;
using CaronaAlvinegra.Domain.Exceptions;

namespace CaronaAlvinegra.Domain.Tests;

public class ParticipanteCpfTests
{
    [Theory]
    [InlineData("52998224725")]
    [InlineData("12345678909")]
    [InlineData("11144477735")]
    [InlineData("39053344705")]
    public void Construtor_CpfValido_GuardaOsOnzeDigitos(string cpf)
    {
        var participante = new Participante("Jones", "24999999999", cpf, Rota.Quitandinha);

        Assert.Equal(cpf, participante.Cpf);
    }

    [Fact]
    public void Construtor_CpfComMascara_NormalizaParaDigitos()
    {
        var participante = new Participante("Jones", "24999999999", "529.982.247-25", Rota.Quitandinha);

        Assert.Equal("52998224725", participante.Cpf);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("..-")]
    [InlineData("abc")]
    public void Construtor_CpfVazioOuSemDigitos_LancaCpfObrigatorio(string? cpf)
    {
        var ex = Assert.Throws<DomainException>(() =>
            new Participante("Jones", "24999999999", cpf, Rota.Quitandinha));

        Assert.Equal("CPF é obrigatório.", ex.Message);
    }

    [Theory]
    [InlineData("52998224724")]
    [InlineData("52998224715")]
    [InlineData("11111111111")]
    [InlineData("5299822472")]
    [InlineData("529982247250")]
    [InlineData("529.982.247-2x")]
    public void Construtor_CpfInvalido_LancaCpfInvalido(string cpf)
    {
        var ex = Assert.Throws<DomainException>(() =>
            new Participante("Jones", "24999999999", cpf, Rota.Quitandinha));

        Assert.Equal("CPF inválido.", ex.Message);
    }

    [Fact]
    public void Atualizar_CpfInvalido_LancaENaoAlteraNenhumCampo()
    {
        var participante = new Participante("Jones", "24999999999", "52998224725", Rota.Quitandinha);

        var ex = Assert.Throws<DomainException>(() =>
            participante.Atualizar("Outro Nome", "24988887777", "52998224724", Rota.Bingen, null));

        Assert.Equal("CPF inválido.", ex.Message);
        Assert.Equal("Jones", participante.Nome);
        Assert.Equal("24999999999", participante.WhatsApp);
        Assert.Equal("52998224725", participante.Cpf);
        Assert.Equal(Rota.Quitandinha, participante.Rota);
    }
}
