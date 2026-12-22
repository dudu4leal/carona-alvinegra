using System.Globalization;
using CaronaAlvinegra.Application.Dtos;
using CaronaAlvinegra.Application.Interfaces;
using CaronaAlvinegra.Domain.Entities;
using CaronaAlvinegra.Domain.Enums;

namespace CaronaAlvinegra.Application.Services;

public class VansPdfService
{
    private static readonly string[] DiasDaSemana =
    {
        "domingo", "segunda-feira", "terça-feira", "quarta-feira",
        "quinta-feira", "sexta-feira", "sábado"
    };

    private static readonly Rota[] OrdemRotas = { Rota.Quitandinha, Rota.Bingen };

    private readonly IJogoRepository _jogos;
    private readonly IAlocacaoRepository _alocacoes;
    private readonly IParticipanteRepository _participantes;
    private readonly IVansPdfRenderer _renderer;

    public VansPdfService(
        IJogoRepository jogos,
        IAlocacaoRepository alocacoes,
        IParticipanteRepository participantes,
        IVansPdfRenderer renderer)
    {
        _jogos = jogos;
        _alocacoes = alocacoes;
        _participantes = participantes;
        _renderer = renderer;
    }

    public async Task<VansPdfResultado?> GerarAsync(Guid jogoId)
    {
        var jogo = await _jogos.GetByIdAsync(jogoId);

        if (jogo is null)
            return null;

        var alocacoes = await _alocacoes.GetByJogoAsync(jogoId);
        var participantes = (await _participantes.GetAllAsync()).ToDictionary(p => p.Id);
        var rotas = new List<VansPdfRota>();

        foreach (var rota in OrdemRotas)
        {
            var alocacao = alocacoes.FirstOrDefault(a => a.Rota == rota);

            if (alocacao is null)
                continue;

            var vans = new List<VansPdfVan>();

            for (var i = 0; i < alocacao.Vans.Count; i++)
            {
                var pessoas = alocacao.Vans[i].ParticipanteIds
                    .Select(id => MontarPessoa(id, participantes))
                    .ToList();

                if (pessoas.Count == 0)
                    continue;

                vans.Add(new VansPdfVan(i + 1, pessoas));
            }

            if (vans.Count > 0)
                rotas.Add(new VansPdfRota(rota, vans));
        }

        var estadio = jogo.Estadio is null
            ? null
            : $"{jogo.Estadio.Nome} ({jogo.Estadio.Cidade})";
        var modelo = new VansPdfModelo(
            $"Botafogo X {jogo.Adversario.Nome}",
            $"{jogo.Data.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)}, {DiaDaSemana(jogo.Data)}",
            estadio,
            rotas);

        var conteudo = _renderer.Gerar(modelo);
        var nomeArquivo = $"vans-{jogo.Data.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}.pdf";

        return new VansPdfResultado(conteudo, nomeArquivo);
    }

    private static VansPdfPessoa MontarPessoa(Guid id, IReadOnlyDictionary<Guid, Participante> participantes)
    {
        if (!participantes.TryGetValue(id, out var participante))
            return new VansPdfPessoa("(participante removido)", "—");

        return new VansPdfPessoa(participante.Nome, FormatarCpf(participante.Cpf));
    }

    private static string FormatarCpf(string? cpf)
    {
        if (string.IsNullOrEmpty(cpf) || cpf.Length != 11)
            return "—";

        return $"{cpf[..3]}.{cpf[3..6]}.{cpf[6..9]}-{cpf[9..]}";
    }

    private static string DiaDaSemana(DateTime data) => DiasDaSemana[(int)data.DayOfWeek];
}
