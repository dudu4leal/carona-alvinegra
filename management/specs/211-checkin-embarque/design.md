# Spec 211: Check-in de embarque — modo dia do jogo — Design

## Design Approach

Espelhar o fluxo de **pagamento** (Spec 60) para a persistência — entidade + configuração EF + repositório + serviço + controller com endpoints por `(jogoId, participanteId)` — e a página `JogoVansPage` (Spec 140) para a renderização por van/spin, numa **tela dedicada** (`DiaDoJogoPage`, rota `/dia-do-jogo`).

O check-in é **binário com horário** (`embarcou` + `horarioCheckin` em UTC). A operação de marcar é **idempotente**: marcar duas vezes mantém o `horarioCheckin` da primeira vez — condição necessária para a fila offline da Spec 212 reenviar o mesmo comando sem perder o horário original.

```
Domain      CheckinEmbarque (entidade)
Application ICheckinEmbarqueRepository · CheckinService · CheckinResponse
Infra       CheckinEmbarqueConfiguration · CheckinEmbarqueRepository · migration AddCheckinEmbarque
API         CheckinsController (api/jogos/{jogoId}/checkins)
Frontend    types.Checkin · client.{obterCheckins,embarcar,desembarcar}
            DiaDoJogoPage (nova rota) · Layout (nav) · Icone ('embarque') · index.css
```

## Architecture Decisions

- **ADR-001 (DDD tático):** a entidade e a regra de idempotência ficam no Domain; o caso de uso (`CheckinService`) na Application; EF Core e repositório na Infrastructure; o controller só traduz HTTP.
- **ADR-004 (JWT):** `CheckinsController` usa `[Authorize]` (além do `RequireAuthorization` global de `Program.cs`).
- **Espelha `Pagamento`:** mesma chave lógica `(ParticipanteId, JogoId)` com índice único, mesmas FKs em cascade, mesmo formato de serviço/controller. Não é reutilizado o `Pagamento` em si (semânticas distintas).
- **Invariante "só convocado tem check-in":** validado no `CheckinService` via `IParticipanteJogoRepository.ExistsAsync` (exatamente como `PagamentoService.MarcarPagoAsync` faz).
- **Convocação removida → check-in removido:** `ConvocacaoService.RemoverAsync` passa a remover o `CheckinEmbarque` do par, como já faz com o `Pagamento`.
- **Sem otimismo no frontend:** o estado local de check-ins só muda com a resposta da API; erro preserva o estado anterior. Isso evita divergência entre tela e banco e prepara a 212 (onde o estado local terá fila própria).

## Component: `CheckinEmbarque` (Domain)

**File:** `backend/src/CaronaAlvinegra.Domain/Entities/CheckinEmbarque.cs`

```csharp
namespace CaronaAlvinegra.Domain.Entities;

public class CheckinEmbarque
{
    public Guid Id { get; private set; }
    public Guid ParticipanteId { get; private set; }
    public Guid JogoId { get; private set; }
    public bool Embarcou { get; private set; }
    public DateTime? HorarioCheckin { get; private set; }

    private CheckinEmbarque() { }

    public CheckinEmbarque(Guid participanteId, Guid jogoId, DateTime horarioCheckin)
    {
        Id = Guid.NewGuid();
        ParticipanteId = participanteId;
        JogoId = jogoId;
        Embarcou = true;
        HorarioCheckin = horarioCheckin;
    }

    public void Embarcar(DateTime horarioCheckin)
    {
        if (Embarcou)
            return;

        Embarcou = true;
        HorarioCheckin = horarioCheckin;
    }

    public void Desembarcar()
    {
        Embarcou = false;
        HorarioCheckin = null;
    }
}
```

Regras:
- Construtor cria no estado **embarcado** com o horário informado.
- `Embarcar` é idempotente e **preserva** `HorarioCheckin` quando já está embarcado.
- `Desembarcar` volta ao estado inicial (`Embarcou = false`, `HorarioCheckin = null`).

## Component: `CheckinEmbarqueConfiguration` (Infrastructure)

**File:** `backend/src/CaronaAlvinegra.Infrastructure/Data/Configurations/CheckinEmbarqueConfiguration.cs`

```csharp
using CaronaAlvinegra.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CaronaAlvinegra.Infrastructure.Data.Configurations;

public class CheckinEmbarqueConfiguration : IEntityTypeConfiguration<CheckinEmbarque>
{
    public void Configure(EntityTypeBuilder<CheckinEmbarque> builder)
    {
        builder.ToTable("CheckinsEmbarque");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.ParticipanteId).IsRequired();
        builder.Property(c => c.JogoId).IsRequired();
        builder.Property(c => c.Embarcou).IsRequired();

        builder.HasOne<Participante>()
            .WithMany()
            .HasForeignKey(c => c.ParticipanteId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne<Jogo>()
            .WithMany()
            .HasForeignKey(c => c.JogoId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(c => new { c.ParticipanteId, c.JogoId }).IsUnique();
    }
}
```

**`ApplicationDbContext`:** adicionar `public DbSet<CheckinEmbarque> CheckinsEmbarque => Set<CheckinEmbarque>();` junto aos demais `DbSet`.

**Migração:** gerar com o comando padrão do projeto (com o workaround do L1 no Windows):

```bash
env 'PROGRAMFILES(X86)=C:\Program Files (x86)' 'PROGRAMFILES=C:\Program Files' \
    'PROGRAMDATA=C:\ProgramData' "APPDATA=$HOME/AppData/Roaming" \
    "LOCALAPPDATA=$HOME/AppData/Local" MSBUILDDISABLENODEREUSE=1 \
    dotnet ef migrations add AddCheckinEmbarque \
      --project backend/src/CaronaAlvinegra.Infrastructure \
      --startup-project backend/src/CaronaAlvinegra.Api
```

`Up` resultante (esperado): `CreateTable("CheckinsEmbarque")` com `Id` (`uuid`, PK), `ParticipanteId` (`uuid`, FK → `Participantes`, cascade), `JogoId` (`uuid`, FK → `Jogos`, cascade), `Embarcou` (`boolean`), `HorarioCheckin` (`timestamp with time zone`, `nullable: true`) e `CreateIndex` único `IX_CheckinsEmbarque_ParticipanteId_JogoId`.

`Down`: `DropTable("CheckinsEmbarque")`.

## Component: `ICheckinEmbarqueRepository` / `CheckinEmbarqueRepository`

**Interfaces file:** `backend/src/CaronaAlvinegra.Application/Interfaces/ICheckinEmbarqueRepository.cs`

```csharp
using CaronaAlvinegra.Domain.Entities;

namespace CaronaAlvinegra.Application.Interfaces;

public interface ICheckinEmbarqueRepository
{
    Task<CheckinEmbarque?> GetByParticipanteJogoAsync(Guid participanteId, Guid jogoId);
    Task<List<CheckinEmbarque>> GetByJogoAsync(Guid jogoId);
    Task AddAsync(CheckinEmbarque checkin);
    void Update(CheckinEmbarque checkin);
    void Remove(CheckinEmbarque checkin);
    Task SaveChangesAsync();
}
```

**Implementação:** `backend/src/CaronaAlvinegra.Infrastructure/Repositories/CheckinEmbarqueRepository.cs` — cópia estrutural de `PagamentoRepository`, trocando o `DbSet` por `_context.CheckinsEmbarque` e o filtro por `c.ParticipanteId == participanteId && c.JogoId == jogoId` / `c.JogoId == jogoId`.

## Component: `CheckinResponse` (DTO)

**File:** `backend/src/CaronaAlvinegra.Application/Dtos/CheckinDtos.cs`

```csharp
namespace CaronaAlvinegra.Application.Dtos;

public record CheckinResponse(
    Guid ParticipanteId,
    Guid JogoId,
    bool Embarcou,
    DateTime? HorarioCheckin);
```

## Component: `CheckinService` (Application)

**File:** `backend/src/CaronaAlvinegra.Application/Services/CheckinService.cs`

**Dependências (nesta ordem):** `ICheckinEmbarqueRepository`, `IJogoRepository`, `IParticipanteRepository`, `IParticipanteJogoRepository`.

```csharp
using CaronaAlvinegra.Application.Dtos;
using CaronaAlvinegra.Application.Interfaces;
using CaronaAlvinegra.Domain.Entities;
using CaronaAlvinegra.Domain.Exceptions;

namespace CaronaAlvinegra.Application.Services;

public class CheckinService
{
    private readonly ICheckinEmbarqueRepository _checkins;
    private readonly IJogoRepository _jogos;
    private readonly IParticipanteRepository _participantes;
    private readonly IParticipanteJogoRepository _convocacoes;

    public CheckinService(
        ICheckinEmbarqueRepository checkins,
        IJogoRepository jogos,
        IParticipanteRepository participantes,
        IParticipanteJogoRepository convocacoes)
    {
        _checkins = checkins;
        _jogos = jogos;
        _participantes = participantes;
        _convocacoes = convocacoes;
    }

    public async Task<List<CheckinResponse>?> ListarAsync(Guid jogoId)
    {
        if (await _jogos.GetByIdAsync(jogoId) is null)
            return null;

        var checkins = await _checkins.GetByJogoAsync(jogoId);

        return checkins
            .OrderBy(c => c.ParticipanteId)
            .Select(ParaResponse)
            .ToList();
    }

    public async Task<CheckinResponse?> MarcarEmbarqueAsync(Guid jogoId, Guid participanteId)
    {
        if (await _jogos.GetByIdAsync(jogoId) is null)
            return null;

        if (await _participantes.GetByIdAsync(participanteId) is null)
            return null;

        if (!await _convocacoes.ExistsAsync(jogoId, participanteId))
            throw new DomainException("Participante não está convocado para este jogo.");

        var checkin = await _checkins.GetByParticipanteJogoAsync(participanteId, jogoId);
        var agora = DateTime.UtcNow;

        if (checkin is null)
        {
            checkin = new CheckinEmbarque(participanteId, jogoId, agora);
            await _checkins.AddAsync(checkin);
        }
        else
        {
            checkin.Embarcar(agora);
            _checkins.Update(checkin);
        }

        await _checkins.SaveChangesAsync();

        return ParaResponse(checkin);
    }

    public async Task<CheckinResponse?> DesmarcarEmbarqueAsync(Guid jogoId, Guid participanteId)
    {
        if (await _jogos.GetByIdAsync(jogoId) is null)
            return null;

        if (await _participantes.GetByIdAsync(participanteId) is null)
            return null;

        var checkin = await _checkins.GetByParticipanteJogoAsync(participanteId, jogoId);

        if (checkin is null)
            return new CheckinResponse(participanteId, jogoId, false, null);

        checkin.Desembarcar();
        _checkins.Update(checkin);
        await _checkins.SaveChangesAsync();

        return ParaResponse(checkin);
    }

    private static CheckinResponse ParaResponse(CheckinEmbarque checkin) =>
        new(checkin.ParticipanteId, checkin.JogoId, checkin.Embarcou, checkin.HorarioCheckin);
}
```

**Erros:** apenas `DomainException` (→ 400 via `DomainExceptionMiddleware`); `null` significa "não encontrado" (→ 404 no controller).

## Component: `CheckinsController` (API)

**File:** `backend/src/CaronaAlvinegra.Api/Controllers/CheckinsController.cs`

```csharp
using CaronaAlvinegra.Application.Dtos;
using CaronaAlvinegra.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CaronaAlvinegra.Api.Controllers;

[ApiController]
[Route("api/jogos/{jogoId}/checkins")]
[Authorize]
public class CheckinsController : ControllerBase
{
    private readonly CheckinService _service;

    public CheckinsController(CheckinService service)
    {
        _service = service;
    }

    [HttpGet]
    public async Task<ActionResult<List<CheckinResponse>>> Listar(Guid jogoId)
    {
        var resultado = await _service.ListarAsync(jogoId);
        return resultado is null ? NotFound() : Ok(resultado);
    }

    [HttpPost("{participanteId}/embarcar")]
    public async Task<ActionResult<CheckinResponse>> Embarcar(Guid jogoId, Guid participanteId)
    {
        var resultado = await _service.MarcarEmbarqueAsync(jogoId, participanteId);
        return resultado is null ? NotFound() : Ok(resultado);
    }

    [HttpPost("{participanteId}/desembarcar")]
    public async Task<ActionResult<CheckinResponse>> Desembarcar(Guid jogoId, Guid participanteId)
    {
        var resultado = await _service.DesmarcarEmbarqueAsync(jogoId, participanteId);
        return resultado is null ? NotFound() : Ok(resultado);
    }
}
```

**DI (`Program.cs`), junto aos demais registros de repositório/serviço:**

```csharp
builder.Services.AddScoped<ICheckinEmbarqueRepository, CheckinEmbarqueRepository>();
builder.Services.AddScoped<CheckinService>();
```

## Component: `ConvocacaoService` (alteração)

**File:** `backend/src/CaronaAlvinegra.Application/Services/ConvocacaoService.cs`

1. Construtor ganha o último parâmetro `ICheckinEmbarqueRepository checkins` (campo `_checkins`).
2. Em `RemoverAsync`, logo após o bloco que remove o pagamento e **antes** de `await _convocacoes.SaveChangesAsync();`:

```csharp
var checkin = await _checkins.GetByParticipanteJogoAsync(participanteId, jogoId);

if (checkin is not null)
    _checkins.Remove(checkin);
```

O restante do método (validação de "já pagou", retornos `null`/`false`/`true`) não muda.

## Frontend

### `frontend/src/types/index.ts`

```ts
export interface Checkin {
  participanteId: string;
  jogoId: string;
  embarcou: boolean;
  horarioCheckin: string | null;
}
```

### `frontend/src/api/client.ts`

```ts
export function obterCheckins(jogoId: string): Promise<Checkin[]> {
  return api
    .get<Checkin[]>(`/api/jogos/${jogoId}/checkins`)
    .then((response) => response.data);
}

export function embarcar(jogoId: string, participanteId: string): Promise<Checkin> {
  return api
    .post<Checkin>(`/api/jogos/${jogoId}/checkins/${participanteId}/embarcar`)
    .then((response) => response.data);
}

export function desembarcar(jogoId: string, participanteId: string): Promise<Checkin> {
  return api
    .post<Checkin>(`/api/jogos/${jogoId}/checkins/${participanteId}/desembarcar`)
    .then((response) => response.data);
}
```

### `frontend/src/components/Icone.tsx`

Adicionar `'embarque'` ao union `NomeIcone` e ao mapa `CAMINHOS`:

```ts
embarque: 'M9 11l3 3L22 4M21 12v7a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h11',
```

### `frontend/src/components/Layout.tsx`

Adicionar como **último** item de `NAVEGACAO`:

```ts
{ para: '/dia-do-jogo', label: 'Dia do jogo', icone: 'embarque' },
```

### `frontend/src/App.tsx`

Importar `DiaDoJogoPage` e registrar, dentro da rota protegida com `Layout`, depois de `/lista`:

```tsx
<Route path="/dia-do-jogo" element={<DiaDoJogoPage />} />
```

### `frontend/src/pages/DiaDoJogoPage.tsx` (novo)

**Imports:**

```tsx
import { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import {
  api,
  apiErrorMessage,
  desembarcar,
  embarcar,
  obterAlocacao,
  obterCheckins,
} from '../api/client';
import CabecalhoPagina from '../components/CabecalhoPagina';
import Icone from '../components/Icone';
import type { Alocacao, Checkin, Jogo, Participante, Rota } from '../types';

const ROTAS: Rota[] = ['Quitandinha', 'Bingen'];
```

**Estado:**

- `jogos: Jogo[]` (inicia `[]`), `jogoId: string` (inicia `''`)
- `alocacoes: Alocacao[]` (inicia `[]`), `participantes: Participante[]` (inicia `[]`)
- `checkins: Record<string, Checkin>` (inicia `{}`) — chave = `participanteId`
- `erro: string` (inicia `''`), `carregando: boolean` (inicia `true` — carga da lista de jogos)
- `carregandoJogo: boolean` (inicia `false`)
- `salvandoId: string | null` (inicia `null`)
- `jogoAtualRef = useRef('')` — guarda contra resposta atrasada

**Derivados:**

- `ocupado = salvandoId !== null`
- `participantePorId = useMemo(() => new Map(participantes.map(p => [p.id, p])), [participantes])`
- `rotas = ROTAS.filter(rota => alocacoes.some(a => a.rota === rota))` com `const ROTAS: Rota[] = ['Quitandinha', 'Bingen']`
- `jogoSelecionado = jogos.find(j => j.id === jogoId) ?? null`

**Funções:**

- `nome(participanteId)` → `participantePorId.get(participanteId)?.nome ?? '(participante removido)'`
- `embarcados(participanteIds)` → `participanteIds.filter(id => checkins[id]?.embarcou === true).length`
- `carregarJogos = useCallback(async () => { ... }, [])` (mesmo padrão de `ListaPage`): `api.get<Jogo[]>('/api/jogos')` → `setJogos(data)`; em erro `setErro(apiErrorMessage(error))`; `finally setCarregando(false)`.
- `carregarJogo(alvo)`:
  1. se `!alvo` retorna; `jogoAtualRef.current = alvo`; `setCarregandoJogo(true)`; `setErro('')`;
  2. `Promise.all([obterAlocacao(alvo), api.get<Participante[]>('/api/participantes'), obterCheckins(alvo)])`;
  3. se `jogoAtualRef.current !== alvo` → descarta (não aplica estados);
  4. senão `setAlocacoes(alocacoesRes)`, `setParticipantes(participantesRes.data)`, `setCheckins(Object.fromEntries(checkinsRes.map(c => [c.participanteId, c])))`;
  5. `catch` → se mesmo jogo, `setErro(apiErrorMessage(error))`;
  6. `finally` → `setCarregandoJogo(false)`.
- `selecionarJogo(valor)` (onChange do select): `setJogoId(valor)`; `setAlocacoes([])`; `setCheckins({})`; `setErro('')`; `jogoAtualRef.current = valor`; se `valor` → `await carregarJogo(valor)`.
- `alternar(participanteId)`:
  1. `const alvo = jogoId;` se `!alvo || ocupado` retorna;
  2. `const embarcado = checkins[participanteId]?.embarcou === true;`
  3. `setSalvandoId(participanteId)`;
  4. `const resposta = embarcado ? await desembarcar(alvo, participanteId) : await embarcar(alvo, participanteId);`
  5. se `jogoAtualRef.current === alvo` → `setCheckins(atual => ({ ...atual, [participanteId]: resposta }))` e `setErro('')`;
  6. `catch` → se mesmo jogo, `setErro(apiErrorMessage(error))`;
  7. `finally setSalvandoId(null)`.

**Efeitos:**

- `useEffect(() => { void carregarJogos(); }, [carregarJogos]);` — carga inicial da lista de jogos.

**Renderização:**

```tsx
<section>
  <CabecalhoPagina titulo="Dia do jogo" subtitulo="Marque quem embarcou em cada van." />

  {erro && <p className="erro">{erro}</p>}

  <div className="formulario">
    <label>
      Jogo
      <select
        value={jogoId}
        disabled={ocupado}
        onChange={(event) => void selecionarJogo(event.target.value)}
      >
        <option value="">Selecione…</option>
        {jogos.map((jogo) => (
          <option key={jogo.id} value={jogo.id}>
            {jogo.competicaoCodigo} — {jogo.adversario}
          </option>
        ))}
      </select>
    </label>

    <button
      type="button"
      onClick={() => void carregarJogo(jogoId)}
      disabled={!jogoId || carregandoJogo || ocupado}
    >
      {carregandoJogo ? 'Atualizando…' : 'Atualizar'}
    </button>
  </div>

  {jogoSelecionado && (
    <p>
      <strong>{jogoSelecionado.competicaoCodigo} — {jogoSelecionado.adversario}</strong>
      {' · '}Saída {jogoSelecionado.horarioSaida.slice(0, 5)}
      {' · '}Embarque: {jogoSelecionado.pontoEmbarque}
    </p>
  )}

  {carregando ? (
    <p className="carregando">Carregando…</p>
  ) : !jogoId ? (
    <p className="vazio">Selecione um jogo para começar.</p>
  ) : carregandoJogo ? (
    <p className="carregando">Carregando…</p>
  ) : rotas.length === 0 ? (
    <p className="vazio">Nenhuma van ou spin. Rode a alocação.</p>
  ) : (
    rotas.map((rota) => { /* ver abaixo */ })
  )}
</section>
```

Para cada `rota`, com `const alocacao = alocacoes.find((a) => a.rota === rota)!`:

```tsx
<article key={rota} className="cartao">
  <h2>Rota {rota}</h2>

  {alocacao.vans.map((van, indice) => (
    <div key={van.id} className="bloco">
      <h3>
        Van {indice + 1} · {embarcados(van.participanteIds)}/{van.ocupacao} embarcados
      </h3>
      <ul className="embarque-lista">
        {van.participanteIds.map((participanteId) => (
          <li key={participanteId}>
            {renderPessoa(participanteId, participanteId === van.responsavelId)}
          </li>
        ))}
      </ul>
    </div>
  ))}

  {alocacao.spin && (
    <div className="bloco">
      <h3>
        Spin · {embarcados(alocacao.spin.participanteIds)}/{alocacao.spin.ocupacao} embarcados
      </h3>
      <ul className="embarque-lista">
        {alocacao.spin.participanteIds.map((participanteId) => (
          <li key={participanteId}>{renderPessoa(participanteId, false)}</li>
        ))}
      </ul>
    </div>
  )}
</article>
```

`renderPessoa(participanteId, responsavel)`:

```tsx
function renderPessoa(participanteId: string, responsavel: boolean) {
  const checkin = checkins[participanteId];
  const embarcado = checkin?.embarcou === true;
  const horario = checkin?.horarioCheckin
    ? new Date(checkin.horarioCheckin).toLocaleTimeString('pt-BR', {
        hour: '2-digit',
        minute: '2-digit',
      })
    : '';

  return (
    <button
      type="button"
      className={embarcado ? 'embarque-pessoa embarcado' : 'embarque-pessoa'}
      aria-pressed={embarcado}
      disabled={ocupado}
      onClick={() => void alternar(participanteId)}
    >
      <span className="embarque-nome">
        {nome(participanteId)}
        {responsavel ? ' (Resp)' : ''}
      </span>
      <span className="embarque-marca">
        {embarcado ? (
          <>
            <Icone nome="embarque" tamanho={16} /> Embarcou {horario}
          </>
        ) : (
          'Embarcar'
        )}
      </span>
    </button>
  );
}
```

### CSS — `frontend/src/index.css`

Nova seção `/* ---------- Dia do jogo ---------- */` inserida **antes** de `/* ---------- Responsivo ---------- */`:

```css
.embarque-lista {
  list-style: none;
  margin: 0;
  padding: 0;
  display: flex;
  flex-direction: column;
  gap: 0.5rem;
}

.embarque-pessoa {
  display: flex;
  width: 100%;
  align-items: center;
  justify-content: space-between;
  gap: 0.75rem;
  min-height: 48px;
  padding: 0.65rem 0.85rem;
  border: 1px solid var(--line);
  border-radius: var(--raio);
  background: var(--surface);
  color: inherit;
  font: inherit;
  text-align: left;
  cursor: pointer;
}

.embarque-pessoa:hover:not(:disabled) {
  background: var(--realce-hover);
  border-color: var(--line-strong);
}

.embarque-pessoa:disabled {
  opacity: 0.6;
  cursor: default;
}

.embarque-pessoa.embarcado {
  background: var(--success-soft);
  border-color: var(--linha-sucesso);
}

.embarque-nome {
  font-weight: 600;
}

.embarque-marca {
  display: inline-flex;
  align-items: center;
  gap: 0.35rem;
  font-size: 0.8rem;
  color: var(--ink-muted);
  white-space: nowrap;
}

.embarque-pessoa.embarcado .embarque-marca {
  color: var(--sucesso-texto);
}
```

## Data Flow

**Carregar a tela:**
1. `GET /api/jogos` → `jogos` → `<select>` de Jogo.
2. Usuário escolhe um jogo → `jogoAtualRef.current = jogoId` → em paralelo: `GET /api/jogos/{id}/alocacao` (vans/spins por rota), `GET /api/participantes` (nomes) e `GET /api/jogos/{id}/checkins` (estado atual).
3. Estado local `checkins` (mapa `participanteId → Checkin`) alimenta a contagem `X/Y` de cada veículo e o rótulo de cada pessoa.

**Marcar/desmarcar:**
1. Toque em uma pessoa → `POST .../embarcar` (ou `.../desembarcar`).
2. Backend: valida jogo/participante (404), valida convocação (400), cria/atualiza `CheckinEmbarque`, `SaveChangesAsync`, devolve `CheckinResponse`.
3. Frontend substitui a entrada do `participanteId` no mapa `checkins` → a contagem do veículo e o rótulo mudam na hora; em erro, `erro` é exibido e o mapa não muda.

**Remover convocação (`DELETE /api/jogos/{id}/participantes/{participanteId}`):**
`ConvocacaoService.RemoverAsync` remove a convocação, o pagamento e o check-in do par antes de `SaveChangesAsync`.

## Data Structures

**Tabela `CheckinsEmbarque`:**

| Coluna | Tipo | Nulo | Restrição |
|---|---|---|---|
| `Id` | `uuid` | não | PK |
| `ParticipanteId` | `uuid` | não | FK → `Participantes.Id`, cascade |
| `JogoId` | `uuid` | não | FK → `Jogos.Id`, cascade |
| `Embarcou` | `boolean` | não | — |
| `HorarioCheckin` | `timestamp with time zone` | sim | UTC (Kind `Utc`) |

Índice único: `IX_CheckinsEmbarque_ParticipanteId_JogoId` em `(ParticipanteId, JogoId)`.

**`CheckinResponse` (JSON camelCase):**

```json
{ "participanteId": "guid", "jogoId": "guid", "embarcou": true, "horarioCheckin": "2026-12-14T21:32:10.123Z" }
```

## File / Module Layout

**Novos (backend):**
- `backend/src/CaronaAlvinegra.Domain/Entities/CheckinEmbarque.cs`
- `backend/src/CaronaAlvinegra.Infrastructure/Data/Configurations/CheckinEmbarqueConfiguration.cs`
- `backend/src/CaronaAlvinegra.Infrastructure/Repositories/CheckinEmbarqueRepository.cs`
- `backend/src/CaronaAlvinegra.Application/Interfaces/ICheckinEmbarqueRepository.cs`
- `backend/src/CaronaAlvinegra.Application/Dtos/CheckinDtos.cs`
- `backend/src/CaronaAlvinegra.Application/Services/CheckinService.cs`
- `backend/src/CaronaAlvinegra.Api/Controllers/CheckinsController.cs`
- `backend/src/CaronaAlvinegra.Infrastructure/Migrations/<timestamp>_AddCheckinEmbarque.cs` (+ `.Designer.cs`)
- `backend/tests/CaronaAlvinegra.Domain.Tests/CheckinServiceTests.cs`
- `backend/tests/CaronaAlvinegra.Domain.Tests/CheckinEmbarqueTests.cs`

**Modificados (backend):**
- `backend/src/CaronaAlvinegra.Infrastructure/Data/ApplicationDbContext.cs`
- `backend/src/CaronaAlvinegra.Infrastructure/Migrations/ApplicationDbContextModelSnapshot.cs` (gerado)
- `backend/src/CaronaAlvinegra.Application/Services/ConvocacaoService.cs`
- `backend/src/CaronaAlvinegra.Api/Program.cs`
- `backend/tests/CaronaAlvinegra.Domain.Tests/TestFakes.cs`
- `backend/tests/CaronaAlvinegra.Domain.Tests/ConvocacaoServiceTests.cs`

**Novos (frontend):**
- `frontend/src/pages/DiaDoJogoPage.tsx`

**Modificados (frontend):**
- `frontend/src/types/index.ts`
- `frontend/src/api/client.ts`
- `frontend/src/components/Icone.tsx`
- `frontend/src/components/Layout.tsx`
- `frontend/src/App.tsx`
- `frontend/src/index.css`

**Documentação:**
- `management/roadmap.md`, `management/vision.md` (já atualizados no plan/new)

## Testing Strategy

**Fakes (`TestFakes.cs`):** novo `FakeCheckinEmbarqueRepository : ICheckinEmbarqueRepository` com `List<CheckinEmbarque> Checkins`, seguindo o padrão de `FakePagamentoRepository` (`GetByParticipanteJogoAsync`, `GetByJogoAsync`, `AddAsync` → `Checkins.Add`, `Update` no-op, `Remove` → `Checkins.Remove`, `SaveChangesAsync` → `Task.CompletedTask`).

| # | Arquivo | Teste | Espera |
|---|---|---|---|
| 1 | `CheckinEmbarqueTests` | `Construtor_CriaEmbarcadoComHorario` | `Embarcou == true`, `HorarioCheckin == horario` |
| 2 | `CheckinEmbarqueTests` | `Embarcar_QuandoJaEmbarcado_MantemHorarioOriginal` | `HorarioCheckin` inalterado |
| 3 | `CheckinEmbarqueTests` | `Desembarcar_LimpaStatusEHorario` | `Embarcou == false`, `HorarioCheckin == null` |
| 4 | `CheckinServiceTests` | `ListarAsync_JogoInexistente_RetornaNull` | `null` |
| 5 | `CheckinServiceTests` | `ListarAsync_RetornaCheckinsDoJogoOrdenadosPorParticipanteId` | ordem por `ParticipanteId` |
| 6 | `CheckinServiceTests` | `MarcarEmbarqueAsync_JogoInexistente_RetornaNull` | `null` |
| 7 | `CheckinServiceTests` | `MarcarEmbarqueAsync_ParticipanteInexistente_RetornaNull` | `null` |
| 8 | `CheckinServiceTests` | `MarcarEmbarqueAsync_NaoConvocado_LancaDomainException` | mensagem contém `não está convocado` |
| 9 | `CheckinServiceTests` | `MarcarEmbarqueAsync_CriaCheckinEmbarcado` | `Embarcou`, `HorarioCheckin` não nulo e `<= DateTime.UtcNow`, `Kind == Utc` |
| 10 | `CheckinServiceTests` | `MarcarEmbarqueAsync_Repetido_MantemHorarioOriginal` | mesmo `HorarioCheckin` da 1ª chamada |
| 11 | `CheckinServiceTests` | `DesmarcarEmbarqueAsync_JogoInexistente_RetornaNull` | `null` |
| 12 | `CheckinServiceTests` | `DesmarcarEmbarqueAsync_SemRegistro_RetornaEmbarcouFalseSemGravar` | `Embarcou == false`, `HorarioCheckin == null`, `Checkins` vazio |
| 13 | `CheckinServiceTests` | `DesmarcarEmbarqueAsync_LimpaHorario` | `Embarcou == false`, `HorarioCheckin == null` |
| 14 | `ConvocacaoServiceTests` | `RemoverAsync_RemoveCheckinDoParticipante` | `Checkins` vazio após remover |
| 15 | `ConvocacaoServiceTests` | `RemoverAsync_SemCheckin_ContinuaRemovendo` | `true`, convocação e pagamento removidos |

`ConvocacaoServiceTests.CriarServico` passa a criar `FakeCheckinEmbarqueRepository`, repassá-lo ao `ConvocacaoService` e devolvê-lo como 6º item da tupla (o teste 14 precisa do fake para inspecionar `Checkins`). Essa atualização (fake + `CriarServico`) acontece na **Task 3**, junto da mudança do `ConvocacaoService`, porque o projeto de testes faz parte de `backend/CaronaAlvinegra.sln` e a solução precisa continuar compilando.

**Verificações de comando:**

| # | Comando | Espera |
|---|---|---|
| 16 | `dotnet build backend/CaronaAlvinegra.sln` | 0 erros |
| 17 | `dotnet test backend/tests/CaronaAlvinegra.Domain.Tests` | 0 falhas |
| 18 | `npx tsc --noEmit` em `frontend/` | exit 0 |
| 19 | `npm run build` em `frontend/` | exit 0 |
| 20 | `docker compose up -d --build` | `backend` e `frontend` sobem; migration aplicada no startup |
| 21 | E2E manual | login → menu `Dia do jogo` → escolher jogo → ver `Van 1 · 0/N embarcados` → tocar pessoa → `1/N` e rótulo `Embarcou HH:MM` → tocar de novo → `0/N` |

## Migration / Rollback

- **Migração:** aditiva — cria apenas a tabela `CheckinsEmbarque` e seu índice. Não altera tabelas existentes nem dados. Aplicada automaticamente no startup do backend (`db.Database.Migrate()`).
- **Rollback:** reverter o commit da spec e, se necessário, `dotnet ef database update <migração-anterior>` (ou `DROP TABLE "CheckinsEmbarque"`), pois não há dados de negócio pré-existentes nessa tabela.
