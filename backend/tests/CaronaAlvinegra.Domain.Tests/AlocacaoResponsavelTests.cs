using CaronaAlvinegra.Application.Interfaces;
using CaronaAlvinegra.Application.Services;
using CaronaAlvinegra.Domain.Entities;
using CaronaAlvinegra.Domain.Enums;
using CaronaAlvinegra.Domain.Exceptions;
using CaronaAlvinegra.Domain.Services;

namespace CaronaAlvinegra.Domain.Tests;

public class AlocacaoResponsavelTests
{
    private sealed class FakeGrupoRepository : IGrupoRepository
    {
        public List<Grupo> Grupos { get; } = new();

        public Task<Grupo?> GetByIdAsync(Guid id) =>
            Task.FromResult(Grupos.FirstOrDefault(g => g.Id == id));

        public Task<List<Grupo>> GetAllAsync() => Task.FromResult(Grupos.ToList());

        public Task AddAsync(Grupo grupo)
        {
            Grupos.Add(grupo);
            return Task.CompletedTask;
        }

        public void Update(Grupo grupo) { }

        public void Remove(Grupo grupo) => Grupos.Remove(grupo);

        public Task SaveChangesAsync() => Task.CompletedTask;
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

    private sealed class FakeJogoRepository : IJogoRepository
    {
        // Jogo aberto devolvido para qualquer id: DefinirResponsavelVanAsync carrega o jogo
        // só para garantir que ele não está finalizado (Spec 360).
        public Jogo Jogo { get; } = new(
            new Competicao("Brasileirão 2026", "BR-26"),
            new Adversario("Vasco"),
            EstadioDeTeste.Criar(),
            new DateTime(2026, 10, 7, 0, 0, 0, DateTimeKind.Utc),
            new TimeOnly(17, 0),
            "Praça 14 bis");

        public Task<Jogo?> GetByIdAsync(Guid id) => Task.FromResult<Jogo?>(Jogo);

        public Task<List<Jogo>> GetAllAsync() => Task.FromResult(new List<Jogo>());

        public Task<bool> ExistsByAdversarioAsync(Guid adversarioId) => Task.FromResult(false);

        public Task<bool> ExistsByCompeticaoAsync(Guid competicaoId) => Task.FromResult(false);

        public Task<bool> ExistsByEstadioAsync(Guid estadioId) => Task.FromResult(false);

        public Task<List<int>> GetAnosComJogoFinalizadoAsync() =>
            Task.FromResult(new List<int>());

        public Task AddAsync(Jogo jogo) => Task.CompletedTask;

        public void Update(Jogo jogo) { }

        public void Remove(Jogo jogo) { }

        public Task SaveChangesAsync() => Task.CompletedTask;
    }

    private sealed class FakePagamentoRepository : IPagamentoRepository
    {
        public Task<Pagamento?> GetByParticipanteJogoAsync(Guid participanteId, Guid jogoId) =>
            Task.FromResult<Pagamento?>(null);

        public Task<List<Pagamento>> GetByJogoAsync(Guid jogoId) =>
            Task.FromResult(new List<Pagamento>());

        public Task AddAsync(Pagamento pagamento) => Task.CompletedTask;

        public void Update(Pagamento pagamento) { }

        public void Remove(Pagamento pagamento) { }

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

    private sealed class FakeListaEsperaRepository : IListaEsperaRepository
    {
        public Task<ListaEspera?> GetByJogoRotaAsync(Guid jogoId, Rota rota) =>
            Task.FromResult<ListaEspera?>(null);
    }

    private static (
        AlocacaoService Service,
        FakeAlocacaoRepository Alocacoes,
        FakeGrupoRepository Grupos,
        FakeParticipanteRepository Participantes,
        FakeJogoRepository Jogos) CriarServico()
    {
        var grupos = new FakeGrupoRepository();
        var participantes = new FakeParticipanteRepository();
        var alocacoes = new FakeAlocacaoRepository();
        var jogos = new FakeJogoRepository();

        var service = new AlocacaoService(
            grupos,
            participantes,
            new FakePagamentoRepository(),
            jogos,
            alocacoes,
            new FakeListaEsperaRepository(),
            new FakeParticipanteJogoRepository(),
            new Alocador());

        return (service, alocacoes, grupos, participantes, jogos);
    }

    private static Grupo CriarGrupo(
        FakeParticipanteRepository participantes,
        params string[] nomes)
    {
        var grupo = new Grupo("Grupo Alvinegro", Rota.Bingen);

        foreach (var nome in nomes)
        {
            var participante = new Participante(nome, "24999999999", CpfDeTeste.Valido, Rota.Bingen, grupo.Id);
            grupo.AdicionarParticipante(participante);
            participantes.Participantes.Add(participante);
        }

        return grupo;
    }

    private static (Alocacao Alocacao, VanAlocada Van, Grupo Grupo) CriarCenario(
        Guid jogoId,
        FakeParticipanteRepository participantes)
    {
        var grupo = CriarGrupo(participantes, "Daodock", "Nicolle");
        var alocacao = new Alocacao(jogoId, Rota.Bingen);
        var van = new VanAlocada(
            string.Empty,
            Guid.Empty,
            grupo.Participantes.Select(p => p.Id).ToList());

        alocacao.AdicionarVan(van);

        return (alocacao, van, grupo);
    }

    [Fact]
    public async Task DefinirResponsavelVanAsync_Sucesso_AtualizaMotoristaEResponsavel()
    {
        var (service, alocacoes, grupos, participantes, _) = CriarServico();
        var jogoId = Guid.NewGuid();
        var (alocacao, van, grupo) = CriarCenario(jogoId, participantes);
        alocacoes.Itens.Add(alocacao);
        grupos.Grupos.Add(grupo);
        var responsavel = grupo.Participantes.First();

        var response = await service.DefinirResponsavelVanAsync(
            jogoId, van.Id, "  Seu Zé  ", responsavel.Id);

        Assert.NotNull(response);
        Assert.Equal("Seu Zé", response!.Motorista);
        Assert.Equal(responsavel.Id, response.ResponsavelId);
        Assert.Equal(grupo.Participantes.Count, response.Ocupacao);
        Assert.Equal(van.ParticipanteIds, response.ParticipanteIds);
    }

    [Fact]
    public async Task DefinirResponsavelVanAsync_JogoSemAlocacao_RetornaNull()
    {
        var (service, _, _, _, _) = CriarServico();

        Assert.Null(await service.DefinirResponsavelVanAsync(
            Guid.NewGuid(), Guid.NewGuid(), "Seu Zé", Guid.NewGuid()));
    }

    [Fact]
    public async Task DefinirResponsavelVanAsync_VanInexistente_RetornaNull()
    {
        var (service, alocacoes, grupos, participantes, _) = CriarServico();
        var jogoId = Guid.NewGuid();
        var (alocacao, _, grupo) = CriarCenario(jogoId, participantes);
        alocacoes.Itens.Add(alocacao);
        grupos.Grupos.Add(grupo);

        Assert.Null(await service.DefinirResponsavelVanAsync(
            jogoId, Guid.NewGuid(), "Seu Zé", Guid.Empty));
    }

    [Fact]
    public async Task DefinirResponsavelVanAsync_ResponsavelDeForaDavan_LancaDomainException()
    {
        var (service, alocacoes, grupos, participantes, _) = CriarServico();
        var jogoId = Guid.NewGuid();
        var (alocacao, van, grupo) = CriarCenario(jogoId, participantes);
        var outroGrupo = CriarGrupo(participantes, "Outro");
        alocacoes.Itens.Add(alocacao);
        grupos.Grupos.Add(grupo);
        grupos.Grupos.Add(outroGrupo);

        var ex = await Assert.ThrowsAsync<DomainException>(() =>
            service.DefinirResponsavelVanAsync(
                jogoId, van.Id, "Seu Zé", outroGrupo.Participantes.First().Id));

        Assert.Contains("Responsável", ex.Message);
    }

    [Fact]
    public async Task DefinirResponsavelVanAsync_GuidEmpty_LimpaResponsavel()
    {
        var (service, alocacoes, grupos, participantes, _) = CriarServico();
        var jogoId = Guid.NewGuid();
        var (alocacao, van, grupo) = CriarCenario(jogoId, participantes);
        alocacoes.Itens.Add(alocacao);
        grupos.Grupos.Add(grupo);
        var responsavel = grupo.Participantes.First();

        await service.DefinirResponsavelVanAsync(jogoId, van.Id, "Seu Zé", responsavel.Id);
        var response = await service.DefinirResponsavelVanAsync(jogoId, van.Id, "Seu Zé", Guid.Empty);

        Assert.NotNull(response);
        Assert.Equal(Guid.Empty, response!.ResponsavelId);
    }

    [Fact]
    public async Task DefinirResponsavelVanAsync_MotoristaAcimaDeCem_LancaDomainException()
    {
        var (service, alocacoes, grupos, participantes, _) = CriarServico();
        var jogoId = Guid.NewGuid();
        var (alocacao, van, grupo) = CriarCenario(jogoId, participantes);
        alocacoes.Itens.Add(alocacao);
        grupos.Grupos.Add(grupo);

        var ex = await Assert.ThrowsAsync<DomainException>(() =>
            service.DefinirResponsavelVanAsync(
                jogoId, van.Id, new string('a', 101), grupo.Participantes.First().Id));

        Assert.Contains("100", ex.Message);
    }

    [Fact]
    public async Task DefinirResponsavelVanAsync_JogoFinalizado_LancaDomainException()
    {
        var (service, alocacoes, grupos, participantes, jogos) = CriarServico();
        var jogoId = Guid.NewGuid();
        var (alocacao, van, grupo) = CriarCenario(jogoId, participantes);
        alocacoes.Itens.Add(alocacao);
        grupos.Grupos.Add(grupo);
        JogoDeTeste.Finalizar(jogos.Jogo);

        var ex = await Assert.ThrowsAsync<DomainException>(() =>
            service.DefinirResponsavelVanAsync(
                jogoId, van.Id, "Seu Zé", grupo.Participantes.First().Id));

        Assert.Equal("Jogo finalizado. Não é possível alterar.", ex.Message);
    }

    [Fact]
    public void ResponsavelNaVan_SoQuandoOResponsavelEstaNaVan()
    {
        var responsavel = Guid.NewGuid();
        var outro = Guid.NewGuid();
        var comResponsavel = new VanAlocada("Motorista", responsavel, new[] { responsavel, outro });
        var semResponsavel = new VanAlocada("Motorista", Guid.Empty, new[] { outro });
        var responsavelFora = new VanAlocada("Motorista", responsavel, new[] { outro });

        Assert.True(comResponsavel.ResponsavelNaVan);
        Assert.False(semResponsavel.ResponsavelNaVan);
        Assert.False(responsavelFora.ResponsavelNaVan);
    }

    [Fact]
    public void ResponsavelNaVan_ViraFalseQuandoOResponsavelSaiDaVan()
    {
        var responsavel = Guid.NewGuid();
        var outro = Guid.NewGuid();
        var van = new VanAlocada("Motorista", responsavel, new[] { responsavel, outro });

        van.RemoverParticipantes(new[] { responsavel });

        Assert.False(van.ResponsavelNaVan);
        Assert.Equal(Guid.Empty, van.ResponsavelId);
    }
}
