using CaronaAlvinegra.Application.Services;
using CaronaAlvinegra.Domain.Entities;
using CaronaAlvinegra.Domain.Enums;

namespace CaronaAlvinegra.Domain.Tests;

internal sealed class RelogioFixo : TimeProvider
{
    private readonly DateTimeOffset _agora;

    public RelogioFixo(DateTime agoraUtc) =>
        _agora = new DateTimeOffset(DateTime.SpecifyKind(agoraUtc, DateTimeKind.Utc));

    public override DateTimeOffset GetUtcNow() => _agora;
}

internal sealed class CenarioPainel
{
    public CenarioAlocacao Base { get; } = new();
    public FakeAdversarioRepository Adversarios { get; } = new();
    public FakeCompeticaoRepository Competicoes { get; } = new();
    public FakeEstadioRepository Estadios { get; } = new();
    public DateTime AgoraUtc { get; set; } = new(2026, 10, 7, 15, 0, 0, DateTimeKind.Utc);
    public PainelService Service => new(
        Base.Jogos, Base.Participantes, Base.Grupos, Adversarios, Competicoes, Estadios,
        Base.Service,
        new ConvocacaoService(Base.Jogos, Base.Participantes, Base.Pagamentos, Base.Convocacoes, Base.Checkins, Base.Creditos),
        new RelogioFixo(AgoraUtc));

    public Jogo CriarJogoEm(DateTime data, TimeOnly? hora = null, Adversario? adversario = null)
    {
        var jogo = new Jogo(
            Base.Competicao,
            adversario ?? Base.Adversario,
            Base.Estadio,
            data,
            hora ?? new TimeOnly(17, 0),
            "Praça 14 bis");
        Base.Jogos.Jogos.Add(jogo);
        return jogo;
    }
}

public class PainelServiceTests
{
    private static DateTime Data(int ano, int mes, int dia) => new(ano, mes, dia);

    [Fact]
    public async Task SemJogos_PainelVazio()
    {
        var cenario = new CenarioPainel();
        cenario.Base.CriarGrupo(2);
        cenario.Adversarios.Adversarios.Add(new Adversario("Vasco"));
        cenario.Competicoes.Competicoes.Add(new Competicao("Brasileirão 2026", "BR-26"));

        var painel = await cenario.Service.ObterAsync();

        Assert.Null(painel.ProximoJogo);
        Assert.False(painel.EhDiaDoJogo);
        Assert.Null(painel.DiasAteProximoJogo);
        Assert.Equal(0, painel.JogosFuturos);
        Assert.Empty(painel.ProximosJogos);
        Assert.Empty(painel.Rotas);
        Assert.Equal(new { Total = 0, Pagos = 0, NaoPagos = 0 },
            new { painel.Convocacao.Total, painel.Convocacao.Pagos, painel.Convocacao.NaoPagos });
        Assert.Equal(new { Participantes = 2, Grupos = 1, Adversarios = 1, Competicoes = 1, Estadios = 0 },
            new
            {
                painel.Cadastros.Participantes,
                painel.Cadastros.Grupos,
                painel.Cadastros.Adversarios,
                painel.Cadastros.Competicoes,
                painel.Cadastros.Estadios,
            });
    }

    [Fact]
    public async Task ProximoJogo_TrazEstadio()
    {
        var cenario = new CenarioPainel();
        cenario.CriarJogoEm(Data(2026, 10, 7));
        cenario.Estadios.Estadios.Add(cenario.Base.Estadio);

        var painel = await cenario.Service.ObterAsync();

        Assert.NotNull(painel.ProximoJogo);
        Assert.Equal(cenario.Base.Estadio.Id, painel.ProximoJogo!.EstadioId);
        Assert.Equal(EstadioDeTeste.NomePadrao, painel.ProximoJogo.EstadioNome);
        Assert.Equal(EstadioDeTeste.CidadePadrao, painel.ProximoJogo.EstadioCidade);
        Assert.Equal(1, painel.Cadastros.Estadios);
    }

    [Fact]
    public async Task JogoDeOntem_NaoEhProximo()
    {
        var cenario = new CenarioPainel();
        cenario.CriarJogoEm(Data(2026, 10, 6));

        var painel = await cenario.Service.ObterAsync();

        Assert.Null(painel.ProximoJogo);
        Assert.Equal(0, painel.JogosFuturos);
    }

    [Fact]
    public async Task JogoDeHoje_EhDiaDoJogo()
    {
        var cenario = new CenarioPainel();
        var jogo = cenario.CriarJogoEm(Data(2026, 10, 7));

        var painel = await cenario.Service.ObterAsync();

        Assert.NotNull(painel.ProximoJogo);
        Assert.Equal(jogo.Id, painel.ProximoJogo!.Id);
        Assert.True(painel.EhDiaDoJogo);
        Assert.Equal(0, painel.DiasAteProximoJogo);
        Assert.Equal(1, painel.JogosFuturos);
    }

    [Fact]
    public async Task JogoDeHojeComSaidaPassada_ContinuaProximo()
    {
        var cenario = new CenarioPainel { AgoraUtc = new DateTime(2026, 10, 7, 23, 0, 0, DateTimeKind.Utc) };
        var jogo = cenario.CriarJogoEm(Data(2026, 10, 7), new TimeOnly(17, 0));

        var painel = await cenario.Service.ObterAsync();

        Assert.NotNull(painel.ProximoJogo);
        Assert.Equal(jogo.Id, painel.ProximoJogo!.Id);
        Assert.True(painel.EhDiaDoJogo);
        Assert.Equal(0, painel.DiasAteProximoJogo);
    }

    [Fact]
    public async Task ViradaDeDiaEmBrasilia()
    {
        var cenario = new CenarioPainel { AgoraUtc = new DateTime(2026, 10, 8, 2, 0, 0, DateTimeKind.Utc) };
        var jogo = cenario.CriarJogoEm(Data(2026, 10, 7));

        var painel = await cenario.Service.ObterAsync();

        Assert.Equal(new DateOnly(2026, 10, 7), painel.HojeBrasilia);
        Assert.NotNull(painel.ProximoJogo);
        Assert.Equal(jogo.Id, painel.ProximoJogo!.Id);
        Assert.True(painel.EhDiaDoJogo);
        Assert.Equal(0, painel.DiasAteProximoJogo);
    }

    [Fact]
    public async Task OrdenaPorDataHoraEId()
    {
        var cenario = new CenarioPainel();
        var dia8Noite = cenario.CriarJogoEm(Data(2026, 10, 8), new TimeOnly(20, 0));
        var dia7Tarde = cenario.CriarJogoEm(Data(2026, 10, 7), new TimeOnly(17, 0));
        var dia8Manha = cenario.CriarJogoEm(Data(2026, 10, 8), new TimeOnly(9, 0));
        var empateA = cenario.CriarJogoEm(Data(2026, 10, 9), new TimeOnly(17, 0));
        var empateB = cenario.CriarJogoEm(Data(2026, 10, 9), new TimeOnly(17, 0));

        var painel = await cenario.Service.ObterAsync();

        var esperado = new[] { dia7Tarde, dia8Manha, dia8Noite, empateA, empateB }
            .OrderBy(jogo => jogo.Data)
            .ThenBy(jogo => jogo.HorarioSaida)
            .ThenBy(jogo => jogo.Id)
            .Select(jogo => jogo.Id)
            .ToList();

        Assert.Equal(esperado, painel.ProximosJogos.Select(jogo => jogo.Id).ToList());
        Assert.Equal(esperado[0], painel.ProximoJogo!.Id);
    }

    [Fact]
    public async Task DiasAteProximoJogo()
    {
        var cenario = new CenarioPainel();
        cenario.CriarJogoEm(Data(2026, 10, 10));

        var painel = await cenario.Service.ObterAsync();

        Assert.Equal(3, painel.DiasAteProximoJogo);
        Assert.False(painel.EhDiaDoJogo);
    }

    [Fact]
    public async Task ProximosJogos_LimitaEmCinco()
    {
        var cenario = new CenarioPainel();
        var jogos = new List<Jogo>();

        for (var dia = 7; dia <= 13; dia++)
            jogos.Add(cenario.CriarJogoEm(Data(2026, 10, dia)));

        var painel = await cenario.Service.ObterAsync();

        Assert.Equal(5, painel.ProximosJogos.Count);
        Assert.Equal(7, painel.JogosFuturos);
        Assert.Equal(painel.ProximoJogo!.Id, painel.ProximosJogos[0].Id);
        Assert.Equal(jogos[0].Id, painel.ProximosJogos[0].Id);
    }

    [Fact]
    public async Task Convocacao_ContaPagosENaoPagos()
    {
        var cenario = new CenarioPainel();
        var jogo = cenario.CriarJogoEm(Data(2026, 10, 7));
        var pago1 = cenario.Base.CriarSolo();
        var pago2 = cenario.Base.CriarSolo();
        var pendente = cenario.Base.CriarSolo();

        cenario.Base.Pagar(jogo, pago1);
        cenario.Base.Pagar(jogo, pago2);
        cenario.Base.Convocar(jogo, pendente);

        var painel = await cenario.Service.ObterAsync();

        Assert.Equal(3, painel.Convocacao.Total);
        Assert.Equal(2, painel.Convocacao.Pagos);
        Assert.Equal(1, painel.Convocacao.NaoPagos);
    }

    [Fact]
    public async Task Rotas_VemDoResumoDaAlocacao()
    {
        var cenario = new CenarioPainel();
        var jogo = cenario.CriarJogoEm(Data(2026, 10, 7));
        var grupo = cenario.Base.CriarGrupo(12, Rota.Quitandinha);

        cenario.Base.Pagar(jogo, grupo);

        var painel = await cenario.Service.ObterAsync();

        var rota = Assert.Single(painel.Rotas);
        Assert.Equal(Rota.Quitandinha, rota.Rota);
        Assert.Equal(12, rota.Confirmados);
        Assert.True(rota.VanPossivel);
        Assert.Equal(0, rota.FaltamParaVan);
    }

    [Fact]
    public async Task SemConvocados_RotasVazio()
    {
        var cenario = new CenarioPainel();
        cenario.CriarJogoEm(Data(2026, 10, 7));

        var painel = await cenario.Service.ObterAsync();

        Assert.Empty(painel.Rotas);
        Assert.Equal(0, painel.Convocacao.Total);
        Assert.Equal(0, painel.Convocacao.Pagos);
        Assert.Equal(0, painel.Convocacao.NaoPagos);
    }

    [Fact]
    public async Task Cadastros_ContaEntidades()
    {
        var cenario = new CenarioPainel();
        cenario.Base.CriarGrupo(2);
        cenario.Adversarios.Adversarios.Add(new Adversario("Vasco"));
        cenario.Competicoes.Competicoes.Add(new Competicao("Brasileirão 2026", "BR-26"));

        var painel = await cenario.Service.ObterAsync();

        Assert.Equal(2, painel.Cadastros.Participantes);
        Assert.Equal(1, painel.Cadastros.Grupos);
        Assert.Equal(1, painel.Cadastros.Adversarios);
        Assert.Equal(1, painel.Cadastros.Competicoes);
    }

    [Fact]
    public async Task AdversarioLogo_Propagado()
    {
        var cenario = new CenarioPainel();
        var comLogo = new Adversario("Vasco");
        comLogo.DefinirLogo(new byte[] { 1, 2, 3 }, "image/png");
        var semLogo = new Adversario("Flamengo");

        var jogoComLogo = cenario.CriarJogoEm(Data(2026, 10, 7), new TimeOnly(17, 0), comLogo);
        var jogoSemLogo = cenario.CriarJogoEm(Data(2026, 10, 7), new TimeOnly(18, 0), semLogo);

        var painel = await cenario.Service.ObterAsync();

        Assert.Equal(jogoComLogo.Id, painel.ProximoJogo!.Id);
        Assert.Equal("data:image/png;base64,AQID", painel.ProximoJogo.AdversarioLogo);

        var segundo = painel.ProximosJogos.Single(jogo => jogo.Id == jogoSemLogo.Id);
        Assert.Null(segundo.AdversarioLogo);
    }

    [Fact]
    public async Task JogoFinalizado_NaoApareceComoProximoNemNosFuturos()
    {
        var cenario = new CenarioPainel();
        cenario.Base.CriarGrupo(2);
        var finalizado = cenario.CriarJogoEm(Data(2026, 10, 7), new TimeOnly(17, 0));
        JogoDeTeste.Finalizar(finalizado);
        var aberto = cenario.CriarJogoEm(Data(2026, 10, 8), new TimeOnly(17, 0));

        var painel = await cenario.Service.ObterAsync();

        Assert.Equal(aberto.Id, painel.ProximoJogo!.Id);
        Assert.DoesNotContain(painel.ProximosJogos, jogo => jogo.Id == finalizado.Id);
        Assert.Equal(1, painel.JogosFuturos);
    }
}
