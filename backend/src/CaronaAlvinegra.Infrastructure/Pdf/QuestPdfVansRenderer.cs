using CaronaAlvinegra.Application.Dtos;
using CaronaAlvinegra.Application.Interfaces;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace CaronaAlvinegra.Infrastructure.Pdf;

public class QuestPdfVansRenderer : IVansPdfRenderer
{
    static QuestPdfVansRenderer()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public byte[] Gerar(VansPdfModelo modelo)
    {
        var documento = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(2, Unit.Centimetre);
                page.DefaultTextStyle(x => x.FontSize(11));

                page.Content().Column(col =>
                {
                    col.Item().Text(modelo.Partida).FontSize(18).Bold();
                    col.Item().Text(modelo.Data).FontSize(12);

                    if (!string.IsNullOrEmpty(modelo.Estadio))
                        col.Item().Text($"Estádio: {modelo.Estadio}").FontSize(11);

                    if (modelo.Rotas.Count == 0)
                    {
                        col.Item().PaddingTop(16).Text("Nenhuma van alocada.");
                        return;
                    }

                    foreach (var rota in modelo.Rotas)
                    {
                        col.Item().PaddingTop(16).Text($"Rota {rota.Rota}").FontSize(14).Bold();

                        foreach (var van in rota.Vans)
                        {
                            col.Item().PaddingTop(10).Text($"Van {van.Numero}").FontSize(12).Bold();

                            col.Item().PaddingTop(4).Table(table =>
                            {
                                table.ColumnsDefinition(columns =>
                                {
                                    columns.ConstantColumn(24);
                                    columns.RelativeColumn();
                                    columns.ConstantColumn(110);
                                });

                                for (var i = 0; i < van.Pessoas.Count; i++)
                                {
                                    var pessoa = van.Pessoas[i];

                                    table.Cell().Text($"{i + 1}.");
                                    table.Cell().Text(pessoa.Nome);
                                    table.Cell().AlignRight().Text(pessoa.Cpf);
                                }
                            });
                        }
                    }
                });

                page.Footer().AlignCenter().Text(text =>
                {
                    text.CurrentPageNumber();
                    text.Span(" / ");
                    text.TotalPages();
                });
            });
        });

        return documento.GeneratePdf();
    }
}
