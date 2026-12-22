using CaronaAlvinegra.Application.Dtos;
using CaronaAlvinegra.Application.Interfaces;
using CaronaAlvinegra.Application.Services;
using CaronaAlvinegra.Domain.Entities;
using CaronaAlvinegra.Domain.Enums;

namespace CaronaAlvinegra.Domain.Tests;

public class VansPdfServiceTests
{
    private sealed class FakeVansPdfRenderer : IVansPdfRenderer
    {
        public int Chamadas { get; private set; }
        public VansPdfModelo? UltimoModelo { get; private set; }
        public byte[] Conteudo { get; set; } = { 1, 2, 3 };

        public byte[] Gerar(VansPdfModelo modelo)
        {
            Chamadas++;
            UltimoModelo = modelo;
            return Conteudo;
        }
    }

    private static (VansPdfService Service, CenarioAlocacao Cenario, FakeVansPdfRenderer Renderer) CriarServico()
    {
        var cenario = new CenarioAlocacao();
        var renderer = new FakeVansPdfRenderer();
        var service = new VansPdfService(
            cenario.Jogos, cenario.Alocacoes, cenario.Participantes, renderer);

        return (service, cenario, renderer);
    }

    private static Jogo CriarJogo(CenarioAlocacao cenario)
    {
        var jogo = new Jogo(
            cenario.Competicao,
            cenario.Adversario,
            cenario.Estadio,
            new DateTime(2026, 10, 7, 0, 0, 0, DateTimeKind.Utc),
            new TimeOnly(17, 0),
            "Praça 14 bis");

        cenario.Jogos.Jogos.Add(jogo);
        return jogo;
    }

    private static Participante CriarParticipante(
        CenarioAlocacao cenario,
        string nome,
        string cpf = CpfDeTeste.Valido,
        Rota rota = Rota.Quitandinha)
    {
        var participante = new Participante(nome, "24999999999", cpf, rota);
        cenario.Participantes.Participantes.Add(participante);
        return participante;
    }

    private static Alocacao CriarAlocacao(CenarioAlocacao cenario, Jogo jogo, Rota rota)
    {
        var alocacao = new Alocacao(jogo.Id, rota);
        cenario.Alocacoes.Itens.Add(alocacao);
        return alocacao;
    }

    private static VanAlocada CriarVan(IReadOnlyList<Guid> participanteIds) =>
        new(string.Empty, participanteIds.FirstOrDefault(), participanteIds);

    [Fact]
    public async Task GerarAsync_JogoInexistente_RetornaNull()
    {
        var (service, _, renderer) = CriarServico();

        Assert.Null(await service.GerarAsync(Guid.NewGuid()));
        Assert.Equal(0, renderer.Chamadas);
    }

    [Fact]
    public async Task GerarAsync_MontaCabecalhoComPartidaEData()
    {
        var (service, cenario, renderer) = CriarServico();
        var jogo = CriarJogo(cenario);

        await service.GerarAsync(jogo.Id);

        Assert.Equal("Botafogo X Vasco", renderer.UltimoModelo!.Partida);
        Assert.Equal("07/10/2026, quarta-feira", renderer.UltimoModelo.Data);
        Assert.Equal("Maracanã (Rio de Janeiro)", renderer.UltimoModelo.Estadio);
    }

    [Fact]
    public async Task GerarAsync_JogoLegadoSemEstadio_ModeloSemEstadio()
    {
        var (service, cenario, renderer) = CriarServico();
        var jogo = CriarJogo(cenario);
        EstadioDeTeste.RemoverDoJogo(jogo);

        await service.GerarAsync(jogo.Id);

        Assert.Null(renderer.UltimoModelo!.Estadio);
    }

    [Fact]
    public async Task GerarAsync_OrdenaRotasENumeraVans_SemRenumerarVanVazia()
    {
        var (service, cenario, renderer) = CriarServico();
        var jogo = CriarJogo(cenario);
        var ana = CriarParticipante(cenario, "Ana");
        var bruno = CriarParticipante(cenario, "Bruno", rota: Rota.Bingen);

        var bingen = CriarAlocacao(cenario, jogo, Rota.Bingen);
        bingen.AdicionarVan(CriarVan(new[] { bruno.Id }));

        var quitandinha = CriarAlocacao(cenario, jogo, Rota.Quitandinha);
        quitandinha.AdicionarVan(CriarVan(Array.Empty<Guid>()));
        quitandinha.AdicionarVan(CriarVan(new[] { ana.Id }));

        await service.GerarAsync(jogo.Id);

        var rotas = renderer.UltimoModelo!.Rotas;
        Assert.Equal(new[] { Rota.Quitandinha, Rota.Bingen }, rotas.Select(r => r.Rota));

        var van = Assert.Single(rotas[0].Vans);
        Assert.Equal(2, van.Numero);
        Assert.Equal("Ana", Assert.Single(van.Pessoas).Nome);
        Assert.Equal(1, Assert.Single(rotas[1].Vans).Numero);
    }

    [Fact]
    public async Task GerarAsync_PessoasNaOrdemComCpfFormatado()
    {
        var (service, cenario, renderer) = CriarServico();
        var jogo = CriarJogo(cenario);
        var ana = CriarParticipante(cenario, "Ana", "52998224725");
        var bruno = CriarParticipante(cenario, "Bruno", "12345678909");

        var alocacao = CriarAlocacao(cenario, jogo, Rota.Quitandinha);
        alocacao.AdicionarVan(CriarVan(new[] { bruno.Id, ana.Id }));

        await service.GerarAsync(jogo.Id);

        var pessoas = Assert.Single(renderer.UltimoModelo!.Rotas[0].Vans).Pessoas;
        Assert.Equal(new[] { "Bruno", "Ana" }, pessoas.Select(p => p.Nome));
        Assert.Equal("123.456.789-09", pessoas[0].Cpf);
        Assert.Equal("529.982.247-25", pessoas[1].Cpf);
    }

    [Fact]
    public async Task GerarAsync_LegadoSemCpf_UsaTraco()
    {
        var (service, cenario, renderer) = CriarServico();
        var jogo = CriarJogo(cenario);
        var legado = CriarParticipante(cenario, "Legado");
        TornarLegadoSemCpf(legado);

        var alocacao = CriarAlocacao(cenario, jogo, Rota.Quitandinha);
        alocacao.AdicionarVan(CriarVan(new[] { legado.Id }));

        await service.GerarAsync(jogo.Id);

        var pessoa = Assert.Single(Assert.Single(renderer.UltimoModelo!.Rotas[0].Vans).Pessoas);
        Assert.Equal("Legado", pessoa.Nome);
        Assert.Equal("—", pessoa.Cpf);
    }

    [Fact]
    public async Task GerarAsync_ParticipanteRemovido_UsaTextoETraco()
    {
        var (service, cenario, renderer) = CriarServico();
        var jogo = CriarJogo(cenario);

        var alocacao = CriarAlocacao(cenario, jogo, Rota.Quitandinha);
        alocacao.AdicionarVan(CriarVan(new[] { Guid.NewGuid() }));

        await service.GerarAsync(jogo.Id);

        var pessoa = Assert.Single(Assert.Single(renderer.UltimoModelo!.Rotas[0].Vans).Pessoas);
        Assert.Equal("(participante removido)", pessoa.Nome);
        Assert.Equal("—", pessoa.Cpf);
    }

    [Fact]
    public async Task GerarAsync_IgnoraSpinENaoAlocados()
    {
        var (service, cenario, renderer) = CriarServico();
        var jogo = CriarJogo(cenario);
        var naVan = CriarParticipante(cenario, "Ana");
        var noSpin = CriarParticipante(cenario, "Bruno");
        var escalado = CriarParticipante(cenario, "Carla");

        var alocacao = CriarAlocacao(cenario, jogo, Rota.Quitandinha);
        alocacao.AdicionarVan(CriarVan(new[] { naVan.Id }));
        alocacao.DefinirSpin(new SpinAlocado(new[] { noSpin.Id }));
        alocacao.Escalar(new[] { escalado.Id });

        await service.GerarAsync(jogo.Id);

        var rota = Assert.Single(renderer.UltimoModelo!.Rotas);
        Assert.Equal(new[] { "Ana" }, Assert.Single(rota.Vans).Pessoas.Select(p => p.Nome));
    }

    [Fact]
    public async Task GerarAsync_SemAlocacao_DevolveRotasVaziasENomeDoArquivo()
    {
        var (service, cenario, renderer) = CriarServico();
        var jogo = CriarJogo(cenario);

        var resultado = await service.GerarAsync(jogo.Id);

        Assert.NotNull(resultado);
        Assert.Empty(renderer.UltimoModelo!.Rotas);
        Assert.Equal("vans-2026-10-07.pdf", resultado!.NomeArquivo);
        Assert.Equal(renderer.Conteudo, resultado.Conteudo);
    }

    [Fact]
    public async Task GerarAsync_SomenteSpin_DevolveRotasVazias()
    {
        var (service, cenario, renderer) = CriarServico();
        var jogo = CriarJogo(cenario);
        var noSpin = CriarParticipante(cenario, "Bruno");
        var alocacao = CriarAlocacao(cenario, jogo, Rota.Quitandinha);
        alocacao.DefinirSpin(new SpinAlocado(new[] { noSpin.Id }));

        await service.GerarAsync(jogo.Id);

        Assert.Empty(renderer.UltimoModelo!.Rotas);
    }

    /// <summary>Participante legado (anterior ao Spec 330) tem Cpf = null no banco.</summary>
    private static void TornarLegadoSemCpf(Participante participante)
    {
        typeof(Participante)
            .GetProperty(nameof(Participante.Cpf))!
            .SetValue(participante, null);
    }
}
