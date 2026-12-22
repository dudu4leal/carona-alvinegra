using System.Text;
using CaronaAlvinegra.Application.Dtos;
using CaronaAlvinegra.Domain.Enums;
using CaronaAlvinegra.Infrastructure.Pdf;

namespace CaronaAlvinegra.Domain.Tests;

public class QuestPdfVansRendererTests
{
    [Fact]
    public void Gerar_ModeloComMuitasPessoas_DevolvePdfValido()
    {
        var modelo = new VansPdfModelo(
            "Botafogo X Vasco",
            "07/10/2026, quarta-feira",
            "Maracanã (Rio de Janeiro)",
            new[]
            {
                new VansPdfRota(Rota.Quitandinha, new[]
                {
                    new VansPdfVan(1, Enumerable.Range(1, 15)
                        .Select(i => new VansPdfPessoa($"Pessoa {i}", "529.982.247-25")).ToList()),
                    new VansPdfVan(2, Enumerable.Range(16, 15)
                        .Select(i => new VansPdfPessoa($"Pessoa {i}", "529.982.247-25")).ToList()),
                }),
                new VansPdfRota(Rota.Bingen, new[]
                {
                    new VansPdfVan(1, Enumerable.Range(1, 10)
                        .Select(i => new VansPdfPessoa($"Pessoa {i}", "—")).ToList()),
                }),
            });

        var bytes = new QuestPdfVansRenderer().Gerar(modelo);

        Assert.True(bytes.Length > 1000);
        Assert.Equal("%PDF-", Encoding.ASCII.GetString(bytes, 0, 5));
    }

    [Fact]
    public void Gerar_ModeloSemRotas_DevolvePdfValido()
    {
        var modelo = new VansPdfModelo(
            "Botafogo X Vasco",
            "07/10/2026, quarta-feira",
            null,
            Array.Empty<VansPdfRota>());

        var bytes = new QuestPdfVansRenderer().Gerar(modelo);

        Assert.True(bytes.Length > 500);
        Assert.Equal("%PDF-", Encoding.ASCII.GetString(bytes, 0, 5));
    }
}
