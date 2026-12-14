using CaronaAlvinegra.Domain.Exceptions;

namespace CaronaAlvinegra.Domain.Entities;

public class Adversario
{
    public Guid Id { get; private set; }
    public string Nome { get; private set; }
    public byte[]? Logo { get; private set; }
    public string? LogoContentType { get; private set; }

    public Adversario(string nome)
    {
        Id = Guid.NewGuid();
        Nome = ValidarNome(nome);
    }

    public void Atualizar(string nome) => Nome = ValidarNome(nome);

    public void DefinirLogo(byte[] logo, string contentType)
    {
        Logo = logo;
        LogoContentType = contentType;
    }

    public void RemoverLogo()
    {
        Logo = null;
        LogoContentType = null;
    }

    private static string ValidarNome(string nome)
    {
        if (string.IsNullOrWhiteSpace(nome))
            throw new DomainException("Nome do adversário é obrigatório.");

        return nome.Trim();
    }
}
