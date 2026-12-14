using System.Text.RegularExpressions;

namespace CaronaAlvinegra.Application.Services;

public sealed record EntidadePseudonimizada(Guid Id, string Nome);

public sealed class Pseudonimizador
{
    public MapaPseudonimos Criar(
        IEnumerable<EntidadePseudonimizada> pessoas,
        IEnumerable<EntidadePseudonimizada> grupos)
    {
        var pessoasOrdenadas = pessoas
            .OrderBy(p => p.Nome, StringComparer.Ordinal)
            .ThenBy(p => p.Id)
            .ToList();

        var gruposOrdenados = grupos
            .OrderBy(g => g.Nome, StringComparer.Ordinal)
            .ThenBy(g => g.Id)
            .ToList();

        return new MapaPseudonimos(pessoasOrdenadas, gruposOrdenados);
    }
}

public sealed class MapaPseudonimos
{
    private static readonly Regex RegexRotulos = new(
        @"\b([PG])(\d+)\b",
        RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private readonly Dictionary<Guid, string> _rotuloPorPessoa = new();
    private readonly Dictionary<string, (Guid Id, string Nome)> _pessoaPorRotulo = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<Guid, string> _rotuloPorGrupo = new();
    private readonly Dictionary<string, (Guid Id, string Nome)> _grupoPorRotulo = new(StringComparer.OrdinalIgnoreCase);
    private readonly IReadOnlyList<(string Nome, string Rotulo)> _substituicoes;

    internal MapaPseudonimos(
        IReadOnlyList<EntidadePseudonimizada> pessoas,
        IReadOnlyList<EntidadePseudonimizada> grupos)
    {
        var substituicoes = new List<(string Nome, string Rotulo)>();

        for (var i = 0; i < pessoas.Count; i++)
        {
            var rotulo = $"P{i + 1}";
            _rotuloPorPessoa[pessoas[i].Id] = rotulo;
            _pessoaPorRotulo[rotulo] = (pessoas[i].Id, pessoas[i].Nome);
            substituicoes.Add((pessoas[i].Nome, rotulo));
        }

        for (var i = 0; i < grupos.Count; i++)
        {
            var rotulo = $"G{i + 1}";
            _rotuloPorGrupo[grupos[i].Id] = rotulo;
            _grupoPorRotulo[rotulo] = (grupos[i].Id, grupos[i].Nome);
            substituicoes.Add((grupos[i].Nome, rotulo));
        }

        _substituicoes = substituicoes
            .Where(s => !string.IsNullOrWhiteSpace(s.Nome))
            .OrderByDescending(s => s.Nome.Length)
            .ThenBy(s => s.Nome, StringComparer.Ordinal)
            .ToList();
    }

    public string RotularPessoa(Guid id) =>
        _rotuloPorPessoa.TryGetValue(id, out var rotulo) ? rotulo : id.ToString();

    public string? RotularGrupo(Guid? grupoId) =>
        grupoId is not null && _rotuloPorGrupo.TryGetValue(grupoId.Value, out var rotulo) ? rotulo : null;

    public bool TentarResolverPessoa(string rotulo, out Guid id)
    {
        var normalizado = (rotulo ?? string.Empty).Trim().ToUpperInvariant();

        if (_pessoaPorRotulo.TryGetValue(normalizado, out var pessoa))
        {
            id = pessoa.Id;
            return true;
        }

        id = Guid.Empty;
        return false;
    }

    public string Restaurar(string texto) =>
        RegexRotulos.Replace(texto, match =>
        {
            var rotulo = match.Value.ToUpperInvariant();

            if (rotulo[0] == 'P' && _pessoaPorRotulo.TryGetValue(rotulo, out var pessoa))
            {
                return pessoa.Nome;
            }

            if (rotulo[0] == 'G' && _grupoPorRotulo.TryGetValue(rotulo, out var grupo))
            {
                return grupo.Nome;
            }

            return match.Value;
        });

    public string Pseudonimizar(string texto)
    {
        var resultado = texto;

        foreach (var (nome, rotulo) in _substituicoes)
        {
            var padrao = $@"(?<![\p{{L}}\p{{N}}]){Regex.Escape(nome)}(?![\p{{L}}\p{{N}}])";
            resultado = Regex.Replace(
                resultado,
                padrao,
                rotulo,
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        }

        return resultado;
    }
}
