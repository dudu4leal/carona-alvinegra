using CaronaAlvinegra.Domain.Entities;

namespace CaronaAlvinegra.Domain.Tests;

public class CheckinEmbarqueTests
{
    private static readonly DateTime Horario = new(2026, 12, 14, 21, 32, 10, DateTimeKind.Utc);

    [Fact]
    public void ConstrutorComHorario_MarcaAIda()
    {
        var checkin = new CheckinEmbarque(Guid.NewGuid(), Guid.NewGuid(), Horario);

        Assert.True(checkin.EmbarcouIda);
        Assert.Equal(Horario, checkin.HorarioIda);
        Assert.False(checkin.EmbarcouVolta);
        Assert.Null(checkin.HorarioVolta);
    }

    [Fact]
    public void ConstrutorVazio_DeixaOsDoisSentidosDesmarcados()
    {
        var checkin = new CheckinEmbarque(Guid.NewGuid(), Guid.NewGuid());

        Assert.False(checkin.EmbarcouIda);
        Assert.Null(checkin.HorarioIda);
        Assert.False(checkin.EmbarcouVolta);
        Assert.Null(checkin.HorarioVolta);
    }

    [Fact]
    public void EmbarcarIda_QuandoJaEmbarcado_MantemHorarioOriginal()
    {
        var checkin = new CheckinEmbarque(Guid.NewGuid(), Guid.NewGuid(), Horario);

        checkin.EmbarcarIda(Horario.AddMinutes(5));

        Assert.True(checkin.EmbarcouIda);
        Assert.Equal(Horario, checkin.HorarioIda);
    }

    [Fact]
    public void DesembarcarIda_LimpaSomenteAIda()
    {
        var checkin = new CheckinEmbarque(Guid.NewGuid(), Guid.NewGuid());
        checkin.EmbarcarIda(Horario);
        checkin.EmbarcarVolta(Horario.AddHours(3));

        checkin.DesembarcarIda();

        Assert.False(checkin.EmbarcouIda);
        Assert.Null(checkin.HorarioIda);
        Assert.True(checkin.EmbarcouVolta);
        Assert.Equal(Horario.AddHours(3), checkin.HorarioVolta);
    }

    [Fact]
    public void EmbarcarVolta_QuandoJaEmbarcado_MantemHorarioOriginal()
    {
        var checkin = new CheckinEmbarque(Guid.NewGuid(), Guid.NewGuid());
        var horarioVolta = Horario.AddHours(3);
        checkin.EmbarcarVolta(horarioVolta);

        checkin.EmbarcarVolta(horarioVolta.AddMinutes(5));

        Assert.True(checkin.EmbarcouVolta);
        Assert.Equal(horarioVolta, checkin.HorarioVolta);
    }

    [Fact]
    public void DesembarcarVolta_LimpaSomenteAVolta()
    {
        var checkin = new CheckinEmbarque(Guid.NewGuid(), Guid.NewGuid(), Horario);
        checkin.EmbarcarVolta(Horario.AddHours(3));

        checkin.DesembarcarVolta();

        Assert.False(checkin.EmbarcouVolta);
        Assert.Null(checkin.HorarioVolta);
        Assert.True(checkin.EmbarcouIda);
        Assert.Equal(Horario, checkin.HorarioIda);
    }

    [Fact]
    public void EmbarcarVolta_NaoAlteraAIda()
    {
        var checkin = new CheckinEmbarque(Guid.NewGuid(), Guid.NewGuid(), Horario);

        checkin.EmbarcarVolta(Horario.AddHours(4));

        Assert.True(checkin.EmbarcouIda);
        Assert.Equal(Horario, checkin.HorarioIda);
        Assert.True(checkin.EmbarcouVolta);
        Assert.Equal(Horario.AddHours(4), checkin.HorarioVolta);
    }

    [Fact]
    public void EmbarcarIda_NaoAlteraAVolta()
    {
        var checkin = new CheckinEmbarque(Guid.NewGuid(), Guid.NewGuid());
        var horarioVolta = Horario.AddHours(4);
        checkin.EmbarcarVolta(horarioVolta);

        checkin.EmbarcarIda(Horario);

        Assert.True(checkin.EmbarcouIda);
        Assert.Equal(Horario, checkin.HorarioIda);
        Assert.True(checkin.EmbarcouVolta);
        Assert.Equal(horarioVolta, checkin.HorarioVolta);
    }
}
