using CaronaAlvinegra.Domain.Exceptions;

namespace CaronaAlvinegra.Domain.Entities;

/// <summary>Custo variável da viagem (nome + valor), lançado enquanto o jogo está aberto.</summary>
public class CustoJogo
{
    public const int NomeMaximo = 100;

    public Guid Id { get; private set; }
    public Guid JogoId { get; private set; }
    public string Nome { get; private set; } = string.Empty;
    public decimal Valor { get; private set; }

    private CustoJogo() { }

    public CustoJogo(Guid jogoId, string nome, decimal valor)
    {
        if (jogoId == Guid.Empty)
            throw new DomainException("Jogo é obrigatório.");

        Id = Guid.NewGuid();
        JogoId = jogoId;
        (Nome, Valor) = Validar(nome, valor);
    }

    public void Atualizar(string nome, decimal valor)
    {
        var (nomeValidado, valorValidado) = Validar(nome, valor);

        Nome = nomeValidado;
        Valor = valorValidado;
    }

    private static (string Nome, decimal Valor) Validar(string nome, decimal valor)
    {
        if (string.IsNullOrWhiteSpace(nome))
            throw new DomainException("Nome do custo é obrigatório.");

        var nomeNormalizado = nome.Trim();

        if (nomeNormalizado.Length > NomeMaximo)
            throw new DomainException($"Nome do custo deve ter no máximo {NomeMaximo} caracteres.");

        var valorNormalizado = ParametroFinanceiro.Normalizar(valor);

        if (valorNormalizado <= 0)
            throw new DomainException("Valor do custo deve ser maior que zero.");

        return (nomeNormalizado, valorNormalizado);
    }
}
