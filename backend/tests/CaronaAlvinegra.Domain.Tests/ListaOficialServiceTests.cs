using CaronaAlvinegra.Application.Interfaces;
using CaronaAlvinegra.Application.Services;
using CaronaAlvinegra.Domain.Entities;
using CaronaAlvinegra.Domain.Enums;
using CaronaAlvinegra.Domain.Exceptions;

namespace CaronaAlvinegra.Domain.Tests;

public class ListaOficialServiceTests
{
    private const string RodapeEsperado =
        "❌ Não é permiti atraso\n" +
        "❌ Não é permitido o uso de drogas.\n" +
        "💯 Volta será uma hora após o jogo, com tolerância de 10 minutos. Caso não apareça, o responsável da van está autorizado a partir sem você.\n" +
        "✅ O carona não é meu, é nosso então, cuide dele!";

    private sealed class FakeJogoRepository : IJogoRepository
    {
        public List<Jogo> Jogos { get; } = new();

        public Task<Jogo?> GetByIdAsync(Guid id) =>
            Task.FromResult(Jogos.FirstOrDefault(j => j.Id == id));

        public Task<List<Jogo>> GetAllAsync() => Task.FromResult(Jogos.ToList());

        public Task<bool> ExistsByAdversarioAsync(Guid adversarioId) =>
            Task.FromResult(Jogos.Any(j => j.AdversarioId == adversarioId));

        public Task<bool> ExistsByCompeticaoAsync(Guid competicaoId) =>
            Task.FromResult(Jogos.Any(j => j.CompeticaoId == competicaoId));

        public Task<bool> ExistsByEstadioAsync(Guid estadioId) =>
            Task.FromResult(Jogos.Any(j => j.EstadioId == estadioId));

        public Task<List<int>> GetAnosComJogoFinalizadoAsync() =>
            Task.FromResult(Jogos.Where(j => j.Finalizado).Select(j => j.Data.Year).Distinct().ToList());

        public Task AddAsync(Jogo jogo)
        {
            Jogos.Add(jogo);
            return Task.CompletedTask;
        }

        public void Update(Jogo jogo) { }

        public void Remove(Jogo jogo) => Jogos.Remove(jogo);

        public Task SaveChangesAsync() => Task.CompletedTask;
    }

    private sealed class FakeAlocacaoRepository : IAlocacaoRepository
    {
        public List<Alocacao> Itens { get; } = new();

        public Task AddAsync(Alocacao alocacao)
        {
            Itens.Add(alocacao);
            return Task.CompletedTask;
        }

        public Task<List<Alocacao>> GetByJogoAsync(Guid jogoId) =>
            Task.FromResult(Itens.Where(a => a.JogoId == jogoId).ToList());

        public Task<List<Guid>> GetJogoIdsPorResponsavelAsync(Guid participanteId) =>
            Task.FromResult(Itens
                .Where(a => a.Vans.Any(v => v.ResponsavelId == participanteId))
                .Select(a => a.JogoId)
                .Distinct()
                .ToList());

        public Task RemoveByJogoAsync(Guid jogoId)
        {
            Itens.RemoveAll(a => a.JogoId == jogoId);
            return Task.CompletedTask;
        }

        public Task SaveChangesAsync() => Task.CompletedTask;

        public void AddVan(VanAlocada van) { }

        public void AddSpin(SpinAlocado spin) { }
    }

    private sealed class FakeParticipanteRepository : IParticipanteRepository
    {
        public List<Participante> Participantes { get; } = new();

        public Task<Participante?> GetByIdAsync(Guid id) =>
            Task.FromResult(Participantes.FirstOrDefault(p => p.Id == id));

        public Task<List<Participante>> GetByIdsAsync(IEnumerable<Guid> ids)
        {
            var lista = ids.ToList();
            return Task.FromResult(Participantes.Where(p => lista.Contains(p.Id)).ToList());
        }

        public Task<List<Participante>> GetAllAsync(Guid? grupoId = null) =>
            Task.FromResult(grupoId.HasValue
                ? Participantes.Where(p => p.GrupoId == grupoId.Value).ToList()
                : Participantes.ToList());

        public Task AddAsync(Participante participante)
        {
            Participantes.Add(participante);
            return Task.CompletedTask;
        }

        public void Update(Participante participante) { }

        public void Remove(Participante participante) => Participantes.Remove(participante);

        public Task<int> CountByGrupoAsync(Guid grupoId) =>
            Task.FromResult(Participantes.Count(p => p.GrupoId == grupoId));

        public Task<bool> ExistsByCpfAsync(string cpf, Guid? ignorarId) =>
            Task.FromResult(Participantes.Any(p =>
                p.Cpf == cpf && (ignorarId == null || p.Id != ignorarId)));

        public Task SaveChangesAsync() => Task.CompletedTask;
    }

    private static (
        ListaOficialService Service,
        FakeJogoRepository Jogos,
        FakeAlocacaoRepository Alocacoes,
        FakeParticipanteRepository Participantes) CriarServico()
    {
        var jogos = new FakeJogoRepository();
        var alocacoes = new FakeAlocacaoRepository();
        var participantes = new FakeParticipanteRepository();

        return (new ListaOficialService(jogos, alocacoes, participantes), jogos, alocacoes, participantes);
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

    private static Grupo CriarGrupo(
        FakeParticipanteRepository participantes,
        Rota rota,
        params string[] nomes)
    {
        var grupo = new Grupo("Grupo Alvinegro", rota);

        foreach (var nome in nomes)
        {
            var participante = new Participante(nome, "24999999999", CpfDeTeste.Valido, rota, grupo.Id);
            grupo.AdicionarParticipante(participante);
            participantes.Participantes.Add(participante);
        }

        return grupo;
    }

    private static Alocacao CriarAlocacaoComVan(Jogo jogo, Grupo grupo, Guid responsavelId, Rota rota)
    {
        var alocacao = new Alocacao(jogo.Id, rota);
        alocacao.AdicionarVan(new VanAlocada(
            string.Empty,
            responsavelId,
            grupo.Participantes.Select(p => p.Id).ToList()));

        return alocacao;
    }

    [Fact]
    public async Task GerarAsync_Cabecalho_ContemFormatoOficial()
    {
        var (service, jogos, alocacoes, participantes) = CriarServico();
        var jogo = CriarJogo(jogos);
        var grupo = CriarGrupo(participantes, Rota.Bingen, "Daodock", "Nicolle");
        alocacoes.Itens.Add(CriarAlocacaoComVan(jogo, grupo, grupo.Participantes.First().Id, Rota.Bingen));

        var resposta = await service.GerarAsync(jogo.Id);

        Assert.NotNull(resposta);
        Assert.StartsWith(
            "LISTA OFICIAL\n" +
            "BR-26\n" +
            "Data: 7-10, Quarta\n" +
            "Saída, 17:00\n" +
            "Embarque: Praça 14 bis ✈️\n" +
            "Estádio: Maracanã (Rio de Janeiro)\n" +
            "Botafogo x Vasco",
            resposta!.Texto);
        Assert.Contains("Van 1 🚐 🚐 ( Bingen)", resposta.Texto);
    }

    [Fact]
    public async Task GerarAsync_JogoLegadoSemEstadio_CabecalhoSemLinhaDeEstadio()
    {
        var (service, jogos, alocacoes, participantes) = CriarServico();
        var jogo = CriarJogo(jogos);
        EstadioDeTeste.RemoverDoJogo(jogo);
        var grupo = CriarGrupo(participantes, Rota.Bingen, "Daodock", "Nicolle");
        alocacoes.Itens.Add(CriarAlocacaoComVan(jogo, grupo, grupo.Participantes.First().Id, Rota.Bingen));

        var resposta = await service.GerarAsync(jogo.Id);

        Assert.NotNull(resposta);
        Assert.DoesNotContain("Estádio:", resposta!.Texto);
        Assert.Contains("Embarque: Praça 14 bis ✈️\nBotafogo x Vasco", resposta.Texto);
    }

    [Fact]
    public async Task GerarAsync_Responsavel_AparecePrimeiroComResp()
    {
        var (service, jogos, alocacoes, participantes) = CriarServico();
        var jogo = CriarJogo(jogos);
        var grupo = CriarGrupo(participantes, Rota.Bingen, "Nicolle", "Daodock");
        var responsavel = grupo.Participantes.Last().Id;
        alocacoes.Itens.Add(CriarAlocacaoComVan(jogo, grupo, responsavel, Rota.Bingen));

        var resposta = await service.GerarAsync(jogo.Id);

        Assert.NotNull(resposta);
        Assert.Contains("1- ✅ Daodock( Resp)\n2- ✅ Nicolle", resposta!.Texto);
    }

    [Fact]
    public async Task GerarAsync_ResponsavelInexistente_NaoMarcaResp()
    {
        var (service, jogos, alocacoes, participantes) = CriarServico();
        var jogo = CriarJogo(jogos);
        var grupo = CriarGrupo(participantes, Rota.Bingen, "Daodock", "Nicolle");
        alocacoes.Itens.Add(CriarAlocacaoComVan(jogo, grupo, Guid.NewGuid(), Rota.Bingen));

        var resposta = await service.GerarAsync(jogo.Id);

        Assert.NotNull(resposta);
        Assert.DoesNotContain("( Resp)", resposta!.Texto);
        Assert.Contains("1- ✅ Daodock\n2- ✅ Nicolle", resposta.Texto);
    }

    [Fact]
    public async Task GerarAsync_RodapeFixo_Presente()
    {
        var (service, jogos, alocacoes, participantes) = CriarServico();
        var jogo = CriarJogo(jogos);
        var grupo = CriarGrupo(participantes, Rota.Bingen, "Daodock");
        alocacoes.Itens.Add(CriarAlocacaoComVan(jogo, grupo, grupo.Participantes.First().Id, Rota.Bingen));

        var resposta = await service.GerarAsync(jogo.Id);

        Assert.NotNull(resposta);
        Assert.EndsWith(RodapeEsperado, resposta!.Texto);
    }

    [Fact]
    public async Task GerarAsync_SemSpin_OmiteBloco()
    {
        var (service, jogos, alocacoes, participantes) = CriarServico();
        var jogo = CriarJogo(jogos);
        var grupo = CriarGrupo(participantes, Rota.Bingen, "Daodock");
        alocacoes.Itens.Add(CriarAlocacaoComVan(jogo, grupo, Guid.Empty, Rota.Bingen));

        var resposta = await service.GerarAsync(jogo.Id);

        Assert.NotNull(resposta);
        Assert.DoesNotContain("Spin", resposta!.Texto);
    }

    [Fact]
    public async Task GerarAsync_ComSpin_IncluiBloco()
    {
        var (service, jogos, alocacoes, participantes) = CriarServico();
        var jogo = CriarJogo(jogos);
        var grupo = CriarGrupo(participantes, Rota.Bingen, "Jones");
        var alocacao = new Alocacao(jogo.Id, Rota.Bingen);
        alocacao.DefinirSpin(new SpinAlocado(grupo.Participantes.Select(p => p.Id).ToList()));
        alocacoes.Itens.Add(alocacao);

        var resposta = await service.GerarAsync(jogo.Id);

        Assert.NotNull(resposta);
        Assert.Contains("Spin\n1- ✅ Jones", resposta!.Texto);
    }

    [Fact]
    public async Task GerarAsync_JogoInexistente_RetornaNull()
    {
        var (service, _, _, _) = CriarServico();

        Assert.Null(await service.GerarAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task GerarAsync_SemAlocacao_LancaDomainException()
    {
        var (service, jogos, _, _) = CriarServico();
        var jogo = CriarJogo(jogos);

        await Assert.ThrowsAsync<DomainException>(() => service.GerarAsync(jogo.Id));
    }

    [Fact]
    public async Task GerarAsync_SemParticipantesAlocados_LancaDomainException()
    {
        var (service, jogos, alocacoes, participantes) = CriarServico();
        var jogo = CriarJogo(jogos);
        var grupo = CriarGrupo(participantes, Rota.Quitandinha, "Daodock");
        var alocacao = new Alocacao(jogo.Id, Rota.Quitandinha);
        alocacao.Escalar(grupo.Participantes.Select(p => p.Id));
        alocacoes.Itens.Add(alocacao);

        await Assert.ThrowsAsync<DomainException>(() => service.GerarAsync(jogo.Id));
    }

    [Fact]
    public async Task GerarAsync_VanComParticipanteInexistente_OmiteBloco()
    {
        var (service, jogos, alocacoes, participantes) = CriarServico();
        var jogo = CriarJogo(jogos);
        var grupo = CriarGrupo(participantes, Rota.Bingen, "Daodock");

        var alocacao = new Alocacao(jogo.Id, Rota.Bingen);
        alocacao.AdicionarVan(new VanAlocada(
            string.Empty,
            grupo.Participantes.First().Id,
            grupo.Participantes.Select(p => p.Id).ToList()));
        alocacao.AdicionarVan(new VanAlocada(
            string.Empty,
            Guid.Empty,
            new[] { Guid.NewGuid() }));
        alocacoes.Itens.Add(alocacao);

        var resposta = await service.GerarAsync(jogo.Id);

        Assert.NotNull(resposta);
        Assert.Contains("Van 1 🚐 🚐 ( Bingen)", resposta!.Texto);
        Assert.DoesNotContain("Van 2", resposta.Texto);
    }

    [Fact]
    public async Task GerarAsync_VanNoLimite_ImprimeQuinzeLinhas()
    {
        var (service, jogos, alocacoes, participantes) = CriarServico();
        var jogo = CriarJogo(jogos);
        var nomes = Enumerable.Range(1, 15).Select(n => $"A{n}").ToArray();
        var grupo = CriarGrupo(participantes, Rota.Bingen, nomes);

        var alocacao = new Alocacao(jogo.Id, Rota.Bingen);
        alocacao.AdicionarVan(new VanAlocada(
            string.Empty,
            Guid.Empty,
            grupo.Participantes.Select(p => p.Id).ToList()));
        alocacoes.Itens.Add(alocacao);

        var resposta = await service.GerarAsync(jogo.Id);

        Assert.NotNull(resposta);
        Assert.Contains("15- ✅ A15", resposta!.Texto);
        Assert.DoesNotContain("16- ✅", resposta.Texto);
    }
}
