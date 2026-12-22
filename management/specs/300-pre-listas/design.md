# Spec 300: Pré-listas para o grupo do WhatsApp — Design

## Design Approach

Uma coluna nova (`Pagamentos.PagoEm`), um serviço de texto determinístico (espelho do
`ListaOficialService`), um endpoint `GET` espelho do `ListaController` e um modal no frontend
chamado de dois pontos (heroi do Início e ações da tabela de Jogos).

```
┌─ BACKEND ───────────────────────────────────────────────────────────────────────────┐
│ Domain: Pagamento.PagoEm (DateTime?) + MarcarPago(utc) / DesmarcarPago()             │
│ Infra:  PagamentoConfiguration (PagoEm) + migration AddPagamentoPagoEm (AddColumn)   │
│ App:    PagamentoService (+ TimeProvider) grava/limpa PagoEm                          │
│         PreListaService.GerarAsync(jogoId) → PreListaResponse(Texto)   (novo)         │
│ API:    PreListaController  ← GET /api/jogos/{jogoId}/pre-lista        (novo)         │
└──────────────────────────────────────────────────────────────────────────────────────┘
                                      │ JSON { "texto": "..." }
                                      ▼
┌─ FRONTEND ───────────────────────────────────────────────────────────────────────────┐
│ api/client.ts: gerarPreLista(jogoId)                                                 │
│ components/ModalPreLista.tsx (novo) — diálogo + <pre class="lista"> + Copiar/Fechar   │
│ pages/InicioPage.tsx  — botão "Pré-lista" no heroi do próximo jogo                   │
│ pages/JogosPage.tsx   — botão "Pré-lista" nas ações da linha                         │
│ index.css             — bloco .modal* (backdrop, diálogo, topo)                      │
└──────────────────────────────────────────────────────────────────────────────────────┘
```

## Architecture Decisions

**DA-001 — Ordem de pagamento materializada em `Pagamento.PagoEm` (UTC).**
Sem timestamp não existe ordem recuperável (o `Id` é `Guid` aleatório e não há coluna de data).
Gravar no domínio, no momento de `MarcarPago`, mantém a ordem estável e não depende de log/auditoria
(que não existem). UTC + `DateTimeKind.Utc` obrigatório por causa do Npgsql (**L3**).

**DA-002 — `PagoEm` legado (`null`) ordena primeiro.**
Pagamentos marcados antes desta spec não têm data; tratá-los como "mais antigos" (`?? DateTime.MinValue`)
preserva a intuição (quem pagou antes quando não havia carimbo continua na frente) e não exige backfill
arbitrário. Empate resolvido por nome (pt-BR, `ignoreCase`) e, por fim, por `ParticipanteId`.

**DA-003 — `MarcarPago(DateTime)` idempotente.**
Remarcar quem já está pago (o botão individual e o lote do Spec 290 fazem isso o tempo todo) **não**
reescreve `PagoEm`; só `DesmarcarPago()` limpa. Isso evita que "Marcar todos" reordene a fila a cada
clique.

**DA-004 — A pré-lista é texto puro gerado no backend (como a lista oficial).**
Nada de cálculo no frontend: o mesmo gerador serve qualquer consumidor futuro (por exemplo, o Biriba) e o
teste é um `string` comparado byte a byte. `PreListaService` **não** reusa `ListaOficialService`
(regras diferentes: sem alocação), mas copia o formato de data/saída/embarque para o cabeçalho ficar
visualmente coerente com a lista oficial.

**DA-005 — Blocos de 15 com numeração reiniciando por bloco.**
`Van k` é só um separador visual de grupo (não é veículo alocado): o `k`-ésimo bloco recebe as
posições `(k-1)*15 .. k*15-1` da ordem de pagamento. `V = ceil(P/15)`, `R = V*15 - P`. A numeração
`1- ✅ Nome` reinicia em cada bloco, igual à lista oficial.

**DA-006 — Modal reutilizável por `jogoId`, não por rota.**
`ModalPreLista` recebe `jogoId: string | null` e busca o texto ao abrir. Serve às duas telas sem
navegação e sem duplicar a chamada de API. O CSS de `.folha-fundo`/`.folha-mais` existente fica
restrito a `≤ 820px`, então o modal tem bloco próprio (`.modal-fundo`, `.modal`, `.modal-topo`) —
o teto de CSS sobe de 26 KiB para 28 KiB (NFR-003).

**DA-007 — Endpoint `GET` e somente leitura.**
`GET /api/jogos/{jogoId}/pre-lista` devolve `{ texto }`. `404` para jogo inexistente (espelho do
`ListaController`), `400` para "nenhum pagamento" (via `DomainExceptionMiddleware`) e `401` sem token.

**DA-008 — Migração aditiva.**
Só `AddColumn<DateTime>(name: "PagoEm", table: "Pagamentos", type: "timestamp with time zone", nullable: true)`. Sem backfill, sem `NOT NULL`, sem
`DROP`. O código antigo continua funcionando com a coluna presente; o código novo exige a coluna —
por isso a migração entra no mesmo release.

## Component / Module Breakdown

### `backend/src/CaronaAlvinegra.Domain/Entities/Pagamento.cs` (modificado)

```csharp
public Guid Id { get; private set; }
public Guid ParticipanteId { get; private set; }
public Guid JogoId { get; private set; }
public bool Pago { get; private set; }
public DateTime? PagoEm { get; private set; }

public Pagamento(Guid participanteId, Guid jogoId) { Id = Guid.NewGuid(); ParticipanteId = participanteId; JogoId = jogoId; Pago = false; }

public void MarcarPago(DateTime pagoEmUtc)
{
    if (pagoEmUtc.Kind != DateTimeKind.Utc)
        throw new DomainException("A data do pagamento deve ser UTC.");

    if (Pago)
        return;              // idempotente: preserva o PagoEm original

    Pago = true;
    PagoEm = pagoEmUtc;
}

public void DesmarcarPago()
{
    Pago = false;
    PagoEm = null;
}
```

### `backend/src/CaronaAlvinegra.Infrastructure/Data/Configurations/PagamentoConfiguration.cs` (modificado)

Adicionar, logo após `builder.Property(p => p.Pago).IsRequired();`:

```csharp
builder.Property(p => p.PagoEm);
```

Nullable por convenção (`DateTime?` → `timestamp with time zone NULL`).

### `backend/src/CaronaAlvinegra.Infrastructure/Migrations/<ts>_AddPagamentoPagoEm.cs` (novo, gerado)

Comando (na raiz do repo):

```bash
dotnet ef migrations add AddPagamentoPagoEm \
  --project backend/src/CaronaAlvinegra.Infrastructure \
  --startup-project backend/src/CaronaAlvinegra.Api
```

Conteúdo esperado (Up): `migrationBuilder.AddColumn<DateTime>(name: "PagoEm", table: "Pagamentos", type: "timestamp with time zone", nullable: true);`
Down: `migrationBuilder.DropColumn(name: "PagoEm", table: "Pagamentos");`
**Conferir o arquivo gerado** — não pode haver `AlterColumn`, `DropColumn`, `Sql(...)` nem backfill no `Up`.
O gerador também cria `<ts>_AddPagamentoPagoEm.Designer.cs` e altera
`backend/src/CaronaAlvinegra.Infrastructure/Migrations/ApplicationDbContextModelSnapshot.cs` — os três
arquivos entram no commit.

### `backend/src/CaronaAlvinegra.Application/Services/PagamentoService.cs` (modificado)

- Construtor ganha `TimeProvider relogio` (último parâmetro) e campo `_relogio` — mesmo padrão do
  `PainelService`. `Program.cs` já registra `TimeProvider` (singleton), então `AddScoped<PagamentoService>()`
  continua resolvendo.
- `MarcarPagoAsync`:
  ```csharp
  if (pagamento is null)
  {
      pagamento = new Pagamento(participanteId, jogoId);
      pagamento.MarcarPago(_relogio.GetUtcNow().UtcDateTime);
      await _pagamentos.AddAsync(pagamento);
  }
  else
  {
      pagamento.MarcarPago(_relogio.GetUtcNow().UtcDateTime);
      _pagamentos.Update(pagamento);
  }
  ```
- `MarcarPagoVariosAsync`: mesma troca (`pagamento.MarcarPago(_relogio.GetUtcNow().UtcDateTime)` nos
  dois ramos, criando **um** instante `var agora = _relogio.GetUtcNow().UtcDateTime;` antes do loop
  para que todo o lote compartilhe o mesmo `PagoEm`).
- `DesmarcarPagoAsync` / `DesmarcarPagoVariosAsync`: inalterados (o domínio limpa `PagoEm`).

### `backend/src/CaronaAlvinegra.Application/Dtos/PreListaDtos.cs` (novo)

```csharp
namespace CaronaAlvinegra.Application.Dtos;

public record PreListaResponse(string Texto);
```

### `backend/src/CaronaAlvinegra.Application/Services/PreListaService.cs` (novo)

```csharp
using System.Globalization;
using CaronaAlvinegra.Application.Dtos;
using CaronaAlvinegra.Application.Interfaces;
using CaronaAlvinegra.Domain.Entities;
using CaronaAlvinegra.Domain.Exceptions;

namespace CaronaAlvinegra.Application.Services;

public class PreListaService
{
    private const string EmojiAviao = "✈️";
    private const string EmojiCheck = "✅";
    private const int CapacidadeVan = Van.Capacidade;   // 15 — fonte única no domínio

    private static readonly StringComparer ComparadorNome =
        StringComparer.Create(CultureInfo.GetCultureInfo("pt-BR"), ignoreCase: true);

    private static readonly string[] DiasDaSemana =
        { "Domingo", "Segunda", "Terça", "Quarta", "Quinta", "Sexta", "Sábado" };

    private readonly IJogoRepository _jogos;
    private readonly IPagamentoRepository _pagamentos;
    private readonly IParticipanteRepository _participantes;

    public PreListaService(IJogoRepository jogos, IPagamentoRepository pagamentos, IParticipanteRepository participantes)
    { _jogos = jogos; _pagamentos = pagamentos; _participantes = participantes; }

    public async Task<PreListaResponse?> GerarAsync(Guid jogoId)
    {
        var jogo = await _jogos.GetByIdAsync(jogoId);
        if (jogo is null) return null;

        var pagos = (await _pagamentos.GetByJogoAsync(jogoId)).Where(x => x.Pago).ToList();
        var participantes = (await _participantes.GetByIdsAsync(pagos.Select(x => x.ParticipanteId)))
            .ToDictionary(x => x.Id);

        var itens = pagos
            .Where(x => participantes.ContainsKey(x.ParticipanteId))
            .Select(x => (Pagamento: x, Participante: participantes[x.ParticipanteId]))
            .OrderBy(x => x.Pagamento.PagoEm ?? DateTime.MinValue)
            .ThenBy(x => x.Participante.Nome, ComparadorNome)
            .ThenBy(x => x.Participante.Id, Comparer<Guid>.Default)
            .ToList();

        if (itens.Count == 0)
            throw new DomainException("Nenhum pagamento marcado neste jogo ainda.");

        var total = itens.Count;
        var vans = (total + CapacidadeVan - 1) / CapacidadeVan;
        var vagas = vans * CapacidadeVan - total;

        var blocos = new List<string> { MontarCabecalho(jogo), MontarResumo(total, vans, vagas) };

        for (var k = 1; k <= vans; k++)
        {
            var linha = new List<string> { $"Van {k}" };
            var doBloco = itens.Skip((k - 1) * CapacidadeVan).Take(CapacidadeVan).ToList();

            for (var i = 0; i < doBloco.Count; i++)
                linha.Add($"{i + 1}- {EmojiCheck} {doBloco[i].Participante.Nome}");

            blocos.Add(string.Join("\n", linha));
        }

        return new PreListaResponse(string.Join("\n\n", blocos));
    }

    private static string MontarCabecalho(Jogo jogo)
    {
        var data = jogo.Data.ToString("d-M", CultureInfo.InvariantCulture);
        var diaDaSemana = DiasDaSemana[(int)jogo.Data.DayOfWeek];
        var horario = jogo.HorarioSaida.ToString("HH:mm", CultureInfo.InvariantCulture);

        return
            "PRÉ-LISTA\n" +
            $"{jogo.Competicao.Codigo} · {jogo.Competicao.Nome}\n" +
            $"Data: {data}, {diaDaSemana}\n" +
            $"Saída, {horario}\n" +
            $"Embarque: {jogo.PontoEmbarque} {EmojiAviao}\n" +
            $"Botafogo x {jogo.Adversario.Nome}";
    }

    private static string MontarResumo(int pagos, int vans, int vagas) =>
        $"{pagos} {(pagos == 1 ? "pago" : "pagos")} · " +
        $"{vans} {(vans == 1 ? "van" : "vans")} · " +
        $"{(vagas == 1 ? "1 vaga restante" : $"{vagas} vagas restantes")}";
}
```

> `Jogo.Competicao`/`Jogo.Adversario` já são carregados por `JogoRepository.GetByIdAsync` (a lista
> oficial usa os dois no cabeçalho). `Van.Capacidade` (15) é a fonte única do tamanho da van — o
> serviço já referencia `CaronaAlvinegra.Domain.Entities`, então não há acoplamento novo.
>
> *Nota de implementação:* o total usa `total` e os lambdas usam `x` porque `p` já é parâmetro dos
> lambdas de `Where`/`Select` — declarar `var p` depois disso é erro de compilação (CS0136). O
> desempate final usa `Comparer<Guid>.Default`.

### `backend/src/CaronaAlvinegra.Api/Controllers/PreListaController.cs` (novo)

Espelho do `ListaController`:

```csharp
using CaronaAlvinegra.Application.Dtos;
using CaronaAlvinegra.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CaronaAlvinegra.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/jogos/{jogoId}/pre-lista")]
public class PreListaController : ControllerBase
{
    private readonly PreListaService _service;
    public PreListaController(PreListaService service) => _service = service;

    [HttpGet]
    public async Task<ActionResult<PreListaResponse>> Gerar(Guid jogoId)
    {
        var lista = await _service.GerarAsync(jogoId);
        return lista is null ? NotFound() : Ok(lista);
    }
}
```

### `backend/src/CaronaAlvinegra.Api/Program.cs` (modificado)

Após `builder.Services.AddScoped<ListaOficialService>();`:

```csharp
builder.Services.AddScoped<PreListaService>();
```

### `backend/tests/CaronaAlvinegra.Domain.Tests/PagamentoTests.cs` (novo)

Casos de FR-009.1–4. Usar `new DateTime(2026, 12, 20, 15, 0, 0, DateTimeKind.Utc)` e variantes.

### `backend/tests/CaronaAlvinegra.Domain.Tests/PreListaServiceTests.cs` (novo)

Fakes no padrão de `ListaOficialServiceTests` (`FakeJogoRepository`, `FakePagamentoRepository`,
`FakeParticipanteRepository`). Helper para montar `Jogo` com `Competicao("Brasileirão 2026", "BR-26")`
e `Adversario("Vasco")`, `Data = 2026-12-24`, `HorarioSaida = 17:00`, `PontoEmbarque = "Praça 14 bis"`.
Casos: cabeçalho exato; resumo `P=1/15/16`; blocos `Van 1`/`Van 2` e numeração reiniciada; ordem por
`PagoEm`; legado `null` primeiro; empate por nome; não pagos fora; `P=0` → `DomainException`;
jogo inexistente → `null`.

Helpers do arquivo: `private static readonly DateTime InstanteBase` (UTC fixo), `Pagar(pagamentos,
jogo, participante, pagoEm)` e `CriarPagamentoLegado(participanteId, jogoId)` — este último usa
reflection em `Pagamento.Pago` para gravar `Pago = true` com `PagoEm = null`, reproduzindo a linha
legada que a migração deixa no banco (o domínio não consegue mais produzir esse estado pela API
pública). Os fakes usados são os compartilhados de `TestFakes.cs`.

### `backend/tests/CaronaAlvinegra.Domain.Tests/PagamentoServiceTests.cs` (modificado)

Reutilizar o helper **já existente** `RelogioFixo : TimeProvider` (declarado em `PainelServiceTests.cs`,
`internal`, mesma assembly): `new RelogioFixo(new DateTime(2026, 12, 20, 15, 0, 0, DateTimeKind.Utc))`,
cujo `GetUtcNow()` devolve `DateTimeOffset` fixo. A classe ganha
`private static readonly DateTime InstantePago = new(2026, 12, 20, 15, 0, 0, DateTimeKind.Utc);` e
`CriarServico` (buscar por `new PagamentoService(`) passa `new RelogioFixo(InstantePago)` como 5º
argumento — `new PagamentoService(pagamentos, jogos, participantes, convocacoes, new RelogioFixo(InstantePago))`.
A tupla de retorno **continua com 5 elementos** (um 6º quebraria as 22 desconstruções existentes); as
asserções usam `InstantePago`, que é o valor de `relogio.GetUtcNow().UtcDateTime`. Asserções novas:
`MarcarPagoAsync`/`MarcarPagoVariosAsync` gravam `PagoEm == instante do relógio` (o lote inteiro com o
mesmo `PagoEm`); `DesmarcarPagoVariosAsync` deixa `PagoEm == null`.

**Call sites de `MarcarPago()` nos testes que precisam receber o argumento UTC** (sem isso o build do
projeto de testes quebra): `TestFakes.cs` → `CenarioAlocacao.Pagar` (~350); `AlocacaoServiceTests.cs`
(~232); `ConvocacaoServiceTests.cs` (~72, ~156, ~246); `GrupoTests.cs` (~109); `PagamentoServiceTests.cs`
(~364, ~407, ~409, ~430, ~432, ~454). Usar `new DateTime(2026, 12, 20, 15, 0, 0, DateTimeKind.Utc)`
(nestes casos o instante não afeta a asserção).

### `frontend/src/types/index.ts` (modificado)

```ts
export interface PreLista {
  texto: string;
}
```

### `frontend/src/api/client.ts` (modificado)

```ts
export function gerarPreLista(jogoId: string): Promise<PreLista> {
  return api.get<PreLista>(`/api/jogos/${jogoId}/pre-lista`).then((response) => response.data);
}
```

### `frontend/src/components/ModalPreLista.tsx` (novo)

```tsx
interface Props { jogoId: string | null; onFechar: () => void; }
```

- `useEffect` com `jogoId`: se `null`, não faz nada; senão limpa estados e chama `gerarPreLista(jogoId)`.
  Guarda de corrida com `useRef<number>` (`sequencia`), como nas páginas.
- `useEffect` de `Escape` (mesmo padrão do `FolhaMais`) e foco no botão `Fechar` ao abrir.
- JSX: `<button className="modal-fundo" aria-label="Fechar pré-lista">`, `<div className="modal" role="dialog" aria-modal="true" aria-label="Pré-lista">`,
  `<div className="modal-topo"><h2>Pré-lista</h2><button type="button" ref={refFechar}>Fechar</button></div>`,
  corpo (`carregando` → `<p className="carregando">Gerando…</p>`; senão `erro`, se houver, **e** `<pre className="lista">{texto}</pre>`, se houver, juntos — na falha de cópia o texto continua visível), `<p className="aviso">Pré-lista copiada.</p>`,
  `<div className="acoes"><button type="button">Copiar</button><button type="button">Fechar</button></div>`.
- `Copiar` faz `setErro('')` + `setCopiado(true)` no sucesso (limpa um erro de cópia anterior).
- Nenhum botão do modal leva ícone (`Icone` **não** é usado aqui); os dois `Fechar` e o fundo chamam `onFechar`.
- Classes reusadas do CSS existente: `.erro`, `.aviso`, `.lista`, `.acoes`, `.carregando` — só `.modal-fundo`,
  `.modal` e `.modal-topo` são novas (FR-008).

### `frontend/src/pages/InicioPage.tsx` (modificado)

- `const [jogoPreLista, setJogoPreLista] = useState<string | null>(null);` **no componente `InicioPage`**
  (que já importa `useState`).
- `Heroi` ganha a prop `onPreLista: (jogoId: string) => void` e passa a ser renderizado como
  `<Heroi painel={painel} onPreLista={setJogoPreLista} />`.
- Dentro do `<div className="acoes">` do `Heroi`, o botão `Pré-lista` (FR-006) entra **entre** o `Link`
  de `Alocação` e o `Link` de `Lista oficial`.
- `<ModalPreLista jogoId={jogoPreLista} onFechar={() => setJogoPreLista(null)} />` no fim do JSX de
  `InicioPage` (depois do último `PainelCartao`).
- Import novo: `import ModalPreLista from '../components/ModalPreLista';`

### `frontend/src/pages/JogosPage.tsx` (modificado)

`const [jogoPreLista, setJogoPreLista] = useState<string | null>(null);` no componente `JogosPage`
(já importa `useState`); botão `<button type="button" onClick={() => setJogoPreLista(jogo.id)}>Pré-lista</button>`
no `<div className="acoes">` da linha, **depois** de `Participantes` e **antes** de `Ver vans`;
`import ModalPreLista from '../components/ModalPreLista';` e `<ModalPreLista jogoId={jogoPreLista}
onFechar={() => setJogoPreLista(null)} />` no fim do JSX (depois do `</TabelaRolavel>`).

### `frontend/src/index.css` (modificado)

Bloco novo (nenhuma regra existente alterada):

```css
/* ---------- Modal da pré-lista ---------- */
.modal-fundo{position:fixed;inset:0;z-index:60;border:0;border-radius:0;padding:0;background:var(--folha-fundo)}
.modal{position:fixed;left:50%;top:50%;transform:translate(-50%,-50%);z-index:61;width:min(92vw,34rem);max-height:86vh;display:flex;flex-direction:column;gap:.6rem;padding:1rem;background:var(--surface);border-radius:var(--raio-g);box-shadow:var(--sombra-3);overflow:auto}
.modal-topo{display:flex;align-items:center;justify-content:space-between;gap:.5rem}
.modal .lista{max-height:52vh;overflow:auto}
.modal .acoes{justify-content:flex-end}
```

## Data Flow

```
Jones clica "Pré-lista" (Início → heroi OU Jogos → ações)
        │  setJogoPreLista(jogo.id)
        ▼
ModalPreLista monta → GET /api/jogos/{jogoId}/pre-lista (Bearer)
        │
        ▼
PreListaController → PreListaService.GerarAsync
        │ JogoRepository.GetByIdAsync (competição/adversário no cabeçalho)
        │ PagamentoRepository.GetByJogoAsync → Where(Pago)
        │ ParticipanteRepository.GetByIdsAsync (nomes)
        │ ordena (PagoEm ?? MinValue, Nome pt-BR, Id) → monta blocos → texto
        ▼
200 { "texto": "..." }  →  <pre className="lista">  →  Copiar → WhatsApp
```

`PagoEm` é escrito no caminho existente do Spec 60/290 (marcar/desmarcar pago) — nenhum fluxo novo
de escrita.

## Data Structures

**Backend (C# / JSON camelCase)**

| Tipo | Campos |
|---|---|
| `Pagamento` (entidade) | `Id`, `ParticipanteId`, `JogoId`, `Pago`, **`PagoEm: DateTime?` (UTC)** |
| `PreListaResponse` | `Texto: string` → `{ "texto": "…" }` |
| Coluna nova | `"Pagamentos"."PagoEm" timestamp with time zone NULL` |

**Frontend (`frontend/src/types/index.ts`)**

```ts
export interface PreLista { texto: string }
```

## File / Module Layout

**Novos:** `Domain.Tests/PagamentoTests.cs`,
`Domain.Tests/PreListaServiceTests.cs`, `Application/Dtos/PreListaDtos.cs`,
`Application/Services/PreListaService.cs`, `Api/Controllers/PreListaController.cs`,
`Infrastructure/Migrations/<ts>_AddPagamentoPagoEm.cs` (+ `.Designer.cs`),
`frontend/src/components/ModalPreLista.tsx`,
`management/specs/300-pre-listas/{requirements,design,task}.md`.

**Modificados:** `Domain/Entities/Pagamento.cs`,
`Infrastructure/Data/Configurations/PagamentoConfiguration.cs`,
`Infrastructure/Migrations/ApplicationDbContextModelSnapshot.cs`,
`Application/Services/PagamentoService.cs`, `Api/Program.cs`,
`Domain.Tests/PagamentoServiceTests.cs`, `Domain.Tests/TestFakes.cs`,
`Domain.Tests/AlocacaoServiceTests.cs`, `Domain.Tests/ConvocacaoServiceTests.cs`,
`Domain.Tests/GrupoTests.cs`, `frontend/src/types/index.ts`,
`frontend/src/api/client.ts`, `frontend/src/pages/InicioPage.tsx`,
`frontend/src/pages/JogosPage.tsx`, `frontend/src/index.css`, `management/vision.md`,
`management/roadmap.md`.

**Não modificados:** `ListaOficialService`, `ListaOficialResponse`, `ListaController`,
`ListaPage`, `ConvocacaoService`, `Alocador`, `docker-compose.yml`, `frontend/Dockerfile`,
`frontend/nginx.conf`, `backend/Dockerfile`.

## Error Handling

| Componente | Situação | Comportamento |
|---|---|---|
| `Pagamento.MarcarPago` | `Kind != Utc` | `DomainException("A data do pagamento deve ser UTC.")` → `400` (o `PagamentoService` sempre passa UTC) |
| `PreListaService.GerarAsync` | jogo inexistente | retorna `null` → controller `404` (corpo vazio) |
| `PreListaService.GerarAsync` | nenhum pagamento pago | `DomainException("Nenhum pagamento marcado neste jogo ainda.")` → `400 { "message": "..." }` |
| `PreListaService.GerarAsync` | pagamento com participante ausente | ignorado (não entra em `P` nem no texto) |
| `PreListaController` | sem token / token inválido | `401` (middleware de autenticação), antes de chegar ao serviço |
| `ModalPreLista` | `gerarPreLista` rejeita | `setErro(apiErrorMessage(error))` → `<p className="erro">`; `texto` vazio; `Copiar` desabilitado |
| `ModalPreLista` | `navigator.clipboard` indisponível/negado | `setErro('Não foi possível copiar automaticamente. Selecione o texto e copie manualmente.')` |
| `ModalPreLista` | fecha durante o `GET` | `sequencia.current` é incrementado no cleanup; a resposta tardia é descartada (nenhum `setState`) |

## Testing Strategy

1. **Domínio (rápido, sem banco):** `PagamentoTests` — `PagoEm` gravado, idempotência, limpeza,
   rejeição de `Kind != Utc`.
2. **Serviço (fakes):** `PreListaServiceTests` — texto byte a byte para os cenários de FR-009
   (cabeçalho, resumo `P=1/15/16`, ordem, legado, empate, vazio, 404).
3. **Serviço de pagamento (fakes + `RelogioFixo`):** `PagamentoServiceTests` — `PagoEm` igual
   ao relógio no individual e no lote; limpo no desmarcar em lote.
4. **Regressão:** `dotnet test` completo (inclui `ListaOficialServiceTests`, `AlocadorTests`,
   `PrevisaoDemandaServiceTests` e os demais do projeto).
5. **Frontend:** `npm run build` (tsc + vite) e medição do CSS (NFR-003).
6. **Smoke E2E local (manual, roteiro no `task.md`):**
   `docker compose up -d --build backend frontend` → migração aplicada no Postgres local →
   `.env` → login → marcar 2 pagamentos com **mais de um segundo de diferença**, conferir a ordem no
   modal a partir do Início e de Jogos; copiar; desmarcar e remarcar um e ver a ordem mudar;
   conferir `P=15`/`P=16` (blocos e resumo) e o `400` com zero pagamentos.
   **Não** fazer push antes deste smoke (o deploy aplica a migração no boot).

## Migration / Rollback

- **Up:** `AddColumn PagoEm (timestamptz, null)` — aditivo, sem lock destrutivo, sem perda de dados.
- **Down:** `DropColumn PagoEm`.
- **Rollback operacional:** redeploy do deployment anterior do `carona-backend` (o código antigo
  ignora a coluna nova) + opcionalmente `dotnet ef database update <migração-anterior>` para limpar
  o schema. Nenhum dado de negócio é afetado pelo rollback.
- **Ordem de release:** o mesmo push leva migração + código; o backend aplica `Database.Migrate()`
  no boot (10 tentativas) antes de servir.
