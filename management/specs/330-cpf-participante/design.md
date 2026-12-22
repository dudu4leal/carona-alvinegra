# Spec 330: CPF do participante (obrigatório, validado e único) — Design

## Design Approach

O `Cpf` entra como **valor de domínio do participante**: normalizado para 11 dígitos e validado pelos
dígitos verificadores (módulo 11) dentro da entidade; a **unicidade** é checada no serviço (com
`ignorarId` para o próprio participante) e garantida por **índice único** no banco. A coluna nasce
`nullable` (legado) e sem backfill. No frontend, o campo aparece só nos dois formulários (cadastro e
edição), com máscara de exibição e sem validação de dígito — o erro vem da API.

```
┌─ BACKEND ────────────────────────────────────────────────────────────────────────────┐
│ Domain: Participante.Cpf (string?) · ValidarCpf/CpfValido (módulo 11, privados)        │
│ Infra:  ParticipanteConfiguration (HasMaxLength(11) + HasIndex unique)                 │
│         migration AddCpfParticipante (AddColumn nullable + CreateIndex unique)          │
│ App:    IParticipanteRepository.ExistsByCpfAsync(cpf, ignorarId)                        │
│         ParticipanteService: valida (domínio) → ExistsByCpf → "CPF já cadastrado."      │
│ API:    ParticipanteCreateRequest/UpdateRequest ganham Cpf; ParticipanteResponse ganha Cpf │
└──────────────────────────────────────────────────────────────────────────────────────┘
                                    │ JSON cpf = 11 dígitos
                                    ▼
┌─ FRONTEND ───────────────────────────────────────────────────────────────────────────┐
│ types: Participante.cpf (string|null) · ParticipanteRequest.cpf (string)               │
│ lib/cpf.ts: somenteDigitos + formatarCpf (máscara de exibição)                         │
│ ParticipantesPage (cadastro) e ParticipanteFormPage (edição): <label>CPF</label>         │
│ nenhuma outra tela/lista renderiza CPF                                                  │
└──────────────────────────────────────────────────────────────────────────────────────┘
```

## Architecture Decisions

**DA-001 — Validação no domínio, com helpers privados em `Participante`.**
A regra do CPF é da entidade (DDD tático) e não tem outro consumidor, então fica em `private static`
dentro de `Participante` (`ValidarCpf`, `CpfValido`, `DigitoVerificador`) — sem value object nem
serviço novo (KISS, DRY sem abstração de uso único).

**DA-002 — Coluna `nullable` + índice único.**
`Cpf` é `string?` no domínio e nullable no banco: os participantes anteriores à spec ficam `NULL`
até serem editados. O índice único do PostgreSQL aceita vários `NULL`, então o legado não conflita;
a unicidade dos valores preenchidos é garantida pelo banco e antecipada por `ExistsByCpfAsync`
(mensagem amigável em vez de erro de constraint).

**DA-003 — Ordem das validações: domínio → unicidade.**
`CriarAsync`/`AtualizarAsync` constroem/atualizam a entidade (que valida formato e dígitos) e só
depois consultam `ExistsByCpfAsync(participante.Cpf!, ignorarId)`. Assim, um CPF inválido e duplicado
ao mesmo tempo devolve `"CPF inválido."` (determinístico) e o próprio participante pode salvar com o
CPF dele (`ignorarId = participante.Id`).

**DA-004 — Frontend só normaliza e mascara.**
Nenhum algoritmo de dígito no cliente. O estado `cpf` guarda só dígitos (`somenteDigitos`), o input
mostra `formatarCpf(cpf)` e o `required` do HTML só impede vazio; o erro (`"CPF inválido."`,
`"CPF já cadastrado."`, `"CPF é obrigatório."`) vem da API pelo `.erro` já existente.

**DA-005 — `Cpf` no `ParticipanteResponse` (nullable), exibido só no formulário.**
O `GET /api/participantes/{id}` precisa devolver o CPF para preencher a edição; por isso o campo entra
no `ParticipanteResponse` (usado também por lista e `GrupoResponse`). A restrição de produto é de
**exibição**: só os dois formulários renderizam o valor — nenhuma lista/quadro ganha coluna, filtro
ou texto com CPF.

**DA-006 — `CpfDeTeste` nos fakes de teste.**
`TestFakes.cs` ganha um gerador determinístico de CPFs válidos (`CpfDeTeste.Gerar(int base9)`), usado
nos call sites de `new Participante(...)` e nos laços que criam vários participantes via serviço
(`PreencherGrupo`) — sem repetir literais e sem violar a unicidade.

## Component / Module Breakdown

### `backend/src/CaronaAlvinegra.Domain/Entities/Participante.cs` (modificado)

```csharp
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

    // ... ValidarNome / ValidarWhatsApp (como hoje)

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
```

> `DigitoVerificador(digitos, 9)` usa pesos 10..2 sobre os 9 primeiros dígitos; `DigitoVerificador(digitos, 10)`
> usa pesos 11..2 sobre os 10 primeiros. Vetores: `52998224725`, `12345678909`, `11144477735`,
> `39053344705` (válidos); `52998224724`, `52998224715`, `11111111111` (inválidos).

### `backend/src/CaronaAlvinegra.Infrastructure/Data/Configurations/ParticipanteConfiguration.cs` (modificado)

```csharp
builder.Property(p => p.Cpf).HasMaxLength(11);
builder.HasIndex(p => p.Cpf).IsUnique();
```

(adicionar depois de `builder.Property(p => p.GrupoId).IsRequired(false);`)

### `backend/src/CaronaAlvinegra.Infrastructure/Migrations/<ts>_AddCpfParticipante.cs` (novo, gerado)

```bash
dotnet ef migrations add AddCpfParticipante \
  --project backend/src/CaronaAlvinegra.Infrastructure \
  --startup-project backend/src/CaronaAlvinegra.Api
```

`Up` esperado: `AddColumn<string>(name: "Cpf", table: "Participantes", type: "character varying(11)",
maxLength: 11, nullable: true)` + `CreateIndex(name: "IX_Participantes_Cpf", table: "Participantes",
column: "Cpf", unique: true)`.
`Down`: `DropIndex("IX_Participantes_Cpf", "Participantes")` + `DropColumn("Cpf", "Participantes")`.
**Sem** `Sql(...)`/backfill. `.Designer.cs` e `ApplicationDbContextModelSnapshot.cs` no commit.

### `backend/src/CaronaAlvinegra.Application/Interfaces/IParticipanteRepository.cs` (modificado)

```csharp
public interface IParticipanteRepository
{
    // ... métodos atuais
    Task<bool> ExistsByCpfAsync(string cpf, Guid? ignorarId);
}
```

### `backend/src/CaronaAlvinegra.Infrastructure/Repositories/ParticipanteRepository.cs` (modificado)

```csharp
public Task<bool> ExistsByCpfAsync(string cpf, Guid? ignorarId) =>
    _context.Participantes.AnyAsync(p =>
        p.Cpf == cpf && (ignorarId == null || p.Id != ignorarId));
```

> `p.Id != ignorarId` compara `Guid` com `Guid?` (operador levantado): com `ignorarId == null` o
> resultado é `true`, mas o `||` curto-circuita e o EF traduz a expressão para SQL sem problema.

### `backend/src/CaronaAlvinegra.Application/Dtos/ParticipanteDtos.cs` (modificado)

```csharp
public record ParticipanteCreateRequest(
    string Nome,
    string WhatsApp,
    [property: JsonRequired] Rota Rota,
    Guid? GrupoId,
    string? Cpf);

public record ParticipanteUpdateRequest(
    string Nome,
    string WhatsApp,
    [property: JsonRequired] Rota Rota,
    Guid? GrupoId,
    string? Cpf);

public record ParticipanteResponse(Guid Id, string Nome, string WhatsApp, Rota Rota, Guid? GrupoId, string? Cpf);
```

> `Cpf` é `string?` nos requests (e no construtor/`Atualizar` do domínio) para que `cpf` ausente ou `null`
> no JSON chegue a `ValidarCpf` e produza `"CPF é obrigatório."` (400 `{ message }`), em vez da validação
> implícita do MVC para referências não-nuláveis (`"The Cpf field is required."`).

### `backend/src/CaronaAlvinegra.Application/Services/ParticipanteService.cs` (modificado)

```csharp
public async Task<ParticipanteResponse> CriarAsync(ParticipanteCreateRequest request)
{
    await ValidarGrupoAsync(request.Rota, request.GrupoId, participanteAtual: null);

    var participante = new Participante(request.Nome, request.WhatsApp, request.Cpf, request.Rota, request.GrupoId);

    if (await _participantes.ExistsByCpfAsync(participante.Cpf!, ignorarId: null))
        throw new DomainException("CPF já cadastrado.");

    await _participantes.AddAsync(participante);
    await _participantes.SaveChangesAsync();

    return ParaResponse(participante);
}

public async Task<ParticipanteResponse?> AtualizarAsync(Guid id, ParticipanteUpdateRequest request)
{
    var participante = await _participantes.GetByIdAsync(id);

    if (participante is null)
        return null;

    await ValidarGrupoAsync(request.Rota, request.GrupoId, participanteAtual: participante);

    participante.Atualizar(request.Nome, request.WhatsApp, request.Cpf, request.Rota, request.GrupoId);

    if (await _participantes.ExistsByCpfAsync(participante.Cpf!, ignorarId: participante.Id))
        throw new DomainException("CPF já cadastrado.");

    _participantes.Update(participante);
    await _participantes.SaveChangesAsync();

    return ParaResponse(participante);
}

private static ParticipanteResponse ParaResponse(Participante participante) =>
    new(participante.Id, participante.Nome, participante.WhatsApp, participante.Rota, participante.GrupoId, participante.Cpf);
```

### `backend/src/CaronaAlvinegra.Application/Services/GrupoService.cs` (modificado)

```csharp
.Select(p => new ParticipanteResponse(p.Id, p.Nome, p.WhatsApp, p.Rota, p.GrupoId, p.Cpf))
```

### `backend/tests/CaronaAlvinegra.Domain.Tests/TestFakes.cs` (modificado)

```csharp
internal static class CpfDeTeste
{
    public const string Valido = "52998224725";

    /// <summary>CPF válido determinístico a partir dos 9 primeiros dígitos (base9 1..999999999).</summary>
    public static string Gerar(int base9)
    {
        var baseDez = base9.ToString("D9");
        var soma1 = 0;

        for (var i = 0; i < 9; i++)
            soma1 += (baseDez[i] - '0') * (10 - i);

        var resto1 = soma1 % 11;
        var dv1 = resto1 < 2 ? 0 : 11 - resto1;
        var baseOnze = baseDez + dv1;
        var soma2 = 0;

        for (var i = 0; i < 10; i++)
            soma2 += (baseOnze[i] - '0') * (11 - i);

        var resto2 = soma2 % 11;
        var dv2 = resto2 < 2 ? 0 : 11 - resto2;

        return baseOnze + dv2;
    }
}
```

e o `FakeParticipanteRepository` compartilhado (e os 4 fakes locais em `AlocacaoResponsavelTests`,
`ListaOficialServiceTests`, `PagamentoServiceTests`, `ParticipanteServiceTests`) passam a implementar
`ExistsByCpfAsync`, por exemplo:

```csharp
public Task<bool> ExistsByCpfAsync(string cpf, Guid? ignorarId) =>
    Task.FromResult(Participantes.Any(p =>
        p.Cpf == cpf && (ignorarId == null || p.Id != ignorarId)));
```

### `frontend/src/types/index.ts` (modificado)

```ts
export interface Participante {
  id: string;
  nome: string;
  whatsApp: string;
  cpf: string | null;
  rota: Rota;
  grupoId: string | null;
}
```

```ts
export interface ParticipanteRequest {
  nome: string;
  whatsApp: string;
  cpf: string;
  rota: Rota;
  grupoId: string | null;
}
```

### `frontend/src/lib/cpf.ts` (novo)

```ts
/** Remove tudo que não é dígito e limita a 11 caracteres. */
export function somenteDigitos(valor: string): string {
  return valor.replace(/\D/g, '').slice(0, 11);
}

/** 52998224725 → 529.982.247-25; máscara parcial enquanto o usuário digita. */
export function formatarCpf(digitos: string): string {
  const d = digitos.replace(/\D/g, '').slice(0, 11);

  if (d.length <= 3) return d;
  if (d.length <= 6) return `${d.slice(0, 3)}.${d.slice(3)}`;
  if (d.length <= 9) return `${d.slice(0, 3)}.${d.slice(3, 6)}.${d.slice(6)}`;

  return `${d.slice(0, 3)}.${d.slice(3, 6)}.${d.slice(6, 9)}-${d.slice(9)}`;
}
```

### `frontend/src/pages/ParticipanteFormPage.tsx` (modificado — edição)

- import `formatarCpf, somenteDigitos from '../lib/cpf'`;
- estado `const [cpf, setCpf] = useState('')`;
- no carregamento: `setCpf(participanteRes.data.cpf ?? '')`;
- no `payload`: `cpf`;
- campo novo **entre** `WhatsApp` e `Rota`:

```tsx
<label>
  CPF
  <input
    inputMode="numeric"
    autoComplete="off"
    value={formatarCpf(cpf)}
    onChange={(event) => setCpf(somenteDigitos(event.target.value))}
    required
  />
</label>
```

### `frontend/src/pages/ParticipantesPage.tsx` (modificado — cadastro)

- import `formatarCpf, somenteDigitos from '../lib/cpf'`;
- estado `const [cpf, setCpf] = useState('')`;
- `limpar()` passa a fazer `setCpf('')` também;
- no `payload` do `POST`: `cpf`;
- o mesmo `<label>CPF</label>` do design, **entre** `WhatsApp` e `Rota`;
- **não** entra coluna nem filtro de CPF na tabela/busca (a busca segue `textosDoParticipante = (p) => [p.nome]`).

## Data Flow

```
cadastro/edição do participante
  input mostra formatarCpf(cpf)  ·  onChange → setCpf(somenteDigitos(valor))
        │  submit
        ▼
  POST /api/participantes  |  PUT /api/participantes/{id}   { nome, whatsApp, cpf(11 dígitos), rota, grupoId }
        │
        ▼
  Participante ctor/Atualizar → ValidarCpf (normaliza + módulo 11)
        │  DomainException("CPF é obrigatório." | "CPF inválido.")  → 400 { message }
        ▼
  ExistsByCpfAsync(cpf, ignorarId) → DomainException("CPF já cadastrado.") → 400 { message }
        ▼
  SaveChanges (índice único IX_Participantes_Cpf como última barreira)
        ▼
  201/200 { id, nome, whatsApp, rota, grupoId, cpf }   →  a tela de edição reabre com cpf mascarado
```

## Data Structures

| Onde | Estrutura |
|---|---|
| Entidade | `Participante { Id, Nome, WhatsApp, Cpf (string?, 11 dígitos), Rota, GrupoId }` |
| Banco | `"Participantes"."Cpf" character varying(11) NULL` + índice único `IX_Participantes_Cpf` |
| Request | `ParticipanteCreateRequest/ParticipanteUpdateRequest(..., string Cpf)` |
| Response | `ParticipanteResponse(Id, Nome, WhatsApp, Rota, GrupoId, string? Cpf)` |
| TS | `Participante.cpf: string \| null` · `ParticipanteRequest.cpf: string` |

## File / Module Layout

**Novos:** `backend/tests/CaronaAlvinegra.Domain.Tests/ParticipanteCpfTests.cs`,
`frontend/src/lib/cpf.ts`,
`backend/src/CaronaAlvinegra.Infrastructure/Migrations/<ts>_AddCpfParticipante.cs` (+ `.Designer.cs`),
`management/specs/330-cpf-participante/{requirements,design,task}.md`.

**Modificados (backend):** `Domain/Entities/Participante.cs`,
`Infrastructure/Data/Configurations/ParticipanteConfiguration.cs`,
`Infrastructure/Migrations/ApplicationDbContextModelSnapshot.cs`,
`Application/Interfaces/IParticipanteRepository.cs`,
`Infrastructure/Repositories/ParticipanteRepository.cs`,
`Application/Dtos/ParticipanteDtos.cs`, `Application/Services/ParticipanteService.cs`,
`Application/Services/GrupoService.cs`; testes: `TestFakes.cs`, `ParticipanteServiceTests.cs`,
`ParticipanteContratoTests.cs`, `AlocacaoResponsavelTests.cs`, `CheckinServiceTests.cs`,
`ConvocacaoServiceTests.cs`, `GrupoTests.cs`, `ListaOficialServiceTests.cs`,
`PagamentoServiceTests.cs`, `PreListaServiceTests.cs`, `PrevisaoDemandaServiceTests.cs`.

**Modificados (frontend):** `src/types/index.ts`, `src/pages/ParticipanteFormPage.tsx`,
`src/pages/ParticipantesPage.tsx`.

**Modificados (docs):** `management/vision.md`, `management/roadmap.md`.

**Não modificados:** `frontend/src/index.css`, `predictor/**`, `ListaOficialService`,
`CopilotoService`, `Pseudonimizador`, `PrevisaoDemandaService`, `Alocador`,
`ConvocadoResponse`, `ParticipantesController` (as rotas não mudam).

## Error Handling

| Situação | Comportamento |
|---|---|
| CPF vazio/null/só símbolos | `DomainException("CPF é obrigatório.")` → `400 { message }` |
| CPF com tamanho ≠ 11, dígitos repetidos ou DV errado | `DomainException("CPF inválido.")` → `400 { message }` |
| CPF já usado por outro participante | `DomainException("CPF já cadastrado.")` → `400 { message }` |
| Participante inexistente no `PUT` | `404` (como hoje) |
| Grupo cheio/rota divergente | mensagens atuais (inalteradas) |
| Violação do índice único (corrida) | `500` do banco (barreira final; o caso normal passa pelo `ExistsByCpfAsync`) |
| Erro na tela | `setErro(apiErrorMessage(error))` no `.erro` existente; os campos mantêm o que foi digitado |

## Testing Strategy

1. **Domínio (novo `ParticipanteCpfTests`):** os 4 vetores válidos, 5 inválidos, entrada mascarada,
   vazio/só símbolos, `Atualizar` inválido não altera `Cpf`.
2. **Serviço (`ParticipanteServiceTests`):** CPF duplicado na criação e na edição (de outro), sucesso ao
   salvar com o próprio CPF, `Cpf` presente na resposta, CPF inválido propagando `DomainException`.
3. **Contrato (`ParticipanteContratoTests`):** JSON com `cpf` é lido no `ParticipanteCreateRequest`.
4. **Regressão:** `dotnet test` completo (os 15 call sites de `new Participante(` e os 5 fakes de
   repositório atualizados; `CpfDeTeste.Gerar` nos laços).
5. **Frontend:** `npm run build` (tsc + vite) — sem testes de UI no projeto.
6. **Smoke local com a migração** (`docker compose up -d --build backend frontend`):
   `\d "Participantes"` com `Cpf character varying(11)` + `IX_Participantes_Cpf` (unique) e legado
   `NULL`; `POST /api/participantes` com `cpf` inválido → 400; com CPF válido → 201 e `cpf` com 11
   dígitos; repetir o mesmo CPF → 400 `CPF já cadastrado.`; `PUT` mantendo o próprio CPF → 200;
   `PUT` com o CPF de outro → 400; `GET /api/participantes` com `cpf` presente; na UI, o campo
   mascarado só nas telas de cadastro e edição.

## Migration / Rollback

- **Up:** `AddColumn Cpf (varchar(11), NULL)` + `CreateIndex IX_Participantes_Cpf (unique)` — aditivo,
  sem backfill, sem perda de dados; legado permanece `NULL` (índice único aceita múltiplos `NULL`).
- **Down:** `DropIndex` + `DropColumn`.
- **Rollback operacional:** redeploy do build anterior do backend (o código antigo ignora a coluna) +
  `dotnet ef database update <migração-anterior>` para limpar o schema.
- **Ordem de release:** migração + código no mesmo push; o backend aplica `Database.Migrate()` no boot.
