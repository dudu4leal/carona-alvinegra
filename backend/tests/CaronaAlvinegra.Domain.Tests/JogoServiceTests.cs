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
        public Competicao Competicao { get; } = new("Brasileirão 2026", "BR-26");
        public Adversario Vasco { get; } = new("Vasco");
        public Adversario Flamengo { get; } = new("Flamengo");
        public JogoService Service { get; }

        public Cenario()
        {
            Competicoes.Competicoes.Add(Competicao);
            Adversarios.Adversarios.Add(Vasco);
            Adversarios.Adversarios.Add(Flamengo);
            Service = new JogoService(Jogos, Competicoes, Adversarios);
        }

        public JogoCreateRequest CriarRequest() =>
            new(
                Competicao.Id,
                Vasco.Id,
                new DateTime(2026, 10, 7),
                new TimeOnly(17, 0),
                "Praça 14 bis");

        public JogoUpdateRequest AtualizarRequest() =>
            new(
                Competicao.Id,
                Flamengo.Id,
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
    public async Task CriarAsync_PersisteJogo()
    {
        var cenario = new Cenario();

        var response = await cenario.Service.CriarAsync(cenario.CriarRequest());

        Assert.Single(cenario.Jogos.Jogos);
        Assert.Equal("BR-26", response.CompeticaoCodigo);
        Assert.Equal("Brasileirão 2026", response.CompeticaoNome);
        Assert.Equal("Vasco", response.AdversarioNome);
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
}
