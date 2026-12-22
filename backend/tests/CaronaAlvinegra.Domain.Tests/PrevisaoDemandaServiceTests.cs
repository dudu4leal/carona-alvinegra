using CaronaAlvinegra.Application.Dtos;
using CaronaAlvinegra.Application.Services;
using CaronaAlvinegra.Domain.Entities;
using CaronaAlvinegra.Domain.Enums;
using CaronaAlvinegra.Domain.Services;

namespace CaronaAlvinegra.Domain.Tests;

public class PrevisaoDemandaServiceTests
{
    private static readonly Guid JogoId = Guid.Parse("33333333-3333-3333-3333-333333333333");

    private sealed class Cenario
    {
        public FakeJogoRepository Jogos { get; } = new();
        public FakeCheckinEmbarqueRepository Checkins { get; } = new();
        public FakeParticipanteRepository Participantes { get; } = new();
        public FakePrevisorDemanda Previsor { get; } = new();
        public Competicao Competicao { get; } = new("Brasileirão 2026", "BR-26");
        public Adversario Adversario { get; } = new("Vasco");
        public PrevisaoDemandaService Service { get; }

        public Cenario()
        {
            Service = new PrevisaoDemandaService(Jogos, Checkins, Participantes, Previsor);
        }

        public Jogo CriarJogo(DateTime data, TimeOnly? horario = null)
        {
            var jogo = new Jogo(
                Competicao,
                Adversario,
                EstadioDeTeste.Criar(),
                data,
                horario ?? new TimeOnly(17, 0),
                "Praça 14 bis");

            Jogos.Jogos.Add(jogo);
            return jogo;
        }

        public Participante CriarParticipante(Rota rota)
        {
            var participante = new Participante($"P{Guid.NewGuid():N}", "24999999999", CpfDeTeste.Valido, rota);
            Participantes.Participantes.Add(participante);
            return participante;
        }

        public CheckinEmbarque Embarcar(Jogo jogo, Participante participante)
        {
            var checkin = new CheckinEmbarque(
                participante.Id,
                jogo.Id,
                new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc));

            Checkins.Checkins.Add(checkin);
            return checkin;
        }
    }

    private static DateTime Data(int ano, int mes, int dia) =>
        new(ano, mes, dia, 0, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task PreverAsync_JogoInexistente_RetornaNull()
    {
        var cenario = new Cenario();

        var resultado = await cenario.Service.PreverAsync(Guid.NewGuid());

        Assert.Null(resultado);
        Assert.Null(cenario.Previsor.UltimasObservacoes);
    }

    [Fact]
    public async Task PreverAsync_MontaObservacoesDuasPorJogoObservado()
    {
        var cenario = new Cenario();
        var alvo = cenario.CriarJogo(Data(2026, 3, 4));
        var anterior = cenario.CriarJogo(Data(2026, 2, 4));
        var quitandinha = cenario.CriarParticipante(Rota.Quitandinha);
        var bingen = cenario.CriarParticipante(Rota.Bingen);
        cenario.Embarcar(anterior, quitandinha);
        cenario.Embarcar(anterior, bingen);

        var resultado = await cenario.Service.PreverAsync(alvo.Id);

        Assert.NotNull(resultado);
        Assert.Equal(2, resultado!.Observacoes);

        var observacoes = cenario.Previsor.UltimasObservacoes!;
        Assert.Equal(2, observacoes.Count);
        Assert.Equal(Rota.Quitandinha, observacoes[0].Rota);
        Assert.Equal(1, observacoes[0].Embarcados);
        Assert.Equal(Rota.Bingen, observacoes[1].Rota);
        Assert.Equal(1, observacoes[1].Embarcados);
        Assert.Equal(alvo.AdversarioId, cenario.Previsor.UltimoAlvo!.AdversarioId);
        Assert.Equal(alvo.CompeticaoId, cenario.Previsor.UltimoAlvo!.CompeticaoId);
    }

    [Fact]
    public async Task PreverAsync_IgnoraJogoAtualEFuturo()
    {
        var cenario = new Cenario();
        var anterior = cenario.CriarJogo(Data(2026, 2, 4));
        var alvo = cenario.CriarJogo(Data(2026, 3, 4));
        var futuro = cenario.CriarJogo(Data(2026, 4, 4));
        var participante = cenario.CriarParticipante(Rota.Quitandinha);
        cenario.Embarcar(anterior, participante);
        cenario.Embarcar(alvo, participante);
        cenario.Embarcar(futuro, participante);

        var resultado = await cenario.Service.PreverAsync(alvo.Id);

        Assert.NotNull(resultado);
        Assert.Equal(2, resultado!.Observacoes);
        Assert.All(cenario.Previsor.UltimasObservacoes!, o => Assert.Equal(anterior.Data, o.Data));
    }

    [Fact]
    public async Task PreverAsync_IgnoraDesembarcouEParticipanteRemovido()
    {
        var cenario = new Cenario();
        var alvo = cenario.CriarJogo(Data(2026, 3, 4));
        var anterior = cenario.CriarJogo(Data(2026, 2, 4));
        var desembarcou = cenario.Embarcar(anterior, cenario.CriarParticipante(Rota.Quitandinha));
        desembarcou.DesembarcarIda();
        var removido = cenario.CriarParticipante(Rota.Quitandinha);
        cenario.Embarcar(anterior, removido);
        cenario.Participantes.Participantes.Remove(removido);

        var resultado = await cenario.Service.PreverAsync(alvo.Id);

        Assert.NotNull(resultado);
        Assert.Equal(2, resultado!.Observacoes);
        Assert.All(cenario.Previsor.UltimasObservacoes!, o => Assert.Equal(0, o.Embarcados));
    }

    [Fact]
    public async Task PreverAsync_JogoSemCheckinNaoEntra()
    {
        var cenario = new Cenario();
        var alvo = cenario.CriarJogo(Data(2026, 3, 4));
        cenario.CriarJogo(Data(2026, 2, 4));
        var comCheckin = cenario.CriarJogo(Data(2026, 1, 4));
        cenario.Embarcar(comCheckin, cenario.CriarParticipante(Rota.Bingen));

        var resultado = await cenario.Service.PreverAsync(alvo.Id);

        Assert.NotNull(resultado);
        Assert.Equal(2, resultado!.Observacoes);
        Assert.All(cenario.Previsor.UltimasObservacoes!, o => Assert.Equal(comCheckin.Data, o.Data));
    }

    [Fact]
    public async Task PreverAsync_CalculaSugestaoEMensagens()
    {
        var cenario = new Cenario();
        var alvo = cenario.CriarJogo(Data(2026, 3, 4));
        cenario.Previsor.Resultado = new ResultadoPrevisao(
            "regressao",
            new List<ResultadoPrevisaoRota>
            {
                new(Rota.Quitandinha, 18, 15, 21),
                new(Rota.Bingen, 9, 7, 11)
            });

        var resultado = await cenario.Service.PreverAsync(alvo.Id);

        Assert.NotNull(resultado);
        Assert.Equal("regressao", resultado!.Metodo);
        Assert.Equal(2, resultado.Rotas.Count);
        Assert.Equal(Rota.Quitandinha, resultado.Rotas[0].Rota);
        Assert.Equal((1, 1, 0), (resultado.Rotas[0].Vans, resultado.Rotas[0].Spins, resultado.Rotas[0].Escalar));
        Assert.Equal("18 embarcados (15–21): abrir 1 van + 1 spin.", resultado.Rotas[0].Mensagem);
        Assert.Equal(Rota.Bingen, resultado.Rotas[1].Rota);
        Assert.Equal((0, 0, 9), (resultado.Rotas[1].Vans, resultado.Rotas[1].Spins, resultado.Rotas[1].Escalar));
        Assert.Equal("9 embarcados (7–11): não fecha van nem spin — decidir.", resultado.Rotas[1].Mensagem);
    }

    [Fact]
    public async Task PreverAsync_SomenteVansOuSomenteSpin_MensagensEPluralizacao()
    {
        var cenario = new Cenario();
        var alvo = cenario.CriarJogo(Data(2026, 3, 4));
        cenario.Previsor.Resultado = new ResultadoPrevisao(
            "regressao",
            new List<ResultadoPrevisaoRota>
            {
                new(Rota.Quitandinha, 30, 28, 32),
                new(Rota.Bingen, 5, 4, 6)
            });

        var resultado = await cenario.Service.PreverAsync(alvo.Id);

        Assert.NotNull(resultado);
        Assert.Equal((2, 0, 0), (resultado!.Rotas[0].Vans, resultado.Rotas[0].Spins, resultado.Rotas[0].Escalar));
        Assert.Equal("30 embarcados (28–32): abrir 2 vans.", resultado.Rotas[0].Mensagem);
        Assert.Equal((0, 1, 0), (resultado.Rotas[1].Vans, resultado.Rotas[1].Spins, resultado.Rotas[1].Escalar));
        Assert.Equal("5 embarcados (4–6): abrir 1 spin (não fecha van).", resultado.Rotas[1].Mensagem);
    }

    [Fact]
    public async Task PreverAsync_PrevistoZero_MensagemSemPrevisao()
    {
        var cenario = new Cenario();
        var alvo = cenario.CriarJogo(Data(2026, 3, 4));
        cenario.Previsor.Resultado = new ResultadoPrevisao(
            "media-movel",
            new List<ResultadoPrevisaoRota>
            {
                new(Rota.Quitandinha, 0, 0, 1),
                new(Rota.Bingen, 0, 0, 1)
            });

        var resultado = await cenario.Service.PreverAsync(alvo.Id);

        Assert.NotNull(resultado);
        Assert.Equal("0 embarcados (0–1): sem previsão de passageiros.", resultado!.Rotas[0].Mensagem);
        Assert.Equal((0, 0, 0), (resultado.Rotas[0].Vans, resultado.Rotas[0].Spins, resultado.Rotas[0].Escalar));
    }

    [Fact]
    public async Task PreverAsync_RotaSemPrevisao_RetornaNullSugestaoZero()
    {
        var cenario = new Cenario();
        var alvo = cenario.CriarJogo(Data(2026, 3, 4));

        var resultado = await cenario.Service.PreverAsync(alvo.Id);

        Assert.NotNull(resultado);
        Assert.Equal("sem-historico", resultado!.Metodo);
        foreach (var rota in resultado.Rotas)
        {
            Assert.Null(rota.Previsto);
            Assert.Null(rota.FaixaMin);
            Assert.Null(rota.FaixaMax);
            Assert.Equal(0, rota.Vans);
            Assert.Equal(0, rota.Spins);
            Assert.Equal(0, rota.Escalar);
            Assert.Equal("Sem histórico de embarques para esta rota.", rota.Mensagem);
        }
    }

    [Fact]
    public void FormatarTexto_Regressao_TextoExato()
    {
        var previsao = new PrevisaoDemandaResponse(
            JogoId,
            "regressao",
            34,
            new List<PrevisaoRotaResponse>
            {
                new(Rota.Quitandinha, 18, 15, 21, 1, 1, 0, "18 embarcados (15–21): abrir 1 van + 1 spin."),
                new(Rota.Bingen, 9, 7, 11, 0, 0, 9, "9 embarcados (7–11): não fecha van nem spin — decidir.")
            });

        var texto = PrevisaoDemandaService.FormatarTexto(previsao, "BR-26", "Vasco");

        var esperado = string.Join("\n",
            "Previsão de demanda — BR-26 x Vasco",
            "Método: regressão linear (34 observações)",
            "Quitandinha: 18 embarcados (15–21): abrir 1 van + 1 spin.",
            "Bingen: 9 embarcados (7–11): não fecha van nem spin — decidir.");

        Assert.Equal(esperado, texto);
    }

    [Fact]
    public void FormatarTexto_MediaMovelESemHistorico_Rotulos()
    {
        var rotas = new List<PrevisaoRotaResponse>
        {
            new(Rota.Quitandinha, null, null, null, 0, 0, 0, "Sem histórico de embarques para esta rota."),
            new(Rota.Bingen, null, null, null, 0, 0, 0, "Sem histórico de embarques para esta rota.")
        };

        var mediaMovel = PrevisaoDemandaService.FormatarTexto(
            new PrevisaoDemandaResponse(JogoId, "media-movel", 6, rotas),
            "BR-26",
            "Vasco");
        var semHistorico = PrevisaoDemandaService.FormatarTexto(
            new PrevisaoDemandaResponse(JogoId, "sem-historico", 0, rotas),
            "BR-26",
            "Vasco");

        Assert.Contains("Método: média móvel (6 observações)", mediaMovel);
        Assert.Contains("Método: sem histórico (0 observações)", semHistorico);
    }
}
