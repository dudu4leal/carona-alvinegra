using CaronaAlvinegra.Domain.Entities;
using CaronaAlvinegra.Domain.Enums;
using CaronaAlvinegra.Domain.Exceptions;

namespace CaronaAlvinegra.Domain.Tests;

public class ExplicacaoAlocacaoTests
{
    private static async Task<(CenarioIa Ia, Jogo Jogo, Grupo Grupo)> CriarCenarioComAlocacaoAsync()
    {
        var ia = new CenarioIa();
        var jogo = ia.Base.CriarJogo();
        var grupo = ia.Base.CriarGrupo(1, Rota.Quitandinha);
        ia.Base.Convocar(jogo, grupo);
        ia.Base.Pagar(jogo, grupo);
        await ia.Base.Service.AlocarJogoAsync(jogo.Id);

        return (ia, jogo, grupo);
    }

    [Fact]
    public async Task ExplicarAsync_JogoInexistente_RetornaNull()
    {
        var ia = new CenarioIa();

        var resultado = await ia.Explicacao.ExplicarAsync(Guid.NewGuid(), null);

        Assert.Null(resultado);
    }

    [Fact]
    public async Task ExplicarAsync_SemAlocacao_LancaDomainException()
    {
        var ia = new CenarioIa();
        var jogo = ia.Base.CriarJogo();

        var ex = await Assert.ThrowsAsync<DomainException>(() => ia.Explicacao.ExplicarAsync(jogo.Id, null));

        Assert.Equal(
            "Nenhuma alocação encontrada para o jogo. Rode a alocação antes de pedir a explicação.",
            ex.Message);
    }

    [Fact]
    public async Task ExplicarAsync_RotaSemAlocacao_LancaDomainException()
    {
        var (ia, jogo, _) = await CriarCenarioComAlocacaoAsync();

        var ex = await Assert.ThrowsAsync<DomainException>(
            () => ia.Explicacao.ExplicarAsync(jogo.Id, Rota.Bingen));

        Assert.Equal("Não há alocação para a rota informada.", ex.Message);
    }

    [Fact]
    public async Task ExplicarAsync_SnapshotContemDadosDaAlocacao()
    {
        var (ia, jogo, _) = await CriarCenarioComAlocacaoAsync();
        ia.Llm.Resposta = "explicação";

        var resultado = await ia.Explicacao.ExplicarAsync(jogo.Id, null);

        Assert.NotNull(resultado);
        var prompt = Assert.Single(ia.Llm.Chamadas).Usuario;
        Assert.Contains("\"competicao\":\"BR-26\"", prompt);
        Assert.Contains("\"rota\":\"Quitandinha\"", prompt);
        Assert.Contains("\"vans\":[]", prompt);
        Assert.Contains("\"capacidade\":6", prompt);
        Assert.Contains("\"ocupacao\":1", prompt);
        Assert.Contains("\"pessoas\":[\"P1\"]", prompt);
        Assert.Contains("\"grupos\":[{\"grupo\":\"G1\",\"pessoas\":[\"P1\"]}]", prompt);
    }

    [Fact]
    public async Task ExplicarAsync_PromptNaoContemNomesReaisNemWhatsApp()
    {
        var (ia, jogo, grupo) = await CriarCenarioComAlocacaoAsync();
        ia.Llm.Resposta = "ok";

        await ia.Explicacao.ExplicarAsync(jogo.Id, null);

        var chamada = Assert.Single(ia.Llm.Chamadas);
        var prompt = $"{chamada.Sistema}\n{chamada.Usuario}";
        var participante = grupo.Participantes.First();

        Assert.DoesNotContain(participante.Nome, prompt);
        Assert.DoesNotContain(grupo.Nome, prompt);
        Assert.DoesNotContain(participante.WhatsApp, prompt);
        Assert.Contains("P1", prompt);
        Assert.Contains("G1", prompt);
    }

    [Fact]
    public async Task ExplicarAsync_RestauraRotulosNoTexto()
    {
        var (ia, jogo, grupo) = await CriarCenarioComAlocacaoAsync();
        ia.Llm.Resposta = "P1 (G1) está na spin.";

        var resultado = await ia.Explicacao.ExplicarAsync(jogo.Id, null);

        Assert.NotNull(resultado);
        Assert.Contains(grupo.Participantes.First().Nome, resultado!.Texto);
        Assert.Contains(grupo.Nome, resultado.Texto);
        Assert.DoesNotContain("P1", resultado.Texto);
        Assert.DoesNotContain("G1", resultado.Texto);
    }

    [Fact]
    public async Task ExplicarAsync_RotuloDesconhecidoPermanece()
    {
        var (ia, jogo, _) = await CriarCenarioComAlocacaoAsync();
        ia.Llm.Resposta = "P99 não existe.";

        var resultado = await ia.Explicacao.ExplicarAsync(jogo.Id, null);

        Assert.NotNull(resultado);
        Assert.Equal("P99 não existe.", resultado!.Texto);
    }

    [Fact]
    public async Task ExplicarAsync_NaoAlteraRepositorios()
    {
        var (ia, jogo, _) = await CriarCenarioComAlocacaoAsync();
        ia.Llm.Resposta = "explicação";

        var alocacoesAntes = ia.Base.Alocacoes.Itens.Select(a => a.Id).ToList();
        var vansAntes = ia.Base.Alocacoes.Itens.Sum(a => a.Vans.Count);
        var spinsAntes = ia.Base.Alocacoes.Itens.Count(a => a.Spin is not null);
        var escaladosAntes = ia.Base.Alocacoes.Itens.Sum(a => a.ParticipantesEscalados.Count);
        var participantesAntes = ia.Base.Participantes.Participantes.Count;
        var gruposAntes = ia.Base.Grupos.Grupos.Count;

        await ia.Explicacao.ExplicarAsync(jogo.Id, null);

        Assert.Equal(alocacoesAntes, ia.Base.Alocacoes.Itens.Select(a => a.Id).ToList());
        Assert.Equal(vansAntes, ia.Base.Alocacoes.Itens.Sum(a => a.Vans.Count));
        Assert.Equal(spinsAntes, ia.Base.Alocacoes.Itens.Count(a => a.Spin is not null));
        Assert.Equal(escaladosAntes, ia.Base.Alocacoes.Itens.Sum(a => a.ParticipantesEscalados.Count));
        Assert.Equal(participantesAntes, ia.Base.Participantes.Participantes.Count);
        Assert.Equal(gruposAntes, ia.Base.Grupos.Grupos.Count);
    }

    [Fact]
    public async Task ExplicarAsync_ParticipanteRemovidoDoCadastro_UsaPlaceholder()
    {
        var (ia, jogo, grupo) = await CriarCenarioComAlocacaoAsync();
        var participante = grupo.Participantes.First();
        ia.Base.Participantes.Participantes.Remove(participante);
        ia.Llm.Resposta = "P1 está alocado.";

        var resultado = await ia.Explicacao.ExplicarAsync(jogo.Id, null);

        Assert.NotNull(resultado);
        var prompt = Assert.Single(ia.Llm.Chamadas).Usuario;
        Assert.Contains("P1", prompt);
        Assert.Equal("(participante removido) está alocado.", resultado!.Texto);
    }

    [Fact]
    public async Task ExplicarAsync_ComRota_FiltraSnapshot()
    {
        var (ia, jogo, _) = await CriarCenarioComAlocacaoAsync();
        ia.Llm.Resposta = "explicação";

        var resultado = await ia.Explicacao.ExplicarAsync(jogo.Id, Rota.Quitandinha);

        Assert.NotNull(resultado);
        var prompt = Assert.Single(ia.Llm.Chamadas).Usuario;
        Assert.Contains("\"rota\":\"Quitandinha\"", prompt);
        Assert.DoesNotContain("\"rota\":\"Bingen\"", prompt);
    }
}
