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
        var responsavelVan = new ResponsavelVanService(
            new FakeResponsavelVanRepository(),
            jogos,
            new FakeAlocacaoRepository(),
            participantes);

        return (
            new CheckinService(checkins, jogos, participantes, convocacoes, responsavelVan),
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
            EstadioDeTeste.Criar(),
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
        var participante = new Participante(nome, "24999999999", CpfDeTeste.Valido, Rota.Quitandinha);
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

        Assert.Null(await service.MarcarEmbarqueAsync(Guid.NewGuid(), participante.Id, SentidoEmbarque.Ida));
    }

    [Fact]
    public async Task MarcarEmbarqueAsync_ParticipanteInexistente_RetornaNull()
    {
        var (service, jogos, _, _, _) = CriarServico();
        var jogo = CriarJogo(jogos);

        Assert.Null(await service.MarcarEmbarqueAsync(jogo.Id, Guid.NewGuid(), SentidoEmbarque.Ida));
    }

    [Fact]
    public async Task MarcarEmbarqueAsync_NaoConvocado_LancaDomainException()
    {
        var (service, jogos, participantes, _, _) = CriarServico();
        var jogo = CriarJogo(jogos);
        var participante = CriarParticipante(participantes);

        var ex = await Assert.ThrowsAsync<DomainException>(() =>
            service.MarcarEmbarqueAsync(jogo.Id, participante.Id, SentidoEmbarque.Ida));

        Assert.Contains("não está convocado", ex.Message);
    }

    [Fact]
    public async Task MarcarEmbarqueAsync_CriaCheckinEmbarcadoNaIda()
    {
        var (service, jogos, participantes, _, convocacoes) = CriarServico();
        var jogo = CriarJogo(jogos);
        var participante = CriarParticipante(participantes);
        Convocar(convocacoes, jogo, participante);

        var resultado = await service.MarcarEmbarqueAsync(jogo.Id, participante.Id, SentidoEmbarque.Ida);

        Assert.NotNull(resultado);
        Assert.True(resultado!.EmbarcouIda);
        Assert.NotNull(resultado.HorarioIda);
        Assert.True(resultado.HorarioIda <= DateTime.UtcNow);
        Assert.Equal(DateTimeKind.Utc, resultado.HorarioIda!.Value.Kind);
        Assert.False(resultado.EmbarcouVolta);
        Assert.Null(resultado.HorarioVolta);
    }

    [Fact]
    public async Task MarcarEmbarqueAsync_Repetido_MantemHorarioOriginal()
    {
        var (service, jogos, participantes, _, convocacoes) = CriarServico();
        var jogo = CriarJogo(jogos);
        var participante = CriarParticipante(participantes);
        Convocar(convocacoes, jogo, participante);

        var primeiro = await service.MarcarEmbarqueAsync(jogo.Id, participante.Id, SentidoEmbarque.Ida);
        await Task.Delay(20);
        var segundo = await service.MarcarEmbarqueAsync(jogo.Id, participante.Id, SentidoEmbarque.Ida);

        Assert.Equal(primeiro!.HorarioIda, segundo!.HorarioIda);
    }

    [Fact]
    public async Task MarcarEmbarqueAsync_IdaEDepoisVolta_MantemOsDoisHorarios()
    {
        var (service, jogos, participantes, _, convocacoes) = CriarServico();
        var jogo = CriarJogo(jogos);
        var participante = CriarParticipante(participantes);
        Convocar(convocacoes, jogo, participante);

        var ida = await service.MarcarEmbarqueAsync(jogo.Id, participante.Id, SentidoEmbarque.Ida);
        await Task.Delay(20);
        var volta = await service.MarcarEmbarqueAsync(jogo.Id, participante.Id, SentidoEmbarque.Volta);

        Assert.NotNull(volta);
        Assert.True(volta!.EmbarcouIda);
        Assert.Equal(ida!.HorarioIda, volta.HorarioIda);
        Assert.True(volta.EmbarcouVolta);
        Assert.NotNull(volta.HorarioVolta);
        Assert.True(volta.HorarioVolta > volta.HorarioIda);
    }

    [Fact]
    public async Task MarcarEmbarqueAsync_EmbarcarVoltaSemIda_NaoMarcaAIda()
    {
        var (service, jogos, participantes, _, convocacoes) = CriarServico();
        var jogo = CriarJogo(jogos);
        var participante = CriarParticipante(participantes);
        Convocar(convocacoes, jogo, participante);

        var resultado = await service.MarcarEmbarqueAsync(jogo.Id, participante.Id, SentidoEmbarque.Volta);

        Assert.NotNull(resultado);
        Assert.False(resultado!.EmbarcouIda);
        Assert.Null(resultado.HorarioIda);
        Assert.True(resultado.EmbarcouVolta);
        Assert.NotNull(resultado.HorarioVolta);
    }

    [Fact]
    public async Task DesmarcarEmbarqueAsync_JogoInexistente_RetornaNull()
    {
        var (service, _, participantes, _, _) = CriarServico();
        var participante = CriarParticipante(participantes);

        Assert.Null(await service.DesmarcarEmbarqueAsync(Guid.NewGuid(), participante.Id, SentidoEmbarque.Ida));
    }

    [Fact]
    public async Task DesmarcarEmbarqueAsync_SemRegistro_RetornaOsSeisCamposFalsosSemGravar()
    {
        var (service, jogos, participantes, checkins, _) = CriarServico();
        var jogo = CriarJogo(jogos);
        var participante = CriarParticipante(participantes);

        var resultado = await service.DesmarcarEmbarqueAsync(jogo.Id, participante.Id, SentidoEmbarque.Ida);

        Assert.NotNull(resultado);
        Assert.False(resultado!.EmbarcouIda);
        Assert.Null(resultado.HorarioIda);
        Assert.False(resultado.EmbarcouVolta);
        Assert.Null(resultado.HorarioVolta);
        Assert.Empty(checkins.Checkins);
    }

    [Fact]
    public async Task DesmarcarEmbarqueAsync_LimpaHorarioDaIda()
    {
        var (service, jogos, participantes, _, convocacoes) = CriarServico();
        var jogo = CriarJogo(jogos);
        var participante = CriarParticipante(participantes);
        Convocar(convocacoes, jogo, participante);
        await service.MarcarEmbarqueAsync(jogo.Id, participante.Id, SentidoEmbarque.Ida);

        var resultado = await service.DesmarcarEmbarqueAsync(jogo.Id, participante.Id, SentidoEmbarque.Ida);

        Assert.NotNull(resultado);
        Assert.False(resultado!.EmbarcouIda);
        Assert.Null(resultado.HorarioIda);
    }

    [Fact]
    public async Task DesmarcarEmbarqueAsync_IdaMantemAVolta()
    {
        var (service, jogos, participantes, _, convocacoes) = CriarServico();
        var jogo = CriarJogo(jogos);
        var participante = CriarParticipante(participantes);
        Convocar(convocacoes, jogo, participante);
        await service.MarcarEmbarqueAsync(jogo.Id, participante.Id, SentidoEmbarque.Ida);
        var volta = await service.MarcarEmbarqueAsync(jogo.Id, participante.Id, SentidoEmbarque.Volta);

        var resultado = await service.DesmarcarEmbarqueAsync(jogo.Id, participante.Id, SentidoEmbarque.Ida);

        Assert.NotNull(resultado);
        Assert.False(resultado!.EmbarcouIda);
        Assert.Null(resultado.HorarioIda);
        Assert.True(resultado.EmbarcouVolta);
        Assert.Equal(volta!.HorarioVolta, resultado.HorarioVolta);
    }

    [Fact]
    public async Task DesmarcarEmbarqueAsync_DesembarcarVolta_NaoAlteraAIda()
    {
        var (service, jogos, participantes, _, convocacoes) = CriarServico();
        var jogo = CriarJogo(jogos);
        var participante = CriarParticipante(participantes);
        Convocar(convocacoes, jogo, participante);
        var ida = await service.MarcarEmbarqueAsync(jogo.Id, participante.Id, SentidoEmbarque.Ida);
        await service.MarcarEmbarqueAsync(jogo.Id, participante.Id, SentidoEmbarque.Volta);

        var resultado = await service.DesmarcarEmbarqueAsync(jogo.Id, participante.Id, SentidoEmbarque.Volta);

        Assert.NotNull(resultado);
        Assert.True(resultado!.EmbarcouIda);
        Assert.Equal(ida!.HorarioIda, resultado.HorarioIda);
        Assert.False(resultado.EmbarcouVolta);
        Assert.Null(resultado.HorarioVolta);
    }

    [Fact]
    public async Task MarcarEmbarqueAsync_JogoFinalizado_LancaDomainException()
    {
        var (service, jogos, participantes, checkins, convocacoes) = CriarServico();
        var jogo = CriarJogo(jogos);
        var participante = CriarParticipante(participantes);
        Convocar(convocacoes, jogo, participante);
        JogoDeTeste.Finalizar(jogo);

        var ex = await Assert.ThrowsAsync<DomainException>(() =>
            service.MarcarEmbarqueAsync(jogo.Id, participante.Id, SentidoEmbarque.Ida));

        Assert.Equal("Jogo finalizado. Não é possível alterar.", ex.Message);
        Assert.Empty(checkins.Checkins);
    }

    [Fact]
    public async Task ListarAsync_JogoFinalizado_ContinuaListando()
    {
        var (service, jogos, participantes, checkins, _) = CriarServico();
        var jogo = CriarJogo(jogos);
        var participante = CriarParticipante(participantes);
        checkins.Checkins.Add(new CheckinEmbarque(participante.Id, jogo.Id, DateTime.UtcNow));
        JogoDeTeste.Finalizar(jogo);

        var resultado = await service.ListarAsync(jogo.Id);

        Assert.NotNull(resultado);
        Assert.True(Assert.Single(resultado!).EmbarcouIda);
    }

    private static (
        CheckinService Service,
        FakeJogoRepository Jogos,
        FakeParticipanteRepository Participantes,
        FakeCheckinEmbarqueRepository Checkins,
        FakeParticipanteJogoRepository Convocacoes,
        FakeResponsavelVanRepository Responsaveis,
        FakeAlocacaoRepository Alocacoes) CriarServicoComResponsavel()
    {
        var jogos = new FakeJogoRepository();
        var participantes = new FakeParticipanteRepository();
        var checkins = new FakeCheckinEmbarqueRepository();
        var convocacoes = new FakeParticipanteJogoRepository();
        var responsaveis = new FakeResponsavelVanRepository();
        var alocacoes = new FakeAlocacaoRepository();
        var responsavelVan = new ResponsavelVanService(responsaveis, jogos, alocacoes, participantes);

        return (
            new CheckinService(checkins, jogos, participantes, convocacoes, responsavelVan),
            jogos,
            participantes,
            checkins,
            convocacoes,
            responsaveis,
            alocacoes);
    }

    private static void AlocarVan(
        FakeAlocacaoRepository alocacoes, Jogo jogo, Guid responsavelId, params Guid[] participanteIds)
    {
        var alocacao = new Alocacao(jogo.Id, Rota.Quitandinha);
        alocacao.AdicionarVan(new VanAlocada("Motorista", responsavelId, participanteIds));
        alocacoes.Itens.Add(alocacao);
    }

    [Fact]
    public async Task ListarDoResponsavelAsync_RetornaSoCheckinsDaVanDoResponsavel()
    {
        var (service, jogos, participantes, checkins, _, responsaveis, alocacoes) = CriarServicoComResponsavel();
        var jogo = CriarJogo(jogos);
        var responsavel = CriarParticipante(participantes, "Jones");
        var membro = CriarParticipante(participantes, "Ana");
        var fora = CriarParticipante(participantes, "Bruno");
        responsaveis.Itens.Add(new ResponsavelVan("u1", responsavel.Id));
        AlocarVan(alocacoes, jogo, responsavel.Id, responsavel.Id, membro.Id);
        checkins.Checkins.Add(new CheckinEmbarque(responsavel.Id, jogo.Id, DateTime.UtcNow));
        checkins.Checkins.Add(new CheckinEmbarque(fora.Id, jogo.Id, DateTime.UtcNow));

        var resultado = await service.ListarDoResponsavelAsync(jogo.Id, "u1");

        Assert.NotNull(resultado);
        Assert.Equal(new[] { responsavel.Id }, resultado!.Select(c => c.ParticipanteId));
    }

    [Fact]
    public async Task ListarDoResponsavelAsync_JogoInexistenteOuNaoResponsavel_RetornaNull()
    {
        var (service, jogos, participantes, _, _, responsaveis, alocacoes) = CriarServicoComResponsavel();
        var jogo = CriarJogo(jogos);
        var responsavel = CriarParticipante(participantes);
        responsaveis.Itens.Add(new ResponsavelVan("u1", responsavel.Id));
        AlocarVan(alocacoes, jogo, responsavel.Id, responsavel.Id);

        Assert.Null(await service.ListarDoResponsavelAsync(Guid.NewGuid(), "u1"));
        Assert.Null(await service.ListarDoResponsavelAsync(jogo.Id, "u-sem-vinculo"));
    }

    [Fact]
    public async Task MarcarEmbarqueDoResponsavelAsync_ParticipanteDaVan_Marca()
    {
        var (service, jogos, participantes, checkins, convocacoes, responsaveis, alocacoes) =
            CriarServicoComResponsavel();
        var jogo = CriarJogo(jogos);
        var responsavel = CriarParticipante(participantes, "Jones");
        var membro = CriarParticipante(participantes, "Ana");
        responsaveis.Itens.Add(new ResponsavelVan("u1", responsavel.Id));
        AlocarVan(alocacoes, jogo, responsavel.Id, responsavel.Id, membro.Id);
        Convocar(convocacoes, jogo, membro);

        var resultado = await service.MarcarEmbarqueDoResponsavelAsync(
            jogo.Id, "u1", membro.Id, SentidoEmbarque.Ida);

        Assert.NotNull(resultado);
        Assert.True(resultado!.EmbarcouIda);
        Assert.Single(checkins.Checkins);
    }

    [Fact]
    public async Task MarcarEmbarqueDoResponsavelAsync_ParticipanteForaDaVan_Lanca()
    {
        var (service, jogos, participantes, checkins, convocacoes, responsaveis, alocacoes) =
            CriarServicoComResponsavel();
        var jogo = CriarJogo(jogos);
        var responsavel = CriarParticipante(participantes, "Jones");
        var fora = CriarParticipante(participantes, "Bruno");
        responsaveis.Itens.Add(new ResponsavelVan("u1", responsavel.Id));
        AlocarVan(alocacoes, jogo, responsavel.Id, responsavel.Id);
        Convocar(convocacoes, jogo, fora);

        var ex = await Assert.ThrowsAsync<DomainException>(() =>
            service.MarcarEmbarqueDoResponsavelAsync(jogo.Id, "u1", fora.Id, SentidoEmbarque.Ida));

        Assert.Equal("Participante não está na sua van.", ex.Message);
        Assert.Empty(checkins.Checkins);
    }

    [Fact]
    public async Task MarcarEmbarqueDoResponsavelAsync_JogoInexistente_RetornaNull()
    {
        var (service, _, participantes, _, _, responsaveis, _) = CriarServicoComResponsavel();
        var responsavel = CriarParticipante(participantes);
        responsaveis.Itens.Add(new ResponsavelVan("u1", responsavel.Id));

        Assert.Null(await service.MarcarEmbarqueDoResponsavelAsync(
            Guid.NewGuid(), "u1", responsavel.Id, SentidoEmbarque.Ida));
    }

    [Fact]
    public async Task MarcarEmbarqueDoResponsavelAsync_JogoFinalizado_Lanca()
    {
        var (service, jogos, participantes, checkins, convocacoes, responsaveis, alocacoes) =
            CriarServicoComResponsavel();
        var jogo = CriarJogo(jogos);
        var responsavel = CriarParticipante(participantes, "Jones");
        var membro = CriarParticipante(participantes, "Ana");
        responsaveis.Itens.Add(new ResponsavelVan("u1", responsavel.Id));
        AlocarVan(alocacoes, jogo, responsavel.Id, responsavel.Id, membro.Id);
        Convocar(convocacoes, jogo, membro);
        JogoDeTeste.Finalizar(jogo);

        var ex = await Assert.ThrowsAsync<DomainException>(() =>
            service.MarcarEmbarqueDoResponsavelAsync(jogo.Id, "u1", membro.Id, SentidoEmbarque.Ida));

        Assert.Equal("Jogo finalizado. Não é possível alterar.", ex.Message);
        Assert.Empty(checkins.Checkins);
    }

    [Fact]
    public async Task DesmarcarEmbarqueDoResponsavelAsync_ParticipanteDaVan_Desmarca()
    {
        var (service, jogos, participantes, checkins, _, responsaveis, alocacoes) = CriarServicoComResponsavel();
        var jogo = CriarJogo(jogos);
        var responsavel = CriarParticipante(participantes, "Jones");
        var membro = CriarParticipante(participantes, "Ana");
        responsaveis.Itens.Add(new ResponsavelVan("u1", responsavel.Id));
        AlocarVan(alocacoes, jogo, responsavel.Id, responsavel.Id, membro.Id);
        checkins.Checkins.Add(new CheckinEmbarque(membro.Id, jogo.Id, DateTime.UtcNow));

        var resultado = await service.DesmarcarEmbarqueDoResponsavelAsync(
            jogo.Id, "u1", membro.Id, SentidoEmbarque.Ida);

        Assert.NotNull(resultado);
        Assert.False(resultado!.EmbarcouIda);
    }

    [Fact]
    public async Task DesmarcarEmbarqueDoResponsavelAsync_ParticipanteForaDaVan_Lanca()
    {
        var (service, jogos, participantes, _, _, responsaveis, alocacoes) = CriarServicoComResponsavel();
        var jogo = CriarJogo(jogos);
        var responsavel = CriarParticipante(participantes, "Jones");
        var fora = CriarParticipante(participantes, "Bruno");
        responsaveis.Itens.Add(new ResponsavelVan("u1", responsavel.Id));
        AlocarVan(alocacoes, jogo, responsavel.Id, responsavel.Id);

        var ex = await Assert.ThrowsAsync<DomainException>(() =>
            service.DesmarcarEmbarqueDoResponsavelAsync(jogo.Id, "u1", fora.Id, SentidoEmbarque.Volta));

        Assert.Equal("Participante não está na sua van.", ex.Message);
    }

    [Fact]
    public async Task MarcarEDesmarcarDoResponsavelAsync_NaoResponsavel_RetornaNull()
    {
        var (service, jogos, participantes, _, _, _, alocacoes) = CriarServicoComResponsavel();
        var jogo = CriarJogo(jogos);
        var responsavel = CriarParticipante(participantes, "Jones");
        var membro = CriarParticipante(participantes, "Ana");
        AlocarVan(alocacoes, jogo, responsavel.Id, responsavel.Id, membro.Id);

        Assert.Null(await service.MarcarEmbarqueDoResponsavelAsync(
            jogo.Id, "u-sem-vinculo", membro.Id, SentidoEmbarque.Ida));
        Assert.Null(await service.DesmarcarEmbarqueDoResponsavelAsync(
            jogo.Id, "u-sem-vinculo", membro.Id, SentidoEmbarque.Ida));
        Assert.Null(await service.DesmarcarEmbarqueDoResponsavelAsync(
            Guid.NewGuid(), "u-sem-vinculo", membro.Id, SentidoEmbarque.Volta));
    }
}
