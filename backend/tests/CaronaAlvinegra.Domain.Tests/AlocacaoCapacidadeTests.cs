using CaronaAlvinegra.Domain.Entities;
using CaronaAlvinegra.Domain.Exceptions;

namespace CaronaAlvinegra.Domain.Tests;

public class AlocacaoCapacidadeTests
{
    [Fact]
    public void VanAlocada_RejeitaMaisDeQuinzeParticipantes()
    {
        var ids = Enumerable.Range(0, 16).Select(_ => Guid.NewGuid()).ToList();

        var ex = Assert.Throws<DomainException>(() =>
            new VanAlocada(string.Empty, Guid.Empty, ids));

        Assert.Contains("Van lotada", ex.Message);
    }

    [Fact]
    public void VanAlocada_AdicionarParticipantes_RejeitaExcedente()
    {
        var ids = Enumerable.Range(0, 15).Select(_ => Guid.NewGuid()).ToList();
        var van = new VanAlocada(string.Empty, Guid.Empty, ids);

        var ex = Assert.Throws<DomainException>(() =>
            van.AdicionarParticipantes(new[] { Guid.NewGuid() }));

        Assert.Contains("Van lotada", ex.Message);
    }

    [Fact]
    public void VanAlocada_RemoveDuplicatasEDerivaOcupacao()
    {
        var id = Guid.NewGuid();
        var van = new VanAlocada(string.Empty, Guid.Empty, new[] { id, id });

        Assert.Single(van.ParticipanteIds);
        Assert.Equal(1, van.Ocupacao);
    }

    [Fact]
    public void SpinAlocado_RejeitaMaisDeSeisParticipantes()
    {
        var ids = Enumerable.Range(0, 7).Select(_ => Guid.NewGuid()).ToList();

        var ex = Assert.Throws<DomainException>(() => new SpinAlocado(ids));

        Assert.Contains("Spin lotada", ex.Message);
    }
}
