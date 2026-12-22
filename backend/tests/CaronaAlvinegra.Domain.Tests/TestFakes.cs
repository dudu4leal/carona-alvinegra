using System.Net;
using CaronaAlvinegra.Application.Dtos;
using CaronaAlvinegra.Application.Interfaces;
using CaronaAlvinegra.Application.Services;
using CaronaAlvinegra.Domain.Entities;
using CaronaAlvinegra.Domain.Enums;
using CaronaAlvinegra.Domain.Services;

namespace CaronaAlvinegra.Domain.Tests;

internal static class CpfDeTeste
{
    public const string Valido = "52998224725";

    /// <summary>CPF válido determinístico a partir dos 9 primeiros dígitos (base9 1..999999999).</summary>
    public static string Gerar(int base9)
    {
        var baseDez = base9.ToString("D9");
        var soma1 = 0;

        for (var i = 0; i < 9; i++)
            soma1 += (baseDez[i] - '0') * (10 - i);

        var resto1 = soma1 % 11;
        var dv1 = resto1 < 2 ? 0 : 11 - resto1;
        var baseOnze = baseDez + dv1;
        var soma2 = 0;

        for (var i = 0; i < 10; i++)
            soma2 += (baseOnze[i] - '0') * (11 - i);

        var resto2 = soma2 % 11;
        var dv2 = resto2 < 2 ? 0 : 11 - resto2;

        return baseOnze + dv2;
    }
}

internal static class EstadioDeTeste
{
    public const string NomePadrao = "Maracanã";
    public const string CidadePadrao = "Rio de Janeiro";

    public static Estadio Criar(string nome = NomePadrao, string cidade = CidadePadrao) =>
        new(nome, cidade);

    /// <summary>Jogo legado (anterior ao Spec 350) tem Estadio/EstadioId nulos no banco.</summary>
    public static void RemoverDoJogo(Jogo jogo)
    {
        typeof(Jogo).GetProperty(nameof(Jogo.Estadio))!.SetValue(jogo, null);
        typeof(Jogo).GetProperty(nameof(Jogo.EstadioId))!.SetValue(jogo, null);
    }
}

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

    public Task<bool> ExistsByCpfAsync(string cpf, Guid? ignorarId) =>
        Task.FromResult(Participantes.Any(p =>
            p.Cpf == cpf && (ignorarId == null || p.Id != ignorarId)));

    public Task SaveChangesAsync() => Task.CompletedTask;
}

internal static class JogoDeTeste
{
    public static readonly DateTime FinalizadoEm = new(2026, 10, 7, 15, 0, 0, DateTimeKind.Utc);

    public static void Finalizar(Jogo jogo) => jogo.Finalizar(FinalizadoEm);
}

internal sealed class FakeJogoRepository : IJogoRepository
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

internal sealed class FakeAdversarioRepository : IAdversarioRepository
{
    public List<Adversario> Adversarios { get; } = new();

    public Task<Adversario?> GetByIdAsync(Guid id) =>
        Task.FromResult(Adversarios.FirstOrDefault(a => a.Id == id));

    public Task<List<Adversario>> GetAllAsync() =>
        Task.FromResult(Adversarios.OrderBy(a => a.Nome).ToList());

    public Task<bool> ExistsByNomeAsync(string nome, Guid? ignorarId = null) =>
        Task.FromResult(Adversarios.Any(a =>
            a.Nome.ToLower() == nome.ToLower() && (ignorarId == null || a.Id != ignorarId)));

    public Task AddAsync(Adversario adversario)
    {
        Adversarios.Add(adversario);
        return Task.CompletedTask;
    }

    public void Update(Adversario adversario) { }

    public void Remove(Adversario adversario) => Adversarios.Remove(adversario);

    public Task SaveChangesAsync() => Task.CompletedTask;
}

internal sealed class FakeEstadioRepository : IEstadioRepository
{
    public List<Estadio> Estadios { get; } = new();

    public Task<Estadio?> GetByIdAsync(Guid id) =>
        Task.FromResult(Estadios.FirstOrDefault(e => e.Id == id));

    public Task<List<Estadio>> GetAllAsync() =>
        Task.FromResult(Estadios.OrderBy(e => e.Nome).ThenBy(e => e.Cidade).ToList());

    public Task<bool> ExistsByNomeCidadeAsync(string nome, string cidade, Guid? ignorarId = null) =>
        Task.FromResult(Estadios.Any(e =>
            e.Nome.ToLower() == nome.ToLower() &&
            e.Cidade.ToLower() == cidade.ToLower() &&
            (ignorarId == null || e.Id != ignorarId)));

    public Task AddAsync(Estadio estadio)
    {
        Estadios.Add(estadio);
        return Task.CompletedTask;
    }

    public void Update(Estadio estadio) { }

    public void Remove(Estadio estadio) => Estadios.Remove(estadio);

    public Task SaveChangesAsync() => Task.CompletedTask;
}

internal sealed class FakeCompeticaoRepository : ICompeticaoRepository
{
    public List<Competicao> Competicoes { get; } = new();

    public Task<Competicao?> GetByIdAsync(Guid id) =>
        Task.FromResult(Competicoes.FirstOrDefault(c => c.Id == id));

    public Task<List<Competicao>> GetAllAsync() =>
        Task.FromResult(Competicoes.OrderBy(c => c.Nome).ToList());

    public Task<bool> ExistsByNomeAsync(string nome, Guid? ignorarId = null) =>
        Task.FromResult(Competicoes.Any(c =>
            c.Nome.ToLower() == nome.ToLower() && (ignorarId == null || c.Id != ignorarId)));

    public Task<bool> ExistsByCodigoAsync(string codigo, Guid? ignorarId = null) =>
        Task.FromResult(Competicoes.Any(c =>
            c.Codigo.ToLower() == codigo.ToLower() && (ignorarId == null || c.Id != ignorarId)));

    public Task AddAsync(Competicao competicao)
    {
        Competicoes.Add(competicao);
        return Task.CompletedTask;
    }

    public void Update(Competicao competicao) { }

    public void Remove(Competicao competicao) => Competicoes.Remove(competicao);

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

internal sealed class FakeCheckinEmbarqueRepository : ICheckinEmbarqueRepository
{
    public List<CheckinEmbarque> Checkins { get; } = new();

    public Task<CheckinEmbarque?> GetByParticipanteJogoAsync(Guid participanteId, Guid jogoId) =>
        Task.FromResult(Checkins.FirstOrDefault(c =>
            c.ParticipanteId == participanteId && c.JogoId == jogoId));

    public Task<List<CheckinEmbarque>> GetByJogoAsync(Guid jogoId) =>
        Task.FromResult(Checkins.Where(c => c.JogoId == jogoId).ToList());

    public Task<List<CheckinEmbarque>> GetAllAsync() => Task.FromResult(Checkins.ToList());

    // Não usado pelos testes de check-in; a premiação tem fake próprio (PremiacaoServiceTests).
    public Task<List<PartidaContagem>> ContarPartidasPorAnoAsync(int ano) =>
        Task.FromResult(new List<PartidaContagem>());

    public Task AddAsync(CheckinEmbarque checkin)
    {
        Checkins.Add(checkin);
        return Task.CompletedTask;
    }

    public void Update(CheckinEmbarque checkin) { }

    public void Remove(CheckinEmbarque checkin) => Checkins.Remove(checkin);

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
    public FakeCheckinEmbarqueRepository Checkins { get; } = new();
    public Competicao Competicao { get; } = new("Brasileirão 2026", "BR-26");
    public Adversario Adversario { get; } = new("Vasco");
    public Estadio Estadio { get; } = EstadioDeTeste.Criar();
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
            Competicao,
            Adversario,
            Estadio,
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
            var participante = new Participante($"P{i}", $"2499999{i:0000}", CpfDeTeste.Gerar(i + 1), rota, grupo.Id);
            grupo.AdicionarParticipante(participante);
            Participantes.Participantes.Add(participante);
        }

        Grupos.Grupos.Add(grupo);
        return grupo;
    }

    public Participante CriarSolo(Rota rota = Rota.Quitandinha)
    {
        var participante = new Participante($"Solo {Guid.NewGuid():N}", "24999999999", CpfDeTeste.Valido, rota);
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
            pagamento.MarcarPago(new DateTime(2026, 12, 20, 15, 0, 0, DateTimeKind.Utc));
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

internal sealed class FakePrevisorDemanda : IPrevisorDemanda
{
    public ResultadoPrevisao Resultado { get; set; } = new(
        "sem-historico",
        new List<ResultadoPrevisaoRota>
        {
            new(Rota.Quitandinha, null, null, null),
            new(Rota.Bingen, null, null, null)
        });

    public List<ObservacaoDemanda>? UltimasObservacoes { get; private set; }
    public DadosJogoAlvo? UltimoAlvo { get; private set; }

    public Task<ResultadoPrevisao> PreverAsync(
        IReadOnlyList<ObservacaoDemanda> observacoes,
        DadosJogoAlvo alvo,
        CancellationToken cancellationToken = default)
    {
        UltimasObservacoes = observacoes.ToList();
        UltimoAlvo = alvo;
        return Task.FromResult(Resultado);
    }
}

internal sealed class CenarioIa
{
    public CenarioAlocacao Base { get; } = new();
    public FakeLlmProvider Llm { get; } = new();
    public Pseudonimizador Pseudonimizador { get; } = new();
    public FakePrevisorDemanda Previsor { get; } = new();
    public ExplicacaoAlocacaoService Explicacao { get; }
    public ListaOficialService Lista { get; }
    public PrevisaoDemandaService Previsao { get; }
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

        Previsao = new PrevisaoDemandaService(
            Base.Jogos,
            Base.Checkins,
            Base.Participantes,
            Previsor);

        Copiloto = new CopilotoService(
            Base.Jogos,
            Base.Service,
            Base.Participantes,
            Base.Grupos,
            Base.Convocacoes,
            Base.Pagamentos,
            Lista,
            Llm,
            Pseudonimizador,
            Previsao);
    }
}
