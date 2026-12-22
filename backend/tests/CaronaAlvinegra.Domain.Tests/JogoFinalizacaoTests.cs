using CaronaAlvinegra.Domain.Entities;
using CaronaAlvinegra.Domain.Exceptions;

namespace CaronaAlvinegra.Domain.Tests;

public class JogoFinalizacaoTests
{
    private static Jogo CriarJogo() =>
        new(
            new Competicao("Brasileirão 2026", "BR-26"),
            new Adversario("Vasco"),
            EstadioDeTeste.Criar(),
            new DateTime(2026, 10, 7, 0, 0, 0, DateTimeKind.Utc),
            new TimeOnly(17, 0),
            "Praça 14 bis");

    [Theory]
    [InlineData(DateTimeKind.Unspecified)]
    [InlineData(DateTimeKind.Local)]
    public void Finalizar_DataNaoUtc_LancaDomainException(DateTimeKind kind)
    {
        var jogo = CriarJogo();
        var data = DateTime.SpecifyKind(new DateTime(2026, 10, 7, 15, 0, 0), kind);

        var ex = Assert.Throws<DomainException>(() => jogo.Finalizar(data));

        Assert.Equal("A data de finalização deve ser UTC.", ex.Message);
        Assert.False(jogo.Finalizado);
        Assert.Null(jogo.FinalizadoEm);
    }

    [Fact]
    public void Finalizar_Utc_MarcaFinalizadoEFinalizadoEm()
    {
        var jogo = CriarJogo();
        var momento = new DateTime(2026, 10, 7, 15, 0, 0, DateTimeKind.Utc);

        jogo.Finalizar(momento);

        Assert.True(jogo.Finalizado);
        Assert.Equal(momento, jogo.FinalizadoEm);
    }

    [Fact]
    public void Finalizar_DuasVezes_MantemPrimeiroFinalizadoEm()
    {
        var jogo = CriarJogo();
        var primeiro = new DateTime(2026, 10, 7, 15, 0, 0, DateTimeKind.Utc);

        jogo.Finalizar(primeiro);
        jogo.Finalizar(primeiro.AddHours(3));

        Assert.Equal(primeiro, jogo.FinalizadoEm);
    }

    [Fact]
    public void GarantirAberto_JogoFinalizado_LancaDomainException()
    {
        var jogo = CriarJogo();
        jogo.Finalizar(new DateTime(2026, 10, 7, 15, 0, 0, DateTimeKind.Utc));

        var ex = Assert.Throws<DomainException>(() => jogo.GarantirAberto());

        Assert.Equal("Jogo finalizado. Não é possível alterar.", ex.Message);
    }

    [Fact]
    public void GarantirAberto_JogoAberto_NaoLanca()
    {
        var jogo = CriarJogo();

        jogo.GarantirAberto();

        Assert.False(jogo.Finalizado);
    }

    [Fact]
    public void Atualizar_JogoFinalizado_LancaENaoAlteraNenhumCampo()
    {
        var jogo = CriarJogo();
        jogo.Finalizar(new DateTime(2026, 10, 7, 15, 0, 0, DateTimeKind.Utc));
        var competicaoOriginal = jogo.Competicao.Nome;
        var adversarioOriginal = jogo.Adversario.Nome;
        var dataOriginal = jogo.Data;
        var horarioOriginal = jogo.HorarioSaida;
        var embarqueOriginal = jogo.PontoEmbarque;

        var ex = Assert.Throws<DomainException>(() => jogo.Atualizar(
            new Competicao("Copa do Brasil", "CB-26"),
            new Adversario("Flamengo"),
            EstadioDeTeste.Criar("Engenhão", "Rio de Janeiro"),
            new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc),
            new TimeOnly(18, 0),
            "Praça da Liberdade"));

        Assert.Equal("Jogo finalizado. Não é possível alterar.", ex.Message);
        Assert.Equal(competicaoOriginal, jogo.Competicao.Nome);
        Assert.Equal(adversarioOriginal, jogo.Adversario.Nome);
        Assert.Equal(dataOriginal, jogo.Data);
        Assert.Equal(horarioOriginal, jogo.HorarioSaida);
        Assert.Equal(embarqueOriginal, jogo.PontoEmbarque);
    }
}
