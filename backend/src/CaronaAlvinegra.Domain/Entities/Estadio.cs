using CaronaAlvinegra.Domain.Exceptions;

namespace CaronaAlvinegra.Domain.Entities;

public class Estadio
{
    public Guid Id { get; private set; }
    public string Nome { get; private set; }
    public string Cidade { get; private set; }

    public Estadio(string nome, string cidade)
    {
        Id = Guid.NewGuid();
        Nome = ValidarNome(nome);
        Cidade = ValidarCidade(cidade);
    }

    public void Atualizar(string nome, string cidade)
    {
        var nomeValidado = ValidarNome(nome);
        var cidadeValidada = ValidarCidade(cidade);

        Nome = nomeValidado;
        Cidade = cidadeValidada;
    }

    private static string ValidarNome(string nome)
    {
        if (string.IsNullOrWhiteSpace(nome))
            throw new DomainException("Nome do estádio é obrigatório.");

        return nome.Trim();
    }

    private static string ValidarCidade(string cidade)
    {
        if (string.IsNullOrWhiteSpace(cidade))
            throw new DomainException("Cidade do estádio é obrigatória.");

        return cidade.Trim();
    }
}
