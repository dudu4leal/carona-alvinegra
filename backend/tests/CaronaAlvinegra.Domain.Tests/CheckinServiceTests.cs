using CaronaAlvinegra.Application.Services;
using CaronaAlvinegra.Domain.Entities;
using CaronaAlvinegra.Domain.Enums;
using CaronaAlvinegra.Domain.Exceptions;

namespace CaronaAlvinegra.Domain.Tests;

public class CheckinServiceTests
{
    private static (
        CheckinService Service,
        FakeJogoRepository Jogos,
        FakeParticipanteRepository Participantes,
        FakeCheckinEmbarqueRepository Checkins,
        FakeParticipanteJogoRepository Convocacoes) CriarServico()
    {
        var jogos = new FakeJogoRepository();
        var participantes = new FakeParticipanteRepository();
        var checkins = new FakeCheckinEmbarqueRepository();
        var convocacoes = new FakeParticipanteJogoRepository();

        return (
            new CheckinService(checkins, jogos, participantes, convocacoes),
            jogos,
            participantes,
            checkins,
            convocacoes);
    }

    private static Jogo CriarJogo(FakeJogoRepository jogos)
    {
        var jogo = new Jogo(
            new Competicao("Brasileirão 2026", "BR-26"),
            new Adversario("Vasco"),
            new DateTime(2026, 10, 7),
            new TimeOnly(17, 0),
            "Praça 14 bis");

        jogos.Jogos.Add(jogo);
        return jogo;
    }

    private static Participante CriarParticipante(
        FakeParticipanteRepository participantes,
        string nome = "Jones")
    {
        var participante = new Participante(nome, "24999999999", Rota.Quitandinha);
        participantes.Participantes.Add(participante);
        return participante;
    }

    private static void Convocar(
        FakeParticipanteJogoRepository convocacoes, Jogo jogo, Participante participante)
    {
        convocacoes.Itens.Add(new ParticipanteJogo(jogo.Id, participante.Id));
    }

    [Fact]
    public async Task ListarAsync_JogoInexistente_RetornaNull()
    {
        var (service, _, _, _, _) = CriarServico();

        Assert.Null(await service.ListarAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task ListarAsync_RetornaCheckinsDoJogoOrdenadosPorParticipanteId()
    {
        var (service, jogos, _, checkins, _) = CriarServico();
        var jogo = CriarJogo(jogos);
        var maior = Guid.Parse("ffffffff-ffff-ffff-ffff-ffffffffffff");
        var menor = Guid.Parse("00000000-0000-0000-0000-000000000001");
        var meio = Guid.Parse("80000000-0000-0000-0000-000000000002");

        checkins.Checkins.Add(new CheckinEmbarque(maior, jogo.Id, DateTime.UtcNow));
        checkins.Checkins.Add(new CheckinEmbarque(menor, jogo.Id, DateTime.UtcNow));
        checkins.Checkins.Add(new CheckinEmbarque(meio, jogo.Id, DateTime.UtcNow));

        var resultado = await service.ListarAsync(jogo.Id);

        Assert.NotNull(resultado);
        Assert.Equal(new[] { menor, meio, maior }, resultado!.Select(c => c.ParticipanteId));
    }

    [Fact]
    public async Task MarcarEmbarqueAsync_JogoInexistente_RetornaNull()
    {
        var (service, _, participantes, _, _) = CriarServico();
        var participante = CriarParticipante(participantes);

        Assert.Null(await service.MarcarEmbarqueAsync(Guid.NewGuid(), participante.Id));
    }

    [Fact]
    public async Task MarcarEmbarqueAsync_ParticipanteInexistente_RetornaNull()
    {
        var (service, jogos, _, _, _) = CriarServico();
        var jogo = CriarJogo(jogos);

        Assert.Null(await service.MarcarEmbarqueAsync(jogo.Id, Guid.NewGuid()));
    }

    [Fact]
    public async Task MarcarEmbarqueAsync_NaoConvocado_LancaDomainException()
    {
        var (service, jogos, participantes, _, _) = CriarServico();
        var jogo = CriarJogo(jogos);
        var participante = CriarParticipante(participantes);

        var ex = await Assert.ThrowsAsync<DomainException>(() =>
            service.MarcarEmbarqueAsync(jogo.Id, participante.Id));

        Assert.Contains("não está convocado", ex.Message);
    }

    [Fact]
    public async Task MarcarEmbarqueAsync_CriaCheckinEmbarcado()
    {
        var (service, jogos, participantes, _, convocacoes) = CriarServico();
        var jogo = CriarJogo(jogos);
        var participante = CriarParticipante(participantes);
        Convocar(convocacoes, jogo, participante);

        var resultado = await service.MarcarEmbarqueAsync(jogo.Id, participante.Id);

        Assert.NotNull(resultado);
        Assert.True(resultado!.Embarcou);
        Assert.NotNull(resultado.HorarioCheckin);
        Assert.True(resultado.HorarioCheckin <= DateTime.UtcNow);
        Assert.Equal(DateTimeKind.Utc, resultado.HorarioCheckin!.Value.Kind);
    }

    [Fact]
    public async Task MarcarEmbarqueAsync_Repetido_MantemHorarioOriginal()
    {
        var (service, jogos, participantes, _, convocacoes) = CriarServico();
        var jogo = CriarJogo(jogos);
        var participante = CriarParticipante(participantes);
        Convocar(convocacoes, jogo, participante);

        var primeiro = await service.MarcarEmbarqueAsync(jogo.Id, participante.Id);
        await Task.Delay(20);
        var segundo = await service.MarcarEmbarqueAsync(jogo.Id, participante.Id);

        Assert.Equal(primeiro!.HorarioCheckin, segundo!.HorarioCheckin);
    }

    [Fact]
    public async Task DesmarcarEmbarqueAsync_JogoInexistente_RetornaNull()
    {
        var (service, _, participantes, _, _) = CriarServico();
        var participante = CriarParticipante(participantes);

        Assert.Null(await service.DesmarcarEmbarqueAsync(Guid.NewGuid(), participante.Id));
    }

    [Fact]
    public async Task DesmarcarEmbarqueAsync_SemRegistro_RetornaEmbarcouFalseSemGravar()
    {
        var (service, jogos, participantes, checkins, _) = CriarServico();
        var jogo = CriarJogo(jogos);
        var participante = CriarParticipante(participantes);

        var resultado = await service.DesmarcarEmbarqueAsync(jogo.Id, participante.Id);

        Assert.NotNull(resultado);
        Assert.False(resultado!.Embarcou);
        Assert.Null(resultado.HorarioCheckin);
        Assert.Empty(checkins.Checkins);
    }

    [Fact]
    public async Task DesmarcarEmbarqueAsync_LimpaHorario()
    {
        var (service, jogos, participantes, _, convocacoes) = CriarServico();
        var jogo = CriarJogo(jogos);
        var participante = CriarParticipante(participantes);
        Convocar(convocacoes, jogo, participante);
        await service.MarcarEmbarqueAsync(jogo.Id, participante.Id);

        var resultado = await service.DesmarcarEmbarqueAsync(jogo.Id, participante.Id);

        Assert.NotNull(resultado);
        Assert.False(resultado!.Embarcou);
        Assert.Null(resultado.HorarioCheckin);
    }
}
