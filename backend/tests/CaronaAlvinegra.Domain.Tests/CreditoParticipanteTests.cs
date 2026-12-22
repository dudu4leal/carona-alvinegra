using CaronaAlvinegra.Domain.Entities;
using CaronaAlvinegra.Domain.Exceptions;

namespace CaronaAlvinegra.Domain.Tests;

public class CreditoParticipanteTests
{
    private static readonly DateTime CriadoEm = new(2026, 12, 20, 15, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Construtor_GravaCamposEDisponivel()
    {
        var participanteId = Guid.NewGuid();
        var jogoId = Guid.NewGuid();

        var credito = new CreditoParticipante(participanteId, jogoId, CriadoEm);

        Assert.NotEqual(Guid.Empty, credito.Id);
        Assert.Equal(participanteId, credito.ParticipanteId);
        Assert.Equal(jogoId, credito.JogoOrigemId);
        Assert.Null(credito.JogoUsoId);
        Assert.Equal(CriadoEm, credito.CriadoEm);
        Assert.True(credito.Disponivel);
    }

    [Fact]
    public void Construtor_ParticipanteVazio_LancaParticipanteObrigatorio()
    {
        var erro = Assert.Throws<DomainException>(() =>
            new CreditoParticipante(Guid.Empty, Guid.NewGuid(), CriadoEm));

        Assert.Equal("Participante é obrigatório.", erro.Message);
    }

    [Fact]
    public void Construtor_JogoVazio_LancaJogoObrigatorio()
    {
        var erro = Assert.Throws<DomainException>(() =>
            new CreditoParticipante(Guid.NewGuid(), Guid.Empty, CriadoEm));

        Assert.Equal("Jogo é obrigatório.", erro.Message);
    }

    [Fact]
    public void Construtor_DataNaoUtc_LancaDataUtc()
    {
        var local = new DateTime(2026, 12, 20, 15, 0, 0, DateTimeKind.Local);

        var erro = Assert.Throws<DomainException>(() =>
            new CreditoParticipante(Guid.NewGuid(), Guid.NewGuid(), local));

        Assert.Equal("A data do crédito deve ser UTC.", erro.Message);
    }

    [Fact]
    public void Usar_GravaJogoUsoEDeixaDeFicarDisponivel()
    {
        var credito = new CreditoParticipante(Guid.NewGuid(), Guid.NewGuid(), CriadoEm);
        var jogoUso = Guid.NewGuid();

        credito.Usar(jogoUso);

        Assert.Equal(jogoUso, credito.JogoUsoId);
        Assert.False(credito.Disponivel);
    }

    [Fact]
    public void Usar_JaUtilizado_LancaCreditoJaUtilizado()
    {
        var credito = new CreditoParticipante(Guid.NewGuid(), Guid.NewGuid(), CriadoEm);
        credito.Usar(Guid.NewGuid());

        var erro = Assert.Throws<DomainException>(() => credito.Usar(Guid.NewGuid()));

        Assert.Equal("Crédito já utilizado.", erro.Message);
    }

    [Fact]
    public void Usar_JogoVazio_LancaJogoObrigatorio()
    {
        var credito = new CreditoParticipante(Guid.NewGuid(), Guid.NewGuid(), CriadoEm);

        var erro = Assert.Throws<DomainException>(() => credito.Usar(Guid.Empty));

        Assert.Equal("Jogo é obrigatório.", erro.Message);
        Assert.True(credito.Disponivel);
    }

    [Fact]
    public void Liberar_VoltaADisponivel()
    {
        var credito = new CreditoParticipante(Guid.NewGuid(), Guid.NewGuid(), CriadoEm);
        credito.Usar(Guid.NewGuid());

        credito.Liberar();

        Assert.Null(credito.JogoUsoId);
        Assert.True(credito.Disponivel);
    }

    [Fact]
    public void Liberar_JaDisponivel_Idempotente()
    {
        var credito = new CreditoParticipante(Guid.NewGuid(), Guid.NewGuid(), CriadoEm);

        credito.Liberar();
        credito.Liberar();

        Assert.Null(credito.JogoUsoId);
        Assert.True(credito.Disponivel);
    }
}
