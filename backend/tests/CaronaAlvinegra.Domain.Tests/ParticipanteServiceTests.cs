using CaronaAlvinegra.Application.Dtos;
using CaronaAlvinegra.Application.Interfaces;
using CaronaAlvinegra.Application.Services;
using CaronaAlvinegra.Domain.Entities;
using CaronaAlvinegra.Domain.Enums;
using CaronaAlvinegra.Domain.Exceptions;

namespace CaronaAlvinegra.Domain.Tests;

public class ParticipanteServiceTests
{
    private sealed class FakeGrupoRepository : IGrupoRepository
    {
        public List<Grupo> Grupos { get; } = new();

        public Task<Grupo?> GetByIdAsync(Guid id) =>
            Task.FromResult(Grupos.FirstOrDefault(g => g.Id == id));

        public Task<List<Grupo>> GetAllAsync() =>
            Task.FromResult(Grupos.ToList());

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

    private static (ParticipanteService Service, FakeGrupoRepository Grupos, FakeParticipanteRepository Participantes)
        CriarServico()
    {
        var grupos = new FakeGrupoRepository();
        var participantes = new FakeParticipanteRepository();
        return (new ParticipanteService(participantes, grupos), grupos, participantes);
    }

    private static Grupo CriarGrupo(
        FakeGrupoRepository grupos,
        string nome = "Família Alvinegra",
        Rota rota = Rota.Quitandinha)
    {
        var grupo = new Grupo(nome, rota);
        grupos.Grupos.Add(grupo);
        return grupo;
    }

    private static async Task PreencherGrupo(
        ParticipanteService service,
        Guid grupoId,
        int quantidade,
        Rota rota = Rota.Quitandinha,
        int cpfBase = 0)
    {
        for (var i = 1; i <= quantidade; i++)
            await service.CriarAsync(new ParticipanteCreateRequest(
                $"Torcedor {i}", $"2499999{i:0000}", rota, grupoId, CpfDeTeste.Gerar(cpfBase + i)));
    }

    [Fact]
    public async Task CriarAsync_AceitaAteQuinzeParticipantes()
    {
        var (service, grupos, participantes) = CriarServico();
        var grupo = CriarGrupo(grupos);

        await PreencherGrupo(service, grupo.Id, Grupo.CapacidadeMaxima);

        Assert.Equal(Grupo.CapacidadeMaxima, participantes.Participantes.Count);
    }

    [Fact]
    public async Task CriarAsync_DecimoSextoLancaDomainException()
    {
        var (service, grupos, _) = CriarServico();
        var grupo = CriarGrupo(grupos);
        await PreencherGrupo(service, grupo.Id, Grupo.CapacidadeMaxima);

        var ex = await Assert.ThrowsAsync<DomainException>(() =>
            service.CriarAsync(new ParticipanteCreateRequest(
                "Excedente", "24999999999", Rota.Quitandinha, grupo.Id, CpfDeTeste.Gerar(99))));

        Assert.Contains("capacidade máxima", ex.Message);
    }

    [Fact]
    public async Task CriarAsync_SemGrupo_EhAceitoComRotaPropria()
    {
        var (service, _, _) = CriarServico();

        var response = await service.CriarAsync(new ParticipanteCreateRequest(
            "Jones", "24999999999", Rota.Bingen, null, CpfDeTeste.Valido));

        Assert.Null(response.GrupoId);
        Assert.Equal(Rota.Bingen, response.Rota);
    }

    [Fact]
    public async Task CriarAsync_RotaDivergenteDoGrupo_LancaDomainException()
    {
        var (service, grupos, participantes) = CriarServico();
        var grupo = CriarGrupo(grupos, rota: Rota.Quitandinha);

        var ex = await Assert.ThrowsAsync<DomainException>(() =>
            service.CriarAsync(new ParticipanteCreateRequest(
                "Jones", "24999999999", Rota.Bingen, grupo.Id, CpfDeTeste.Valido)));

        Assert.Contains("Rota do participante", ex.Message);
        Assert.Empty(participantes.Participantes);
    }

    [Fact]
    public async Task AtualizarAsync_MoverParaGrupoCheioLancaDomainException()
    {
        var (service, grupos, participantes) = CriarServico();
        var origem = CriarGrupo(grupos, "Origem");
        var destino = CriarGrupo(grupos, "Destino");
        await PreencherGrupo(service, origem.Id, 1);
        await PreencherGrupo(service, destino.Id, Grupo.CapacidadeMaxima, cpfBase: 100);

        var participante = participantes.Participantes.First(p => p.GrupoId == origem.Id);

        var ex = await Assert.ThrowsAsync<DomainException>(() =>
            service.AtualizarAsync(
                participante.Id,
                new ParticipanteUpdateRequest(
                    participante.Nome, participante.WhatsApp, participante.Rota, destino.Id, participante.Cpf!)));

        Assert.Contains("capacidade máxima", ex.Message);
    }

    [Fact]
    public async Task CriarAsync_GrupoInexistenteLancaDomainException()
    {
        var (service, _, _) = CriarServico();

        var ex = await Assert.ThrowsAsync<DomainException>(() =>
            service.CriarAsync(new ParticipanteCreateRequest(
                "Jones", "24999999999", Rota.Quitandinha, Guid.NewGuid(), CpfDeTeste.Valido)));

        Assert.Contains("Grupo não encontrado", ex.Message);
    }

    [Fact]
    public async Task AtualizarAsync_MesmoGrupoCheio_NaoLanca()
    {
        var (service, grupos, participantes) = CriarServico();
        var grupo = CriarGrupo(grupos);
        await PreencherGrupo(service, grupo.Id, Grupo.CapacidadeMaxima);

        var participante = participantes.Participantes.First();

        var atualizado = await service.AtualizarAsync(
            participante.Id,
            new ParticipanteUpdateRequest(
                "Nome Atualizado", participante.WhatsApp, participante.Rota, grupo.Id, participante.Cpf!));

        Assert.NotNull(atualizado);
        Assert.Equal("Nome Atualizado", atualizado!.Nome);
    }

    [Fact]
    public async Task ExcluirAsync_GrupoComParticipantes_RetornaConflito()
    {
        var grupos = new FakeGrupoRepository();
        var participantes = new FakeParticipanteRepository();
        var grupo = CriarGrupo(grupos);
        participantes.Participantes.Add(
            new Participante("Jones", "24999999999", CpfDeTeste.Valido, Rota.Quitandinha, grupo.Id));
        var service = new GrupoService(grupos, participantes);

        var resultado = await service.ExcluirAsync(grupo.Id);

        Assert.Equal(ExclusaoResult.Conflito, resultado);
    }

    [Fact]
    public async Task CriarAsync_CpfJaCadastrado_LancaDomainException()
    {
        var (service, _, participantes) = CriarServico();

        await service.CriarAsync(new ParticipanteCreateRequest(
            "Jones", "24999999999", Rota.Quitandinha, null, "52998224725"));

        var ex = await Assert.ThrowsAsync<DomainException>(() =>
            service.CriarAsync(new ParticipanteCreateRequest(
                "Outro", "24999999998", Rota.Quitandinha, null, "52998224725")));

        Assert.Equal("CPF já cadastrado.", ex.Message);
        Assert.Single(participantes.Participantes);
    }

    [Fact]
    public async Task CriarAsync_DevolveCpfComOnzeDigitos()
    {
        var (service, _, _) = CriarServico();

        var response = await service.CriarAsync(new ParticipanteCreateRequest(
            "Jones", "24999999999", Rota.Quitandinha, null, "529.982.247-25"));

        Assert.Equal("52998224725", response.Cpf);
    }

    [Fact]
    public async Task AtualizarAsync_MantendoProprioCpf_Salva()
    {
        var (service, _, _) = CriarServico();
        var criado = await service.CriarAsync(new ParticipanteCreateRequest(
            "Jones", "24999999999", Rota.Quitandinha, null, "52998224725"));

        var atualizado = await service.AtualizarAsync(
            criado.Id,
            new ParticipanteUpdateRequest(
                "Jones II", "24999999999", Rota.Quitandinha, null, "52998224725"));

        Assert.NotNull(atualizado);
        Assert.Equal("Jones II", atualizado!.Nome);
        Assert.Equal("52998224725", atualizado.Cpf);
    }

    [Fact]
    public async Task AtualizarAsync_CpfDeOutroParticipante_LancaDomainException()
    {
        var (service, _, _) = CriarServico();
        var jones = await service.CriarAsync(new ParticipanteCreateRequest(
            "Jones", "24999999999", Rota.Quitandinha, null, "52998224725"));
        await service.CriarAsync(new ParticipanteCreateRequest(
            "Outro", "24999999998", Rota.Quitandinha, null, CpfDeTeste.Gerar(7)));

        var ex = await Assert.ThrowsAsync<DomainException>(() =>
            service.AtualizarAsync(
                jones.Id,
                new ParticipanteUpdateRequest(
                    "Jones", "24999999999", Rota.Quitandinha, null, CpfDeTeste.Gerar(7))));

        Assert.Equal("CPF já cadastrado.", ex.Message);
    }

    [Fact]
    public async Task CriarAsync_CpfInvalido_LancaAntesDaChecagemDeDuplicidade()
    {
        var (service, _, participantes) = CriarServico();

        var ex = await Assert.ThrowsAsync<DomainException>(() =>
            service.CriarAsync(new ParticipanteCreateRequest(
                "Jones", "24999999999", Rota.Quitandinha, null, "52998224724")));

        Assert.Equal("CPF inválido.", ex.Message);
        Assert.Empty(participantes.Participantes);
    }
}
