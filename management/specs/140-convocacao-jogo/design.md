# Spec 140: Convocação por jogo — Design

## Design Approach

Uma tabela de junção `ParticipantesJogo` materializa "quem vai a este jogo". Ela passa a ser o **filtro
único** de pagamentos e alocação: nada fora da convocação entra em pagamento nem em van.

```
Jogo ─┬─< ParticipantesJogo >─ Participante
      └─< Pagamento
```

- Convocação: cria/remove o vínculo. Remover apaga o `Pagamento` **somente se não pago**.
- Pagamento: `marcar-pago` exige convocação.
- Alocação: monta unidades só com convocados; grupo parcial vira unidade menor.

## Component / Module Breakdown

### Domínio: `ParticipanteJogo` (novo)

**File:** `backend/src/CaronaAlvinegra.Domain/Entities/ParticipanteJogo.cs`

```csharp
public class ParticipanteJogo
{
    public Guid JogoId { get; private set; }
    public Guid ParticipanteId { get; private set; }

    private ParticipanteJogo() { }

    public ParticipanteJogo(Guid jogoId, Guid participanteId)
    {
        JogoId = jogoId;
        ParticipanteId = participanteId;
    }
}
```

### Application: `IParticipanteJogoRepository` (novo)

```csharp
public interface IParticipanteJogoRepository
{
    Task<List<Guid>> GetParticipanteIdsAsync(Guid jogoId);
    Task<bool> ExistsAsync(Guid jogoId, Guid participanteId);
    Task AddAsync(ParticipanteJogo item);
    void Remove(ParticipanteJogo item);
    Task<ParticipanteJogo?> GetAsync(Guid jogoId, Guid participanteId);
    Task SaveChangesAsync();
}
```

### Application: DTOs (novos, em `AlocacaoDtos.cs` ou arquivo próprio)

```csharp
public record ConvocadoResponse(Guid ParticipanteId, string Nome, Rota Rota, Guid? GrupoId, bool Pago);
public record ConvocarParticipantesRequest(List<Guid> ParticipanteIds);
```

### Application: `ConvocacaoService` (novo)

Dependências: `IJogoRepository`, `IParticipanteRepository`, `IPagamentoRepository`, `IParticipanteJogoRepository`.

```csharp
Task<List<ConvocadoResponse>?> ListarAsync(Guid jogoId);
Task<List<ConvocadoResponse>?> AdicionarAsync(Guid jogoId, List<Guid> participanteIds);
Task<bool?> RemoverAsync(Guid jogoId, Guid participanteId);
```

**Ordem exata:**

- `ListarAsync`: jogo inexistente → `null`; `ids = GetParticipanteIdsAsync`; participantes por `GetByIdsAsync`;
  pagamentos do jogo → `pago` por participante; ordena por `Nome` com
  `StringComparer.Create(CultureInfo.GetCultureInfo("pt-BR"), ignoreCase: true)` (pt-BR, ignorando caixa).
- `AdicionarAsync`: jogo inexistente → `null`; `ids` distintos, vazio → `DomainException("Informe ao menos um participante.")`;
  todos existem em `GetByIdsAsync` senão `DomainException("Participante não encontrado.")`; para cada id sem
  vínculo, `AddAsync`; `SaveChangesAsync`; retorna `ListarAsync`.
- `RemoverAsync`: jogo inexistente → `null`; vínculo inexistente → `false` (404);
  `pagamento = _pagamentos.GetByParticipanteJogoAsync`; se `pagamento?.Pago == true` →
  `DomainException("Não é possível remover um participante que já pagou.")`; remove vínculo;
  se `pagamento is not null` → `_pagamentos.Remove(pagamento)`; salva; `true`.

### Application: `PagamentoService`

- Nova dependência `IParticipanteJogoRepository`.
- `MarcarPagoAsync`: depois de validar jogo e participante, se `!await _convocados.ExistsAsync(jogoId, participanteId)`
  → `DomainException("Participante não está convocado para este jogo.")`.
- `DesmarcarPagoAsync` e `ListarPorJogoAsync` inalterados no contrato.

### Application: `AlocacaoService`

- Nova dependência `IParticipanteJogoRepository`.
- `ConstruirUnidadesAsync(Guid jogoId)`:

```
convocados = (await _convocados.GetParticipanteIdsAsync(jogoId)).ToHashSet();
grupos = await _grupos.GetAllAsync();
participantes = await _participantes.GetAllAsync();

unidades = grupos
    .Select(g => new UnidadeAlocacao(g.Id,
        g.Participantes.Where(p => convocados.Contains(p.Id)).Select(p => p.Id).ToList(),
        g.Rota))
    .Where(u => u.Tamanho > 0)
    .ToList();

unidades.AddRange(participantes
    .Where(p => p.GrupoId is null && convocados.Contains(p.Id))
    .Select(p => new UnidadeAlocacao(null, new[] { p.Id }, p.Rota)));
```

- `AlocarJogoAsync`, `ObterAsync` e `ObterResumoAsync` passam `jogoId` para `ConstruirUnidadesAsync`.
- Nada mais muda: confirmação continua por "todos pagos", pendentes por rota.

### Infrastructure: configuração e migration

**`ParticipanteJogoConfiguration` (novo):**

```csharp
builder.ToTable("ParticipantesJogo");
builder.HasKey(x => new { x.JogoId, x.ParticipanteId });
builder.HasOne<Jogo>().WithMany().HasForeignKey(x => x.JogoId).OnDelete(DeleteBehavior.Cascade);
builder.HasOne<Participante>().WithMany().HasForeignKey(x => x.ParticipanteId).OnDelete(DeleteBehavior.Cascade);
```

**Repositório:** `ParticipanteJogoRepository` com as consultas do design; `AddAsync` usa
`_context.Set<ParticipanteJogo>().Add(...)` (estado `Added` explícito — ver L6).

**Migration `AddConvocacaoJogo`:**

```sql
CREATE TABLE "ParticipantesJogo" (
    "JogoId" uuid NOT NULL,
    "ParticipanteId" uuid NOT NULL,
    CONSTRAINT "PK_ParticipantesJogo" PRIMARY KEY ("JogoId", "ParticipanteId"),
    CONSTRAINT "FK_ParticipantesJogo_Jogos_JogoId" FOREIGN KEY ("JogoId") REFERENCES "Jogos" ("Id") ON DELETE CASCADE,
    CONSTRAINT "FK_ParticipantesJogo_Participantes_ParticipanteId" FOREIGN KEY ("ParticipanteId") REFERENCES "Participantes" ("Id") ON DELETE CASCADE
);
CREATE INDEX "IX_ParticipantesJogo_ParticipanteId" ON "ParticipantesJogo" ("ParticipanteId");

-- backfill a partir do que já existe
INSERT INTO "ParticipantesJogo" ("JogoId", "ParticipanteId")
SELECT "JogoId", "ParticipanteId" FROM "Pagamentos"
ON CONFLICT DO NOTHING;
```

**Down:** `DROP TABLE "ParticipantesJogo";`.

Gerar com `dotnet ef migrations add AddConvocacaoJogo ...` e substituir o corpo por este SQL.

### API: `JogoParticipantesController` (novo)

`[Route("api/jogos/{jogoId}/participantes")]`, `[Authorize]`.

| Método | Rota | Corpo | Resposta |
|---|---|---|---|
| GET | `` | — | 200 `ConvocadoResponse[]` / 404 |
| POST | `` | `{ participanteIds }` | 200 `ConvocadoResponse[]` / 404 |
| DELETE | `/{participanteId}` | — | 204 / 404 |

### Frontend: `types/index.ts`

```ts
export interface Convocado { participanteId: string; nome: string; rota: Rota; grupoId: string | null; pago: boolean; }
export interface ConvocarParticipantesRequest { participanteIds: string[]; }
```

### Frontend: `JogosPage`

- Remove `editandoId`/`editar()`/`PUT`; criação inline permanece; `Excluir` com `window.confirm`.
- Ações: `Participantes` → `/jogos/{id}/participantes`, `Ver vans` → `/jogos/{id}/vans`,
  `Editar` → `/jogos/{id}`.

### Frontend: `JogoFormPage` (novo)

- `GET /api/jogos/{id}`, campos código/adversário/data/saída/embarque, `PUT`, volta para `/jogos`.
- 404 → `Registro não encontrado.`

### Frontend: `JogoParticipantesPage` (novo)

- Carrega `GET /api/jogos/{id}`, `GET /api/participantes`, `GET /api/grupos`, `GET /api/jogos/{id}/participantes`.
- Tabela com checkbox por pessoa (`checked = convocado`), `Nome`, `Rota`, `Grupo`, `Pago`, selo `Parcial (N/M)`.
- `N` = convocados do grupo (helper compartilhado `contarConvocadosPorGrupo`), `M` = `grupo.participantes.length`;
  selo só quando `0 < N < M`.
- `alternar(participante)`: se convocado → `DELETE`; senão → `POST { participanteIds: [id] }`; recarrega convocados.
- Erro de remoção de pago exibido no aviso da página.
- Cabeçalho: `BOTFLA26 — Flamengo`, `N convocados`, link `Voltar`.

### Frontend: `lib/convocacao.ts` (novo)

- `contarConvocadosPorGrupo(convocados): Map<string, number>` — quantos convocados cada grupo tem no jogo.
- Consumido por `JogoParticipantesPage` (selo `Parcial (N/M)`) e `AlocacaoPage` (aviso de grupo parcial).

### Frontend: `JogoVansPage` (novo)

- Carrega jogo, alocação, resumo, participantes e grupos.
- Render somente leitura: por rota, `mensagem`; colunas com `Van N · x/15` e nomes numerados, `Spin · x/6`;
  bloco `Não alocados` (escalados + pendentes).
- Sem drag, sem selects; botão `Editar alocação` → `/alocacao`.

### Frontend: `AlocacaoPage` (editar)

- Carrega, junto de `obterAlocacao(id)` e `obterResumo(id)`, `obterConvocados(id)` (FR-003).
- `gruposParciais` (memo): para cada grupo com `0 < N < M` convocados, guarda `{ id, rota, nome, convocados, total }`,
  onde `N = contarConvocadosPorGrupo(convocados).get(grupo.id)` e `M = grupo.participantes.length`.
- Em cada cartão de rota, antes das vans/spin, renderiza um `<p className="aviso">`
  `Grupo {nome} tem {N} de {M} convocados` para os `gruposParciais` daquela rota.
- Nenhuma mutação nova: o restante da tela continua igual ao Spec 120.

### Frontend: `PagamentosPage`

- Troca `GET /api/participantes` por `GET /api/jogos/{id}/participantes`.
- Tabela usa `convocados`; status vem de `pagamentoDe(participanteId)?.pago ?? convocado.pago`.
- Vazio → `Nenhum participante convocado para este jogo.`

## Testing Strategy

| # | Comando | Resultado esperado |
|---|---|---|
| 1 | `dotnet build backend/CaronaAlvinegra.sln` | 0 erros |
| 2 | `dotnet test backend/CaronaAlvinegra.sln` | 0 falhas |
| 3 | `docker compose up -d --build` | migration aplicada; `/health` 200 |
| 4 | `GET /api/jogos/{id}/participantes` | 18 convocados (backfill) |
| 5 | `POST /api/jogos/{id}/pagamentos/{id}/marcar-pago` de não convocado | 400 |
| 6 | `DELETE` de convocado pago | 400 |
| 7 | `POST /alocar` | aloca apenas convocados |
| 8 | `npm run build` | exit 0 |
