using CaronaAlvinegra.Domain.Entities;
using CaronaAlvinegra.Domain.Exceptions;

namespace CaronaAlvinegra.Domain.Tests;

public class JogoValoresFinanceirosTests
{
    private static readonly Competicao Competicao = new("Brasileirão 2026", "BR-26");
    private static readonly Adversario Adversario = new("Vasco");
    private static readonly Estadio Estadio = EstadioDeTeste.Criar();
    private static readonly DateTime Data = new(2026, 10, 7);
    private static readonly TimeOnly Hora = new(17, 0);

    [Fact]
    public void Construtor_ComOsTresValores_GravaOSnapshot()
    {
        var jogo = new Jogo(Competicao, Adversario, Estadio, Data, Hora, "Praça 14 bis", 70m, 900m, 500m);

        Assert.Equal(70m, jogo.ValorParticipante);
        Assert.Equal(900m, jogo.ValorVan);
        Assert.Equal(500m, jogo.ValorSpin);
    }

    [Fact]
    public void Construtor_SemValores_DeixaOsTresNulos()
    {
        var jogo = new Jogo(Competicao, Adversario, Estadio, Data, Hora, "Praça 14 bis");

        Assert.Null(jogo.ValorParticipante);
        Assert.Null(jogo.ValorVan);
        Assert.Null(jogo.ValorSpin);
    }

    [Theory]
    [InlineData(70d, null, null)]
    [InlineData(70d, 900d, null)]
    [InlineData(null, 900d, 500d)]
    public void Construtor_ComValoresParciais_LancaMensagemExata(
        double? valorParticipante, double? valorVan, double? valorSpin)
    {
        var ex = Assert.Throws<DomainException>(() =>
            new Jogo(
                Competicao,
                Adversario,
                Estadio,
                Data,
                Hora,
                "Praça 14 bis",
                (decimal?)valorParticipante,
                (decimal?)valorVan,
                (decimal?)valorSpin));

        Assert.Equal("Valores financeiros do jogo devem ser informados por completo.", ex.Message);
    }

    [Fact]
    public void Construtor_ComValorNaoPositivo_LancaMensagemDoParametro()
    {
        var ex = Assert.Throws<DomainException>(() =>
            new Jogo(Competicao, Adversario, Estadio, Data, Hora, "Praça 14 bis", 65m, 0m, 460m));

        Assert.Equal("Custo da van deve ser maior que zero.", ex.Message);
    }

    [Fact]
    public void Atualizar_PreservaOSnapshot()
    {
        var jogo = new Jogo(Competicao, Adversario, Estadio, Data, Hora, "Praça 14 bis", 70m, 900m, 500m);
        var outroAdversario = new Adversario("Flamengo");
        var outroEstadio = EstadioDeTeste.Criar("Engenhão", "Rio de Janeiro");

        jogo.Atualizar(Competicao, outroAdversario, outroEstadio, Data, Hora, "Praça 14 bis");

        Assert.Equal(70m, jogo.ValorParticipante);
        Assert.Equal(900m, jogo.ValorVan);
        Assert.Equal(500m, jogo.ValorSpin);
        Assert.Equal(outroAdversario.Id, jogo.AdversarioId);
    }
}
