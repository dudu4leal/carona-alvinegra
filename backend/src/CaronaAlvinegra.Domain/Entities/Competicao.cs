using CaronaAlvinegra.Domain.Exceptions;

namespace CaronaAlvinegra.Domain.Entities;

public class Competicao
{
    public Guid Id { get; private set; }
    public string Nome { get; private set; }
    public string Codigo { get; private set; }

    public Competicao(string nome, string codigo)
    {
        Id = Guid.NewGuid();
        Nome = ValidarNome(nome);
        Codigo = ValidarCodigo(codigo);
    }

    public void Atualizar(string nome, string codigo)
    {
        Nome = ValidarNome(nome);
        Codigo = ValidarCodigo(codigo);
    }

    private static string ValidarNome(string nome)
    {
        if (string.IsNullOrWhiteSpace(nome))
            throw new DomainException("Nome da competição é obrigatório.");

        return nome.Trim();
    }

    private static string ValidarCodigo(string codigo)
    {
        if (string.IsNullOrWhiteSpace(codigo))
            throw new DomainException("Código da competição é obrigatório.");

        return codigo.Trim();
    }
}
