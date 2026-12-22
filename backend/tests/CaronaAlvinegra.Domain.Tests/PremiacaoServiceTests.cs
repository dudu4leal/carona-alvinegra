using CaronaAlvinegra.Application.Dtos;
using CaronaAlvinegra.Application.Interfaces;
using CaronaAlvinegra.Application.Services;
using CaronaAlvinegra.Domain.Entities;
using CaronaAlvinegra.Domain.Enums;
using CaronaAlvinegra.Domain.Exceptions;

namespace CaronaAlvinegra.Domain.Tests;

public class PremiacaoServiceTests
{
    private sealed class FakeContagemRepository : ICheckinEmbarqueRepository
    {
        public Dictionary<int, List<PartidaContagem>> PorAno { get; } = new();

        public Task<List<PartidaContagem>> ContarPartidasPorAnoAsync(int ano) =>
            Task.FromResult(PorAno.TryGetValue(ano, out var lista)
                ? lista
                : new List<PartidaContagem>());

        public Task<CheckinEmbarque?> GetByParticipanteJogoAsync(Guid participanteId, Guid jogoId) =>
            Task.FromResult<CheckinEmbarque?>(null);

        public Task<List<CheckinEmbarque>> GetByJogoAsync(Guid jogoId) =>
            Task.FromResult(new List<CheckinEmbarque>());

        public Task<List<CheckinEmbarque>> GetAllAsync() =>
            Task.FromResult(new List<CheckinEmbarque>());

        public Task AddAsync(CheckinEmbarque checkin) => Task.CompletedTask;

        public void Update(CheckinEmbarque checkin) { }

        public void Remove(CheckinEmbarque checkin) { }

        public Task SaveChangesAsync() => Task.CompletedTask;
    }

    private sealed class Cenario
    {
        public FakeContagemRepository Checkins { get; } = new();
        public FakeJogoRepository Jogos { get; } = new();
        public FakeParticipanteRepository Participantes { get; } = new();
        public DateTime AgoraUtc { get; set; } = new(2026, 12, 20, 15, 0, 0, DateTimeKind.Utc);

        public PremiacaoService Service =>
            new(Checkins, Jogos, Participantes, new RelogioFixo(AgoraUtc));

        public Participante CriarParticipante(string nome)
        {
            var participante = new Participante(nome, "24999999999", CpfDeTeste.Valido, Rota.Quitandinha);
            Participantes.Participantes.Add(participante);
            return participante;
        }

        public Jogo CriarJogoFinalizadoEm(DateTime data)
        {
            var jogo = new Jogo(
                new Competicao("Brasileirão 2026", "BR-26"),
                new Adversario("Vasco"),
                EstadioDeTeste.Criar(),
                data,
                new TimeOnly(17, 0),
                "Praça 14 bis");

            JogoDeTeste.Finalizar(jogo);
            Jogos.Jogos.Add(jogo);
            return jogo;
        }

        public void Contar(int ano, params (Participante Participante, int Partidas)[] contagens) =>
            Checkins.PorAno[ano] = contagens
                .Select(c => new PartidaContagem(c.Participante.Id, c.Partidas))
                .ToList();
    }

    [Fact]
    public async Task ObterAsync_AnoSemPartidas_RetornaItensVazioEAnoAtual()
    {
        var cenario = new Cenario();

        var resposta = await cenario.Service.ObterAsync(null);

        Assert.Equal(2026, resposta.Ano);
        Assert.Empty(resposta.Itens);
        Assert.Contains(2026, resposta.Anos);
    }

    [Fact]
    public async Task ObterAsync_OrdenaPorPartidasDescEDepoisPorNome()
    {
        var cenario = new Cenario();
        var carla = cenario.CriarParticipante("Carla");
        var alvaro = cenario.CriarParticipante("Álvaro");
        var bruno = cenario.CriarParticipante("Bruno");
        cenario.Contar(2026, (carla, 3), (bruno, 2), (alvaro, 2));

        var resposta = await cenario.Service.ObterAsync(2026);

        Assert.Equal(
            new[] { "Carla", "Álvaro", "Bruno" },
            resposta.Itens.Select(i => i.Nome).ToArray());
        Assert.Equal(
            new[] { 3, 2, 2 },
            resposta.Itens.Select(i => i.Partidas).ToArray());
    }

    [Fact]
    public async Task ObterAsync_AnoNulo_UsaAnoDeBrasiliaNaViradaDoAno()
    {
        var cenario = new Cenario { AgoraUtc = new DateTime(2027, 1, 1, 1, 0, 0, DateTimeKind.Utc) };
        var ana = cenario.CriarParticipante("Ana");
        cenario.Contar(2026, (ana, 1));

        var resposta = await cenario.Service.ObterAsync(null);

        Assert.Equal(2026, resposta.Ano);
        Assert.Equal("Ana", Assert.Single(resposta.Itens).Nome);
    }

    [Theory]
    [InlineData(1999)]
    [InlineData(2101)]
    public async Task ObterAsync_AnoForaDoIntervalo_LancaDomainException(int ano)
    {
        var cenario = new Cenario();

        var ex = await Assert.ThrowsAsync<DomainException>(() => cenario.Service.ObterAsync(ano));

        Assert.Equal("Ano inválido.", ex.Message);
    }

    [Fact]
    public async Task ObterAsync_Anos_UniaoDosFinalizadosComAnoAtualEAnoAlvo()
    {
        var cenario = new Cenario();
        cenario.CriarJogoFinalizadoEm(new DateTime(2025, 5, 1, 0, 0, 0, DateTimeKind.Utc));
        cenario.CriarJogoFinalizadoEm(new DateTime(2026, 5, 1, 0, 0, 0, DateTimeKind.Utc));

        var resposta = await cenario.Service.ObterAsync(2024);

        Assert.Equal(new[] { 2026, 2025, 2024 }, resposta.Anos.ToArray());
    }

    [Fact]
    public async Task ObterAsync_ParticipanteSemNome_EDescartado()
    {
        var cenario = new Cenario();
        var ana = cenario.CriarParticipante("Ana");
        cenario.Checkins.PorAno[2026] = new List<PartidaContagem>
        {
            new(ana.Id, 2),
            new(Guid.NewGuid(), 5),
        };

        var resposta = await cenario.Service.ObterAsync(2026);

        var item = Assert.Single(resposta.Itens);
        Assert.Equal("Ana", item.Nome);
        Assert.Equal(2, item.Partidas);
    }
}
