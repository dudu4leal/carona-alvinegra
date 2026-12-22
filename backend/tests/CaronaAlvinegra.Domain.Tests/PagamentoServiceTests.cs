using CaronaAlvinegra.Application.Interfaces;
using CaronaAlvinegra.Application.Services;
using CaronaAlvinegra.Domain.Entities;
using CaronaAlvinegra.Domain.Enums;
using CaronaAlvinegra.Domain.Exceptions;

namespace CaronaAlvinegra.Domain.Tests;

public class PagamentoServiceTests
{
    private static readonly DateTime InstantePago = new(2026, 12, 20, 15, 0, 0, DateTimeKind.Utc);

    private sealed class FakePagamentoRepository : IPagamentoRepository
    {
        public List<Pagamento> Pagamentos { get; } = new();

        public Task<Pagamento?> GetByParticipanteJogoAsync(Guid participanteId, Guid jogoId) =>
            Task.FromResult(Pagamentos.FirstOrDefault(p =>
                p.ParticipanteId == participanteId && p.JogoId == jogoId));

        public Task<List<Pagamento>> GetByJogoAsync(Guid jogoId) =>
            Task.FromResult(Pagamentos.Where(p => p.JogoId == jogoId).ToList());

        public Task AddAsync(Pagamento pagamento)
        {
            Pagamentos.Add(pagamento);
            return Task.CompletedTask;
        }

        public void Update(Pagamento pagamento) { }

        public void Remove(Pagamento pagamento) => Pagamentos.Remove(pagamento);

        public Task SaveChangesAsync() => Task.CompletedTask;
    }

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

    private sealed class FakeParticipanteJogoRepository : IParticipanteJogoRepository
    {
        public bool Convocado { get; set; } = true;
        public List<Guid> Convocados { get; } = new();

        public Task<List<Guid>> GetParticipanteIdsAsync(Guid jogoId) =>
            Task.FromResult(Convocados.ToList());

        public Task<bool> ExistsAsync(Guid jogoId, Guid participanteId) =>
            Task.FromResult(Convocado);

        public Task<ParticipanteJogo?> GetAsync(Guid jogoId, Guid participanteId) =>
            Task.FromResult<ParticipanteJogo?>(null);

        public Task AddAsync(ParticipanteJogo item) => Task.CompletedTask;

        public void Remove(ParticipanteJogo item) { }

        public Task SaveChangesAsync() => Task.CompletedTask;
    }

    private static (
        PagamentoService Service,
        FakePagamentoRepository Pagamentos,
        FakeJogoRepository Jogos,
        FakeParticipanteRepository Participantes,
        FakeParticipanteJogoRepository Convocacoes) CriarServico(
        bool convocado = true, FakeCreditoParticipanteRepository? creditos = null)
    {
        var pagamentos = new FakePagamentoRepository();
        var jogos = new FakeJogoRepository();
        var participantes = new FakeParticipanteRepository();
        var convocacoes = new FakeParticipanteJogoRepository { Convocado = convocado };

        return (
            new PagamentoService(
                pagamentos,
                jogos,
                participantes,
                convocacoes,
                creditos ?? new FakeCreditoParticipanteRepository(),
                new RelogioFixo(InstantePago)),
            pagamentos,
            jogos,
            participantes,
            convocacoes);
    }

    private static Jogo CriarJogo(FakeJogoRepository jogos, DateTime momento)
    {
        var jogo = new Jogo(
            new Competicao("Brasileirão 2026", "BR-26"),
            new Adversario("Vasco"),
            EstadioDeTeste.Criar(),
            momento.Date,
            TimeOnly.FromDateTime(momento),
            "Praça 14 bis");
        jogos.Jogos.Add(jogo);
        return jogo;
    }

    private static Participante CriarParticipante(FakeParticipanteRepository participantes)
    {
        var participante = new Participante("Jones", "24999999999", CpfDeTeste.Valido, Rota.Quitandinha);
        participantes.Participantes.Add(participante);
        return participante;
    }

    [Fact]
    public async Task MarcarPagoAsync_CriaPagamentoPago()
    {
        var (service, pagamentos, jogos, participantes, _) = CriarServico();
        var jogo = CriarJogo(jogos, DateTime.Now.AddDays(7));
        var participante = CriarParticipante(participantes);

        var response = await service.MarcarPagoAsync(jogo.Id, participante.Id);

        Assert.NotNull(response);
        Assert.True(response!.Pago);
        Assert.Single(pagamentos.Pagamentos);
        Assert.Equal(InstantePago, pagamentos.Pagamentos[0].PagoEm);
    }

    [Fact]
    public async Task MarcarPagoAsync_QuandoJaPago_EhIdempotente()
    {
        var (service, pagamentos, jogos, participantes, _) = CriarServico();
        var jogo = CriarJogo(jogos, DateTime.Now.AddDays(7));
        var participante = CriarParticipante(participantes);

        await service.MarcarPagoAsync(jogo.Id, participante.Id);
        var segundo = await service.MarcarPagoAsync(jogo.Id, participante.Id);

        Assert.NotNull(segundo);
        Assert.True(segundo!.Pago);
        Assert.Single(pagamentos.Pagamentos);
    }

    [Fact]
    public async Task MarcarPagoAsync_JogoInexistente_RetornaNull()
    {
        var (service, _, _, participantes, _) = CriarServico();
        var participante = CriarParticipante(participantes);

        Assert.Null(await service.MarcarPagoAsync(Guid.NewGuid(), participante.Id));
    }

    [Fact]
    public async Task MarcarPagoAsync_ParticipanteInexistente_RetornaNull()
    {
        var (service, _, jogos, _, _) = CriarServico();
        var jogo = CriarJogo(jogos, DateTime.Now.AddDays(7));

        Assert.Null(await service.MarcarPagoAsync(jogo.Id, Guid.NewGuid()));
    }

    [Fact]
    public async Task DesmarcarPagoAsync_MaisDeQuarentaEOitoHoras_ReembolsoDevido()
    {
        var (service, pagamentos, jogos, participantes, _) = CriarServico();
        var jogo = CriarJogo(jogos, DateTime.Now.AddHours(72));
        var participante = CriarParticipante(participantes);
        await service.MarcarPagoAsync(jogo.Id, participante.Id);

        var response = await service.DesmarcarPagoAsync(jogo.Id, participante.Id);

        Assert.NotNull(response);
        Assert.True(response!.ReembolsoDevido);
        Assert.False(pagamentos.Pagamentos.Single().Pago);
    }

    [Fact]
    public async Task DesmarcarPagoAsync_MenosDeQuarentaEOitoHoras_SemReembolso()
    {
        var (service, pagamentos, jogos, participantes, _) = CriarServico();
        var jogo = CriarJogo(jogos, DateTime.Now.AddHours(24));
        var participante = CriarParticipante(participantes);
        await service.MarcarPagoAsync(jogo.Id, participante.Id);

        var response = await service.DesmarcarPagoAsync(jogo.Id, participante.Id);

        Assert.NotNull(response);
        Assert.False(response!.ReembolsoDevido);
        Assert.False(pagamentos.Pagamentos.Single().Pago);
    }

    [Fact]
    public async Task DesmarcarPagoAsync_QuandoJaNaoPago_MantemFalse()
    {
        var (service, pagamentos, jogos, participantes, _) = CriarServico();
        var jogo = CriarJogo(jogos, DateTime.Now.AddHours(72));
        var participante = CriarParticipante(participantes);
        await service.MarcarPagoAsync(jogo.Id, participante.Id);
        await service.DesmarcarPagoAsync(jogo.Id, participante.Id);

        var response = await service.DesmarcarPagoAsync(jogo.Id, participante.Id);

        Assert.NotNull(response);
        Assert.Single(pagamentos.Pagamentos);
        Assert.False(pagamentos.Pagamentos.Single().Pago);
    }

    [Fact]
    public async Task DesmarcarPagoAsync_SemPagamento_RetornaSemReembolsoESemCriar()
    {
        var (service, pagamentos, jogos, participantes, _) = CriarServico();
        var jogo = CriarJogo(jogos, DateTime.Now.AddHours(72));
        var participante = CriarParticipante(participantes);

        var response = await service.DesmarcarPagoAsync(jogo.Id, participante.Id);

        Assert.NotNull(response);
        Assert.False(response!.ReembolsoDevido);
        Assert.Empty(pagamentos.Pagamentos);
    }

    [Fact]
    public async Task DesmarcarPagoAsync_JogoInexistente_RetornaNull()
    {
        var (service, _, _, _, _) = CriarServico();

        Assert.Null(await service.DesmarcarPagoAsync(Guid.NewGuid(), Guid.NewGuid()));
    }

    [Fact]
    public async Task MarcarPagoAsync_NaoConvocado_LancaDomainException()
    {
        var (service, pagamentos, jogos, participantes, _) = CriarServico(convocado: false);
        var jogo = CriarJogo(jogos, DateTime.Now.AddDays(7));
        var participante = CriarParticipante(participantes);

        var ex = await Assert.ThrowsAsync<DomainException>(() =>
            service.MarcarPagoAsync(jogo.Id, participante.Id));

        Assert.Contains("convocado", ex.Message);
        Assert.Empty(pagamentos.Pagamentos);
    }

    [Fact]
    public async Task MarcarPagoVariosAsync_JogoInexistente_RetornaNull()
    {
        var (service, _, _, _, _) = CriarServico();

        var resultado = await service.MarcarPagoVariosAsync(
            Guid.NewGuid(), new List<Guid> { Guid.NewGuid() });

        Assert.Null(resultado);
    }

    [Fact]
    public async Task MarcarPagoVariosAsync_ListaVazia_LancaDomainException()
    {
        var (service, _, jogos, _, _) = CriarServico();
        var jogo = CriarJogo(jogos, DateTime.Now.AddDays(7));

        var ex = await Assert.ThrowsAsync<DomainException>(() =>
            service.MarcarPagoVariosAsync(jogo.Id, new List<Guid>()));

        Assert.Contains("ao menos um participante", ex.Message);
    }

    [Fact]
    public async Task MarcarPagoVariosAsync_ParticipanteInexistente_LancaDomainException()
    {
        var (service, pagamentos, jogos, _, _) = CriarServico();
        var jogo = CriarJogo(jogos, DateTime.Now.AddDays(7));

        var ex = await Assert.ThrowsAsync<DomainException>(() =>
            service.MarcarPagoVariosAsync(jogo.Id, new List<Guid> { Guid.NewGuid() }));

        Assert.Contains("não encontrado", ex.Message);
        Assert.Empty(pagamentos.Pagamentos);
    }

    [Fact]
    public async Task MarcarPagoVariosAsync_NaoConvocado_LancaDomainException()
    {
        var (service, pagamentos, jogos, participantes, _) = CriarServico();
        var jogo = CriarJogo(jogos, DateTime.Now.AddDays(7));
        var participante = CriarParticipante(participantes);

        var ex = await Assert.ThrowsAsync<DomainException>(() =>
            service.MarcarPagoVariosAsync(jogo.Id, new List<Guid> { participante.Id }));

        Assert.Contains("convocado", ex.Message);
        Assert.Empty(pagamentos.Pagamentos);
    }

    [Fact]
    public async Task MarcarPagoVariosAsync_MarcaTodosECriaPagamentos()
    {
        var (service, pagamentos, jogos, participantes, convocacoes) = CriarServico();
        var jogo = CriarJogo(jogos, DateTime.Now.AddDays(7));
        var a = CriarParticipante(participantes);
        var b = CriarParticipante(participantes);
        convocacoes.Convocados.AddRange(new[] { a.Id, b.Id });
        pagamentos.Pagamentos.Add(new Pagamento(a.Id, jogo.Id));

        var resultado = await service.MarcarPagoVariosAsync(
            jogo.Id, new List<Guid> { a.Id, b.Id });

        Assert.NotNull(resultado);
        Assert.Equal(2, resultado!.Marcados);
        Assert.Equal(2, pagamentos.Pagamentos.Count);
        Assert.All(pagamentos.Pagamentos, p => Assert.True(p.Pago));
        Assert.All(pagamentos.Pagamentos, p => Assert.Equal(InstantePago, p.PagoEm));
    }

    [Fact]
    public async Task MarcarPagoVariosAsync_Idempotente_ComJaPagoEContaUmaVezPorId()
    {
        var (service, pagamentos, jogos, participantes, convocacoes) = CriarServico();
        var jogo = CriarJogo(jogos, DateTime.Now.AddDays(7));
        var a = CriarParticipante(participantes);
        var b = CriarParticipante(participantes);
        convocacoes.Convocados.AddRange(new[] { a.Id, b.Id });
        var pago = new Pagamento(a.Id, jogo.Id);
        pago.MarcarPago(new DateTime(2026, 12, 20, 15, 0, 0, DateTimeKind.Utc));
        pagamentos.Pagamentos.Add(pago);

        var resultado = await service.MarcarPagoVariosAsync(
            jogo.Id, new List<Guid> { a.Id, a.Id, b.Id });

        Assert.NotNull(resultado);
        Assert.Equal(2, resultado!.Marcados);
        Assert.Equal(2, pagamentos.Pagamentos.Count);
        Assert.All(pagamentos.Pagamentos, p => Assert.True(p.Pago));
    }

    [Fact]
    public async Task DesmarcarPagoVariosAsync_JogoInexistente_RetornaNull()
    {
        var (service, _, _, _, _) = CriarServico();

        var resultado = await service.DesmarcarPagoVariosAsync(
            Guid.NewGuid(), new List<Guid> { Guid.NewGuid() });

        Assert.Null(resultado);
    }

    [Fact]
    public async Task DesmarcarPagoVariosAsync_ListaVazia_LancaDomainException()
    {
        var (service, _, jogos, _, _) = CriarServico();
        var jogo = CriarJogo(jogos, DateTime.Now.AddHours(72));

        var ex = await Assert.ThrowsAsync<DomainException>(() =>
            service.DesmarcarPagoVariosAsync(jogo.Id, new List<Guid>()));

        Assert.Contains("ao menos um participante", ex.Message);
    }

    [Fact]
    public async Task DesmarcarPagoVariosAsync_MaisDe48Horas_ReembolsoDevido()
    {
        var (service, pagamentos, jogos, participantes, _) = CriarServico();
        var jogo = CriarJogo(jogos, DateTime.Now.AddHours(72));
        var a = CriarParticipante(participantes);
        var b = CriarParticipante(participantes);
        var pagoA = new Pagamento(a.Id, jogo.Id);
        pagoA.MarcarPago(new DateTime(2026, 12, 20, 15, 0, 0, DateTimeKind.Utc));
        var pagoB = new Pagamento(b.Id, jogo.Id);
        pagoB.MarcarPago(new DateTime(2026, 12, 20, 15, 0, 0, DateTimeKind.Utc));
        pagamentos.Pagamentos.Add(pagoA);
        pagamentos.Pagamentos.Add(pagoB);

        var resultado = await service.DesmarcarPagoVariosAsync(
            jogo.Id, new List<Guid> { a.Id, b.Id });

        Assert.NotNull(resultado);
        Assert.Equal(2, resultado!.Desmarcados);
        Assert.True(resultado.ReembolsoDevido);
        Assert.All(pagamentos.Pagamentos, p => Assert.False(p.Pago));
        Assert.All(pagamentos.Pagamentos, p => Assert.Null(p.PagoEm));
    }

    [Fact]
    public async Task DesmarcarPagoVariosAsync_MenosDe48Horas_SemReembolso()
    {
        var (service, pagamentos, jogos, participantes, _) = CriarServico();
        var jogo = CriarJogo(jogos, DateTime.Now.AddHours(24));
        var a = CriarParticipante(participantes);
        var b = CriarParticipante(participantes);
        var pagoA = new Pagamento(a.Id, jogo.Id);
        pagoA.MarcarPago(new DateTime(2026, 12, 20, 15, 0, 0, DateTimeKind.Utc));
        var pagoB = new Pagamento(b.Id, jogo.Id);
        pagoB.MarcarPago(new DateTime(2026, 12, 20, 15, 0, 0, DateTimeKind.Utc));
        pagamentos.Pagamentos.Add(pagoA);
        pagamentos.Pagamentos.Add(pagoB);

        var resultado = await service.DesmarcarPagoVariosAsync(
            jogo.Id, new List<Guid> { a.Id, b.Id });

        Assert.NotNull(resultado);
        Assert.Equal(2, resultado!.Desmarcados);
        Assert.False(resultado.ReembolsoDevido);
        Assert.All(pagamentos.Pagamentos, p => Assert.False(p.Pago));
    }

    [Fact]
    public async Task DesmarcarPagoVariosAsync_IgnoraNaoPagoESemPagamento()
    {
        var (service, pagamentos, jogos, participantes, _) = CriarServico();
        var jogo = CriarJogo(jogos, DateTime.Now.AddHours(72));
        var a = CriarParticipante(participantes);
        var b = CriarParticipante(participantes);
        var c = CriarParticipante(participantes);
        var pagoA = new Pagamento(a.Id, jogo.Id);
        pagoA.MarcarPago(new DateTime(2026, 12, 20, 15, 0, 0, DateTimeKind.Utc));
        pagamentos.Pagamentos.Add(pagoA);
        pagamentos.Pagamentos.Add(new Pagamento(b.Id, jogo.Id));

        var resultado = await service.DesmarcarPagoVariosAsync(
            jogo.Id, new List<Guid> { a.Id, b.Id, c.Id });

        Assert.NotNull(resultado);
        Assert.Equal(1, resultado!.Desmarcados);
        Assert.True(resultado.ReembolsoDevido);
        Assert.Equal(2, pagamentos.Pagamentos.Count);
        Assert.All(pagamentos.Pagamentos, p => Assert.False(p.Pago));
        Assert.DoesNotContain(pagamentos.Pagamentos, p => p.ParticipanteId == c.Id);
    }

    [Fact]
    public async Task DesmarcarPagoVariosAsync_NadaAlterado_ReembolsoFalso()
    {
        var (service, pagamentos, jogos, participantes, _) = CriarServico();
        var jogo = CriarJogo(jogos, DateTime.Now.AddHours(72));
        var b = CriarParticipante(participantes);
        var c = CriarParticipante(participantes);
        pagamentos.Pagamentos.Add(new Pagamento(b.Id, jogo.Id));

        var resultado = await service.DesmarcarPagoVariosAsync(
            jogo.Id, new List<Guid> { b.Id, c.Id });

        Assert.NotNull(resultado);
        Assert.Equal(0, resultado!.Desmarcados);
        Assert.False(resultado.ReembolsoDevido);
        var restante = Assert.Single(pagamentos.Pagamentos);
        Assert.Equal(b.Id, restante.ParticipanteId);
        Assert.False(restante.Pago);
    }

    [Fact]
    public async Task MarcarPagoAsync_JogoFinalizado_LancaDomainException()
    {
        var (service, pagamentos, jogos, participantes, _) = CriarServico();
        var jogo = CriarJogo(jogos, DateTime.Now.AddDays(7));
        var participante = CriarParticipante(participantes);
        JogoDeTeste.Finalizar(jogo);

        var ex = await Assert.ThrowsAsync<DomainException>(() =>
            service.MarcarPagoAsync(jogo.Id, participante.Id));

        Assert.Equal("Jogo finalizado. Não é possível alterar.", ex.Message);
        Assert.Empty(pagamentos.Pagamentos);
    }

    [Fact]
    public async Task ListarPorJogoAsync_JogoFinalizado_ContinuaListando()
    {
        var (service, _, jogos, participantes, _) = CriarServico();
        var jogo = CriarJogo(jogos, DateTime.Now.AddDays(7));
        var participante = CriarParticipante(participantes);
        await service.MarcarPagoAsync(jogo.Id, participante.Id);
        JogoDeTeste.Finalizar(jogo);

        var resultado = await service.ListarPorJogoAsync(jogo.Id);

        Assert.Single(resultado);
    }

    [Fact]
    public async Task DesmarcarPagoAsync_PagamentoComCredito_LiberaOCredito()
    {
        var creditos = new FakeCreditoParticipanteRepository();
        var (service, pagamentos, jogos, participantes, _) = CriarServico(creditos: creditos);
        var jogo = CriarJogo(jogos, DateTime.Now.AddDays(7));
        var participante = CriarParticipante(participantes);
        var pagamento = new Pagamento(participante.Id, jogo.Id);
        pagamento.MarcarPagoComCredito(InstantePago);
        pagamentos.Pagamentos.Add(pagamento);
        var credito = new CreditoParticipante(participante.Id, Guid.NewGuid(), InstantePago);
        credito.Usar(jogo.Id);
        creditos.Itens.Add(credito);

        var resultado = await service.DesmarcarPagoAsync(jogo.Id, participante.Id);

        Assert.NotNull(resultado);
        Assert.True(resultado!.ReembolsoDevido);
        Assert.False(pagamento.Pago);
        Assert.Equal(OrigemPagamento.Dinheiro, pagamento.Origem);
        Assert.True(credito.Disponivel);
        Assert.Null(credito.JogoUsoId);
    }

    [Fact]
    public async Task DesmarcarPagoAsync_PagamentoEmDinheiro_NaoTocaEmCreditos()
    {
        var creditos = new FakeCreditoParticipanteRepository();
        var (service, pagamentos, jogos, participantes, _) = CriarServico(creditos: creditos);
        var jogo = CriarJogo(jogos, DateTime.Now.AddDays(7));
        var outroJogo = CriarJogo(jogos, DateTime.Now.AddDays(14));
        var participante = CriarParticipante(participantes);
        var pagamento = new Pagamento(participante.Id, jogo.Id);
        pagamento.MarcarPago(InstantePago);
        pagamentos.Pagamentos.Add(pagamento);
        var credito = new CreditoParticipante(participante.Id, Guid.NewGuid(), InstantePago);
        credito.Usar(outroJogo.Id);
        creditos.Itens.Add(credito);

        await service.DesmarcarPagoAsync(jogo.Id, participante.Id);

        Assert.False(credito.Disponivel);
        Assert.Equal(outroJogo.Id, credito.JogoUsoId);
    }

    [Fact]
    public async Task DesmarcarPagoVariosAsync_ComCredito_LiberaOsCreditos()
    {
        var creditos = new FakeCreditoParticipanteRepository();
        var (service, pagamentos, jogos, participantes, _) = CriarServico(creditos: creditos);
        var jogo = CriarJogo(jogos, DateTime.Now.AddDays(7));
        var p1 = CriarParticipante(participantes);
        var p2 = CriarParticipante(participantes);

        var pag1 = new Pagamento(p1.Id, jogo.Id);
        pag1.MarcarPagoComCredito(InstantePago);
        pagamentos.Pagamentos.Add(pag1);
        var pag2 = new Pagamento(p2.Id, jogo.Id);
        pag2.MarcarPagoComCredito(InstantePago);
        pagamentos.Pagamentos.Add(pag2);

        var c1 = new CreditoParticipante(p1.Id, Guid.NewGuid(), InstantePago);
        c1.Usar(jogo.Id);
        creditos.Itens.Add(c1);
        var c2 = new CreditoParticipante(p2.Id, Guid.NewGuid(), InstantePago);
        c2.Usar(jogo.Id);
        creditos.Itens.Add(c2);

        var resultado = await service.DesmarcarPagoVariosAsync(jogo.Id, new List<Guid> { p1.Id, p2.Id });

        Assert.NotNull(resultado);
        Assert.Equal(2, resultado!.Desmarcados);
        Assert.True(c1.Disponivel);
        Assert.True(c2.Disponivel);
    }

    [Fact]
    public async Task ListarPorJogoAsync_TrazPagoComCredito()
    {
        var (service, pagamentos, jogos, participantes, _) = CriarServico();
        var jogo = CriarJogo(jogos, DateTime.Now.AddDays(7));
        var pDinheiro = CriarParticipante(participantes);
        var pCredito = CriarParticipante(participantes);

        var pagDinheiro = new Pagamento(pDinheiro.Id, jogo.Id);
        pagDinheiro.MarcarPago(InstantePago);
        pagamentos.Pagamentos.Add(pagDinheiro);
        var pagCredito = new Pagamento(pCredito.Id, jogo.Id);
        pagCredito.MarcarPagoComCredito(InstantePago);
        pagamentos.Pagamentos.Add(pagCredito);

        var lista = await service.ListarPorJogoAsync(jogo.Id);

        Assert.False(lista.Single(x => x.ParticipanteId == pDinheiro.Id).PagoComCredito);
        Assert.True(lista.Single(x => x.ParticipanteId == pCredito.Id).PagoComCredito);
    }
}
