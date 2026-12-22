# Spec 350: Estádio do jogo (cadastro de estádios) — Design

## Design Approach

`Estadio` é uma entidade de cadastro simples (`Id`, `Nome`, `Cidade`), espelhando `Adversario`/
`Competicao` (Spec 220): repositório + serviço + controller REST + telas de fichas com busca e
formulário de edição. `Jogo` ganha uma FK **nullable** (`EstadioId`) para `Estadios` — jogos
legados ficam sem estádio (migração aditiva, sem backfill) e a linha/selo do estádio é **omitida**
quando nulo; no cadastro/edição de jogo o estádio é **obrigatório** (`Estádio não encontrado.` se
inválido/ausente). O estádio é exibido na lista oficial, pré-lista, PDF das vans, painel Início,
lista de Jogos, formulário do jogo, Dia do jogo e Vans do jogo, sempre no formato
`{Nome} ({Cidade})` (com prefixo `Estádio: ` nos textos/PDF/selos).

```
┌─ BACKEND ───────────────────────────────────────────────────────────────────────────┐
│ Domain: Estadio(nome, cidade) · Jogo.EstadioId (Guid?) / Jogo.Estadio (nav)            │
│ Infra:  EstadioConfiguration (Estadios, unique Nome+Cidade) + migration AddEstadios    │
│         JogoRepository inclui Estadio; IJogoRepository.ExistsByEstadioAsync            │
│ App:    EstadioService (CRUD + ExclusaoResult/409) · JogoService valida EstadioId      │
│         ListaOficial/PreLista: linha "Estádio: {Nome} ({Cidade})" · VansPdfService     │
│         PainelService: JogoPainelResponse + cadastros.Estadios                         │
│ API:    api/estadios (POST/GET/GET id/PUT/DELETE) · api/jogos com estadioId            │
└──────────────────────────────────────────────────────────────────────────────────────┘
                                    │ JSON
                                    ▼
┌─ FRONTEND ───────────────────────────────────────────────────────────────────────────┐
│ tipos: Estadio/EstadioRequest · Jogo/JogoRequest/JogoPainel com estádio                │
│ cadastro: /estadios (fichas + busca + criar/excluir) e /estadios/:id (editar)          │
│ nav: Cadastros → Estádios (ícone estadios) · Início: selo Estádio + card Cadastros     │
│ Jogos: select Estádio no form + coluna Estádio + busca · JogoFormPage: select Estádio  │
│ Dia do jogo / Vans do jogo: linha/cabeçalho com Estádio                                │
└──────────────────────────────────────────────────────────────────────────────────────┘
```

## Architecture Decisions

**DA-001 — `Estadio` como cadastro próprio (padrão Spec 220).** Entidade com `Nome` e `Cidade`
(trim; `Nome` e `Cidade` obrigatórios, máx. 100), índice único `(Nome, Cidade)` e checagem
case-insensitive no repositório (`ToLower()`, como `AdversarioRepository`). `EstadioService`
segue `AdversarioService`: `CriarAsync`, `ListarAsync`, `ObterAsync`, `AtualizarAsync`,
`ExcluirAsync` → `ExclusaoResult` (`Conflito` → `409` quando `IJogoRepository.ExistsByEstadioAsync`).

**DA-002 — `Jogo.EstadioId` nullable (legado) e obrigatório no contrato.** `Jogos.EstadioId` nasce
`uuid NULL` com FK `Restrict`; `Jogo` mantém o construtor privado sem parâmetros (EF materializa
legado com `EstadioId/Estadio = null` sem validação). `JogoCreateRequest`/`JogoUpdateRequest`
ganham `Guid EstadioId`; `Guid.Empty`/ausente/inexistente → `DomainException("Estádio não encontrado.")`
no `JogoService` (mesmo padrão de competição/adversário). `JogoResponse` ganha
`EstadioId/EstadioNome/EstadioCidade` nullable.

**DA-003 — Renomear o estádio corrige o passado.** Os textos (lista oficial, pré-lista, PDF) e as
telas leem `jogo.Estadio.Nome/Cidade` pela FK — não há cópia de texto no jogo.

**DA-004 — Linha `Estádio: {Nome} ({Cidade})` nos textos e no PDF.** Na lista oficial e na
pré-lista entra entre `Embarque: …` e `Botafogo x …`; no PDF entra logo abaixo da linha da data.
Jogo legado (sem estádio) não imprime a linha — o formato atual é preservado.

**DA-005 — Exibição nas telas.** `GET /api/jogos` já devolve `estadioId/estadioNome/estadioCidade`
(usados por `JogosPage` — coluna Estádio + busca —, `JogoFormPage`, `DiaDoJogoPage` e
`JogoVansPage`); `GET /api/painel` devolve o estádio do próximo jogo (selo no herói do `InicioPage`)
e `cadastros.estadios` (card Cadastros). Telas sem estádio: Alocação, Pagamentos, Convocação,
Check-in, Biriba, preditor.

**DA-006 — Sem CSS novo.** A tela de estádios reusa `.fichas`/`.ficha`/`.formulario`/`.acoes`/
`.erro`/`.vazio` (Spec 150/240); o CSS compilado fica dentro do teto.

## Component / Module Breakdown

### `backend/src/CaronaAlvinegra.Domain/Entities/Estadio.cs` (novo)

```csharp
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
```

### `backend/src/CaronaAlvinegra.Domain/Entities/Jogo.cs` (modificado)

```csharp
public Guid? EstadioId { get; private set; }
public Estadio? Estadio { get; private set; } = null!;

public Jogo(
    Competicao competicao,
    Adversario adversario,
    Estadio estadio,
    DateTime data,
    TimeOnly horarioSaida,
    string pontoEmbarque)
{
    // ...
    Estadio = estadio;
    EstadioId = estadio.Id;
    // ...
}

public void Atualizar(
    Competicao competicao,
    Adversario adversario,
    Estadio estadio,
    DateTime data,
    TimeOnly horarioSaida,
    string pontoEmbarque)
{
    // ...
    Estadio = estadio;
    EstadioId = estadio.Id;
    // ...
}
```

### `backend/src/CaronaAlvinegra.Infrastructure/Data/Configurations/EstadioConfiguration.cs` (novo)

```csharp
builder.ToTable("Estadios");
builder.HasKey(e => e.Id);
builder.Property(e => e.Nome).HasMaxLength(100).IsRequired();
builder.Property(e => e.Cidade).HasMaxLength(100).IsRequired();
builder.HasIndex(e => new { e.Nome, e.Cidade }).IsUnique();
```

### `JogoConfiguration.cs` (modificado)

```csharp
builder.HasOne(j => j.Estadio)
    .WithMany()
    .HasForeignKey(j => j.EstadioId)
    .OnDelete(DeleteBehavior.Restrict);
```

### `backend/src/CaronaAlvinegra.Infrastructure/Migrations/<ts>_AddEstadios.cs` (novo, gerado)

`Up`: `CreateTable("Estadios")` (Id uuid PK, Nome varchar(100) NOT NULL, Cidade varchar(100) NOT
NULL) + `CreateIndex("IX_Estadios_Nome_Cidade", "Estadios", new[] { "Nome", "Cidade" }, unique: true)`;
`AddColumn<Guid>("EstadioId", "Jogos", type: "uuid", nullable: true)` +
`CreateIndex("IX_Jogos_EstadioId", "Jogos", "EstadioId")` +
`AddForeignKey("FK_Jogos_Estadios_EstadioId", "Jogos", "EstadioId", "Estadios", principalColumn: "Id", onDelete: ReferentialAction.Restrict)`.
`Down`: inverte na ordem (drop FK, drop index, drop column, drop unique index, drop table). Sem `Sql(...)`.

### `backend/src/CaronaAlvinegra.Application/Interfaces/IEstadioRepository.cs` (novo)

```csharp
public interface IEstadioRepository
{
    Task<Estadio?> GetByIdAsync(Guid id);
    Task<List<Estadio>> GetAllAsync();
    Task<bool> ExistsByNomeCidadeAsync(string nome, string cidade, Guid? ignorarId = null);
    Task AddAsync(Estadio estadio);
    void Update(Estadio estadio);
    void Remove(Estadio estadio);
    Task SaveChangesAsync();
}
```

### `backend/src/CaronaAlvinegra.Infrastructure/Repositories/EstadioRepository.cs` (novo)

```csharp
public Task<Estadio?> GetByIdAsync(Guid id) =>
    _context.Estadios.FirstOrDefaultAsync(e => e.Id == id);

public Task<List<Estadio>> GetAllAsync() =>
    _context.Estadios.OrderBy(e => e.Nome).ThenBy(e => e.Cidade).ToListAsync();

public Task<bool> ExistsByNomeCidadeAsync(string nome, string cidade, Guid? ignorarId = null) =>
    _context.Estadios.AnyAsync(e =>
        e.Nome.ToLower() == nome.ToLower() &&
        e.Cidade.ToLower() == cidade.ToLower() &&
        (ignorarId == null || e.Id != ignorarId));
```

### `backend/src/CaronaAlvinegra.Application/Dtos/EstadioDtos.cs` (novo)

```csharp
public record EstadioRequest(string Nome, string Cidade);
public record EstadioResponse(Guid Id, string Nome, string Cidade);
```

### `backend/src/CaronaAlvinegra.Application/Services/EstadioService.cs` (novo)

```csharp
public class EstadioService
{
    private const string Duplicado = "Já existe um estádio com este nome nesta cidade.";

    private readonly IEstadioRepository _estadios;
    private readonly IJogoRepository _jogos;

    public EstadioService(IEstadioRepository estadios, IJogoRepository jogos) { ... }

    public async Task<EstadioResponse> CriarAsync(EstadioRequest request)
    {
        var nome = (request.Nome ?? string.Empty).Trim();
        var cidade = (request.Cidade ?? string.Empty).Trim();

        if (await _estadios.ExistsByNomeCidadeAsync(nome, cidade))
            throw new DomainException(Duplicado);

        var estadio = new Estadio(nome, cidade);

        await _estadios.AddAsync(estadio);
        await _estadios.SaveChangesAsync();

        return ParaResponse(estadio);
    }

    public async Task<List<EstadioResponse>> ListarAsync() =>
        (await _estadios.GetAllAsync()).Select(ParaResponse).ToList();

    public async Task<EstadioResponse?> ObterAsync(Guid id) { /* null ou ParaResponse */ }

    public async Task<EstadioResponse?> AtualizarAsync(Guid id, EstadioRequest request)
    {
        var estadio = await _estadios.GetByIdAsync(id);
        if (estadio is null) return null;

        var nome = (request.Nome ?? string.Empty).Trim();
        var cidade = (request.Cidade ?? string.Empty).Trim();

        if (await _estadios.ExistsByNomeCidadeAsync(nome, cidade, id))
            throw new DomainException(Duplicado);

        estadio.Atualizar(nome, cidade);
        _estadios.Update(estadio);
        await _estadios.SaveChangesAsync();

        return ParaResponse(estadio);
    }

    public async Task<ExclusaoResult> ExcluirAsync(Guid id)
    {
        var estadio = await _estadios.GetByIdAsync(id);
        if (estadio is null) return ExclusaoResult.NotFound;
        if (await _jogos.ExistsByEstadioAsync(id)) return ExclusaoResult.Conflito;

        _estadios.Remove(estadio);
        await _estadios.SaveChangesAsync();

        return ExclusaoResult.Ok;
    }

    private static EstadioResponse ParaResponse(Estadio estadio) =>
        new(estadio.Id, estadio.Nome, estadio.Cidade);
}
```

### `backend/src/CaronaAlvinegra.Api/Controllers/EstadiosController.cs` (novo)

Espelha `AdversariosController` sem as rotas de logo: `[Route("api/estadios")]`, `[Authorize]`,
`POST`/`GET`/`GET {id:guid}`/`PUT {id:guid}`/`DELETE {id:guid}` com `ExclusaoResult` →
`204`/`404`/`409`.

### `JogoDtos.cs` / `JogoService.cs` (modificados)

```csharp
public record JogoCreateRequest(
    Guid CompeticaoId, Guid AdversarioId, Guid EstadioId,
    DateTime Data, TimeOnly HorarioSaida, string PontoEmbarque);

public record JogoUpdateRequest(
    Guid CompeticaoId, Guid AdversarioId, Guid EstadioId,
    DateTime Data, TimeOnly HorarioSaida, string PontoEmbarque);

public record JogoResponse(
    Guid Id,
    Guid CompeticaoId, string CompeticaoNome, string CompeticaoCodigo,
    Guid AdversarioId, string AdversarioNome,
    Guid? EstadioId, string? EstadioNome, string? EstadioCidade,
    DateTime Data, TimeOnly HorarioSaida, string PontoEmbarque);
```

No `JogoService` (injetando `IEstadioRepository estadios` como 4º parâmetro):

```csharp
var estadio = await _estadios.GetByIdAsync(request.EstadioId)
    ?? throw new DomainException("Estádio não encontrado.");
var jogo = new Jogo(competicao, adversario, estadio, NormalizarData(request.Data), request.HorarioSaida, request.PontoEmbarque);
```

`ParaResponse` passa a ler `jogo.Estadio?.Id`, `jogo.Estadio?.Nome`, `jogo.Estadio?.Cidade`.

### `ListaOficialService.MontarCabecalho` e `PreListaService.MontarCabecalho` (modificados)

```csharp
var estadio = jogo.Estadio is null
    ? string.Empty
    : $"Estádio: {jogo.Estadio.Nome} ({jogo.Estadio.Cidade})\n";

return
    "LISTA OFICIAL\n" +
    $"{jogo.Competicao.Codigo}\n" +
    $"Data: {data}, {diaDaSemana}\n" +
    $"Saída, {horario}\n" +
    $"Embarque: {jogo.PontoEmbarque} {EmojiAviao}\n" +
    estadio +
    $"Botafogo x {jogo.Adversario.Nome}";
```

(na pré-lista, mesma inserção entre `Embarque:` e `Botafogo x`.)

### `VansPdfDtos.cs` / `VansPdfService.cs` / `QuestPdfVansRenderer.cs` (modificados)

```csharp
public record VansPdfModelo(
    string Partida, string Data, string? Estadio, IReadOnlyList<VansPdfRota> Rotas);
```

```csharp
var estadio = jogo.Estadio is null ? null : $"{jogo.Estadio.Nome} ({jogo.Estadio.Cidade})";
var modelo = new VansPdfModelo($"Botafogo X {jogo.Adversario.Nome}", data, estadio, rotas);
```

```csharp
col.Item().Text(modelo.Partida).FontSize(18).Bold();
col.Item().Text(modelo.Data).FontSize(12);
if (!string.IsNullOrEmpty(modelo.Estadio))
    col.Item().Text($"Estádio: {modelo.Estadio}").FontSize(11);
```

### `PainelDtos.cs` / `PainelService.cs` (modificados)

- `JogoPainelResponse` ganha `Guid? EstadioId, string? EstadioNome, string? EstadioCidade` (no fim).
- `PainelCadastrosResponse(int Participantes, int Grupos, int Adversarios, int Competicoes, int Estadios)`.
- `PainelService`: injeta `IEstadioRepository estadios`; `cadastros` inclui
  `(await _estadios.GetAllAsync()).Count`; `ParaJogo` mapeia `jogo.Estadio?.Id/Nome/Cidade`.

### `Program.cs` (modificado)

```csharp
builder.Services.AddScoped<IEstadioRepository, EstadioRepository>();
builder.Services.AddScoped<EstadioService>();
```

### `frontend/src/types/index.ts` (modificado)

```ts
export interface Estadio {
  id: string;
  nome: string;
  cidade: string;
}

export interface EstadioRequest {
  nome: string;
  cidade: string;
}

// Jogo: estadioId: string | null; estadioNome: string | null; estadioCidade: string | null;
// JogoRequest: estadioId: string;
// JogoPainel: estadioId: string | null; estadioNome: string | null; estadioCidade: string | null;
// PainelResposta.cadastros: { participantes; grupos; adversarios; competicoes; estadios: number }
```

### `frontend/src/lib/navegacao.ts` / `components/Icone.tsx` (modificados)

- `CADASTROS` ganha `{ para: '/estadios', label: 'Estádios', icone: 'estadios' }` (após Competições);
  `ORDEM_MAIS` inclui `'/estadios'` (após `'/competicoes'`).
- `Icone.tsx`: `NomeIcone` ganha `'estadios'`; `CAMINHOS.estadios`:
  `'M4 21V7a2 2 0 0 1 2-2h12a2 2 0 0 1 2 2v14M2 21h20M9 5v14M15 5v14M4 13h16'`.

### `frontend/src/pages/EstadiosPage.tsx` (novo — espelha `AdversariosPage`)

- carrega `GET /api/estadios`; `textosDoEstadio = (e) => [e.nome, e.cidade]`; `useBusca` +
  `compararPorNome`; contagem `X estádio(s)`; botão `+ Novo`; formulário inline com **Nome** e
  **Cidade** → `POST /api/estadios { nome, cidade }`; ficha:

```tsx
<li key={estadio.id} className="ficha">
  <div className="ficha-topo">
    <strong className="ficha-nome">{estadio.nome}</strong>
  </div>
  <p className="subtitulo">{estadio.cidade}</p>
  <div className="ficha-rodape">
    <div className="acoes compactas">
      <button type="button" onClick={() => navigate(`/estadios/${estadio.id}`)}>Editar</button>
      <button type="button" className="perigo" onClick={() => void excluir(estadio)}>Excluir</button>
    </div>
  </div>
</li>
```

- `Excluir`: `window.confirm(\`Excluir "${estadio.nome}"? Esta ação não pode ser desfeita.\`)`;
  `409` → `setErro('Não é possível excluir um estádio que possui jogos.')`; outros erros via
  `apiErrorMessage(error)`.
- vazio: `Nenhum estádio cadastrado.` + `Cadastrar o primeiro`.

### `frontend/src/pages/EstadioFormPage.tsx` (novo — espelha `AdversarioFormPage` sem logo)

Carrega `GET /api/estadios/{id}`, campos **Nome** e **Cidade**, `PUT /api/estadios/{id}` e
`navigate('/estadios')`; `404` → `Registro não encontrado.` com botão `Voltar`.

### `frontend/src/pages/JogosPage.tsx` (modificado)

- `carregar`: `Promise.all` inclui `api.get<Estadio[]>('/api/estadios')`; estado `estadios` e
  `estadioId`; `limpar()` zera `estadioId`; `payload` inclui `estadioId`.
- formulário: select `Estádio` (`required`) entre `Adversário` e `Data`:
  ```tsx
  <label>
    Estádio
    <select value={estadioId} onChange={(event) => setEstadioId(event.target.value)} required>
      <option value="">Selecione…</option>
      {estadios.map((estadio) => (
        <option key={estadio.id} value={estadio.id}>
          {estadio.nome} — {estadio.cidade}
        </option>
      ))}
    </select>
  </label>
  ```
- tabela: `<th>Estádio</th>` depois de `Adversário`; célula
  `{jogo.estadioNome ? `${jogo.estadioNome} (${jogo.estadioCidade})` : '—'}` com
  `data-label="Estádio"`; `colSpan` do vazio passa de 6 para 7.
- `textosDoJogo` inclui `jogo.estadioNome ?? ''` e `jogo.estadioCidade ?? ''`.

### `frontend/src/pages/JogoFormPage.tsx` (modificado)

Carrega `/api/estadios` no `Promise.all`; estado `estadioId` (`setEstadioId(jogo.estadioId ?? '')`);
select `Estádio` `required` (mesmas opções do cadastro, entre `Adversário` e `Data`); `payload`
com `estadioId`.

### `frontend/src/pages/InicioPage.tsx` (modificado)

- `Heroi`: depois do selo de `pontoEmbarque`,
  `{jogo.estadioNome && <span className="selo">Estádio: {jogo.estadioNome}</span>}`.
- `Cadastros`: `itens` ganha `{ para: '/estadios', valor: cadastros.estadios, rotulo: 'Estádios' }`.

### `frontend/src/pages/DiaDoJogoPage.tsx` (modificado)

Na linha de info do jogo selecionado, após `Embarque:`:

```tsx
{jogoSelecionado.estadioNome && (
  <>
    {' · '}Estádio: {jogoSelecionado.estadioNome} ({jogoSelecionado.estadioCidade})
  </>
)}
```

### `frontend/src/pages/JogoVansPage.tsx` (modificado)

No cabeçalho da tela (`<strong>{jogo?.competicaoCodigo} — {jogo?.adversarioNome}</strong>`),
acrescentar `{jogo?.estadioNome && \` · Estádio: ${jogo.estadioNome} (${jogo.estadioCidade})\`}`.

## Data Flow

```
/cadastros → Estádios → POST/GET/PUT/DELETE api/estadios → EstadioService → Estadios
JogosPage / JogoFormPage → GET api/estadios (select) → POST/PUT api/jogos { ..., estadioId }
JogoService → Jogo(estadio) → Jogos.EstadioId (FK) → JogoRepository (Include Estadio)
ListaOficialService / PreListaService / VansPdfService / PainelService → leem jogo.Estadio
```

## Data Structures

| Camada | Estrutura |
|---|---|
| Domínio | `Estadio { Id, Nome, Cidade }` · `Jogo { ..., EstadioId?, Estadio? }` |
| Banco | `"Estadios" (Id, Nome varchar(100), Cidade varchar(100), UNIQUE (Nome, Cidade))` · `"Jogos"."EstadioId" uuid NULL` (FK Restrict) |
| API | `EstadioRequest(Nome, Cidade)` / `EstadioResponse(Id, Nome, Cidade)` · `JogoCreate/UpdateRequest(..., EstadioId, ...)` · `JogoResponse(..., EstadioId?, EstadioNome?, EstadioCidade?, ...)` |
| Painel | `JogoPainelResponse(..., EstadioId?, EstadioNome?, EstadioCidade?)` · `PainelCadastrosResponse(..., Estadios)` |
| PDF | `VansPdfModelo(Partida, Data, Estadio?, Rotas)` |
| TS | `Estadio`, `EstadioRequest`, `Jogo`/`JogoRequest`/`JogoPainel` com estádio |

## File / Module Layout

**Novos (backend):** `Domain/Entities/Estadio.cs`,
`Infrastructure/Data/Configurations/EstadioConfiguration.cs`,
`Infrastructure/Repositories/EstadioRepository.cs`,
`Application/Interfaces/IEstadioRepository.cs`, `Application/Dtos/EstadioDtos.cs`,
`Application/Services/EstadioService.cs`, `Api/Controllers/EstadiosController.cs`,
`Infrastructure/Migrations/<ts>_AddEstadios.cs` (+ `.Designer.cs`), testes `EstadioTests.cs`,
`EstadioServiceTests.cs`.

**Modificados (backend):** `Domain/Entities/Jogo.cs`,
`Infrastructure/Data/Configurations/JogoConfiguration.cs`,
`Infrastructure/Data/ApplicationDbContext.cs`, `Infrastructure/Repositories/JogoRepository.cs`,
`Application/Interfaces/IJogoRepository.cs`, `Application/Dtos/JogoDtos.cs`,
`Application/Services/JogoService.cs`, `Application/Services/ListaOficialService.cs`,
`Application/Services/PreListaService.cs`, `Application/Dtos/VansPdfDtos.cs`,
`Application/Services/VansPdfService.cs`,
`Infrastructure/Pdf/QuestPdfVansRenderer.cs`, `Application/Dtos/PainelDtos.cs`,
`Application/Services/PainelService.cs`, `Api/Program.cs`,
`Infrastructure/Migrations/ApplicationDbContextModelSnapshot.cs`; testes: `TestFakes.cs`,
`JogoServiceTests.cs`, `ListaOficialServiceTests.cs`, `PreListaServiceTests.cs`,
`VansPdfServiceTests.cs`, `QuestPdfVansRendererTests.cs`, `PainelServiceTests.cs`, `AlocacaoResponsavelTests.cs`,
`PagamentoServiceTests.cs`, `AdversarioServiceTests.cs`, `CompeticaoServiceTests.cs`,
`AdversarioCompeticaoTests.cs`, `CheckinServiceTests.cs`, `ConvocacaoServiceTests.cs`,
`CopilotoTests.cs`, `PrevisaoDemandaServiceTests.cs`.

**Novos (frontend):** `src/pages/EstadiosPage.tsx`, `src/pages/EstadioFormPage.tsx`.

**Modificados (frontend):** `src/types/index.ts`, `src/lib/navegacao.ts`,
`src/components/Icone.tsx`, `src/App.tsx`, `src/pages/JogosPage.tsx`,
`src/pages/JogoFormPage.tsx`, `src/pages/InicioPage.tsx`, `src/pages/DiaDoJogoPage.tsx`,
`src/pages/JogoVansPage.tsx`.

**Modificados (docs):** `management/vision.md`, `management/roadmap.md`.

**Não modificados:** `frontend/src/index.css`, `Alocador`, `AlocacaoService`, `CheckinService`,
`PrevisaoDemandaService`, `CopilotoService`, `Pseudonimizador`, `predictor/**`.

## Error Handling

| Situação | Comportamento |
|---|---|
| Nome/cidade vazios no estádio | `400` `"Nome do estádio é obrigatório."` / `"Cidade do estádio é obrigatória."` |
| Estádio duplicado (nome+cidade, ignorando caixa) | `400` `"Já existe um estádio com este nome nesta cidade."` |
| Excluir estádio usado por jogo | `409`; UI mostra `Não é possível excluir um estádio que possui jogos.` |
| `estadioId` ausente/`Guid.Empty`/inexistente no jogo | `400` `"Estádio não encontrado."` |
| Estádio inexistente no GET/PUT/DELETE | `404` |
| Jogo legado sem estádio | `estadio*` vêm `null`; linha/selo omitidos; edição exige escolher estádio |
| Sem token | `401` (interceptor leva a `/login`) |

## Testing Strategy

1. `dotnet build` (L1) → 0 erros / 0 avisos; `dotnet test` → 100% (`EstadioTests`,
   `EstadioServiceTests` e atualizações listadas em FR-009).
2. `npm run build` em `frontend/` → exit 0; `index.css` inalterado; CSS ≤ 28.672 / ≤ 7.168.
3. **Smoke local** (`docker compose up -d --build backend frontend`): `\d "Estadios"` e
   `\d "Jogos"`; `POST /api/estadios`, duplicado → 400, criar jogo com estádio → 201 com
   `estadioNome/estadioCidade`, `estadioId` inválido → 400, `DELETE` em uso → 409; lista oficial,
   pré-lista e PDF com `Estádio: {Nome} ({Cidade})`; jogo legado sem a linha; `GET /api/painel`
   com `estadioNome` e `cadastros.estadios`; bundle do frontend com Estádios/`estadioNome`.

## Migration / Rollback

- **Up:** cria `Estadios` (+ índice único) e adiciona `Jogos.EstadioId` nullable (+ FK Restrict +
  índice) — aditivo, sem backfill.
- **Down:** `DropForeignKey` + `DropIndex` + `DropColumn` de `Jogos.EstadioId`; `DropTable("Estadios")`.
- **Rollback operacional:** redeploy do build anterior + `dotnet ef database update <migração-anterior>`.
