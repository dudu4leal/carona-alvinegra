using System.Net;
using CaronaAlvinegra.Application.Interfaces;
using CaronaAlvinegra.Application.Services;
using CaronaAlvinegra.Domain.Entities;
using CaronaAlvinegra.Domain.Enums;
using CaronaAlvinegra.Domain.Services;

namespace CaronaAlvinegra.Domain.Tests;

internal sealed class FakeGrupoRepository : IGrupoRepository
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

internal sealed class FakeParticipanteRepository : IParticipanteRepository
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

    public Task SaveChangesAsync() => Task.CompletedTask;
}

internal sealed class FakeJogoRepository : IJogoRepository
{
    public List<Jogo> Jogos { get; } = new();

    public Task<Jogo?> GetByIdAsync(Guid id) =>
        Task.FromResult(Jogos.FirstOrDefault(j => j.Id == id));

    public Task<List<Jogo>> GetAllAsync() => Task.FromResult(Jogos.ToList());

    public Task AddAsync(Jogo jogo)
    {
        Jogos.Add(jogo);
        return Task.CompletedTask;
    }

    public void Update(Jogo jogo) { }

    public void Remove(Jogo jogo) => Jogos.Remove(jogo);

    public Task SaveChangesAsync() => Task.CompletedTask;
}

internal sealed class FakePagamentoRepository : IPagamentoRepository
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

internal sealed class FakeAlocacaoRepository : IAlocacaoRepository
{
    public List<Alocacao> Itens { get; } = new();

    public Task AddAsync(Alocacao alocacao)
    {
        Itens.Add(alocacao);
        return Task.CompletedTask;
    }

    public Task<List<Alocacao>> GetByJogoAsync(Guid jogoId) =>
        Task.FromResult(Itens.Where(a => a.JogoId == jogoId).ToList());

    public Task RemoveByJogoAsync(Guid jogoId)
    {
        Itens.RemoveAll(a => a.JogoId == jogoId);
        return Task.CompletedTask;
    }

    public Task SaveChangesAsync() => Task.CompletedTask;

    public void AddVan(VanAlocada van) { }

    public void AddSpin(SpinAlocado spin) { }
}

internal sealed class FakeListaEsperaRepository : IListaEsperaRepository
{
    public ListaEspera? Lista { get; set; }

    public Task<ListaEspera?> GetByJogoRotaAsync(Guid jogoId, Rota rota) =>
        Task.FromResult(Lista);
}

internal sealed class FakeParticipanteJogoRepository : IParticipanteJogoRepository
{
    public List<ParticipanteJogo> Itens { get; } = new();

    public Task<List<Guid>> GetParticipanteIdsAsync(Guid jogoId) =>
        Task.FromResult(Itens
            .Where(x => x.JogoId == jogoId)
            .Select(x => x.ParticipanteId)
            .ToList());

    public Task<bool> ExistsAsync(Guid jogoId, Guid participanteId) =>
        Task.FromResult(Itens.Any(x => x.JogoId == jogoId && x.ParticipanteId == participanteId));

    public Task<ParticipanteJogo?> GetAsync(Guid jogoId, Guid participanteId) =>
        Task.FromResult(Itens.FirstOrDefault(x =>
            x.JogoId == jogoId && x.ParticipanteId == participanteId));

    public Task AddAsync(ParticipanteJogo item)
    {
        Itens.Add(item);
        return Task.CompletedTask;
    }

    public void Remove(ParticipanteJogo item) => Itens.Remove(item);

    public Task SaveChangesAsync() => Task.CompletedTask;
}

/// <summary>Cenário compartilhado dos testes de alocação: fakes + serviço + fábricas.</summary>
internal sealed class CenarioAlocacao
{
    public FakeGrupoRepository Grupos { get; } = new();
    public FakeParticipanteRepository Participantes { get; } = new();
    public FakeJogoRepository Jogos { get; } = new();
    public FakePagamentoRepository Pagamentos { get; } = new();
    public FakeAlocacaoRepository Alocacoes { get; } = new();
    public FakeListaEsperaRepository ListasEspera { get; } = new();
    public FakeParticipanteJogoRepository Convocacoes { get; } = new();
    public AlocacaoService Service { get; }

    public CenarioAlocacao()
    {
        Service = new AlocacaoService(
            Grupos,
            Participantes,
            Pagamentos,
            Jogos,
            Alocacoes,
            ListasEspera,
            Convocacoes,
            new Alocador());
    }

    public Jogo CriarJogo()
    {
        var jogo = new Jogo(
            "BR-26",
            "Vasco",
            DateTime.Now.AddDays(7).Date,
            new TimeOnly(17, 0),
            "Praça 14 bis");

        Jogos.Jogos.Add(jogo);
        return jogo;
    }

    public Grupo CriarGrupo(int quantidade, Rota rota = Rota.Quitandinha)
    {
        var grupo = new Grupo($"Grupo {Guid.NewGuid():N}", rota);

        for (var i = 0; i < quantidade; i++)
        {
            var participante = new Participante($"P{i}", $"2499999{i:0000}", rota, grupo.Id);
            grupo.AdicionarParticipante(participante);
            Participantes.Participantes.Add(participante);
        }

        Grupos.Grupos.Add(grupo);
        return grupo;
    }

    public Participante CriarSolo(Rota rota = Rota.Quitandinha)
    {
        var participante = new Participante($"Solo {Guid.NewGuid():N}", "24999999999", rota);
        Participantes.Participantes.Add(participante);
        return participante;
    }

    public void Convocar(Jogo jogo, IEnumerable<Guid> participanteIds)
    {
        foreach (var id in participanteIds.Distinct())
        {
            if (!Convocacoes.Itens.Any(x => x.JogoId == jogo.Id && x.ParticipanteId == id))
                Convocacoes.Itens.Add(new ParticipanteJogo(jogo.Id, id));
        }
    }

    public void Convocar(Jogo jogo, Grupo grupo) =>
        Convocar(jogo, grupo.Participantes.Select(p => p.Id));

    public void Convocar(Jogo jogo, Participante participante) =>
        Convocar(jogo, new[] { participante.Id });

    public void Pagar(Jogo jogo, IEnumerable<Guid> participanteIds)
    {
        var ids = participanteIds.ToList();
        Convocar(jogo, ids);

        foreach (var id in ids)
        {
            var pagamento = new Pagamento(id, jogo.Id);
            pagamento.MarcarPago();
            Pagamentos.Pagamentos.Add(pagamento);
        }
    }

    public void Pagar(Jogo jogo, Grupo grupo) =>
        Pagar(jogo, grupo.Participantes.Select(p => p.Id));

    public void Pagar(Jogo jogo, Participante participante) =>
        Pagar(jogo, new[] { participante.Id });
}

internal sealed class StubHttpMessageHandler : HttpMessageHandler
{
    public Func<HttpRequestMessage, HttpResponseMessage> Responder { get; set; } =
        _ => new HttpResponseMessage(HttpStatusCode.OK);

    public HttpRequestMessage? UltimaRequisicao { get; private set; }
    public string? UltimoCorpo { get; private set; }

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        UltimaRequisicao = request;
        UltimoCorpo = request.Content is null
            ? null
            : await request.Content.ReadAsStringAsync(cancellationToken);

        return Responder(request);
    }
}

internal sealed class FakeLlmProvider : ILlmProvider
{
    public string Resposta { get; set; } = string.Empty;
    public List<(string Sistema, string Usuario)> Chamadas { get; } = new();

    public Task<string> GerarAsync(
        string promptSistema,
        string promptUsuario,
        CancellationToken cancellationToken = default)
    {
        Chamadas.Add((promptSistema, promptUsuario));
        return Task.FromResult(Resposta);
    }
}

internal sealed class CenarioIa
{
    public CenarioAlocacao Base { get; } = new();
    public FakeLlmProvider Llm { get; } = new();
    public Pseudonimizador Pseudonimizador { get; } = new();
    public ExplicacaoAlocacaoService Explicacao { get; }
    public ListaOficialService Lista { get; }
    public CopilotoService Copiloto { get; }

    public CenarioIa()
    {
        Explicacao = new ExplicacaoAlocacaoService(
            Base.Jogos,
            Base.Service,
            Base.Participantes,
            Base.Grupos,
            Llm,
            Pseudonimizador);

        Lista = new ListaOficialService(Base.Jogos, Base.Alocacoes, Base.Participantes);

        Copiloto = new CopilotoService(
            Base.Jogos,
            Base.Service,
            Base.Participantes,
            Base.Grupos,
            Base.Convocacoes,
            Base.Pagamentos,
            Lista,
            Llm,
            Pseudonimizador);
    }
}
