using CaronaAlvinegra.Application.Dtos;
using CaronaAlvinegra.Application.Interfaces;
using CaronaAlvinegra.Application.Services;
using CaronaAlvinegra.Domain.Entities;
using CaronaAlvinegra.Domain.Exceptions;

namespace CaronaAlvinegra.Domain.Tests;

public class JogoServiceTests
{
    private sealed class FakeJogoRepository : IJogoRepository
    {
        public List<Jogo> Jogos { get; } = new();

        public Task<Jogo?> GetByIdAsync(Guid id) =>
            Task.FromResult(Jogos.FirstOrDefault(j => j.Id == id));

        public Task<List<Jogo>> GetAllAsync() =>
            Task.FromResult(Jogos.OrderBy(j => j.Data).ToList());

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

    private sealed class Cenario
    {
        public FakeJogoRepository Jogos { get; } = new();
        public FakeCompeticaoRepository Competicoes { get; } = new();
        public FakeAdversarioRepository Adversarios { get; } = new();
        public FakeEstadioRepository Estadios { get; } = new();
        public FakeParametroFinanceiroRepository Parametros { get; } = new();
        public Competicao Competicao { get; } = new("Brasileirão 2026", "BR-26");
        public Adversario Vasco { get; } = new("Vasco");
        public Adversario Flamengo { get; } = new("Flamengo");
        public Estadio Maracana { get; } = EstadioDeTeste.Criar();
        public Estadio Engenhao { get; } = EstadioDeTeste.Criar("Engenhão", "Rio de Janeiro");
        public DateTime AgoraUtc { get; set; } = new(2026, 10, 7, 15, 0, 0, DateTimeKind.Utc);
        public JogoService Service => new(Jogos, Competicoes, Adversarios, Estadios, Parametros, new RelogioFixo(AgoraUtc));

        public Cenario()
        {
            Competicoes.Competicoes.Add(Competicao);
            Adversarios.Adversarios.Add(Vasco);
            Adversarios.Adversarios.Add(Flamengo);
            Estadios.Estadios.Add(Maracana);
            Estadios.Estadios.Add(Engenhao);
        }

        public JogoCreateRequest CriarRequest() =>
            new(
                Competicao.Id,
                Vasco.Id,
                Maracana.Id,
                new DateTime(2026, 10, 7),
                new TimeOnly(17, 0),
                "Praça 14 bis");

        public JogoUpdateRequest AtualizarRequest() =>
            new(
                Competicao.Id,
                Flamengo.Id,
                Engenhao.Id,
                new DateTime(2026, 10, 8),
                new TimeOnly(18, 0),
                "Praça da Liberdade");
    }

    [Fact]
    public async Task CriarAsync_CompeticaoInexistente_LancaDomainException()
    {
        var cenario = new Cenario();
        var request = cenario.CriarRequest() with { CompeticaoId = Guid.NewGuid() };

        var ex = await Assert.ThrowsAsync<DomainException>(() => cenario.Service.CriarAsync(request));

        Assert.Contains("Competição não encontrada.", ex.Message);
    }

    [Fact]
    public async Task CriarAsync_AdversarioInexistente_LancaDomainException()
    {
        var cenario = new Cenario();
        var request = cenario.CriarRequest() with { AdversarioId = Guid.NewGuid() };

        var ex = await Assert.ThrowsAsync<DomainException>(() => cenario.Service.CriarAsync(request));

        Assert.Contains("Adversário não encontrado.", ex.Message);
    }

    [Fact]
    public async Task CriarAsync_EstadioInexistente_LancaDomainException()
    {
        var cenario = new Cenario();
        var request = cenario.CriarRequest() with { EstadioId = Guid.NewGuid() };

        var ex = await Assert.ThrowsAsync<DomainException>(() => cenario.Service.CriarAsync(request));

        Assert.Contains("Estádio não encontrado.", ex.Message);
    }

    [Fact]
    public async Task AtualizarAsync_EstadioInexistente_LancaDomainException()
    {
        var cenario = new Cenario();
        var criado = await cenario.Service.CriarAsync(cenario.CriarRequest());
        var request = cenario.AtualizarRequest() with { EstadioId = Guid.NewGuid() };

        var ex = await Assert.ThrowsAsync<DomainException>(() =>
            cenario.Service.AtualizarAsync(criado.Id, request));

        Assert.Contains("Estádio não encontrado.", ex.Message);
    }

    [Fact]
    public async Task CriarAsync_PersisteJogo()
    {
        var cenario = new Cenario();

        var response = await cenario.Service.CriarAsync(cenario.CriarRequest());

        Assert.Single(cenario.Jogos.Jogos);
        Assert.Equal("BR-26", response.CompeticaoCodigo);
        Assert.Equal("Brasileirão 2026", response.CompeticaoNome);
        Assert.Equal("Vasco", response.AdversarioNome);
        Assert.Equal(cenario.Maracana.Id, response.EstadioId);
        Assert.Equal("Maracanã", response.EstadioNome);
        Assert.Equal("Rio de Janeiro", response.EstadioCidade);
    }

    [Fact]
    public async Task ObterAsync_RetornaJogoCriado()
    {
        var cenario = new Cenario();
        var criado = await cenario.Service.CriarAsync(cenario.CriarRequest());

        var obtido = await cenario.Service.ObterAsync(criado.Id);

        Assert.NotNull(obtido);
        Assert.Equal(criado.Id, obtido!.Id);
        Assert.Equal("Praça 14 bis", obtido.PontoEmbarque);
    }

    [Fact]
    public async Task AtualizarAsync_AlteraDadosDoJogo()
    {
        var cenario = new Cenario();
        var criado = await cenario.Service.CriarAsync(cenario.CriarRequest());

        var atualizado = await cenario.Service.AtualizarAsync(criado.Id, cenario.AtualizarRequest());

        Assert.NotNull(atualizado);
        Assert.Equal("Flamengo", atualizado!.AdversarioNome);
        Assert.Equal("Engenhão", atualizado.EstadioNome);
        Assert.Equal("Rio de Janeiro", atualizado.EstadioCidade);
        Assert.Equal(new DateTime(2026, 10, 8), atualizado.Data);
    }

    [Fact]
    public async Task ExcluirAsync_RemoveJogo()
    {
        var cenario = new Cenario();
        var criado = await cenario.Service.CriarAsync(cenario.CriarRequest());

        var excluido = await cenario.Service.ExcluirAsync(criado.Id);

        Assert.True(excluido);
        Assert.Empty(cenario.Jogos.Jogos);
    }

    [Fact]
    public async Task CriarAsync_DataSemFuso_NormalizaParaUtc()
    {
        var cenario = new Cenario();

        await cenario.Service.CriarAsync(cenario.CriarRequest());

        Assert.Equal(DateTimeKind.Utc, cenario.Jogos.Jogos.Single().Data.Kind);
    }

    [Fact]
    public async Task AtualizarAsync_DataSemFuso_NormalizaParaUtc()
    {
        var cenario = new Cenario();
        var criado = await cenario.Service.CriarAsync(cenario.CriarRequest());

        await cenario.Service.AtualizarAsync(criado.Id, cenario.AtualizarRequest());

        Assert.Equal(DateTimeKind.Utc, cenario.Jogos.Jogos.Single().Data.Kind);
    }

    [Fact]
    public async Task ObterAsync_Inexistente_RetornaNull()
    {
        var cenario = new Cenario();

        Assert.Null(await cenario.Service.ObterAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task FinalizarAsync_MarcaFinalizadoComHorarioUtc()
    {
        var cenario = new Cenario();
        var jogo = await cenario.Service.CriarAsync(cenario.CriarRequest());

        var response = await cenario.Service.FinalizarAsync(jogo.Id);

        Assert.NotNull(response);
        Assert.True(response!.Finalizado);
        Assert.Equal(cenario.AgoraUtc, response.FinalizadoEm);
    }

    [Fact]
    public async Task FinalizarAsync_TruncaFinalizadoEmParaMicrossegundos()
    {
        var cenario = new Cenario
        {
            AgoraUtc = new DateTime(2026, 10, 7, 15, 0, 0, DateTimeKind.Utc).AddTicks(1234567),
        };
        var jogo = await cenario.Service.CriarAsync(cenario.CriarRequest());

        var response = await cenario.Service.FinalizarAsync(jogo.Id);

        var esperado = new DateTime(
            cenario.AgoraUtc.Ticks - (cenario.AgoraUtc.Ticks % 10), DateTimeKind.Utc);
        Assert.NotNull(response);
        Assert.Equal(esperado, response!.FinalizadoEm);
        Assert.NotEqual(cenario.AgoraUtc, response.FinalizadoEm);
    }

    [Fact]
    public async Task FinalizarAsync_JogoInexistente_RetornaNull()
    {
        var cenario = new Cenario();

        Assert.Null(await cenario.Service.FinalizarAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task FinalizarAsync_DuasVezes_MantemFinalizadoEm()
    {
        var cenario = new Cenario();
        var jogo = await cenario.Service.CriarAsync(cenario.CriarRequest());
        var primeiro = await cenario.Service.FinalizarAsync(jogo.Id);
        cenario.AgoraUtc = new DateTime(2026, 10, 9, 12, 0, 0, DateTimeKind.Utc);

        var segundo = await cenario.Service.FinalizarAsync(jogo.Id);

        Assert.Equal(primeiro!.FinalizadoEm, segundo!.FinalizadoEm);
    }

    [Fact]
    public async Task AtualizarAsync_JogoFinalizado_LancaDomainException()
    {
        var cenario = new Cenario();
        var jogo = await cenario.Service.CriarAsync(cenario.CriarRequest());
        await cenario.Service.FinalizarAsync(jogo.Id);

        var ex = await Assert.ThrowsAsync<DomainException>(() =>
            cenario.Service.AtualizarAsync(jogo.Id, cenario.AtualizarRequest()));

        Assert.Equal("Jogo finalizado. Não é possível alterar.", ex.Message);
        Assert.Equal("Vasco", cenario.Jogos.Jogos.Single().Adversario.Nome);
    }

    [Fact]
    public async Task ExcluirAsync_JogoFinalizado_LancaDomainException()
    {
        var cenario = new Cenario();
        var jogo = await cenario.Service.CriarAsync(cenario.CriarRequest());
        await cenario.Service.FinalizarAsync(jogo.Id);

        var ex = await Assert.ThrowsAsync<DomainException>(() =>
            cenario.Service.ExcluirAsync(jogo.Id));

        Assert.Equal("Jogo finalizado. Não é possível alterar.", ex.Message);
        Assert.Single(cenario.Jogos.Jogos);
    }

    [Fact]
    public async Task CriarAsync_GravaSnapshotDosValoresVigentes()
    {
        var cenario = new Cenario();
        cenario.Parametros.Itens.Add(new ParametroFinanceiro(70m, 900m, 500m));

        await cenario.Service.CriarAsync(cenario.CriarRequest());

        var jogo = cenario.Jogos.Jogos.Single();
        Assert.Equal(70m, jogo.ValorParticipante);
        Assert.Equal(900m, jogo.ValorVan);
        Assert.Equal(500m, jogo.ValorSpin);
    }

    [Fact]
    public async Task CriarAsync_SemParametro_GravaOsDefaults()
    {
        var cenario = new Cenario();

        await cenario.Service.CriarAsync(cenario.CriarRequest());

        var jogo = cenario.Jogos.Jogos.Single();
        Assert.Equal(65m, jogo.ValorParticipante);
        Assert.Equal(800m, jogo.ValorVan);
        Assert.Equal(460m, jogo.ValorSpin);
    }
}
