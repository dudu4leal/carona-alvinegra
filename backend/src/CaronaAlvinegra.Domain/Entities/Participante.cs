using CaronaAlvinegra.Domain.Enums;
using CaronaAlvinegra.Domain.Exceptions;

namespace CaronaAlvinegra.Domain.Entities;

public class Participante
{
    public Guid Id { get; private set; }
    public string Nome { get; private set; } = string.Empty;
    public string WhatsApp { get; private set; } = string.Empty;
    public string? Cpf { get; private set; }
    public Rota Rota { get; private set; }
    public Guid? GrupoId { get; private set; }

    // EF Core usa este construtor ao materializar linhas legadas (Cpf = NULL).
    private Participante() { }

    public Participante(string nome, string whatsApp, string? cpf, Rota rota, Guid? grupoId = null)
    {
        Id = Guid.NewGuid();
        Nome = ValidarNome(nome);
        WhatsApp = ValidarWhatsApp(whatsApp);
        Cpf = ValidarCpf(cpf);
        Rota = rota;
        GrupoId = grupoId;
    }

    public void Atualizar(string nome, string whatsApp, string? cpf, Rota rota, Guid? grupoId)
    {
        var nomeValidado = ValidarNome(nome);
        var whatsAppValidado = ValidarWhatsApp(whatsApp);
        var cpfValidado = ValidarCpf(cpf);

        Nome = nomeValidado;
        WhatsApp = whatsAppValidado;
        Cpf = cpfValidado;
        Rota = rota;
        GrupoId = grupoId;
    }

    private static string ValidarNome(string nome)
    {
        if (string.IsNullOrWhiteSpace(nome))
            throw new DomainException("Nome do participante é obrigatório.");

        return nome.Trim();
    }

    private static string ValidarWhatsApp(string whatsApp)
    {
        if (string.IsNullOrWhiteSpace(whatsApp))
            throw new DomainException("WhatsApp do participante é obrigatório.");

        return whatsApp.Trim();
    }

    private static string ValidarCpf(string? cpf)
    {
        var digitos = new string((cpf ?? string.Empty).Where(char.IsDigit).ToArray());

        if (digitos.Length == 0)
            throw new DomainException("CPF é obrigatório.");

        if (!CpfValido(digitos))
            throw new DomainException("CPF inválido.");

        return digitos;
    }

    private static bool CpfValido(string digitos)
    {
        if (digitos.Length != 11)
            return false;

        if (digitos.All(d => d == digitos[0]))
            return false;

        return DigitoVerificador(digitos, 9) == digitos[9]
            && DigitoVerificador(digitos, 10) == digitos[10];
    }

    private static char DigitoVerificador(string digitos, int quantidade)
    {
        var soma = 0;

        for (var i = 0; i < quantidade; i++)
            soma += (digitos[i] - '0') * (quantidade + 1 - i);

        var resto = soma % 11;
        var digito = resto < 2 ? 0 : 11 - resto;

        return (char)('0' + digito);
    }
}
