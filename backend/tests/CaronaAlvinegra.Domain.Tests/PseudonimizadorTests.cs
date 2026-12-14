using CaronaAlvinegra.Application.Services;

namespace CaronaAlvinegra.Domain.Tests;

public class PseudonimizadorTests
{
    private static MapaPseudonimos CriarMapa() =>
        new Pseudonimizador().Criar(
            new[]
            {
                new EntidadePseudonimizada(Guid.NewGuid(), "Bia"),
                new EntidadePseudonimizada(Guid.NewGuid(), "Ana")
            },
            new[]
            {
                new EntidadePseudonimizada(Guid.NewGuid(), "Grupo B"),
                new EntidadePseudonimizada(Guid.NewGuid(), "Grupo A")
            });

    [Fact]
    public void Criar_RotulosDeterministicosPorNome()
    {
        var ana = new EntidadePseudonimizada(Guid.NewGuid(), "Ana");
        var bia = new EntidadePseudonimizada(Guid.NewGuid(), "Bia");
        var grupoA = new EntidadePseudonimizada(Guid.NewGuid(), "Grupo A");
        var grupoB = new EntidadePseudonimizada(Guid.NewGuid(), "Grupo B");

        var mapa = new Pseudonimizador().Criar(
            new[] { bia, ana },
            new[] { grupoB, grupoA });

        Assert.Equal("P1", mapa.RotularPessoa(ana.Id));
        Assert.Equal("P2", mapa.RotularPessoa(bia.Id));
        Assert.Equal("G1", mapa.RotularGrupo(grupoA.Id));
        Assert.Equal("G2", mapa.RotularGrupo(grupoB.Id));

        var desconhecido = Guid.NewGuid();
        Assert.Equal(desconhecido.ToString(), mapa.RotularPessoa(desconhecido));
        Assert.Null(mapa.RotularGrupo(null));
        Assert.Null(mapa.RotularGrupo(desconhecido));

        Assert.True(mapa.TentarResolverPessoa("p1", out var resolvido));
        Assert.Equal(ana.Id, resolvido);
        Assert.False(mapa.TentarResolverPessoa("P99", out _));
    }

    [Fact]
    public void Restaurar_SubstituiRotulosConhecidos()
    {
        var mapa = CriarMapa();

        Assert.Equal("Ana (Grupo A)", mapa.Restaurar("P1 (G1)"));
        Assert.Equal("Bia", mapa.Restaurar("p2"));
    }

    [Fact]
    public void Restaurar_MantemRotuloDesconhecido()
    {
        var mapa = CriarMapa();

        Assert.Equal("P99 não existe.", mapa.Restaurar("P99 não existe."));
    }

    [Fact]
    public void Pseudonimizar_SubstituiNomesReaisPorRotulos()
    {
        var mapa = new Pseudonimizador().Criar(
            new[] { new EntidadePseudonimizada(Guid.NewGuid(), "João") },
            new[] { new EntidadePseudonimizada(Guid.NewGuid(), "Família Silva") });

        Assert.Equal("Fala com P1 e P1, G1.", mapa.Pseudonimizar("Fala com João e joão, Família Silva."));
        Assert.Equal("Joãozinho", mapa.Pseudonimizar("Joãozinho"));
    }
}
