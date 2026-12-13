using CaronaAlvinegra.Domain.Entities;
using CaronaAlvinegra.Domain.Enums;

namespace CaronaAlvinegra.Domain.Services;

public class Alocador
{
    private const int OcupacaoMinimaVan = 12;

    public Alocacao Alocar(
        Guid jogoId,
        Rota rota,
        IReadOnlyList<UnidadeAlocacao> unidades,
        IReadOnlyList<Guid> participantesListaEspera)
    {
        var alocacao = new Alocacao(jogoId, rota);

        var ordenadas = unidades
            .Where(u => u.Tamanho > 0)
            .OrderByDescending(u => u.Tamanho)
            .ThenBy(u => u.ChaveOrdenacao)
            .ToList();

        var vans = new List<(List<UnidadeAlocacao> Unidades, int Ocupacao)>();
        foreach (var unidade in ordenadas)
        {
            var indice = vans.FindIndex(v => v.Ocupacao + unidade.Tamanho <= Van.Capacidade);

            if (indice < 0)
            {
                vans.Add((new List<UnidadeAlocacao>(), 0));
                indice = vans.Count - 1;
            }

            var (unidadesDaVan, ocupacao) = vans[indice];
            unidadesDaVan.Add(unidade);
            vans[indice] = (unidadesDaVan, ocupacao + unidade.Tamanho);
        }

        var sobra = new List<Guid>();
        foreach (var (unidadesDaVan, ocupacao) in vans)
        {
            if (ocupacao >= OcupacaoMinimaVan)
            {
                var participantes = unidadesDaVan
                    .SelectMany(u => u.ParticipanteIds)
                    .ToList();

                alocacao.AdicionarVan(new VanAlocada(string.Empty, Guid.Empty, participantes));
            }
            else
            {
                sobra.AddRange(unidadesDaVan.SelectMany(u => u.ParticipanteIds));
            }
        }

        SpinAlocado? spin = null;

        if (sobra.Count > 0 && sobra.Count <= Spin.Capacidade)
        {
            spin = new SpinAlocado(sobra);
        }
        else if (sobra.Count >= Spin.Capacidade + 1)
        {
            alocacao.Escalar(sobra);
        }

        if (spin is not null)
        {
            var participantesPromovidos = spin.ParticipanteIds
                .Concat(participantesListaEspera)
                .Distinct()
                .ToList();

            if (participantesPromovidos.Count >= OcupacaoMinimaVan)
            {
                alocacao.AdicionarVan(new VanAlocada(string.Empty, Guid.Empty, participantesPromovidos));
            }
            else
            {
                alocacao.DefinirSpin(spin);
            }
        }

        return alocacao;
    }
}
