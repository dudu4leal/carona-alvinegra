using CaronaAlvinegra.Domain.Entities;
using CaronaAlvinegra.Domain.Enums;
using CaronaAlvinegra.Domain.Services;

namespace CaronaAlvinegra.Domain.Tests;

public class AlocadorTests
{
    private static readonly Guid JogoId = Guid.NewGuid();

    private static UnidadeAlocacao Unidade(int quantidade, Rota rota = Rota.Quitandinha)
    {
        var ids = Enumerable.Range(0, quantidade).Select(_ => Guid.NewGuid()).ToList();
        return new UnidadeAlocacao(null, ids, rota);
    }

    private static UnidadeAlocacao Grupo(int quantidade, Rota rota = Rota.Quitandinha)
    {
        var ids = Enumerable.Range(0, quantidade).Select(_ => Guid.NewGuid()).ToList();
        return new UnidadeAlocacao(Guid.NewGuid(), ids, rota);
    }

    private static Alocacao Alocar(
        IReadOnlyList<UnidadeAlocacao> unidades,
        IReadOnlyList<Guid>? espera = null) =>
        new Alocador().Alocar(JogoId, Rota.Quitandinha, unidades, espera ?? Array.Empty<Guid>());

    [Fact]
    public void Alocar_UnidadeDeQuinze_CriaUmaVanCheia()
    {
        var grupo = Grupo(15);

        var alocacao = Alocar(new[] { grupo });

        var van = Assert.Single(alocacao.Vans);
        Assert.Equal(15, van.Ocupacao);
        Assert.All(grupo.ParticipanteIds, id => Assert.Contains(id, van.ParticipanteIds));
        Assert.Null(alocacao.Spin);
        Assert.Empty(alocacao.ParticipantesEscalados);
    }

    [Fact]
    public void Alocar_OitoESete_CriaUmaVan()
    {
        var alocacao = Alocar(new[] { Grupo(8), Grupo(7) });

        var van = Assert.Single(alocacao.Vans);
        Assert.Equal(15, van.Ocupacao);
        Assert.Null(alocacao.Spin);
        Assert.Empty(alocacao.ParticipantesEscalados);
        Assert.All(alocacao.Vans, v => Assert.True(v.Ocupacao <= Van.Capacidade));
    }

    [Fact]
    public void Alocar_OitoSeisSeis_CriaVanESpin()
    {
        var alocacao = Alocar(new[] { Grupo(8), Grupo(6), Grupo(6) });

        var van = Assert.Single(alocacao.Vans);
        Assert.Equal(14, van.Ocupacao);
        Assert.NotNull(alocacao.Spin);
        Assert.Equal(6, alocacao.Spin!.Ocupacao);
        Assert.Empty(alocacao.ParticipantesEscalados);
    }

    [Fact]
    public void Alocar_OitoOitoSeis_CriaVanEEscalaOito()
    {
        var alocacao = Alocar(new[] { Grupo(8), Grupo(8), Grupo(6) });

        var van = Assert.Single(alocacao.Vans);
        Assert.Equal(14, van.Ocupacao);
        Assert.Null(alocacao.Spin);
        Assert.Equal(8, alocacao.ParticipantesEscalados.Count);
    }

    [Fact]
    public void Alocar_SeisSolos_CriaSpin()
    {
        var unidades = Enumerable.Range(0, 6).Select(_ => Unidade(1)).ToList();

        var alocacao = Alocar(unidades);

        Assert.Empty(alocacao.Vans);
        Assert.NotNull(alocacao.Spin);
        Assert.Equal(6, alocacao.Spin!.Ocupacao);
        Assert.Empty(alocacao.ParticipantesEscalados);
    }

    [Fact]
    public void Alocar_SeteSolos_EscalaTodos()
    {
        var unidades = Enumerable.Range(0, 7).Select(_ => Unidade(1)).ToList();
        var esperados = unidades.SelectMany(u => u.ParticipanteIds).ToList();

        var alocacao = Alocar(unidades);

        Assert.Empty(alocacao.Vans);
        Assert.Null(alocacao.Spin);
        Assert.Equal(esperados.OrderBy(id => id), alocacao.ParticipantesEscalados.OrderBy(id => id));
    }

    [Fact]
    public void Alocar_GrupoTresMaisNoveSolos_CriaVanDeDoze()
    {
        var grupo = Grupo(3);
        var solos = Enumerable.Range(0, 9).Select(_ => Unidade(1)).ToList();

        var alocacao = Alocar(new[] { grupo }.Concat(solos).ToList());

        var van = Assert.Single(alocacao.Vans);
        Assert.Equal(12, van.Ocupacao);
        Assert.Empty(alocacao.ParticipantesEscalados);
    }

    [Fact]
    public void Alocar_SeisComEsperaSeis_PromoveVan()
    {
        var seis = Grupo(6);
        var espera = Enumerable.Range(0, 6).Select(_ => Guid.NewGuid()).ToList();

        var alocacao = Alocar(new[] { seis }, espera);

        var van = Assert.Single(alocacao.Vans);
        Assert.Equal(12, van.Ocupacao);
        Assert.Null(alocacao.Spin);
        Assert.All(seis.ParticipanteIds, id => Assert.Contains(id, van.ParticipanteIds));
        Assert.All(espera, id => Assert.Contains(id, van.ParticipanteIds));
    }

    [Fact]
    public void Alocar_SeisComEsperaCinco_MantemSpin()
    {
        var seis = Grupo(6);
        var espera = Enumerable.Range(0, 5).Select(_ => Guid.NewGuid()).ToList();

        var alocacao = Alocar(new[] { seis }, espera);

        Assert.Empty(alocacao.Vans);
        Assert.NotNull(alocacao.Spin);
        Assert.Equal(6, alocacao.Spin!.Ocupacao);
    }

    [Fact]
    public void Alocar_Dez_EscalaDezParticipantes()
    {
        var dez = Grupo(10);

        var alocacao = Alocar(new[] { dez });

        Assert.Empty(alocacao.Vans);
        Assert.Null(alocacao.Spin);
        Assert.Equal(10, alocacao.ParticipantesEscalados.Count);
    }
}
