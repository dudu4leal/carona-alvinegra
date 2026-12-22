# Spec 340: PDF das vans com nome e CPF — Design

## Design Approach

O PDF é gerado no **backend** (`GET /api/jogos/{jogoId}/vans/pdf`, autenticado): o
`VansPdfService` (Application) lê jogo, alocação e participantes, monta um modelo determinístico
(partida, data com dia da semana, rotas → vans → pessoas com CPF formatado) e entrega ao
`IVansPdfRenderer`; o `QuestPdfVansRenderer` (Infrastructure, QuestPDF) faz o layout e devolve os
bytes; o controller responde `application/pdf` com `Content-Disposition`. No frontend, os botões
(na tela `Vans do jogo` e no Início) baixam o arquivo como **blob** via axios (o JWT vai no header
`Authorization`; `window.open` direto não autenticaria) e disparam o download.

```
┌─ BACKEND ────────────────────────────────────────────────────────────────────────────┐
│ App:  VansPdfService.GerarAsync(jogoId) → VansPdfModelo(Partida, Data, Rotas)          │
│         → IVansPdfRenderer.Gerar(modelo) → byte[] → VansPdfResultado(Conteudo, Nome)   │
│ Infra: QuestPdfVansRenderer (QuestPDF 2026.9.2, licença Community) — A4, tabela        │
│ API:  GET api/jogos/{jogoId}/vans/pdf (JWT) → 200 application/pdf | 404                │
└──────────────────────────────────────────────────────────────────────────────────────┘
                                    │ application/pdf (blob)
                                    ▼
┌─ FRONTEND ───────────────────────────────────────────────────────────────────────────┐
│ api/client.ts: gerarPdfVans(jogoId) → { arquivo: Blob, nome }                          │
│ lib/pdfVans.ts: baixarPdfVans(jogoId) → object URL + <a download> + revoke              │
│ JogoVansPage: botão "Gerar PDF" · InicioPage (herói): botão "PDF das vans"              │
└──────────────────────────────────────────────────────────────────────────────────────┘
```

## Architecture Decisions

**DA-001 — Geração no backend com QuestPDF (ADR-009).** O PDF é determinístico, testável em C# e
consumível por qualquer cliente; o frontend não ganha dependência. `QuestPDF` fica isolado em
`CaronaAlvinegra.Infrastructure` e a Application só conhece `IVansPdfRenderer`.

**DA-002 — Modelo intermediário; formatação no serviço, layout no renderer.** `VansPdfService`
monta todos os textos (partida, data, CPF) com `CultureInfo.InvariantCulture` e array pt-BR fixo
de dias da semana; o renderer só posiciona. Assim os testes do serviço verificam o conteúdo sem
abrir o PDF.

**DA-003 — Somente vans, numeradas como na tela.** Rotas na ordem fixa `Quitandinha` → `Bingen`;
`Van {Numero}` com `Numero = índice + 1` da lista original de `Alocacao.Vans`; van sem
participantes é omitida **sem renumerar**; pessoas na ordem de `VanAlocada.ParticipanteIds`.
`Spin`, `ParticipantesEscalados` e `ParticipantesPendentes` ficam fora.

**DA-004 — Cabeçalho mínimo.** Só `Botafogo X {Adversario.Nome}` e
`{dd/MM/yyyy}, {dia da semana}` (ex.: `07/10/2026, quarta-feira`); nada de competição, saída,
embarque, motorista, responsável ou grupo.

**DA-005 — CPF: formatado no serviço, `—` no legado.** `Participante.Cpf` (11 dígitos, Spec 330)
vira `###.###.###-##`; `Cpf == null` ou participante inexistente → `—` (e nome
`(participante removido)` para id inexistente). Este PDF é o único lugar fora dos formulários onde
o CPF aparece (supersede parcial do 330).

**DA-006 — Download autenticado como blob.** `gerarPdfVans` no `api/client.ts` usa
`responseType: 'blob'` (o interceptor do axios leva o `Authorization: Bearer`); `lib/pdfVans.ts`
extrai o nome do `Content-Disposition` (fallback `vans-do-jogo.pdf`) e dispara o download com
`<a download>` + `URL.revokeObjectURL` adiado com `setTimeout(..., 0)` (não cancela o download em
navegadores que resolvem o blob de forma assíncrona).

**DA-007 — Sem mudança de schema.** Nenhuma migração: a feature só lê `Jogos`, `Alocacoes`,
`VansAlocadas` e `Participantes.Cpf`. `backend/Dockerfile` runtime ganha `libfontconfig1` para o
Skia nativo do QuestPDF.

## Component / Module Breakdown

### `backend/src/CaronaAlvinegra.Application/Dtos/VansPdfDtos.cs` (novo)

```csharp
using CaronaAlvinegra.Domain.Enums;

namespace CaronaAlvinegra.Application.Dtos;

public record VansPdfPessoa(string Nome, string Cpf);

public record VansPdfVan(int Numero, IReadOnlyList<VansPdfPessoa> Pessoas);

public record VansPdfRota(Rota Rota, IReadOnlyList<VansPdfVan> Vans);

public record VansPdfModelo(string Partida, string Data, IReadOnlyList<VansPdfRota> Rotas);

public record VansPdfResultado(byte[] Conteudo, string NomeArquivo);
```

### `backend/src/CaronaAlvinegra.Application/Interfaces/IVansPdfRenderer.cs` (novo)

```csharp
using CaronaAlvinegra.Application.Dtos;

namespace CaronaAlvinegra.Application.Interfaces;

public interface IVansPdfRenderer
{
    byte[] Gerar(VansPdfModelo modelo);
}
```

### `backend/src/CaronaAlvinegra.Application/Services/VansPdfService.cs` (novo)

```csharp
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

        var modelo = new VansPdfModelo(
            $"Botafogo X {jogo.Adversario.Nome}",
            $"{jogo.Data.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)}, {DiaDaSemana(jogo.Data)}",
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
```

### `backend/src/CaronaAlvinegra.Infrastructure/Pdf/QuestPdfVansRenderer.cs` (novo)

```csharp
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
```

### `backend/src/CaronaAlvinegra.Api/Controllers/VansPdfController.cs` (novo)

```csharp
using CaronaAlvinegra.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CaronaAlvinegra.Api.Controllers;

[ApiController]
[Route("api/jogos/{jogoId}/vans/pdf")]
[Authorize]
public class VansPdfController : ControllerBase
{
    private readonly VansPdfService _service;

    public VansPdfController(VansPdfService service)
    {
        _service = service;
    }

    [HttpGet]
    public async Task<IActionResult> Gerar(Guid jogoId)
    {
        var resultado = await _service.GerarAsync(jogoId);

        return resultado is null
            ? NotFound()
            : File(resultado.Conteudo, "application/pdf", resultado.NomeArquivo);
    }
}
```

### `backend/src/CaronaAlvinegra.Api/Program.cs` (modificado)

```csharp
builder.Services.AddScoped<IVansPdfRenderer, QuestPdfVansRenderer>();
builder.Services.AddScoped<VansPdfService>();
```

(adicionar `using CaronaAlvinegra.Infrastructure.Pdf;` ao topo, junto dos demais usings de Infrastructure.)

### `backend/Dockerfile` (modificado — estágio runtime)

```dockerfile
FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS runtime
WORKDIR /app
RUN apt-get update \
    && apt-get install -y --no-install-recommends libfontconfig1 \
    && rm -rf /var/lib/apt/lists/*
COPY --from=build /app/publish ./
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "CaronaAlvinegra.Api.dll"]
```

### `backend/tests/CaronaAlvinegra.Domain.Tests/VansPdfServiceTests.cs` (novo)

Usa `CenarioAlocacao` (fakes de `IJogoRepository`/`IAlocacaoRepository`/`IParticipanteRepository`)
e um `FakeVansPdfRenderer` (`IVansPdfRenderer`) que guarda o último `VansPdfModelo` recebido e
devolve bytes fixos (ex.: `new byte[] { 1, 2, 3 }`). Casos de FR-005:

- `GerarAsync_JogoInexistente_RetornaNull` (renderer não é chamado);
- `GerarAsync_MontaCabecalhoComPartidaEData` (`Botafogo X Vasco`, `07/10/2026, quarta-feira` para
  jogo em `new DateTime(2026, 10, 7)`);
- `GerarAsync_OrdenaRotasENumeraVans` (Quitandinha → Bingen; van 1 vazia + van 2 com pessoas →
  só `Van 2` com pessoas);
- `GerarAsync_PessoasNaOrdemComCpfFormatado` (`52998224725` → `529.982.247-25`);
- `GerarAsync_LegadoSemCpf_UsaTraco` e `GerarAsync_ParticipanteRemovido_UsaTextoEPendencia`;
- `GerarAsync_IgnoraSpinENaoAlocados` (alocação com `Spin` e `Escalar` → só as vans aparecem);
- `GerarAsync_SemAlocacao_DevolveRotasVazias` (modelo com `Rotas` vazia e `NomeArquivo`
  `vans-2026-10-07.pdf`; `Conteudo` = bytes do renderer fake).

### `backend/tests/CaronaAlvinegra.Domain.Tests/QuestPdfVansRendererTests.cs` (novo)

```csharp
[Fact]
public void Gerar_ModeloComMuitasPessoas_DevolvePdfValido()
{
    var modelo = new VansPdfModelo(
        "Botafogo X Vasco",
        "07/10/2026, quarta-feira",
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
    Assert.Equal("%PDF-", System.Text.Encoding.ASCII.GetString(bytes, 0, 5));
}
```

### `frontend/src/api/client.ts` (modificado)

```ts
function nomeDoArquivo(disposicao: string | undefined): string | null {
  if (!disposicao) {
    return null;
  }

  const encontrado = /filename=([^;]+)/i.exec(disposicao);
  return encontrado ? encontrado[1].trim().replace(/^"|"$/g, '') : null;
}

export function gerarPdfVans(jogoId: string): Promise<{ arquivo: Blob; nome: string }> {
  return api
    .get<Blob>(`/api/jogos/${jogoId}/vans/pdf`, { responseType: 'blob' })
    .then((response) => ({
      arquivo: response.data,
      nome: nomeDoArquivo(response.headers['content-disposition'] as string | undefined) ?? 'vans-do-jogo.pdf',
    }));
}
```

### `frontend/src/lib/pdfVans.ts` (novo)

```ts
import { gerarPdfVans } from '../api/client';

export async function baixarPdfVans(jogoId: string): Promise<void> {
  const { arquivo, nome } = await gerarPdfVans(jogoId);
  const url = URL.createObjectURL(arquivo);
  const link = document.createElement('a');

  link.href = url;
  link.download = nome;
  document.body.appendChild(link);
  link.click();
  link.remove();
  window.setTimeout(() => URL.revokeObjectURL(url), 0);
}
```

### `frontend/src/pages/JogoVansPage.tsx` (modificado)

- import `baixarPdfVans` de `../lib/pdfVans`; estado `const [gerandoPdf, setGerandoPdf] = useState(false);`
- handler:

```tsx
async function gerarPdf() {
  if (!id || gerandoPdf) {
    return;
  }

  setGerandoPdf(true);

  try {
    await baixarPdfVans(id);
    setErro('');
  } catch (error) {
    setErro(apiErrorMessage(error));
  } finally {
    setGerandoPdf(false);
  }
}
```

- no bloco `.formulario` das ações, depois de `Editar alocação`:

```tsx
<button type="button" onClick={() => void gerarPdf()} disabled={gerandoPdf}>
  {gerandoPdf ? 'Gerando…' : 'Gerar PDF'}
</button>
```

### `frontend/src/pages/InicioPage.tsx` (modificado)

- `Heroi` ganha as props `onPdfVans: (jogoId: string) => void` e `gerandoPdf: boolean`; nas
  `.acoes` do cartão do próximo jogo, depois de `Pré-lista` (ou junto das demais ações):

```tsx
<button
  type="button"
  className="botao-link"
  disabled={gerandoPdf}
  onClick={() => onPdfVans(jogo.id)}
>
  {gerandoPdf ? 'Gerando…' : 'PDF das vans'}
</button>
```

- `InicioPage` ganha `const [gerandoPdf, setGerandoPdf] = useState(false);` e:

```tsx
async function gerarPdfVans(jogoId: string) {
  if (gerandoPdf) {
    return;
  }

  setGerandoPdf(true);

  try {
    await baixarPdfVans(jogoId);
    setErro('');
  } catch (error) {
    setErro(apiErrorMessage(error));
  } finally {
    setGerandoPdf(false);
  }
}
```

- passagem para o herói: `<Heroi painel={painel} onPreLista={setJogoPreLista} onPdfVans={(jogoId) => void gerarPdfVans(jogoId)} gerandoPdf={gerandoPdf} />`.

## Data Flow

```
clique em "Gerar PDF" (JogoVansPage) ou "PDF das vans" (InicioPage, herói)
  → baixarPdfVans(jogoId) → gerarPdfVans(jogoId) → GET /api/jogos/{jogoId}/vans/pdf (Bearer JWT, responseType blob)
      → VansPdfController.Gerar → VansPdfService.GerarAsync
          → IJogoRepository.GetByIdAsync (null → 404)
          → IAlocacaoRepository.GetByJogoAsync + IParticipanteRepository.GetAllAsync
          → VansPdfModelo → IVansPdfRenderer.Gerar → QuestPDF → byte[]
      ← 200 application/pdf, Content-Disposition: attachment; filename=vans-{yyyy-MM-dd}.pdf
  ← { arquivo: Blob, nome } → object URL → <a download> → arquivo salvo
```

## Data Structures

| Camada | Estrutura |
|---|---|
| Modelo | `VansPdfModelo(Partida, Data, Rotas)` → `VansPdfRota(Rota, Vans)` → `VansPdfVan(Numero, Pessoas)` → `VansPdfPessoa(Nome, Cpf)` |
| Resultado | `VansPdfResultado(Conteudo: byte[], NomeArquivo: string)` |
| HTTP | `GET /api/jogos/{jogoId}/vans/pdf` → `200 application/pdf` (`vans-{yyyy-MM-dd}.pdf`) / `404` / `401` |
| TS | `gerarPdfVans(jogoId): Promise<{ arquivo: Blob; nome: string }>` · `baixarPdfVans(jogoId): Promise<void>` |

## File / Module Layout

**Novos:** `Application/Dtos/VansPdfDtos.cs`, `Application/Interfaces/IVansPdfRenderer.cs`,
`Application/Services/VansPdfService.cs`, `Infrastructure/Pdf/QuestPdfVansRenderer.cs`,
`Api/Controllers/VansPdfController.cs`,
`Domain.Tests/VansPdfServiceTests.cs`, `Domain.Tests/QuestPdfVansRendererTests.cs`,
`frontend/src/lib/pdfVans.ts`,
`management/specs/340-pdf-vans-cpf/{requirements,design,task}.md`.

**Modificados (backend):** `Infrastructure/CaronaAlvinegra.Infrastructure.csproj` (QuestPDF
2026.9.2), `Api/Program.cs`, `backend/Dockerfile`.

**Modificados (frontend):** `src/api/client.ts`, `src/pages/JogoVansPage.tsx`, `src/pages/InicioPage.tsx`.

**Modificados (docs):** `management/vision.md`, `management/roadmap.md`, `management/adr.md` (ADR-009).

**Não modificados:** `frontend/src/index.css`, `ListaOficialService`, `PreListaService`,
`CopilotoService`, `Pseudonimizador`, `PrevisaoDemandaService`, `Alocador`, `predictor/**`,
migrations, `ParticipanteResponse`/contratos de participante.

## Error Handling

| Situação | Comportamento |
|---|---|
| Jogo inexistente | `404` (serviço devolve `null`, renderer não é chamado) |
| Sem token / expirado | `401` (interceptor limpa token e vai para `/login`) |
| Jogo sem alocação / sem vans com pessoas | `200` PDF com `Nenhuma van alocada.` |
| Participante legado (`Cpf = null`) | `—` na coluna CPF |
| Participante removido da base | `(participante removido)` + `—` |
| Nome longo | quebra na coluna Nome (coluna CPF fixa de 110 pt) |
| Falha de rede/renderização | `setErro(apiErrorMessage(error))`; nenhum arquivo é baixado |

## Testing Strategy

1. `dotnet build` (L1) → 0 erros / 0 avisos; `dotnet test` → 100% (`VansPdfServiceTests` +
   `QuestPdfVansRendererTests`).
2. `npm run build` em `frontend/` → exit 0; CSS inalterado dentro do teto (28.672 / 7.168).
3. **Smoke local** (`docker compose up -d --build backend frontend`): `GET /api/jogos/{id}/vans/pdf`
   → `200`, `Content-Type: application/pdf`, `Content-Disposition` com `vans-*.pdf`, corpo
   começando em `%PDF-` e tamanho > 1 KB; jogo inexistente → `404`; sem token → `401`; conferir no
   bundle do frontend servido os textos `Gerar PDF` e `PDF das vans`.
4. Conferir que `index.css`, `ListaOficialService`, `PreListaService`, `CopilotoService` e
   `predictor/**` não mudaram.

## Migration / Rollback

- **Sem migração** (nenhuma coluna/índice novo).
- **Rollback:** remover `VansPdfController`, `VansPdfService`, `QuestPdfVansRenderer` e o
  `PackageReference` do QuestPDF; reverter `Program.cs`, `Dockerfile` e os dois botões do frontend.
