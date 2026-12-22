using CaronaAlvinegra.Domain.Entities;
using CaronaAlvinegra.Domain.Exceptions;

namespace CaronaAlvinegra.Domain.Tests;

public class ResponsavelVanTests
{
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Construtor_UsuarioVazio_Lanca(string usuarioId)
    {
        var ex = Assert.Throws<DomainException>(() => new ResponsavelVan(usuarioId, Guid.NewGuid()));

        Assert.Equal("Usuário é obrigatório.", ex.Message);
    }

    [Fact]
    public void Construtor_ParticipanteVazio_Lanca()
    {
        var ex = Assert.Throws<DomainException>(() => new ResponsavelVan("u1", Guid.Empty));

        Assert.Equal("Participante é obrigatório.", ex.Message);
    }

    [Fact]
    public void Construtor_Valido_GravaCampos()
    {
        var participanteId = Guid.NewGuid();

        var vinculo = new ResponsavelVan("  u1  ", participanteId);

        Assert.Equal("u1", vinculo.UsuarioId);
        Assert.Equal(participanteId, vinculo.ParticipanteId);
    }
}
