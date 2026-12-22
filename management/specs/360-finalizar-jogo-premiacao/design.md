# Spec 360: Finalizar o jogo (congelamento) e premiação do carona — Design

## Design Approach

O congelamento é um **estado no próprio `Jogo`** (`Finalizado` + `FinalizadoEm`), não um snapshot:
o domínio ganha `Finalizar(utc)` (idempotente) e `GarantirAberto()` (lança
`DomainException("Jogo finalizado. Não é possível alterar.")`), e **cada** serviço que escreve no
jogo chama `GarantirAberto()` logo depois de carregar o jogo. A leitura não muda. O painel
`Início` passa a ignorar jogos finalizados ao escolher o próximo jogo.

A premiação é **derivada**: nenhuma coluna de contador, nenhuma tabela de ranking, nenhuma rotina
de virada de ano. As partidas de um participante no ano `A` são um `COUNT` de `CheckinsEmbarque`
com `EmbarcouIda = true` cujo `Jogo` está `Finalizado` e tem `Data` no intervalo
`[A-01-01T00:00Z, (A+1)-01-01T00:00Z)`. O "reset anual" é o próprio filtro de ano — a divisão de
anos da tela `Premiação do Carona` dá o histórico de graça.

```
┌─ BACKEND ───────────────────────────────────────────────────────────────────────────┐
│ Domain: Jogo.Finalizado/FinalizadoEm · Finalizar(utc) · GarantirAberto()              │
│ Infra:  migration AddFinalizacaoJogo (2 colunas) · CheckinEmbarqueRepository           │
│         .ContarPartidasPorAnoAsync(ano) · JogoRepository.GetAnosComJogoFinalizado     │
│ App:    JogoService.FinalizarAsync · guards em Jogo/Convocacao/Pagamento/Checkin/      │
│         Alocacao · PainelService filtra !Finalizado · PremiacaoService (derivada)      │
│ API:    POST api/jogos/{id}/finalizar · GET api/premiacao?ano=YYYY                     │
└──────────────────────────────────────────────────────────────────────────────────────┘
                                    │ JSON
                                    ▼
┌─ FRONTEND ───────────────────────────────────────────────────────────────────────────┐
│ types: Jogo.finalizado/finalizadoEm · PremiacaoItem/PremiacaoResposta                 │
│ nav: Premiação (topo + "Mais" no mobile) · rota /premiacao                            │
│ PremiacaoPage: divisão de anos (chips) + busca + ranking (posição, nome, partidas)     │
│ Jogos: selo Finalizado + botão Finalizar · Dia do jogo: botão Finalizar jogo          │
│ Alocação/Convocação/Pagamentos/Dia do jogo/JogoForm: aviso + controles desabilitados   │
└──────────────────────────────────────────────────────────────────────────────────────┘
```

## Architecture Decisions

**DA-001 — Congelar é uma flag no `Jogo`, não um snapshot.** `Jogo.Finalizado` (bool) e
`Jogo.FinalizadoEm` (UTC nullable) com migração **aditiva** (legado fica `false`/`NULL`).
A alternativa (copiar o jogo inteiro para uma tabela imutável) contradiz o KISS e a regra da V11
(cadastros compartilhados renomeiam o passado e o futuro). Congelar = congelar **os vínculos**
(quem foi convocado, pagou, embarcou, em qual van).

**DA-002 — Finalização irreversível.** Só existe `Finalizar`; não existe `Reabrir`, nem endpoint,
nem método de domínio. `Finalizar` é **idempotente** (chamar duas vezes devolve `200` com o
`FinalizadoEm` original) para que duplo clique/repetição de rede não gere erro.

**DA-003 — A guarda mora no domínio e é chamada pelos serviços.** `Jogo.GarantirAberto()` é o
único lugar com a mensagem `"Jogo finalizado. Não é possível alterar."`; `Jogo.Atualizar` já a
chama e cada serviço de escrita chama logo após `await _jogos.GetByIdAsync(jogoId)`. É o menor
acoplamento possível sem espalhar `if (jogo.Finalizado)` com mensagens duplicadas (DRY) e cobre
também o copiloto/Biriba, que escreve pelos mesmos serviços.

**DA-004 — Leitura intacta.** Nenhum método de leitura (`ListarAsync`, `ObterAsync`,
`ObterResumoAsync`, lista oficial, pré-lista, PDF, painel, previsão, explicação) chama a guarda.
O jogo finalizado continua consultável e imprimível.

**DA-005 — Contagem derivada, sem contador nem reset.** As partidas do ano são uma consulta
(`CheckinsEmbarque` ⋈ `Jogos` com `EmbarcouIda && Finalizado && Data no intervalo do ano`). Assim
não existe estado a resetar, não há divergência possível entre contador e fatos, o histórico de
outros anos sai de graça (filtro por ano / divisão de anos), e o congelamento dá sentido à finalização: **só jogo
finalizado entra no histórico oficial**.

**DA-006 — Ano = data de calendário do jogo, selecionado por intervalo UTC.** `Jogo.Data` é a
data de calendário gravada em `00:00` UTC (Lição L3). O filtro é
`Data >= new DateTime(ano,1,1,0,0,0,Utc) && Data < inicio.AddYears(1)` — **não**
`EXTRACT(YEAR FROM "Data")`/`Data.Year` em SQL, porque a extração de ano de `timestamptz` depende
do fuso da sessão do Postgres (Lição L4). O ano "corrente" é o de **Brasília** (UTC-3), como em
`PainelService`.

**DA-007 — `PremiacaoResponse` já entrega os anos da divisão.** `Anos` = anos com jogo finalizado
∪ `{anoAtual, anoAlvo}`, desc — uma chamada só; a divisão de anos da tela nunca fica sem o ano
ativo e todo ano com jogo finalizado aparece nela.

**DA-008 — Participante excluído some do ranking.** `CheckinEmbarque` tem FK `Cascade` para
`Participante` e para `Jogo` (configuração já existente): excluir o participante apaga os
check-ins e ele sai da contagem. Decisão de produto (o histórico acompanha o cadastro).

**DA-009 — Duas adições de CSS.** O selo `Finalizado` usa `.selo .selo-finalizado` (espelho de
`.selo-escalado`, tokens já existentes) e a divisão de anos da `PremiacaoPage` usa `.anos` +
`.anos button.ativo` (os botões herdam o `button` global do design system). O aviso de bloqueio
reusa `.aviso`. Nada mais em `index.css` muda, e o teto de CSS (28.672 / 7.168) continua valendo.

**DA-010 — Não existe fechamento de ano.** O ranking de um ano passado pode mudar se um jogo
daquele ano for finalizado depois — e isso é **desejado**: o ano vem de `Jogo.Data`, não de
`FinalizadoEm`, então fechar em 02/01/2027 um jogo de 31/12/2026 soma em 2026. Não há trava por
ano, tabela de ano fechado nem snapshot do ranking (KISS; o Jones controla quando finaliza).

## Component / Module Breakdown

### `backend/src/CaronaAlvinegra.Domain/Entities/Jogo.cs` (modificado)

```csharp
public Guid? EstadioId { get; private set; }
...
public bool Finalizado { get; private set; }
public DateTime? FinalizadoEm { get; private set; }

// ... construtor e propriedades existentes ...

public void Atualizar(
    Competicao competicao,
    Adversario adversario,
    Estadio estadio,
    DateTime data,
    TimeOnly horarioSaida,
    string pontoEmbarque)
{
    GarantirAberto();

    Competicao = competicao;
    // ... resto do corpo atual, inalterado ...
}

/// <summary>Fecha o jogo. Idempotente: repetir preserva o primeiro horário.</summary>
public void Finalizar(DateTime finalizadoEmUtc)
{
    if (finalizadoEmUtc.Kind != DateTimeKind.Utc)
        throw new DomainException("A data de finalização deve ser UTC.");

    if (Finalizado)
        return;

    Finalizado = true;
    FinalizadoEm = finalizadoEmUtc;
}

/// <summary>Lança se o jogo já foi finalizado (usada por toda escrita no jogo).</summary>
public void GarantirAberto()
{
    if (Finalizado)
        throw new DomainException("Jogo finalizado. Não é possível alterar.");
}
```

### `JogoConfiguration.cs` (modificado)

```csharp
builder.Property(j => j.Finalizado).IsRequired();
builder.Property(j => j.FinalizadoEm);
```

### `backend/src/CaronaAlvinegra.Infrastructure/Migrations/<ts>_AddFinalizacaoJogo.cs` (novo, gerado)

```csharp
protected override void Up(MigrationBuilder migrationBuilder)
{
    migrationBuilder.AddColumn<bool>(
        name: "Finalizado",
        table: "Jogos",
        type: "boolean",
        nullable: false,
        defaultValue: false);

    migrationBuilder.AddColumn<DateTime>(
        name: "FinalizadoEm",
        table: "Jogos",
        type: "timestamp with time zone",
        nullable: true);
}

protected override void Down(MigrationBuilder migrationBuilder)
{
    migrationBuilder.DropColumn(name: "FinalizadoEm", table: "Jogos");
    migrationBuilder.DropColumn(name: "Finalizado", table: "Jogos");
}
```

Gerada com `dotnet ef migrations add AddFinalizacaoJogo` (prefixo da **L1**); `.Designer.cs` e
`ApplicationDbContextModelSnapshot.cs` no mesmo commit. Sem `Sql(...)`/backfill.

### `JogoDtos.cs` (modificado)

```csharp
public record JogoResponse(
    Guid Id,
    Guid CompeticaoId,
    string CompeticaoNome,
    string CompeticaoCodigo,
    Guid AdversarioId,
    string AdversarioNome,
    Guid? EstadioId,
    string? EstadioNome,
    string? EstadioCidade,
    DateTime Data,
    TimeOnly HorarioSaida,
    string PontoEmbarque,
    bool Finalizado,
    DateTime? FinalizadoEm);
```

### `JogoService.cs` (modificado)

```csharp
public class JogoService
{
    private readonly IJogoRepository _jogos;
    private readonly ICompeticaoRepository _competicoes;
    private readonly IAdversarioRepository _adversarios;
    private readonly IEstadioRepository _estadios;
    private readonly TimeProvider _relogio;

    public JogoService(
        IJogoRepository jogos,
        ICompeticaoRepository competicoes,
        IAdversarioRepository adversarios,
        IEstadioRepository estadios,
        TimeProvider relogio)
    { /* ... atribuições ... */ }

    public async Task<JogoResponse?> AtualizarAsync(Guid id, JogoUpdateRequest request)
    {
        var jogo = await _jogos.GetByIdAsync(id);

        if (jogo is null)
            return null;

        jogo.GarantirAberto();   // guarda explícita (Jogo.Atualizar repete)

        // ... corpo atual inalterado ...
    }

    public async Task<bool> ExcluirAsync(Guid id)
    {
        var jogo = await _jogos.GetByIdAsync(id);

        if (jogo is null)
            return false;

        jogo.GarantirAberto();

        _jogos.Remove(jogo);
        await _jogos.SaveChangesAsync();

        return true;
    }

    public async Task<JogoResponse?> FinalizarAsync(Guid id)
    {
        var jogo = await _jogos.GetByIdAsync(id);

        if (jogo is null)
            return null;

        // Postgres guarda timestamptz com precisão de microssegundos: truncar garante que a
        // resposta da 1ª finalização e a de uma repetição (lida do banco) tenham o mesmo valor.
        var agoraUtc = _relogio.GetUtcNow().UtcDateTime;
        jogo.Finalizar(new DateTime(agoraUtc.Ticks - (agoraUtc.Ticks % 10), DateTimeKind.Utc));

        _jogos.Update(jogo);
        await _jogos.SaveChangesAsync();

        return ParaResponse(jogo, jogo.Competicao, jogo.Adversario);
    }

    private static JogoResponse ParaResponse(Jogo jogo, Competicao competicao, Adversario adversario) =>
        new(
            jogo.Id,
            // ... campos atuais, inalterados ...
            jogo.PontoEmbarque,
            jogo.Finalizado,
            jogo.FinalizadoEm);
}
```

### `JogosController.cs` (modificado)

```csharp
[HttpPost("{id:guid}/finalizar")]
public async Task<ActionResult<JogoResponse>> Finalizar(Guid id)
{
    var jogo = await _service.FinalizarAsync(id);
    return jogo is null ? NotFound() : Ok(jogo);
}
```

### Guardas nos serviços de escrita (modificados)

Padrão (trocar o `if (await _jogos.GetByIdAsync(jogoId) is null) return null;` existente):

```csharp
var jogo = await _jogos.GetByIdAsync(jogoId);

if (jogo is null)
    return null;

jogo.GarantirAberto();
```

| Arquivo | Métodos |
|---|---|
| `ConvocacaoService.cs` | `AdicionarAsync`, `RemoverAsync`, `RemoverVariosAsync` |
| `PagamentoService.cs` | `MarcarPagoAsync`, `DesmarcarPagoAsync`, `MarcarPagoVariosAsync`, `DesmarcarPagoVariosAsync` |
| `CheckinService.cs` | `MarcarEmbarqueAsync`, `DesmarcarEmbarqueAsync` |
| `AlocacaoService.cs` | `AlocarJogoAsync`, `CriarVanAsync`, `RemoverVanAsync`, `CriarSpinAsync`, `RemoverSpinAsync`, `MoverAsync`, `DefinirResponsavelVanAsync` |

`DefinirResponsavelVanAsync` não carrega o jogo hoje — passa a começar por:

```csharp
public async Task<VanAlocadaResponse?> DefinirResponsavelVanAsync(
    Guid jogoId, Guid vanId, string motorista, Guid responsavelId)
{
    var jogo = await _jogos.GetByIdAsync(jogoId);

    if (jogo is null)
        return null;

    jogo.GarantirAberto();

    var alocacoes = await _alocacoes.GetByJogoAsync(jogoId);
    // ... resto inalterado ...
}
```

Nenhum outro comportamento desses serviços muda (mesmas validações, mesmas mensagens, mesma
ordem depois da guarda). Os métodos de **leitura** não recebem guarda.

### `PainelService.cs` (modificado)

```csharp
var futuros = (await _jogos.GetAllAsync())
    .Where(jogo => !jogo.Finalizado && DateOnly.FromDateTime(jogo.Data) >= hojeBrasilia)
    .OrderBy(jogo => jogo.Data)
    .ThenBy(jogo => jogo.HorarioSaida)
    .ThenBy(jogo => jogo.Id)
    .ToList();
```

### `PremiacaoDtos.cs` (novo)

```csharp
namespace CaronaAlvinegra.Application.Dtos;

public record PartidaContagem(Guid ParticipanteId, int Partidas);

public record PremiacaoItemResponse(Guid ParticipanteId, string Nome, int Partidas);

public record PremiacaoResponse(int Ano, List<PremiacaoItemResponse> Itens, List<int> Anos);
```

### `ICheckinEmbarqueRepository.cs` / `CheckinEmbarqueRepository.cs` (modificados)

```csharp
// interface
Task<List<PartidaContagem>> ContarPartidasPorAnoAsync(int ano);
```

```csharp
// implementação (Infrastructure/Repositories/CheckinEmbarqueRepository.cs)
public Task<List<PartidaContagem>> ContarPartidasPorAnoAsync(int ano)
{
    // Lição L3/L4: Jogo.Data é data de calendário em 00:00 UTC; intervalo UTC evita
    // depender do fuso da sessão do Postgres (nada de EXTRACT(YEAR FROM ...)).
    var inicio = new DateTime(ano, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    var fim = inicio.AddYears(1);

    return (from c in _context.CheckinsEmbarque
            join j in _context.Jogos on c.JogoId equals j.Id
            where c.EmbarcouIda && j.Finalizado && j.Data >= inicio && j.Data < fim
            group c by c.ParticipanteId into g
            select new PartidaContagem(g.Key, g.Count()))
        .ToListAsync();
}
```

### `IJogoRepository.cs` / `JogoRepository.cs` (modificados)

```csharp
// interface
Task<List<int>> GetAnosComJogoFinalizadoAsync();
```

```csharp
// implementação
public async Task<List<int>> GetAnosComJogoFinalizadoAsync()
{
    var datas = await _context.Jogos
        .Where(j => j.Finalizado)
        .Select(j => j.Data)
        .ToListAsync();

    // .Year em C# sobre o DateTime UTC materializado (sem EXTRACT no SQL).
    return datas.Select(d => d.Year).Distinct().ToList();
}
```

### `PremiacaoService.cs` (novo)

```csharp
using System.Globalization;
using CaronaAlvinegra.Application.Dtos;
using CaronaAlvinegra.Application.Interfaces;
using CaronaAlvinegra.Domain.Entities;
using CaronaAlvinegra.Domain.Exceptions;

namespace CaronaAlvinegra.Application.Services;

public class PremiacaoService
{
    // Horário de Brasília (UTC-3, sem horário de verão desde 2019) — Lição L4.
    private static readonly TimeSpan FusoBrasilia = TimeSpan.FromHours(-3);

    private static readonly StringComparer ComparadorNome =
        StringComparer.Create(CultureInfo.GetCultureInfo("pt-BR"), ignoreCase: true);

    private readonly ICheckinEmbarqueRepository _checkins;
    private readonly IJogoRepository _jogos;
    private readonly IParticipanteRepository _participantes;
    private readonly TimeProvider _relogio;

    public PremiacaoService(
        ICheckinEmbarqueRepository checkins,
        IJogoRepository jogos,
        IParticipanteRepository participantes,
        TimeProvider relogio)
    {
        _checkins = checkins;
        _jogos = jogos;
        _participantes = participantes;
        _relogio = relogio;
    }

    public async Task<PremiacaoResponse> ObterAsync(int? ano)
    {
        var agoraUtc = _relogio.GetUtcNow().UtcDateTime;
        var anoAtual = agoraUtc.Add(FusoBrasilia).Year;
        var anoAlvo = ano ?? anoAtual;

        if (anoAlvo < 2000 || anoAlvo > 2100)
            throw new DomainException("Ano inválido.");

        var contagens = await _checkins.ContarPartidasPorAnoAsync(anoAlvo);
        var ids = contagens.Select(c => c.ParticipanteId).ToList();

        var participantes = ids.Count == 0
            ? new List<Participante>()
            : await _participantes.GetByIdsAsync(ids);

        var nomes = participantes.ToDictionary(p => p.Id, p => p.Nome);

        var itens = contagens
            .Where(c => nomes.ContainsKey(c.ParticipanteId))
            .Select(c => new PremiacaoItemResponse(c.ParticipanteId, nomes[c.ParticipanteId], c.Partidas))
            .OrderByDescending(i => i.Partidas)
            .ThenBy(i => i.Nome, ComparadorNome)
            .ToList();

        var anos = (await _jogos.GetAnosComJogoFinalizadoAsync())
            .Append(anoAtual)
            .Append(anoAlvo)
            .Distinct()
            .OrderByDescending(a => a)
            .ToList();

        return new PremiacaoResponse(anoAlvo, itens, anos);
    }
}
```

### `PremiacaoController.cs` (novo)

```csharp
using CaronaAlvinegra.Application.Dtos;
using CaronaAlvinegra.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CaronaAlvinegra.Api.Controllers;

[ApiController]
[Route("api/premiacao")]
[Authorize]
public class PremiacaoController : ControllerBase
{
    private readonly PremiacaoService _service;

    public PremiacaoController(PremiacaoService service)
    {
        _service = service;
    }

    [HttpGet]
    public async Task<ActionResult<PremiacaoResponse>> Obter([FromQuery] int? ano)
    {
        return Ok(await _service.ObterAsync(ano));
    }
}
```

### `Program.cs` (modificado)

```csharp
builder.Services.AddScoped<PremiacaoService>();
```

### `frontend/src/types/index.ts` (modificado)

```ts
export interface Jogo {
  // ... campos atuais ...
  pontoEmbarque: string;
  finalizado: boolean;
  finalizadoEm: string | null;
}

export interface PremiacaoItem {
  participanteId: string;
  nome: string;
  partidas: number;
}

export interface PremiacaoResposta {
  ano: number;
  itens: PremiacaoItem[];
  anos: number[];
}
```

### `frontend/src/api/client.ts` (modificado)

```ts
export function finalizarJogo(jogoId: string): Promise<Jogo> {
  return api.post<Jogo>(`/api/jogos/${jogoId}/finalizar`).then((response) => response.data);
}

export function obterPremiacao(ano?: number): Promise<PremiacaoResposta> {
  return api
    .get<PremiacaoResposta>('/api/premiacao', { params: ano ? { ano } : undefined })
    .then((response) => response.data);
}
```

### `frontend/src/lib/navegacao.ts` / `components/Icone.tsx` / `App.tsx` (modificados)

```ts
// navegacao.ts
export const NAVEGACAO_PRINCIPAL: ItemNav[] = [
  // ... itens atuais ...
  { para: '/dia-do-jogo', label: 'Dia do jogo', icone: 'embarque' },
  { para: '/premiacao', label: 'Premiação', icone: 'premiacao' },
];

export const ABAS_MOBILE: ItemNav[] = NAVEGACAO_PRINCIPAL.filter(
  (item) => item.para !== '/lista' && item.para !== '/dia-do-jogo' && item.para !== '/premiacao',
);

const ORDEM_MAIS = [
  // ... itens atuais ...
  '/estadios',
  '/premiacao',
];
```

```ts
// Icone.tsx
| 'premiacao'   // em NomeIcone

premiacao: 'M12 13a4 4 0 1 0 0-8 4 4 0 0 0 0 8ZM9 12.5 7 21l5-2.5L17 21l-2-8.5',
```

```tsx
// App.tsx
<Route path="/premiacao" element={<PremiacaoPage />} />
```

### `frontend/src/pages/PremiacaoPage.tsx` (novo)

```tsx
import { useCallback, useEffect, useMemo, useState } from 'react';
import { apiErrorMessage, obterPremiacao } from '../api/client';
import CabecalhoPagina from '../components/CabecalhoPagina';
import CampoBusca from '../components/CampoBusca';
import TabelaRolavel from '../components/TabelaRolavel';
import { useBusca } from '../hooks/useBusca';
import type { PremiacaoItem } from '../types';

const textosDoItem = (item: PremiacaoItem) => [item.nome];

export default function PremiacaoPage() {
  const [ano, setAno] = useState<number | null>(null);
  const [itens, setItens] = useState<PremiacaoItem[]>([]);
  const [anos, setAnos] = useState<number[]>([]);
  const [busca, setBusca] = useState('');
  const [erro, setErro] = useState('');
  const [carregando, setCarregando] = useState(true);

  const carregar = useCallback(async (anoEscolhido?: number) => {
    setCarregando(true);
    try {
      const dados = await obterPremiacao(anoEscolhido);
      setAno(dados.ano);
      setItens(dados.itens);
      setAnos(dados.anos);
      setErro('');
    } catch (error) {
      setErro(apiErrorMessage(error));
    } finally {
      setCarregando(false);
    }
  }, []);

  useEffect(() => { void carregar(); }, [carregar]);

  const posicoes = useMemo(
    () => new Map(itens.map((item, indice) => [item.participanteId, indice + 1])),
    [itens],
  );
  const visiveis = useBusca(itens, busca, textosDoItem);

  return (
    <>
      <CabecalhoPagina
        titulo="Premiação do Carona"
        subtitulo={ano === null ? undefined : `Embarcou (ida) em jogos finalizados de ${ano}`}
      />

      <div className="anos" role="group" aria-label="Ano">
        {anos.map((a) => (
          <button
            key={a}
            type="button"
            className={a === ano ? 'ativo' : undefined}
            aria-pressed={a === ano}
            onClick={() => void carregar(a)}
          >
            {a}
          </button>
        ))}
      </div>

      <CampoBusca valor={busca} onChange={setBusca} placeholder="Pesquisar por nome" />

      {erro && <p className="erro">{erro}</p>}
      {carregando ? (
        <p className="carregando">Carregando…</p>
      ) : itens.length === 0 ? (
        <p className="vazio">Nenhuma partida registrada em {ano}.</p>
      ) : visiveis.length === 0 ? (
        <p className="vazio">Nenhum participante encontrado.</p>
      ) : (
        <TabelaRolavel>
          <thead>
            <tr><th>#</th><th>Participante</th><th>Partidas</th></tr>
          </thead>
          <tbody>
            {visiveis.map((item) => (
              <tr key={item.participanteId}>
                <td data-label="#">{posicoes.get(item.participanteId)}</td>
                <td data-label="Participante">{item.nome}</td>
                <td data-label="Partidas">{item.partidas}</td>
              </tr>
            ))}
          </tbody>
        </TabelaRolavel>
      )}
    </>
  );
}
```

Sem ordenação na tabela (a ordem vem da API: `partidas` desc, `nome` asc). A posição `#` é sempre
a da lista **completa** (o filtro de busca só esconde linhas).

### `frontend/src/index.css` (modificado — duas adições)

```css
.selo-finalizado {
  color: var(--ink-muted);
  background: var(--realce-suave);
  border-color: var(--line-strong);
}

.anos {
  display: flex;
  gap: 0.4rem;
  flex-wrap: wrap;
  margin: 0.5rem 0 1rem;
}

.anos button.ativo {
  background: var(--ink);
  border-color: var(--ink);
  color: var(--ink-contraste);
}
```

### `frontend/src/pages/JogosPage.tsx` (modificado)

```tsx
// na célula td-acoes: Participantes, Pré-lista e Ver vans são leitura e valem para qualquer jogo
<div className="acoes">
  <button type="button" onClick={() => navigate(`/jogos/${jogo.id}/participantes`)}>
    Participantes
  </button>
  <button type="button" onClick={() => setJogoPreLista(jogo.id)}>
    Pré-lista
  </button>
  <button type="button" onClick={() => navigate(`/jogos/${jogo.id}/vans`)}>
    Ver vans
  </button>

  {jogo.finalizado ? (
    <span className="selo selo-finalizado">Finalizado</span>
  ) : (
    <>
      <button type="button" onClick={() => navigate(`/jogos/${jogo.id}`)}>
        Editar
      </button>
      <button type="button" className="perigo" onClick={() => void excluir(jogo)}>
        Excluir
      </button>
      <button type="button" onClick={() => void finalizar(jogo)}>
        Finalizar
      </button>
    </>
  )}
</div>
```

```tsx
async function finalizar(jogo: Jogo) {
  if (!window.confirm(`Finalizar "${jogo.adversarioNome}"? Depois de finalizado, o jogo não pode mais ser alterado.`))
    return;

  try {
    await finalizarJogo(jogo.id);
    await carregar();
  } catch (error) {
    setErro(apiErrorMessage(error));
  }
}
```

### `JogoFormPage.tsx`, `AlocacaoPage.tsx`, `JogoParticipantesPage.tsx`, `PagamentosPage.tsx`, `DiaDoJogoPage.tsx` (modificados)

Padrão comum (em cada página, `finalizado` vem do jogo selecionado):

```tsx
const finalizado = jogoSelecionado?.finalizado === true;

{finalizado && <p className="aviso">Jogo finalizado. Não é possível alterar.</p>}
```

- `JogoFormPage`: `finalizado = jogo?.finalizado === true`; `disabled={finalizado}` em todos os
  campos e o `<button type="submit">Salvar</button>` não é renderizado (o `Voltar` permanece).
- `AlocacaoPage`: `finalizado` entra em todo `disabled` já existente
  (`disabled={!jogoId || processando || finalizado}` em alocar/criar van/criar spin;
  `disabled={processando || finalizado}` nos demais). `PessoaArrastavel` já tem a prop
  `disabled: boolean` e a repassa ao `useDraggable({ id, disabled, data })` — as 3 chamadas
  passam a `disabled={processando || finalizado}`. `Coluna` ganha a prop `disabled: boolean` e
  chama `useDroppable({ id, data: dados, disabled })`, com `disabled={finalizado}` nas 3
  chamadas. `aoTerminarArrasto` retorna cedo se `finalizado`.
- `JogoParticipantesPage`: `disabled={processando || finalizado}` em convocar/desconvocar e nas
  ações em lote (`disabled={processando || aMarcar.length === 0 || finalizado}` e
  `disabled={processando || aDesmarcar.length === 0 || finalizado}`).
- `PagamentosPage`: `disabled={processando || finalizado}` em marcar/desmarcar pago (individual e
  em lote).
- `DiaDoJogoPage`: `disabled={ocupado || finalizado}` nos botões de ida/volta; no parágrafo do
  cabeçalho do jogo (`{jogoSelecionado && (<p>…)}`), selo
  `<span className="selo selo-finalizado">Finalizado</span>` quando `finalizado` e, quando
  `!finalizado`, o botão `Finalizar jogo` (mesmo `window.confirm` → `await finalizarJogo(jogoId)`
  → `carregarJogos()`).

### `frontend/src/pages/ListaPage.tsx`, `ModalPreLista.tsx`, `JogoVansPage.tsx`

Sem mudança de comportamento (leitura); o selo/aviso não é necessário nessas telas.

## Data Flow

```
JogosPage/DiaDoJogo → POST api/jogos/{id}/finalizar → JogoService.FinalizarAsync
  → Jogo.Finalizar(UtcNow) → Jogos.Finalizado/FinalizadoEm
  → (daqui em diante) todo serviço de escrita: jogo.GarantirAberto() → 400

PremiacaoPage → GET api/premiacao[?ano=] → PremiacaoService.ObterAsync
  → CheckinEmbarqueRepository.ContarPartidasPorAnoAsync(ano)   [CheckinsEmbarque ⋈ Jogos]
  → ParticipanteRepository.GetByIdsAsync(ids)                  [nomes]
  → JogoRepository.GetAnosComJogoFinalizadoAsync()             [divisão de anos]
  → PremiacaoResponse { ano, itens[], anos[] }

PainelService → GetAllAsync().Where(!Finalizado && Data >= hojeBrasilia) → ProximoJogo
```

## Data Structures

| Camada | Estrutura |
|---|---|
| Domínio | `Jogo { ..., Finalizado, FinalizadoEm?, Finalizar(utc), GarantirAberto() }` |
| Banco | `"Jogos".Finalizado boolean NOT NULL DEFAULT false` · `"Jogos".FinalizadoEm timestamptz NULL` |
| API (jogo) | `JogoResponse(..., Finalizado, FinalizadoEm?)` · `POST api/jogos/{id}/finalizar` |
| API (premiação) | `GET api/premiacao?ano=YYYY` → `PremiacaoResponse(Ano, Itens[{ ParticipanteId, Nome, Partidas }], Anos[])` |
| Application | `PartidaContagem(ParticipanteId, Partidas)` |
| TS | `Jogo.finalizado/finalizadoEm` · `PremiacaoItem` · `PremiacaoResposta` |

## File / Module Layout

**Novos (backend):** `Application/Dtos/PremiacaoDtos.cs`, `Application/Services/PremiacaoService.cs`,
`Api/Controllers/PremiacaoController.cs`, `Infrastructure/Migrations/<ts>_AddFinalizacaoJogo.cs`
(+ `.Designer.cs`), testes `JogoFinalizacaoTests.cs`, `PremiacaoServiceTests.cs`.

**Modificados (backend):** `Domain/Entities/Jogo.cs`,
`Infrastructure/Data/Configurations/JogoConfiguration.cs`,
`Infrastructure/Migrations/ApplicationDbContextModelSnapshot.cs`,
`Infrastructure/Repositories/JogoRepository.cs`,
`Infrastructure/Repositories/CheckinEmbarqueRepository.cs`,
`Application/Interfaces/IJogoRepository.cs`, `Application/Interfaces/ICheckinEmbarqueRepository.cs`,
`Application/Dtos/JogoDtos.cs`, `Application/Services/JogoService.cs`,
`Application/Services/ConvocacaoService.cs`, `Application/Services/PagamentoService.cs`,
`Application/Services/CheckinService.cs`, `Application/Services/AlocacaoService.cs`,
`Application/Services/PainelService.cs`, `Api/Controllers/JogosController.cs`, `Api/Program.cs`;
testes: `TestFakes.cs`, `JogoServiceTests.cs`, `ConvocacaoServiceTests.cs`,
`PagamentoServiceTests.cs`, `CheckinServiceTests.cs`, `AlocacaoServiceTests.cs`,
`AlocacaoResponsavelTests.cs`, `PainelServiceTests.cs` e os fakes locais de `IJogoRepository` /
`ICheckinEmbarqueRepository`.

**Novos (frontend):** `src/pages/PremiacaoPage.tsx`.

**Modificados (frontend):** `src/types/index.ts`, `src/api/client.ts`, `src/lib/navegacao.ts`,
`src/components/Icone.tsx`, `src/App.tsx`, `src/pages/JogosPage.tsx`,
`src/pages/JogoFormPage.tsx`, `src/pages/AlocacaoPage.tsx`,
`src/pages/JogoParticipantesPage.tsx`, `src/pages/PagamentosPage.tsx`,
`src/pages/DiaDoJogoPage.tsx`, `src/index.css` (só `.selo-finalizado` e `.anos`).

**Modificados (docs):** `management/vision.md` (V23), `management/roadmap.md` (linha + grafo).

**Não modificados:** `Alocador`, `ListaOficialService`, `PreListaService`, `VansPdfService`,
`QuestPdfVansRenderer`, `PrevisaoDemandaService`, `CopilotoService`, `ExplicacaoAlocacaoService`,
`Pseudonimizador`, `predictor/**`, `frontend/src/pwa/**`.

## Error Handling

| Situação | Comportamento |
|---|---|
| Escrita em jogo finalizado | `400` `"Jogo finalizado. Não é possível alterar."` (middleware de `DomainException`) |
| `Finalizar` com data não-UTC (uso interno) | `400` `"A data de finalização deve ser UTC."` |
| `POST /api/jogos/{id}/finalizar` em jogo inexistente | `404` |
| Finalizar jogo já finalizado | `200` com o mesmo `FinalizadoEm` (idempotente) |
| `ano` fora de 2000–2100 | `400` `"Ano inválido."` |
| `GET /api/premiacao` sem partidas no ano | `200` com `itens: []` |
| Check-in offline sincronizando após finalizar | `400`; a fila do PWA descarta o item e reporta a mensagem |
| Sem token | `401` (interceptor leva a `/login`) |

## Testing Strategy

1. `dotnet build` (L1) → 0 erros / 0 avisos; `dotnet test` → 100% (`JogoFinalizacaoTests`,
   `PremiacaoServiceTests` e os casos de guarda/leitura por serviço).
2. `npm run build` em `frontend/` → exit 0; CSS ≤ 28.672 / ≤ 7.168; `index.css` só com
   `.selo-finalizado` e `.anos`.
3. **Smoke local** (`docker compose up -d --build backend frontend`): `\d "Jogos"` com as duas
   colunas; finalizar → `200`; repetir → mesmo `finalizadoEm`; todas as escritas → `400`; todas as
   leituras → `200`; painel ignorando o jogo finalizado; `GET /api/premiacao` com o ranking,
   `?ano=` filtrando, `?ano=1800` → `400`; tela `/premiacao` com a divisão de anos, a busca e o
   ranking; selo e botão em `Jogos`; bloqueio nas telas de escrita; bundle servido com
   `/api/premiacao`.

## Migration / Rollback

- **Up:** adiciona `Jogos.Finalizado boolean NOT NULL DEFAULT false` e `Jogos.FinalizadoEm
  timestamptz NULL` — aditivo, sem backfill (legado = aberto).
- **Down:** `DropColumn` de `FinalizadoEm` e depois de `Finalizado`.
- **Rollback operacional:** redeploy do build anterior + `dotnet ef database update
  <migração-anterior>`; o código anterior ignora as colunas.
