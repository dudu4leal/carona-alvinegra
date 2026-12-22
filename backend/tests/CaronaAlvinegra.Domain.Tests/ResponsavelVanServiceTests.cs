using CaronaAlvinegra.Application.Services;
using CaronaAlvinegra.Domain.Entities;
using CaronaAlvinegra.Domain.Enums;

namespace CaronaAlvinegra.Domain.Tests;

public class ResponsavelVanServiceTests
{
    private sealed class Cenario
    {
        public FakeResponsavelVanRepository Responsaveis { get; } = new();
        public FakeJogoRepository Jogos { get; } = new();
        public FakeAlocacaoRepository Alocacoes { get; } = new();
        public FakeParticipanteRepository Participantes { get; } = new();

        public ResponsavelVanService Service =>
            new(Responsaveis, Jogos, Alocacoes, Participantes);

        public Participante CriarParticipante(string nome, int cpfBase)
        {
            var participante = new Participante(nome, "24999999999", CpfDeTeste.Gerar(cpfBase), Rota.Quitandinha);
            Participantes.Participantes.Add(participante);
            return participante;
        }

        public Jogo CriarJogo(DateTime data, string adversario = "Vasco")
        {
            var jogo = new Jogo(
                new Competicao("Brasileirão 2026", "BR-26"),
                new Adversario(adversario),
                EstadioDeTeste.Criar(),
                data,
                new TimeOnly(17, 0),
                "Praça 14 bis");

            Jogos.Jogos.Add(jogo);
            return jogo;
        }

        public void Vincular(string usuarioId, Participante participante) =>
            Responsaveis.Itens.Add(new ResponsavelVan(usuarioId, participante.Id));

        public void AlocarVan(Jogo jogo, Rota rota, Guid responsavelId, params Guid[] participanteIds)
        {
            var alocacao = new Alocacao(jogo.Id, rota);
            alocacao.AdicionarVan(new VanAlocada("Motorista", responsavelId, participanteIds));
            Alocacoes.Itens.Add(alocacao);
        }

        public void AlocarSpin(Jogo jogo, Rota rota, params Guid[] participanteIds)
        {
            var alocacao = new Alocacao(jogo.Id, rota);
            alocacao.DefinirSpin(new SpinAlocado(participanteIds));
            Alocacoes.Itens.Add(alocacao);
        }
    }

    [Fact]
    public async Task ListarJogosAsync_SemVinculo_RetornaVazio()
    {
        var cenario = new Cenario();

        var jogos = await cenario.Service.ListarJogosAsync("u-inexistente");

        Assert.Empty(jogos);
    }

    [Fact]
    public async Task ListarJogosAsync_RetornaSoJogosOndeParticipanteEResponsavel()
    {
        var cenario = new Cenario();
        var responsavel = cenario.CriarParticipante("Jones", 1);
        var outro = cenario.CriarParticipante("Ana", 2);
        var jogo1 = cenario.CriarJogo(new DateTime(2026, 10, 7, 0, 0, 0, DateTimeKind.Utc), "Vasco");
        var jogo2 = cenario.CriarJogo(new DateTime(2026, 10, 14, 0, 0, 0, DateTimeKind.Utc), "Flamengo");
        cenario.Vincular("u1", responsavel);
        cenario.AlocarVan(jogo1, Rota.Quitandinha, responsavel.Id, responsavel.Id, outro.Id);
        cenario.AlocarVan(jogo2, Rota.Bingen, outro.Id, outro.Id);

        var jogos = await cenario.Service.ListarJogosAsync("u1");

        var jogo = Assert.Single(jogos);
        Assert.Equal(jogo1.Id, jogo.Id);
        Assert.Equal("Brasileirão 2026", jogo.CompeticaoNome);
        Assert.Equal("BR-26", jogo.CompeticaoCodigo);
        Assert.Equal("Vasco", jogo.AdversarioNome);
        Assert.Equal(EstadioDeTeste.NomePadrao, jogo.EstadioNome);
        Assert.Equal(EstadioDeTeste.CidadePadrao, jogo.EstadioCidade);
        Assert.Equal(new TimeOnly(17, 0), jogo.HorarioSaida);
        Assert.Equal("Praça 14 bis", jogo.PontoEmbarque);
        Assert.False(jogo.Finalizado);
        Assert.Null(jogo.FinalizadoEm);
    }

    [Fact]
    public async Task ObterJogoAsync_JogoInexistente_RetornaNull()
    {
        var cenario = new Cenario();
        var responsavel = cenario.CriarParticipante("Jones", 1);
        cenario.Vincular("u1", responsavel);

        Assert.Null(await cenario.Service.ObterJogoAsync("u1", Guid.NewGuid()));
    }

    [Fact]
    public async Task ObterJogoAsync_SemVinculo_RetornaNull()
    {
        var cenario = new Cenario();
        var responsavel = cenario.CriarParticipante("Jones", 1);
        var jogo = cenario.CriarJogo(new DateTime(2026, 10, 7, 0, 0, 0, DateTimeKind.Utc));
        cenario.AlocarVan(jogo, Rota.Quitandinha, responsavel.Id, responsavel.Id);

        Assert.Null(await cenario.Service.ObterJogoAsync("u-sem-vinculo", jogo.Id));
    }

    [Fact]
    public async Task ObterJogoAsync_NaoEResponsavelDeVanDoJogo_RetornaNull()
    {
        var cenario = new Cenario();
        var vinculado = cenario.CriarParticipante("Jones", 1);
        var outro = cenario.CriarParticipante("Ana", 2);
        var jogo = cenario.CriarJogo(new DateTime(2026, 10, 7, 0, 0, 0, DateTimeKind.Utc));
        cenario.Vincular("u1", vinculado);
        cenario.AlocarVan(jogo, Rota.Quitandinha, outro.Id, outro.Id);

        Assert.Null(await cenario.Service.ObterJogoAsync("u1", jogo.Id));
    }

    [Fact]
    public async Task ObterJogoAsync_RetornaVanDoResponsavelComPessoasOrdenadasESemSpin()
    {
        var cenario = new Cenario();
        var responsavel = cenario.CriarParticipante("Jones", 1);
        var alvaro = cenario.CriarParticipante("Álvaro", 2);
        var bruno = cenario.CriarParticipante("bruno", 3);
        var carla = cenario.CriarParticipante("Carla", 4);
        var doSpin = cenario.CriarParticipante("Zé", 5);
        var jogo = cenario.CriarJogo(new DateTime(2026, 10, 7, 0, 0, 0, DateTimeKind.Utc));
        cenario.Vincular("u1", responsavel);
        cenario.AlocarVan(jogo, Rota.Quitandinha, responsavel.Id, carla.Id, responsavel.Id, bruno.Id, alvaro.Id);
        cenario.AlocarSpin(jogo, Rota.Quitandinha, doSpin.Id);
        JogoDeTeste.Finalizar(jogo);

        var resultado = await cenario.Service.ObterJogoAsync("u1", jogo.Id);

        Assert.NotNull(resultado);
        Assert.Equal(jogo.Id, resultado!.JogoId);
        Assert.Equal(Rota.Quitandinha, resultado.Rota);
        Assert.Equal(responsavel.Id, resultado.ResponsavelParticipanteId);
        Assert.True(resultado.Finalizado);
        Assert.Equal(
            new[] { "Álvaro", "bruno", "Carla", "Jones" },
            resultado.Pessoas.Select(p => p.Nome).ToArray());
        Assert.Equal(
            new[] { alvaro.Id, bruno.Id, carla.Id, responsavel.Id },
            resultado.Pessoas.Select(p => p.ParticipanteId).ToArray());
    }

    [Fact]
    public async Task ObterParticipantesDaVanAsync_SemVinculoOuNaoResponsavel_RetornaNull()
    {
        var cenario = new Cenario();
        var responsavel = cenario.CriarParticipante("Jones", 1);
        var outro = cenario.CriarParticipante("Ana", 2);
        var jogo = cenario.CriarJogo(new DateTime(2026, 10, 7, 0, 0, 0, DateTimeKind.Utc));
        cenario.Vincular("u1", responsavel);
        cenario.AlocarVan(jogo, Rota.Quitandinha, outro.Id, outro.Id);

        Assert.Null(await cenario.Service.ObterParticipantesDaVanAsync("u-sem-vinculo", jogo.Id));
        Assert.Null(await cenario.Service.ObterParticipantesDaVanAsync("u1", jogo.Id));
        Assert.Null(await cenario.Service.ObterParticipantesDaVanAsync("u1", Guid.NewGuid()));
    }

    [Fact]
    public async Task ObterParticipantesDaVanAsync_RetornaSoOsIdsDaVanDoResponsavel()
    {
        var cenario = new Cenario();
        var responsavel = cenario.CriarParticipante("Jones", 1);
        var membro = cenario.CriarParticipante("Ana", 2);
        var deOutraVan = cenario.CriarParticipante("Bruno", 3);
        var doSpin = cenario.CriarParticipante("Zé", 4);
        var jogo = cenario.CriarJogo(new DateTime(2026, 10, 7, 0, 0, 0, DateTimeKind.Utc));
        cenario.Vincular("u1", responsavel);
        cenario.AlocarVan(jogo, Rota.Quitandinha, responsavel.Id, responsavel.Id, membro.Id);
        cenario.AlocarVan(jogo, Rota.Bingen, deOutraVan.Id, deOutraVan.Id);
        cenario.AlocarSpin(jogo, Rota.Bingen, doSpin.Id);

        var ids = await cenario.Service.ObterParticipantesDaVanAsync("u1", jogo.Id);

        Assert.NotNull(ids);
        Assert.Equal(new[] { responsavel.Id, membro.Id }.OrderBy(id => id), ids!.OrderBy(id => id));
    }
}
