using CaronaAlvinegra.Application.Dtos;
using CaronaAlvinegra.Application.Interfaces;
using CaronaAlvinegra.Domain.Entities;
using CaronaAlvinegra.Domain.Enums;
using CaronaAlvinegra.Domain.Exceptions;
using CaronaAlvinegra.Domain.Services;

namespace CaronaAlvinegra.Application.Services;

public class AlocacaoService
{
    private const int OcupacaoMinimaVan = 12;

    private readonly IGrupoRepository _grupos;
    private readonly IParticipanteRepository _participantes;
    private readonly IPagamentoRepository _pagamentos;
    private readonly IJogoRepository _jogos;
    private readonly IAlocacaoRepository _alocacoes;
    private readonly IListaEsperaRepository _listasEspera;
    private readonly IParticipanteJogoRepository _convocacoes;
    private readonly Alocador _alocador;

    public AlocacaoService(
        IGrupoRepository grupos,
        IParticipanteRepository participantes,
        IPagamentoRepository pagamentos,
        IJogoRepository jogos,
        IAlocacaoRepository alocacoes,
        IListaEsperaRepository listasEspera,
        IParticipanteJogoRepository convocacoes,
        Alocador alocador)
    {
        _grupos = grupos;
        _participantes = participantes;
        _pagamentos = pagamentos;
        _jogos = jogos;
        _alocacoes = alocacoes;
        _listasEspera = listasEspera;
        _convocacoes = convocacoes;
        _alocador = alocador;
    }

    public async Task<List<AlocacaoResponse>?> AlocarJogoAsync(Guid jogoId)
    {
        var jogo = await _jogos.GetByIdAsync(jogoId);

        if (jogo is null)
            return null;

        jogo.GarantirAberto();

        var unidades = await ConstruirUnidadesAsync(jogoId);
        var pagantes = await ObterPagantesAsync(jogoId);
        var (confirmadosPorRota, pendentesPorRota) = Classificar(unidades, pagantes);

        await _alocacoes.RemoveByJogoAsync(jogoId);

        var respostas = new List<AlocacaoResponse>();

        foreach (var rota in RotasPresentes(confirmadosPorRota, pendentesPorRota))
        {
            var confirmados = confirmadosPorRota.GetValueOrDefault(rota) ?? new List<UnidadeAlocacao>();
            var pendentes = pendentesPorRota.GetValueOrDefault(rota) ?? new List<Guid>();
            var listaEspera = await _listasEspera.GetByJogoRotaAsync(jogoId, rota);
            var espera = listaEspera?.ParticipanteIds.ToList() ?? new List<Guid>();

            var alocacao = _alocador.Alocar(jogoId, rota, confirmados, espera);
            await _alocacoes.AddAsync(alocacao);
            respostas.Add(ParaResponse(alocacao, pendentes));
        }

        await _alocacoes.SaveChangesAsync();

        return respostas;
    }

    public async Task<List<AlocacaoResponse>?> ObterAsync(Guid jogoId)
    {
        if (await _jogos.GetByIdAsync(jogoId) is null)
            return null;

        var unidades = await ConstruirUnidadesAsync(jogoId);
        var pagantes = await ObterPagantesAsync(jogoId);
        var (_, pendentesPorRota) = Classificar(unidades, pagantes);

        var alocacoes = await _alocacoes.GetByJogoAsync(jogoId);

        return alocacoes
            .Select(alocacao => ParaResponse(
                alocacao,
                pendentesPorRota.GetValueOrDefault(alocacao.Rota) ?? new List<Guid>()))
            .ToList();
    }

    public async Task<List<RotaResumoResponse>?> ObterResumoAsync(Guid jogoId)
    {
        if (await _jogos.GetByIdAsync(jogoId) is null)
            return null;

        var unidades = await ConstruirUnidadesAsync(jogoId);
        var pagantes = await ObterPagantesAsync(jogoId);

        var resumos = new List<RotaResumoResponse>();

        foreach (var grupo in unidades.GroupBy(u => u.Rota).OrderBy(g => g.Key))
        {
            var confirmados = grupo
                .Where(u => u.ParticipanteIds.All(pagantes.Contains))
                .Sum(u => u.Tamanho);

            var pendentes = grupo
                .Where(u => !u.ParticipanteIds.All(pagantes.Contains))
                .Sum(u => u.Tamanho);

            var faltam = Math.Max(0, OcupacaoMinimaVan - confirmados);

            resumos.Add(new RotaResumoResponse(
                grupo.Key,
                confirmados,
                pendentes,
                Van.Capacidade,
                OcupacaoMinimaVan,
                Spin.Capacidade,
                confirmados >= OcupacaoMinimaVan,
                faltam,
                MontarMensagem(confirmados, faltam)));
        }

        return resumos;
    }

    public async Task<VanAlocadaResponse?> CriarVanAsync(Guid jogoId, Rota rota)
    {
        var jogo = await _jogos.GetByIdAsync(jogoId);

        if (jogo is null)
            return null;

        jogo.GarantirAberto();

        var alocacoes = await _alocacoes.GetByJogoAsync(jogoId);
        var alocacao = alocacoes.FirstOrDefault(a => a.Rota == rota);

        if (alocacao is null)
        {
            alocacao = new Alocacao(jogoId, rota);
            await _alocacoes.AddAsync(alocacao);
        }

        var van = new VanAlocada(string.Empty, Guid.Empty, Array.Empty<Guid>());
        alocacao.AdicionarVan(van);
        _alocacoes.AddVan(van);

        await _alocacoes.SaveChangesAsync();

        return ParaResponse(van);
    }

    public async Task<bool?> RemoverVanAsync(Guid jogoId, Guid vanId)
    {
        var jogo = await _jogos.GetByIdAsync(jogoId);

        if (jogo is null)
            return null;

        jogo.GarantirAberto();

        var alocacoes = await _alocacoes.GetByJogoAsync(jogoId);
        var alocacao = alocacoes.FirstOrDefault(a => a.Vans.Any(v => v.Id == vanId));

        if (alocacao is null)
            return false;

        alocacao.RemoverVan(vanId);
        await _alocacoes.SaveChangesAsync();

        return true;
    }

    public async Task<SpinAlocadoResponse?> CriarSpinAsync(Guid jogoId, Rota rota)
    {
        var jogo = await _jogos.GetByIdAsync(jogoId);

        if (jogo is null)
            return null;

        jogo.GarantirAberto();

        var alocacoes = await _alocacoes.GetByJogoAsync(jogoId);
        var alocacao = alocacoes.FirstOrDefault(a => a.Rota == rota);

        if (alocacao is null)
        {
            alocacao = new Alocacao(jogoId, rota);
            await _alocacoes.AddAsync(alocacao);
        }

        if (alocacao.Spin is not null)
            throw new DomainException("Já existe uma spin nesta rota.");

        var spin = new SpinAlocado(Array.Empty<Guid>());
        alocacao.DefinirSpin(spin);
        _alocacoes.AddSpin(spin);

        await _alocacoes.SaveChangesAsync();

        return ParaResponse(spin);
    }

    public async Task<bool?> RemoverSpinAsync(Guid jogoId, Guid spinId)
    {
        var jogo = await _jogos.GetByIdAsync(jogoId);

        if (jogo is null)
            return null;

        jogo.GarantirAberto();

        var alocacoes = await _alocacoes.GetByJogoAsync(jogoId);
        var alocacao = alocacoes.FirstOrDefault(a => a.Spin?.Id == spinId);

        if (alocacao is null)
            return false;

        alocacao.RemoverSpin();
        await _alocacoes.SaveChangesAsync();

        return true;
    }

    public async Task<List<AlocacaoResponse>?> MoverAsync(Guid jogoId, MoverParticipantesRequest request)
    {
        var jogo = await _jogos.GetByIdAsync(jogoId);

        if (jogo is null)
            return null;

        jogo.GarantirAberto();

        var ids = (request.ParticipanteIds ?? new List<Guid>()).Distinct().ToList();

        if (ids.Count == 0)
            throw new DomainException("Informe ao menos um participante.");

        var participantes = await _participantes.GetByIdsAsync(ids);

        if (participantes.Count != ids.Count)
            throw new DomainException("Participante não encontrado.");

        var alocacoes = await _alocacoes.GetByJogoAsync(jogoId);

        Alocacao? destino = null;
        VanAlocada? vanDestino = null;
        SpinAlocado? spinDestino = null;

        if (request.Destino == DestinoAlocacao.Fora && request.DestinoId is not null)
            throw new DomainException("Destino 'fora' não aceita destinoId.");

        if (request.Destino != DestinoAlocacao.Fora)
        {
            if (request.DestinoId is null)
                throw new DomainException("Destino é obrigatório.");

            if (request.Destino == DestinoAlocacao.Van)
            {
                destino = alocacoes.FirstOrDefault(a => a.Vans.Any(v => v.Id == request.DestinoId));
                vanDestino = destino?.ObterVan(request.DestinoId.Value);
            }
            else
            {
                destino = alocacoes.FirstOrDefault(a => a.Spin?.Id == request.DestinoId);
                spinDestino = destino?.Spin;
            }

            if (destino is null)
                throw new DomainException("Destino não encontrado neste jogo.");

            // Movimentação manual: van/spin aceitam pessoa de outra rota
            // (ex.: alguém de Bingen numa van de Quitandinha). A alocação automática
            // continua separando por rota.
        }

        if (request.Destino == DestinoAlocacao.Fora &&
            participantes.Select(p => p.Rota).Distinct().Count() > 1)
            throw new DomainException("Participantes de rotas diferentes.");

        foreach (var alocacao in alocacoes)
            alocacao.RemoverParticipantes(ids);

        if (request.Destino == DestinoAlocacao.Van)
        {
            vanDestino!.AdicionarParticipantes(ids);
        }
        else if (request.Destino == DestinoAlocacao.Spin)
        {
            spinDestino!.AdicionarParticipantes(ids);
        }
        else
        {
            // "Não alocados" é sempre da rota do participante.
            var rota = participantes[0].Rota;
            alocacoes.FirstOrDefault(a => a.Rota == rota)?.Escalar(ids);
        }

        await _alocacoes.SaveChangesAsync();

        return await ObterAsync(jogoId);
    }

    public async Task<VanAlocadaResponse?> DefinirResponsavelVanAsync(
        Guid jogoId, Guid vanId, string motorista, Guid responsavelId)
    {
        var jogo = await _jogos.GetByIdAsync(jogoId);

        if (jogo is null)
            return null;

        jogo.GarantirAberto();

        var alocacoes = await _alocacoes.GetByJogoAsync(jogoId);
        var alocacao = alocacoes.FirstOrDefault(a => a.Vans.Any(v => v.Id == vanId));

        if (alocacao is null)
            return null;

        var van = alocacao.ObterVan(vanId)!;

        if (responsavelId != Guid.Empty && !van.ParticipanteIds.Contains(responsavelId))
            throw new DomainException("Responsável deve ser participante da van.");

        van.DefinirResponsavel(motorista, responsavelId);
        await _alocacoes.SaveChangesAsync();

        return ParaResponse(van);
    }

    private async Task<List<UnidadeAlocacao>> ConstruirUnidadesAsync(Guid jogoId)
    {
        var convocados = (await _convocacoes.GetParticipanteIdsAsync(jogoId)).ToHashSet();
        var grupos = await _grupos.GetAllAsync();
        var participantes = await _participantes.GetAllAsync();

        var unidades = grupos
            .Select(g => new UnidadeAlocacao(
                g.Id,
                g.Participantes
                    .Where(p => convocados.Contains(p.Id))
                    .Select(p => p.Id)
                    .ToList(),
                g.Rota))
            .Where(u => u.Tamanho > 0)
            .ToList();

        unidades.AddRange(participantes
            .Where(p => p.GrupoId is null && convocados.Contains(p.Id))
            .Select(p => new UnidadeAlocacao(null, new[] { p.Id }, p.Rota)));

        return unidades;
    }

    private static string MontarMensagem(int confirmados, int faltam)
    {
        if (confirmados == 0)
            return "Sem confirmados nesta rota.";

        if (confirmados <= Spin.Capacidade)
            return $"{confirmados} confirmados: cabe na spin ({Spin.Capacidade} lugares).";

        if (confirmados < OcupacaoMinimaVan)
            return $"{confirmados} confirmados: faltam {faltam} para abrir van e não cabe na spin ({Spin.Capacidade}).";

        return $"{confirmados} confirmados: van possível.";
    }

    private async Task<HashSet<Guid>> ObterPagantesAsync(Guid jogoId)
    {
        var pagamentos = await _pagamentos.GetByJogoAsync(jogoId);
        return pagamentos.Where(p => p.Pago).Select(p => p.ParticipanteId).ToHashSet();
    }

    private static (
        Dictionary<Rota, List<UnidadeAlocacao>> Confirmados,
        Dictionary<Rota, List<Guid>> Pendentes) Classificar(
        List<UnidadeAlocacao> unidades,
        HashSet<Guid> pagantes)
    {
        var confirmados = new Dictionary<Rota, List<UnidadeAlocacao>>();
        var pendentes = new Dictionary<Rota, List<Guid>>();

        foreach (var unidade in unidades)
        {
            var todosPagos = unidade.ParticipanteIds.All(pagantes.Contains);

            if (todosPagos)
            {
                if (!confirmados.TryGetValue(unidade.Rota, out var lista))
                {
                    lista = new List<UnidadeAlocacao>();
                    confirmados[unidade.Rota] = lista;
                }

                lista.Add(unidade);
            }
            else
            {
                if (!pendentes.TryGetValue(unidade.Rota, out var lista))
                {
                    lista = new List<Guid>();
                    pendentes[unidade.Rota] = lista;
                }

                lista.AddRange(unidade.ParticipanteIds);
            }
        }

        return (confirmados, pendentes);
    }

    private static IEnumerable<Rota> RotasPresentes(
        Dictionary<Rota, List<UnidadeAlocacao>> confirmados,
        Dictionary<Rota, List<Guid>> pendentes) =>
        confirmados.Keys.Union(pendentes.Keys).OrderBy(rota => rota);

    private static VanAlocadaResponse ParaResponse(VanAlocada van) =>
        new(van.Id, van.Motorista, van.ResponsavelId, van.ParticipanteIds.ToList(), van.Ocupacao);

    private static SpinAlocadoResponse ParaResponse(SpinAlocado spin) =>
        new(spin.Id, spin.ParticipanteIds.ToList(), spin.Ocupacao);

    private static AlocacaoResponse ParaResponse(Alocacao alocacao, List<Guid> pendentes) =>
        new(
            alocacao.Id,
            alocacao.JogoId,
            alocacao.Rota,
            alocacao.Vans.Select(ParaResponse).ToList(),
            alocacao.Spin is null ? null : ParaResponse(alocacao.Spin),
            alocacao.ParticipantesEscalados.ToList(),
            pendentes);
}
