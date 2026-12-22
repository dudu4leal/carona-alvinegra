using System.Globalization;
using CaronaAlvinegra.Application.Dtos;
using CaronaAlvinegra.Application.Interfaces;
using CaronaAlvinegra.Domain.Entities;
using CaronaAlvinegra.Domain.Exceptions;

namespace CaronaAlvinegra.Application.Services;

public class PreListaService
{
    private const string EmojiAviao = "✈️";
    private const string EmojiCheck = "✅";
    private const int CapacidadeVan = Van.Capacidade;

    private static readonly StringComparer ComparadorNome =
        StringComparer.Create(CultureInfo.GetCultureInfo("pt-BR"), ignoreCase: true);

    private static readonly string[] DiasDaSemana =
    {
        "Domingo", "Segunda", "Terça", "Quarta", "Quinta", "Sexta", "Sábado"
    };

    private readonly IJogoRepository _jogos;
    private readonly IPagamentoRepository _pagamentos;
    private readonly IParticipanteRepository _participantes;

    public PreListaService(
        IJogoRepository jogos,
        IPagamentoRepository pagamentos,
        IParticipanteRepository participantes)
    {
        _jogos = jogos;
        _pagamentos = pagamentos;
        _participantes = participantes;
    }

    public async Task<PreListaResponse?> GerarAsync(Guid jogoId)
    {
        var jogo = await _jogos.GetByIdAsync(jogoId);

        if (jogo is null)
            return null;

        var pagos = (await _pagamentos.GetByJogoAsync(jogoId)).Where(x => x.Pago).ToList();
        var participantes = (await _participantes.GetByIdsAsync(pagos.Select(x => x.ParticipanteId)))
            .ToDictionary(x => x.Id);

        var itens = pagos
            .Where(x => participantes.ContainsKey(x.ParticipanteId))
            .Select(x => (Pagamento: x, Participante: participantes[x.ParticipanteId]))
            .OrderBy(x => x.Pagamento.PagoEm ?? DateTime.MinValue)
            .ThenBy(x => x.Participante.Nome, ComparadorNome)
            .ThenBy(x => x.Participante.Id, Comparer<Guid>.Default)
            .ToList();

        if (itens.Count == 0)
            throw new DomainException("Nenhum pagamento marcado neste jogo ainda.");

        var total = itens.Count;
        var vans = (total + CapacidadeVan - 1) / CapacidadeVan;
        var vagas = vans * CapacidadeVan - total;

        var blocos = new List<string> { MontarCabecalho(jogo), MontarResumo(total, vans, vagas) };

        for (var k = 1; k <= vans; k++)
        {
            var linha = new List<string> { $"Van {k}" };
            var doBloco = itens.Skip((k - 1) * CapacidadeVan).Take(CapacidadeVan).ToList();

            for (var i = 0; i < doBloco.Count; i++)
                linha.Add($"{i + 1}- {EmojiCheck} {doBloco[i].Participante.Nome}");

            blocos.Add(string.Join("\n", linha));
        }

        return new PreListaResponse(string.Join("\n\n", blocos));
    }

    private static string MontarCabecalho(Jogo jogo)
    {
        var data = jogo.Data.ToString("d-M", CultureInfo.InvariantCulture);
        var diaDaSemana = DiasDaSemana[(int)jogo.Data.DayOfWeek];
        var horario = jogo.HorarioSaida.ToString("HH:mm", CultureInfo.InvariantCulture);
        var estadio = jogo.Estadio is null
            ? string.Empty
            : $"Estádio: {jogo.Estadio.Nome} ({jogo.Estadio.Cidade})\n";

        return
            "PRÉ-LISTA\n" +
            $"{jogo.Competicao.Codigo} · {jogo.Competicao.Nome}\n" +
            $"Data: {data}, {diaDaSemana}\n" +
            $"Saída, {horario}\n" +
            $"Embarque: {jogo.PontoEmbarque} {EmojiAviao}\n" +
            estadio +
            $"Botafogo x {jogo.Adversario.Nome}";
    }

    private static string MontarResumo(int pagos, int vans, int vagas) =>
        $"{pagos} {(pagos == 1 ? "pago" : "pagos")} · " +
        $"{vans} {(vans == 1 ? "van" : "vans")} · " +
        $"{(vagas == 1 ? "1 vaga restante" : $"{vagas} vagas restantes")}";
}
