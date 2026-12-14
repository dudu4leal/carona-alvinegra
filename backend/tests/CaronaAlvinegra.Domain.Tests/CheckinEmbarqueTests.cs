using CaronaAlvinegra.Domain.Entities;

namespace CaronaAlvinegra.Domain.Tests;

public class CheckinEmbarqueTests
{
    private static readonly DateTime Horario = new(2026, 12, 14, 21, 32, 10, DateTimeKind.Utc);

    [Fact]
    public void Construtor_CriaEmbarcadoComHorario()
    {
        var checkin = new CheckinEmbarque(Guid.NewGuid(), Guid.NewGuid(), Horario);

        Assert.True(checkin.Embarcou);
        Assert.Equal(Horario, checkin.HorarioCheckin);
    }

    [Fact]
    public void Embarcar_QuandoJaEmbarcado_MantemHorarioOriginal()
    {
        var checkin = new CheckinEmbarque(Guid.NewGuid(), Guid.NewGuid(), Horario);

        checkin.Embarcar(Horario.AddMinutes(5));

        Assert.True(checkin.Embarcou);
        Assert.Equal(Horario, checkin.HorarioCheckin);
    }

    [Fact]
    public void Desembarcar_LimpaStatusEHorario()
    {
        var checkin = new CheckinEmbarque(Guid.NewGuid(), Guid.NewGuid(), Horario);

        checkin.Desembarcar();

        Assert.False(checkin.Embarcou);
        Assert.Null(checkin.HorarioCheckin);
    }
}
