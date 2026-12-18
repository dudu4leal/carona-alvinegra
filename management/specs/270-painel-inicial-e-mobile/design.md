# Spec 270: Painel inicial, navegação mobile e acabamento visual — Design

## Design Approach

O backend ganha **um** endpoint de leitura que agrega a operação do próximo jogo (`GET /api/painel`),
reusando os serviços existentes (nenhuma regra nova de domínio). O frontend ganha a rota `/inicio`
com painéis que só leem esse objeto, e a camada de apresentação passa a ter **três breakpoints**:
1020px (chat lateral), 820px (mobile: barra inferior + alvos ≥ 44px) e 640px (tabelas em cartões,
chat em tela cheia).

```
┌─ BACKEND ───────────────────────────────────────────────────────────────┐
│ PainelController  GET api/painel  [Authorize]                           │
│   └─ PainelService (Application)                                        │
│        ├─ IJogoRepository.GetAllAsync()        → jogos futuros + ordem  │
│        ├─ TimeProvider.GetUtcNow()             → hojeBrasilia (UTC-3)   │
│        ├─ AlocacaoService.ObterResumoAsync(id) → rotas (12/15/6 já)     │
│        ├─ ConvocacaoService.ListarAsync(id)    → total/pagos/naoPagos   │
│        ├─ CheckinService.ListarAsync(id)       → embarcados             │
│        └─ IParticipante/IGrupo/IAdversario/ICompeticao .GetAllAsync()   │
│                                                  → cadastros             │
└─────────────────────────────────────────────────────────────────────────┘
                                  │ JSON (camelCase)
                                  ▼
┌─ FRONTEND ──────────────────────────────────────────────────────────────┐
│ /inicio  InicioPage ── obterPainel() ──► painel-grid                    │
│   ├─ .heroi        (próximo jogo + ações ?jogo=<id>)                    │
│   ├─ .painel-cartao Ocupação por rota  (rotas + .barra com marca 12)    │
│   ├─ .painel-cartao Pagamentos / Check-in / Próximos jogos / Cadastros  │
│ Layout ─┬─ topo (desktop: nav + <details Cadastros> | mobile: marca+Sair)│
│         ├─ .barra-inferior (≤820: Início, Jogos, Alocação, Pagto, Mais) │
│         └─ .folha-mais (folha dos 6 destinos secundários)               │
│ index.css: tokens + componentes + @media 1020 / 820 / 640               │
└─────────────────────────────────────────────────────────────────────────┘
```

## Architecture Decisions

- **Um endpoint, uma chamada.** O painel faz **só** `GET /api/painel`; qualquer número exibido vem
  dele. Isso evita 4–5 requisições por abertura e mantém as regras (data/calendário, contagens) no
  backend, testáveis com xUnit (coerente com a Lição L4: o fuso de Brasília não vai para o JS).
- **Reuso, não duplicação.** `rotas` é exatamente o `List<RotaResumoResponse>` de
  `AlocacaoService.ObterResumoAsync`; `convocacao` sai de `ConvocacaoService.ListarAsync`;
  `checkin` de `CheckinService.ListarAsync`. O `PainelService` **não** recalcula 12/15/6, grupos ou
  confirmados — apenas orquestra leituras e conta.
- **Formato da logo em um só lugar.** `Adversario.Logo` é `byte[]?` e `Adversario.LogoContentType` é
  `string?`; a conversão para data URL base64 que a API expõe (Spec 250) é extraída para
  `LogoAdversario.DataUrl`, usada por `AdversarioService` e `PainelService`. Não existe segunda
  implementação do formato.
- **Calendário, não instante.** `Jogo.Data` é a data de calendário gravada em `00:00Z` (Lição L3).
  "Jogo futuro" = `DateOnly.FromDateTime(jogo.Data) >= hojeBrasilia`, com
  `hojeBrasilia = DateOnly.FromDateTime(agoraUtc.Add(TimeSpan.FromHours(-3)))` — o mesmo
  `FusoBrasilia` de `PagamentoService`. O jogo de hoje continua sendo o próximo depois da saída
  (o Jones ainda precisa da tela do dia do jogo).
- **Relógio injetado.** `TimeProvider` (built-in do .NET 8+, sem pacote novo) registrado como
  `TimeProvider.System`; os testes usam um `RelogioFixo : TimeProvider`. Nenhum `DateTime.UtcNow`
  dentro do `PainelService`.
- **Ordenação estável:** `OrderBy(Data).ThenBy(HorarioSaida).ThenBy(Id)`.
- **`?jogo=<id>` como contrato de navegação.** Os atalhos do painel levam o jogo na query string;
  `AlocacaoPage`, `ListaPage`, `PagamentosPage` e `DiaDoJogoPage` aplicam o parâmetro **uma vez**
  (hook `useJogoDaUrl`), ignorando ids inexistentes. Não há estado global novo.
- **Navegação em duas camadas.** Desktop (`≥ 821px`) mantém o topo com os 6 destinos operacionais +
  `<details class="menu-cadastros">` para os 4 cadastros (elemento nativo: abre/fecha sem JS, com
  teclado). Mobile (`≤ 820px`) usa a `.barra-inferior` (4 abas + `Mais`) e a `.folha-mais` com os 6
  destinos secundários. O `inicio`, `mais`, `fechar` e `atualizar` viram ícones em `Icone.tsx`.
- **Tabelas viram cartões por CSS**, mantendo o markup e o `useOrdenacao`: cada `<td>` ganha
  `data-label` e, em `≤ 640px`, `thead` fica *visually hidden* e as linhas viram cartões. A ordenação
  no celular passa a um `SeletorOrdenacao` (mesmo estado do hook) — nada de segunda implementação de
  ordenação.
- **Toque no arrasto:** `MouseSensor` (distância 6) + `TouchSensor` (**delay 250 ms**, tolerância 10)
  + `KeyboardSensor`. `.pessoa` troca `touch-action: none` por `touch-action: manipulation`; rolar a
  página sobre uma pessoa não arrasta mais.
- **Alvos ≥ 44px** apenas em `≤ 820px` (não infla o layout de desktop).
- **Sem Biriba no início** (o chat exige `jogoId` + alocações + participantes) e **sem escrita** no
  painel: as ações são links.
- **Sem dependência nova** (CSS puro; `TimeProvider` é do BCL). `sw.js`, migrations e o `Alocador`
  ficam intocados.

## Component: `backend/src/CaronaAlvinegra.Application/Dtos/PainelDtos.cs` (novo)

```csharp
namespace CaronaAlvinegra.Application.Dtos;

public record JogoPainelResponse(
    Guid Id,
    Guid CompeticaoId,
    string CompeticaoNome,
    string CompeticaoCodigo,
    Guid AdversarioId,
    string AdversarioNome,
    string? AdversarioLogo,
    DateTime Data,
    TimeOnly HorarioSaida,
    string PontoEmbarque);

public record PainelConvocacaoResponse(int Total, int Pagos, int NaoPagos);

public record PainelCheckinResponse(int Embarcados, int Total);

public record PainelCadastrosResponse(int Participantes, int Grupos, int Adversarios, int Competicoes);

public record PainelResponse(
    DateTime AgoraUtc,
    DateOnly HojeBrasilia,
    JogoPainelResponse? ProximoJogo,
    bool EhDiaDoJogo,
    int? DiasAteProximoJogo,
    int JogosFuturos,
    List<JogoPainelResponse> ProximosJogos,
    List<RotaResumoResponse> Rotas,
    PainelConvocacaoResponse Convocacao,
    PainelCheckinResponse Checkin,
    PainelCadastrosResponse Cadastros);
```

> `DateOnly` serializa como `"yyyy-MM-dd"` e `DateTime` (Kind=Utc) como `"...Z"` no
> System.Text.Json do .NET 9 — o frontend nunca faz conta de fuso.

## Component: `backend/src/CaronaAlvinegra.Application/Services/LogoAdversario.cs` (novo)

Formato único da logo na API: **data URL base64**, idêntico ao que `AdversarioResponse.Logo` já devolve
(Spec 250). Como `Adversario.Logo` é `byte[]?` e `Adversario.LogoContentType` é `string?`, a conversão
não pode ser duplicada em dois serviços.

```csharp
using CaronaAlvinegra.Domain.Entities;

namespace CaronaAlvinegra.Application.Services;

public static class LogoAdversario
{
    public static string? DataUrl(Adversario adversario) =>
        adversario.Logo is null || adversario.LogoContentType is null
            ? null
            : $"data:{adversario.LogoContentType};base64,{Convert.ToBase64String(adversario.Logo)}";
}
```

### `backend/src/CaronaAlvinegra.Application/Services/AdversarioService.cs` (modificado)

```diff
     private static AdversarioResponse ParaResponse(Adversario adversario) =>
         new(
             adversario.Id,
             adversario.Nome,
-            adversario.Logo is null || adversario.LogoContentType is null
-                ? null
-                : $"data:{adversario.LogoContentType};base64,{Convert.ToBase64String(adversario.Logo)}");
+            LogoAdversario.DataUrl(adversario));
```

> Mesmo namespace (`CaronaAlvinegra.Application.Services`): não precisa de `using`. O comportamento é
> idêntico — `AdversarioServiceTests` continua verde sem alteração.

## Component: `backend/src/CaronaAlvinegra.Application/Services/PainelService.cs` (novo)

```csharp
using CaronaAlvinegra.Application.Dtos;
using CaronaAlvinegra.Application.Interfaces;
using CaronaAlvinegra.Domain.Entities;

namespace CaronaAlvinegra.Application.Services;

public class PainelService
{
    private const int MaxProximosJogos = 5;

    // Horário de Brasília (UTC-3, sem horário de verão desde 2019) — Lição L4.
    private static readonly TimeSpan FusoBrasilia = TimeSpan.FromHours(-3);

    private readonly IJogoRepository _jogos;
    private readonly IParticipanteRepository _participantes;
    private readonly IGrupoRepository _grupos;
    private readonly IAdversarioRepository _adversarios;
    private readonly ICompeticaoRepository _competicoes;
    private readonly AlocacaoService _alocacao;
    private readonly ConvocacaoService _convocacao;
    private readonly CheckinService _checkin;
    private readonly TimeProvider _relogio;

    public PainelService(
        IJogoRepository jogos,
        IParticipanteRepository participantes,
        IGrupoRepository grupos,
        IAdversarioRepository adversarios,
        ICompeticaoRepository competicoes,
        AlocacaoService alocacao,
        ConvocacaoService convocacao,
        CheckinService checkin,
        TimeProvider relogio)
    {
        _jogos = jogos;
        _participantes = participantes;
        _grupos = grupos;
        _adversarios = adversarios;
        _competicoes = competicoes;
        _alocacao = alocacao;
        _convocacao = convocacao;
        _checkin = checkin;
        _relogio = relogio;
    }

    public async Task<PainelResponse> ObterAsync()
    {
        var agoraUtc = _relogio.GetUtcNow().UtcDateTime;
        var hojeBrasilia = DateOnly.FromDateTime(agoraUtc.Add(FusoBrasilia));

        // Jogo.Data é a data de calendário gravada em 00:00 UTC (Lição L3): compara-se a data.
        var futuros = (await _jogos.GetAllAsync())
            .Where(jogo => DateOnly.FromDateTime(jogo.Data) >= hojeBrasilia)
            .OrderBy(jogo => jogo.Data)
            .ThenBy(jogo => jogo.HorarioSaida)
            .ThenBy(jogo => jogo.Id)
            .ToList();

        var cadastros = new PainelCadastrosResponse(
            (await _participantes.GetAllAsync()).Count,
            (await _grupos.GetAllAsync()).Count,
            (await _adversarios.GetAllAsync()).Count,
            (await _competicoes.GetAllAsync()).Count);

        var proximo = futuros.FirstOrDefault();

        if (proximo is null)
        {
            return new PainelResponse(
                agoraUtc,
                hojeBrasilia,
                ProximoJogo: null,
                EhDiaDoJogo: false,
                DiasAteProximoJogo: null,
                JogosFuturos: 0,
                ProximosJogos: new List<JogoPainelResponse>(),
                Rotas: new List<RotaResumoResponse>(),
                Convocacao: new PainelConvocacaoResponse(0, 0, 0),
                Checkin: new PainelCheckinResponse(0, 0),
                Cadastros: cadastros);
        }

        var dias = DateOnly.FromDateTime(proximo.Data).DayNumber - hojeBrasilia.DayNumber;
        var convocados = await _convocacao.ListarAsync(proximo.Id) ?? new List<ConvocadoResponse>();
        var pagos = convocados.Count(convocado => convocado.Pago);
        var checkins = await _checkin.ListarAsync(proximo.Id) ?? new List<CheckinResponse>();
        var rotas = await _alocacao.ObterResumoAsync(proximo.Id) ?? new List<RotaResumoResponse>();

        return new PainelResponse(
            agoraUtc,
            hojeBrasilia,
            ParaJogo(proximo),
            EhDiaDoJogo: dias == 0,
            DiasAteProximoJogo: dias,
            JogosFuturos: futuros.Count,
            ProximosJogos: futuros.Take(MaxProximosJogos).Select(ParaJogo).ToList(),
            Rotas: rotas,
            Convocacao: new PainelConvocacaoResponse(convocados.Count, pagos, convocados.Count - pagos),
            Checkin: new PainelCheckinResponse(checkins.Count(c => c.Embarcou), convocados.Count),
            Cadastros: cadastros);
    }

    private static JogoPainelResponse ParaJogo(Jogo jogo) => new(
        jogo.Id,
        jogo.CompeticaoId,
        jogo.Competicao.Nome,
        jogo.Competicao.Codigo,
        jogo.AdversarioId,
        jogo.Adversario.Nome,
        LogoAdversario.DataUrl(jogo.Adversario),
        jogo.Data,
        jogo.HorarioSaida,
        jogo.PontoEmbarque);
}
```

> Dependências de repositório apenas para contagens e para a lista de jogos; o `Jogo` já traz
> `Competicao` e `Adversario` (o `JogoRepository.GetAllAsync()` faz `Include` dos dois), então o logo
> do adversário sai de `jogo.Adversario` sem consulta extra — **convertido** para data URL pelo helper
> `LogoAdversario.DataUrl` (o campo `Adversario.Logo` é `byte[]?`).

## Component: `backend/src/CaronaAlvinegra.Api/Controllers/PainelController.cs` (novo)

```csharp
using CaronaAlvinegra.Application.Dtos;
using CaronaAlvinegra.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CaronaAlvinegra.Api.Controllers;

[ApiController]
[Route("api/painel")]
[Authorize]
public class PainelController : ControllerBase
{
    private readonly PainelService _service;

    public PainelController(PainelService service)
    {
        _service = service;
    }

    [HttpGet]
    public async Task<ActionResult<PainelResponse>> Obter()
    {
        return Ok(await _service.ObterAsync());
    }
}
```

## Component: `backend/src/CaronaAlvinegra.Api/Program.cs` (modificado)

```diff
 builder.Services.AddScoped<ICheckinEmbarqueRepository, CheckinEmbarqueRepository>();
 builder.Services.AddScoped<CheckinService>();
+builder.Services.AddSingleton<TimeProvider>(TimeProvider.System);
+builder.Services.AddScoped<PainelService>();
 builder.Services.Configure<PrevisaoOptions>(builder.Configuration.GetSection("Previsao"));
```

## Component: `backend/tests/CaronaAlvinegra.Domain.Tests/PainelServiceTests.cs` (novo)

Harness (no próprio arquivo de teste, sem tocar em `TestFakes.cs`):

```csharp
internal sealed class RelogioFixo : TimeProvider
{
    private readonly DateTimeOffset _agora;

    public RelogioFixo(DateTime agoraUtc) =>
        _agora = new DateTimeOffset(DateTime.SpecifyKind(agoraUtc, DateTimeKind.Utc));

    public override DateTimeOffset GetUtcNow() => _agora;
}

internal sealed class CenarioPainel
{
    public CenarioAlocacao Base { get; } = new();
    public FakeAdversarioRepository Adversarios { get; } = new();
    public FakeCompeticaoRepository Competicoes { get; } = new();
    public DateTime AgoraUtc { get; set; } = new(2026, 10, 7, 15, 0, 0, DateTimeKind.Utc);
    public PainelService Service => new(
        Base.Jogos, Base.Participantes, Base.Grupos, Adversarios, Competicoes,
        Base.Service,
        new ConvocacaoService(Base.Jogos, Base.Participantes, Base.Pagamentos, Base.Convocacoes, Base.Checkins),
        new CheckinService(Base.Checkins, Base.Jogos, Base.Participantes, Base.Convocacoes),
        new RelogioFixo(AgoraUtc));

    public Jogo CriarJogoEm(DateTime data, TimeOnly? hora = null, Adversario? adversario = null)
    {
        var jogo = new Jogo(
            Base.Competicao,
            adversario ?? Base.Adversario,
            data,
            hora ?? new TimeOnly(17, 0),
            "Praça 14 bis");
        Base.Jogos.Jogos.Add(jogo);
        return jogo;
    }
}
```

| # | Teste | Asserção principal |
|---|---|---|
| 1 | `SemJogos_PainelVazio` | `ProximoJogo` null, `EhDiaDoJogo` false, `DiasAteProximoJogo` null, `JogosFuturos` 0, `ProximosJogos`/`Rotas` vazios, `Convocacao` (0,0,0), `Checkin` (0,0), `Cadastros` com as contagens |
| 2 | `JogoDeOntem_NaoEhProximo` | `AgoraUtc` 2026-10-07T15:00Z; jogo em 2026-10-06 → `ProximoJogo` null |
| 3 | `JogoDeHoje_EhDiaDoJogo` | jogo em 2026-10-07 → `EhDiaDoJogo` true, `DiasAteProximoJogo` 0, `JogosFuturos` 1 |
| 4 | `JogoDeHojeComSaidaPassada_ContinuaProximo` | `AgoraUtc` 2026-10-07T23:00Z (20:00 em Brasília), jogo 17:00 → ainda é o próximo, `EhDiaDoJogo` true |
| 5 | `ViradaDeDiaEmBrasilia` | `AgoraUtc` 2026-10-08T02:00Z → `HojeBrasilia` 2026-10-07; jogo de 2026-10-07 é hoje |
| 6 | `OrdenaPorDataHoraEId` | 3 jogos (datas/horas distintas) + 2 no mesmo instante → ordem `(Data, HorarioSaida, Id)` |
| 7 | `DiasAteProximoJogo` | jogo em 2026-10-10 → `DiasAteProximoJogo` 3, `EhDiaDoJogo` false |
| 8 | `ProximosJogos_LimitaEmCinco` | 7 futuros → `ProximosJogos.Count` 5, `JogosFuturos` 7, o 1º é o `ProximoJogo` |
| 9 | `Convocacao_ContaPagosENaoPagos` | 3 convocados, 2 pagos → (3, 2, 1) |
| 10 | `Checkin_ContaEmbarcados` | 3 convocados, 2 com `Embarcar` → `Checkin` (2, 3) |
| 11 | `Rotas_VemDoResumoDaAlocacao` | 12 pagos numa rota → 1 rota, `VanPossivel` true, `FaltamParaVan` 0, `Confirmados` 12 |
| 12 | `SemConvocados_RotasVazio` | jogo futuro sem convocados → `Rotas` vazio, `Convocacao` (0,0,0) |
| 13 | `Cadastros_ContaEntidades` | 1 grupo, 2 participantes, 1 adversário, 1 competição → (2, 1, 1, 1) |
| 14 | `AdversarioLogo_Propagado` | adversário com `DefinirLogo(new byte[] { 1, 2, 3 }, "image/png")` → `AdversarioLogo == "data:image/png;base64,AQID"`; adversário sem logo → `null` |

> Todo teste instancia `CenarioPainel` e chama `ObterAsync()` (ou o helper local de criação de
> jogo); zero rede, zero banco, zero `Thread.Sleep`.

## Component: `frontend/src/types/index.ts` (modificado)

```ts
export interface JogoPainel {
  id: string;
  competicaoId: string;
  competicaoNome: string;
  competicaoCodigo: string;
  adversarioId: string;
  adversarioNome: string;
  adversarioLogo: string | null;
  data: string;
  horarioSaida: string;
  pontoEmbarque: string;
}

export interface PainelResposta {
  agoraUtc: string;
  hojeBrasilia: string;
  proximoJogo: JogoPainel | null;
  ehDiaDoJogo: boolean;
  diasAteProximoJogo: number | null;
  jogosFuturos: number;
  proximosJogos: JogoPainel[];
  rotas: RotaResumo[];
  convocacao: { total: number; pagos: number; naoPagos: number };
  checkin: { embarcados: number; total: number };
  cadastros: { participantes: number; grupos: number; adversarios: number; competicoes: number };
}
```

## Component: `frontend/src/api/client.ts` (modificado)

```ts
export function obterPainel(): Promise<PainelResposta> {
  return api.get<PainelResposta>('/api/painel').then((response) => response.data);
}
```

## Component: `frontend/src/pages/InicioPage.tsx` (novo)

Estado e efeito obrigatórios (uma única chamada de dados) e estrutura obrigatória (todos os textos
abaixo são literais):

```tsx
const [painel, setPainel] = useState<PainelResposta | null>(null);
const [carregando, setCarregando] = useState(true);
const [erro, setErro] = useState('');

const carregar = useCallback(async () => {
  setCarregando(true);

  try {
    setPainel(await obterPainel());
    setErro('');
  } catch (error) {
    setErro(apiErrorMessage(error));
  } finally {
    setCarregando(false);
  }
}, []);

useEffect(() => {
  void carregar();
}, [carregar]);

return (
  <section>
    <CabecalhoPagina titulo="Início" subtitulo="Próximo jogo e atalhos da operação.">
      <button type="button" onClick={() => void carregar()} disabled={carregando}>
        <Icone nome="atualizar" tamanho={15} />
        Atualizar
      </button>
    </CabecalhoPagina>

    {erro && <p className="erro">{erro}</p>}

    {carregando && !painel ? (
      <div className="painel-grid" aria-hidden="true">
        <div className="esqueleto heroi-esqueleto" />
        <div className="esqueleto" />
        <div className="esqueleto" />
        <div className="esqueleto" />
      </div>
    ) : painel && (
      <div className="painel-grid">
        {/* 1. heroi — próximo jogo (ou estado vazio + link /jogos) */}
        {/* 2. Ocupação por rota — itens de painel.rotas */}
        {/* 3. Pagamentos — painel.convocacao */}
        {/* 4. Check-in — painel.checkin */}
        {/* 5. Próximos jogos — painel.proximosJogos + painel.jogosFuturos */}
        {/* 6. Cadastros — <div className="kpis"> com 4 <Link className="kpi"> */}
      </div>
    )}
  </section>
);
```

> Em falha de `Atualizar` com dados já carregados, o `.erro` aparece e o `painel` anterior **permanece**
> na tela (o esqueleto só substitui quando `painel === null`).

Regras de renderização (determinísticas):

- **Contagem regressiva** (`.selo-contagem`): `ehDiaDoJogo` → `Hoje`; `diasAteProximoJogo === 1` →
  `Amanhã`; `diasAteProximoJogo >= 2` → `Em ${n} dias`.
- **Data** (`dd/mm` + dia da semana): formatar a partir de `proximoJogo.data.slice(0, 10)` com
  `new Date(ano, mes - 1, dia)` (construtor local, **sem** `new Date('yyyy-mm-dd')`, que é UTC) e
  `toLocaleDateString('pt-BR', { weekday: 'long' })`; o `/` e o `-` do formato pt-BR são aceitos como
  vieram do `toLocaleDateString` (ex.: `07/10, terça-feira`).
- **Saída**: `proximoJogo.horarioSaida.slice(0, 5)` (mesmo padrão de `JogosPage`).
- **Medalhão**: `<span className="medalhao">{adversarioLogo ? <img src={...} alt="" /> : iniciais(nome)}</span>`
  (reusa `lib/iniciais.ts`).
- **Barras** (`BarraProgresso`): `valor`/`maximo` normalizados em `0..100`; `marca` só é desenhada
  quando `marca < maximo` (para a ocupação usa `marca={ocupacaoMinimaVan}` e `maximo={capacidadeVan}`).
- **Links**: sempre `<Link to={...}>` do `react-router-dom` (nunca `window.location`).
- **Cada painel** usa `<PainelCartao titulo="…" icone="…">`; o link de ação no topo (`Abrir alocação`,
  `Abrir pagamentos`, `Abrir dia do jogo`) vai no slot `acao` do `PainelCartao`.
- **Próximos jogos**: `<ul className="lista-proximos">` com um `<li>` por jogo contendo
  `<Link to={`/alocacao?jogo=${id}`}>` → medalhão + `<span>{adversarioNome}</span>` +
  `<span className="selo selo-rota">{competicaoCodigo}</span>` + `<span className="quando">{dd/mm} · {horarioSaida.slice(0, 5)}</span>`;
  o rodapé é um `<p className="vazio">` com `{jogosFuturos} jogos futuros` (prefixado por `… e mais {jogosFuturos - 5} ` quando `jogosFuturos > 5`).
- **Cadastros**: `<div className="kpis">` com 4 `<Link className="kpi">` (para `/participantes`,
  `/grupos`, `/adversarios`, `/competicoes`), cada um com `<span className="kpi-valor">{n}</span>` e
  `<span className="kpi-rotulo">{Participantes|Grupos|Adversários|Competições}</span>`.
- **Ausência de próximo jogo**: heroi e "Próximos jogos" viram `.estado-vazio` com `Nenhum jogo futuro
  cadastrado.` + `<Link to="/jogos">Ver jogos</Link>`; "Ocupação por rota" mostra
  `Nenhum convocado neste jogo ainda.` + `<Link to="/jogos">Ver jogos</Link>`; "Pagamentos" mostra o
  mesmo `Nenhum convocado neste jogo ainda.` (sem link, pois não há jogo para abrir); "Check-in" mostra
  `0 de 0` e o texto auxiliar `O check-in começa no dia do jogo.`; "Cadastros" continua com os números reais.
- **Próximo jogo sem convocados** (jogo existe, `rotas` vazio): "Ocupação por rota" mostra
  `Nenhum convocado neste jogo ainda.` + `<Link to={`/jogos/${id}/participantes`}>Convocar</Link>`;
  "Pagamentos" e "Check-in" seguem com os zeros e os links normais no topo do painel.

## Component: `frontend/src/components/BarraProgresso.tsx` (novo)

```tsx
interface Props {
  valor: number;
  maximo: number;
  marca?: number;
  rotulo: string;
}

export default function BarraProgresso({ valor, maximo, marca, rotulo }: Props) {
  const pct = (n: number) => `${maximo > 0 ? Math.min(100, Math.max(0, (n / maximo) * 100)) : 0}%`;

  return (
    <div
      className="barra"
      role="progressbar"
      aria-label={rotulo}
      aria-valuenow={valor}
      aria-valuemin={0}
      aria-valuemax={maximo}
    >
      <span className="barra-preenchida" style={{ width: pct(valor) }} />
      {marca !== undefined && marca < maximo && (
        <span className="barra-marca" style={{ left: pct(marca) }} aria-hidden="true" />
      )}
    </div>
  );
}
```

## Component: `frontend/src/components/PainelCartao.tsx` (novo)

```tsx
interface Props {
  titulo: string;
  icone?: NomeIcone;
  acao?: ReactNode;
  children: ReactNode;
}
// <section className="painel-cartao">
//   <header className="painel-topo">
//     <h2>{icone && <Icone nome={icone} tamanho={16} />}{titulo}</h2>
//     {acao}
//   </header>
//   {children}
// </section>
```

## Component: `frontend/src/lib/navegacao.ts` (novo)

Fonte única dos destinos (rota + rótulo + ícone), usada por `Layout`, `BarraInferior` e `FolhaMais` —
evita que a mesma rota apareça com rótulo ou ícone diferente nas três navegações.

```ts
import type { NomeIcone } from '../components/Icone';

export interface ItemNav {
  para: string;
  label: string;
  icone: NomeIcone;
}

export const NAVEGACAO_PRINCIPAL: ItemNav[] = [
  { para: '/inicio', label: 'Início', icone: 'inicio' },
  { para: '/jogos', label: 'Jogos', icone: 'jogos' },
  { para: '/alocacao', label: 'Alocação', icone: 'alocacao' },
  { para: '/pagamentos', label: 'Pagamentos', icone: 'pagamentos' },
  { para: '/lista', label: 'Lista oficial', icone: 'lista' },
  { para: '/dia-do-jogo', label: 'Dia do jogo', icone: 'embarque' },
];

export const CADASTROS: ItemNav[] = [
  { para: '/grupos', label: 'Grupos', icone: 'grupos' },
  { para: '/participantes', label: 'Participantes', icone: 'participantes' },
  { para: '/adversarios', label: 'Adversários', icone: 'adversarios' },
  { para: '/competicoes', label: 'Competições', icone: 'competicoes' },
];

export const ABAS_MOBILE: ItemNav[] = NAVEGACAO_PRINCIPAL.filter(
  (item) => item.para !== '/lista' && item.para !== '/dia-do-jogo',
);

const ORDEM_MAIS = [
  '/grupos',
  '/participantes',
  '/lista',
  '/dia-do-jogo',
  '/adversarios',
  '/competicoes',
];

export const DESTINOS_MAIS: ItemNav[] = ORDEM_MAIS.map(
  (para) => [...NAVEGACAO_PRINCIPAL, ...CADASTROS].find((item) => item.para === para) as ItemNav,
);
```

## Component: `frontend/src/components/BarraInferior.tsx` (novo)

```tsx
interface Props {
  aberta: boolean;
  onAbrirMais: () => void;
  refMais: RefObject<HTMLButtonElement>;
}
```

- `const location = useLocation();` e
  `const rotaSecundaria = DESTINOS_MAIS.some((destino) => destino.para === location.pathname);`
- `<nav className="barra-inferior" aria-label="Navegação principal">` com um `<NavLink>` por item de
  `ABAS_MOBILE` (`className={({ isActive }) => (isActive ? 'aba ativa' : 'aba')}`, ícone 20 + rótulo) e,
  no fim, o botão `Mais`: `className={rotaSecundaria ? 'aba ativa' : 'aba'}`, `onClick={onAbrirMais}`,
  `aria-haspopup="dialog"`, `aria-expanded={aberta}`, `ref={refMais}`, ícone `mais` + rótulo `Mais`.
- A barra é sempre renderizada; o CSS a esconde fora de `≤ 820px`.

## Component: `frontend/src/components/FolhaMais.tsx` (novo)

```tsx
interface Props {
  aberta: boolean;
  onFechar: () => void;
}
import { DESTINOS_MAIS } from '../lib/navegacao'; // 6 destinos, nesta ordem
```

- Quando `aberta`: `<button type="button" className="folha-fundo" aria-label="Fechar menu" onClick={onFechar} />`
  + `<div className="folha-mais" role="dialog" aria-modal="true" aria-label="Mais opções">` com
  cabeçalho (título `Mais` + botão `Fechar` com `ref`, recebendo foco ao abrir) e um `<NavLink>` por
  item de `DESTINOS_MAIS` (cada um chama `onFechar` no `onClick`).
- `useEffect` com listener de `keydown` fechando em `Escape` quando aberta.
- Ao fechar, `Layout` devolve o foco para `refMais.current?.focus()`.

## Component: `frontend/src/components/Layout.tsx` (modificado)

```tsx
import { CADASTROS, NAVEGACAO_PRINCIPAL } from '../lib/navegacao';

const ROTAS_CADASTRO = CADASTROS.map((item) => item.para);
```

- Estado `maisAberto` (`useState(false)`) + `refMais` (`useRef<HTMLButtonElement>(null)`);
  `useLocation()` para calcular `cadastroAtivo = ROTAS_CADASTRO.includes(location.pathname)`.
- `<nav>` com os 6 `NavLink` de `NAVEGACAO_PRINCIPAL` + `<details className="menu-cadastros">` (`<summary className={cadastroAtivo ? 'ativo' : undefined}>Cadastros</summary>` + `<div className="menu-cadastros-itens">` com os 4 links).
- `<BarraInferior aberta={maisAberto} onAbrirMais={() => setMaisAberto(true)} onFechar={() => setMaisAberto(false)} refMais={refMais} />`
  e `<FolhaMais aberta={maisAberto} onFechar={fecharMais} />`.
- O `<Link>` ativo dentro do `<details>` não fecha o `<details>` por si; adicionar um `onClick` que
  fecha o `<details>` (`detailsRef.current?.removeAttribute('open')`) para o menu não ficar aberto
  após navegar.

## Component: `frontend/src/components/SeletorOrdenacao.tsx` (novo)

```tsx
interface Props<C extends string> {
  campos: { valor: C; label: string }[];
  campoAtivo: C;
  direcao: Direcao;
  onOrdenar: (campo: C) => void;
}
```

- Renderiza `<div className="ordenar-mobile">` com
  `<label>Ordenar por <select value={campoAtivo} onChange={(e) => onOrdenar(e.target.value as C)}>` e
  um `<button type="button">` com `{direcao === 'asc' ? '▲' : '▼'}` e `aria-label` `Ordem crescente`/`Ordem decrescente`.
- Usado em `GruposPage` (`nome`, `rota`, `participantes`) e `ParticipantesPage` (`nome`, `rota`, `grupo`),
  logo antes do `TabelaRolavel`, com os mesmos `campo`/`direcao`/`ordenarPor` do hook.

## Component: `frontend/src/hooks/useJogoDaUrl.ts` (novo)

```ts
export function useJogoDaUrl(
  jogos: { id: string }[],
  jogoId: string,
  selecionar: (id: string) => void,
): void {
  const [params] = useSearchParams();
  const aplicado = useRef(false);

  useEffect(() => {
    if (aplicado.current || jogos.length === 0) return;
    aplicado.current = true;
    const alvo = params.get('jogo');
    if (alvo && alvo !== jogoId && jogos.some((jogo) => jogo.id === alvo)) {
      selecionar(alvo);
    }
  }, [jogos, jogoId, params, selecionar]);
}
```

Aplicação por tela:

| Tela | `selecionar` | Observação |
|---|---|---|
| `AlocacaoPage` | `setJogoId` | o `useEffect([jogoId])` existente já carrega a alocação |
| `PagamentosPage` | `setJogoId` | o `useEffect([jogoId])` existente já carrega o jogo |
| `ListaPage` | `setJogoId` | apenas seleciona; não gera a lista |
| `DiaDoJogoPage` | `selecionarJogo` (persiste no `localStorage`) | o efeito do valor salvo passa a ignorar quando o `?jogo=` da URL é **válido** — `const alvoDaUrlValido = alvoDaUrl !== null && jogos.some((jogo) => jogo.id === alvoDaUrl);` e `if (jogos.length === 0 \|\| jogoId !== '' \|\| alvoDaUrlValido) return;` (deps `[jogos, jogoId, alvoDaUrlValido]`). `?jogo=` válido tem precedência; id inválido é ignorado e o valor salvo continua sendo restaurado |

## Component: `frontend/src/App.tsx` e `LoginPage.tsx` (modificados)

```diff
-        <Route path="/" element={<Navigate to="/grupos" replace />} />
+        <Route path="/" element={<Navigate to="/inicio" replace />} />
+        <Route path="/inicio" element={<InicioPage />} />
```

```diff
-  if (token) {
-    return <Navigate to="/grupos" replace />;
-  }
+  if (token) {
+    return <Navigate to="/inicio" replace />;
+  }
...
-      navigate('/grupos', { replace: true });
+      navigate('/inicio', { replace: true });
```

## Component: `frontend/src/components/Icone.tsx` (modificado)

Adicionar ao union `NomeIcone` e a `CAMINHOS`:

| Nome | Traçado (SVG 24×24, stroke) |
|---|---|
| `inicio` | `M3 10.5 12 3l9 7.5M5 9.5V20a1 1 0 0 0 1 1h4v-6h4v6h4a1 1 0 0 0 1-1V9.5` |
| `mais` | `M4 4h6v6H4zM14 4h6v6h-6zM4 14h6v6H4zM14 14h6v6h-6z` (grade de 4 quadrados) |
| `fechar` | `M18 6 6 18M6 6l12 12` |
| `atualizar` | `M21 12a9 9 0 1 1-3-6.7M21 4v5h-5` |

## Component: `frontend/src/index.css` (modificado)

### 1. Tokens novos em `:root` (junto aos derivados existentes)

```css
--heroi-fundo: linear-gradient(150deg, #1b1b20 0%, var(--ink) 62%);
--heroi-texto: #f6f5f2;
--heroi-realce: rgba(200, 162, 74, 0.22);
--barra-trilha: #e9e6df;
--barra-marca: var(--gold);
--esqueleto-1: #eeece7;
--esqueleto-2: #f7f6f3;
--folha-fundo: rgba(11, 11, 13, 0.45);
```

### 2. Componentes novos (bloco `/* ---------- Início / painéis ---------- */`)

```css
.painel-grid { display: grid; grid-template-columns: repeat(auto-fit, minmax(min(100%, 300px), 1fr)); gap: 1rem; align-items: start; }
.painel-cartao { display: flex; flex-direction: column; gap: .75rem; background: var(--surface); border: 1px solid var(--line); border-radius: var(--raio-g); padding: 1rem 1.1rem; box-shadow: var(--sombra-1); }
.painel-topo { display: flex; align-items: center; gap: .5rem; }
.painel-topo h2 { flex: 1; margin: 0; font-size: 1rem; display: flex; align-items: center; gap: .45rem; }
.painel-topo a { font-size: .82rem; font-weight: 650; color: var(--dourado-texto); text-decoration: none; }
.kpi { display: flex; flex-direction: column; gap: .1rem; text-decoration: none; color: inherit; }
.kpi-valor { font-size: 1.6rem; font-weight: 750; letter-spacing: -.02em; line-height: 1.1; }
.kpi-rotulo { font-size: .72rem; font-weight: 700; letter-spacing: .06em; text-transform: uppercase; color: var(--ink-muted); }
.kpis { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: .75rem; }

.barra { position: relative; height: 10px; border-radius: 999px; background: var(--barra-trilha); overflow: hidden; }
.barra-preenchida { display: block; height: 100%; border-radius: 999px; background: var(--ink); transition: width .3s ease; }
.barra-marca { position: absolute; top: -2px; bottom: -2px; width: 2px; background: var(--barra-marca); }

.heroi { grid-column: 1 / -1; display: flex; flex-direction: column; gap: .9rem; padding: 1.25rem; border-radius: var(--raio-g); background: var(--heroi-fundo); color: var(--heroi-texto); box-shadow: var(--sombra-2); }
.heroi-topo { display: flex; align-items: center; gap: .85rem; }
.heroi-topo h2 { margin: 0; font-size: clamp(1.1rem, 1rem + .6vw, 1.4rem); color: inherit; }
.heroi-dados { display: flex; flex-wrap: wrap; gap: .45rem; }
.heroi .selo:not(.selo-contagem) { background: var(--heroi-realce); border-color: transparent; color: var(--heroi-texto); }
.heroi .medalhao { width: 56px; height: 56px; background: var(--ink-contraste); color: var(--ink); }
.selo-contagem { background: var(--gold); border-color: var(--gold); color: var(--ink); font-weight: 750; }

.botao-link { display: inline-flex; align-items: center; gap: .4rem; padding: .5rem .85rem; border: 1px solid var(--line-strong); border-radius: var(--raio-p); background: var(--surface); color: var(--ink); font-size: .9rem; font-weight: 600; text-decoration: none; }
.botao-link:hover { background: var(--surface-muted); border-color: var(--ink-muted); }
.heroi .botao-link { background: var(--ink-contraste); border-color: transparent; }
.heroi .botao-link.destaque { background: var(--gold); font-weight: 700; }

.estado-vazio { display: flex; flex-direction: column; align-items: center; gap: .45rem; padding: 1.25rem .5rem; text-align: center; color: var(--ink-muted); font-size: .9rem; }
.estado-vazio a { font-weight: 650; color: var(--dourado-texto); }
.heroi .estado-vazio { color: var(--heroi-texto); }
.heroi .estado-vazio a { color: var(--gold); }

.esqueleto { min-height: 112px; border-radius: var(--raio-g); background: linear-gradient(90deg, var(--esqueleto-1) 25%, var(--esqueleto-2) 37%, var(--esqueleto-1) 63%); background-size: 400% 100%; animation: brilhar 1.4s ease infinite; }
.esqueleto.heroi-esqueleto { grid-column: 1 / -1; min-height: 168px; }
@keyframes brilhar { from { background-position: 100% 0; } to { background-position: 0 0; } }

.ordenar-mobile { display: none; }

.lista-proximos { list-style: none; margin: 0; padding: 0; display: flex; flex-direction: column; gap: .35rem; }
.lista-proximos a { display: flex; align-items: center; gap: .6rem; padding: .45rem .55rem; border: 1px solid var(--line); border-radius: var(--raio); color: inherit; text-decoration: none; }
.lista-proximos a:hover { background: var(--realce-hover); border-color: var(--line-strong); }
.lista-proximos .medalhao { width: 32px; height: 32px; font-size: .72rem; }
.lista-proximos .quando { margin-left: auto; font-size: .78rem; color: var(--ink-muted); white-space: nowrap; }
```

### 3. Navegação (bloco `/* ---------- Barra inferior / folha ---------- */`)

```css
.barra-inferior { display: none; }
.folha-fundo, .folha-mais, .chat-fundo { display: none; }
.menu-cadastros { position: relative; }
.menu-cadastros summary { display: inline-flex; align-items: center; gap: .4rem; list-style: none; cursor: pointer; padding: .42rem .7rem; border-radius: 999px; font-size: .9rem; font-weight: 550; color: var(--topo-texto-suave); }
.menu-cadastros summary::-webkit-details-marker { display: none; }
.menu-cadastros summary:hover { color: var(--ink-contraste); background: var(--topo-hover); }
.menu-cadastros summary.ativo { color: var(--ink); background: var(--ink-contraste); font-weight: 650; }
.menu-cadastros-itens { position: absolute; top: calc(100% + .35rem); right: 0; z-index: 45; min-width: 210px; display: flex; flex-direction: column; gap: .1rem; padding: .4rem; background: var(--ink); border: 1px solid var(--topo-borda); border-radius: var(--raio); box-shadow: var(--sombra-3); }
.menu-cadastros-itens a { display: flex; align-items: center; gap: .5rem; padding: .5rem .6rem; border-radius: var(--raio-p); color: var(--topo-texto-suave); text-decoration: none; font-size: .9rem; }
.menu-cadastros-itens a:hover { background: var(--topo-hover); color: var(--ink-contraste); }
.menu-cadastros-itens a[aria-current='page'] { background: var(--ink-contraste); color: var(--ink); font-weight: 650; }
```

### 4. Regra base do `.tabela-rolavel` (todas as larguras)

```css
.tabela-rolavel { overflow-x: auto; -webkit-overflow-scrolling: touch; }
```

(hoje só existe dentro do `@media (max-width: 820px)` — move-se para a base; a regra do media 820
apenas mantém `white-space: nowrap`).

### 5. `@media (max-width: 820px)` — substituir o bloco atual

```css
@media (max-width: 820px) {
  .topo { align-items: center; gap: .6rem; padding: .55rem .9rem; }
  .marca { margin-right: auto; }
  .topo nav { display: none; }

  .conteudo { padding: 1.1rem .9rem calc(5.5rem + env(safe-area-inset-bottom)); }
  .pagina-topo { align-items: stretch; }
  .pagina-topo .acoes { margin-left: 0; }
  .formulario { flex-direction: column; align-items: stretch; }
  .formulario .acoes { flex-direction: row; }

  /* Alvos de toque (FR-007) */
  button, input, select, .botao-link, .toque-44 { min-height: 44px; }
  .acoes.compactas button, td .acoes button { min-height: 44px; padding: .5rem .7rem; font-size: .85rem; }
  th .ordenar { min-height: 44px; }
  .pessoa { min-height: 44px; }
  .chat-biriba-chips button { min-height: 44px; }
  .toque-44 { display: inline-flex; align-items: center; justify-content: center; min-width: 44px; }

  .tabela-rolavel table { white-space: nowrap; box-shadow: none; }
  th, td { padding: .6rem .65rem; }

  /* Barra inferior */
  .barra-inferior { display: flex; position: fixed; left: 0; right: 0; bottom: 0; z-index: 40; background: var(--topo-fundo); border-top: 1px solid var(--topo-borda); padding-bottom: env(safe-area-inset-bottom); backdrop-filter: saturate(140%) blur(8px); }
  .aba { flex: 1 1 0; display: flex; flex-direction: column; align-items: center; justify-content: center; gap: .15rem; min-height: 52px; padding: .35rem .25rem; border: 0; border-radius: 0; background: transparent; color: var(--topo-texto-suave); font-size: .7rem; font-weight: 650; text-decoration: none; }
  .aba svg { width: 20px; height: 20px; }
  .aba:hover { background: var(--topo-hover); }
  .aba.ativa { color: var(--ink-contraste); background: var(--topo-hover-forte); }

  .folha-fundo { display: block; position: fixed; inset: 0; z-index: 50; border: 0; border-radius: 0; padding: 0; background: var(--folha-fundo); }
  .folha-fundo:hover, .folha-fundo:active { background: var(--folha-fundo); transform: none; }
  .folha-mais { display: flex; position: fixed; left: 0; right: 0; bottom: 0; z-index: 51; flex-direction: column; gap: .3rem; padding: .75rem .9rem calc(1rem + env(safe-area-inset-bottom)); background: var(--surface); border-radius: var(--raio-g) var(--raio-g) 0 0; box-shadow: var(--sombra-3); }
  .folha-mais-topo { display: flex; align-items: center; justify-content: space-between; gap: .5rem; }
  .folha-mais a { display: flex; align-items: center; gap: .6rem; min-height: 48px; padding: .45rem .6rem; border-radius: var(--raio); color: var(--ink); font-weight: 600; text-decoration: none; }
  .folha-mais a[aria-current='page'] { background: var(--gold-soft); color: var(--dourado-texto); }

  .biriba-fab { bottom: calc(4.75rem + env(safe-area-inset-bottom)); right: 1rem; }
}
```

### 6. `@media (max-width: 640px)` — cartões, ordenação e chat

```css
@media (max-width: 640px) {
  /* Tabelas em cartões (FR-008) */
  .tabela-rolavel { overflow-x: visible; }
  .tabela-rolavel table { display: block; background: transparent; border: 0; border-radius: 0; white-space: normal; box-shadow: none; }
  .tabela-rolavel thead { position: absolute; width: 1px; height: 1px; overflow: hidden; clip-path: inset(50%); white-space: nowrap; }
  .tabela-rolavel tbody { display: flex; flex-direction: column; gap: .6rem; }
  .tabela-rolavel tr { display: flex; flex-direction: column; background: var(--surface); border: 1px solid var(--line); border-radius: var(--raio-g); padding: .35rem .8rem; box-shadow: var(--sombra-1); }
  .tabela-rolavel td { display: flex; align-items: center; justify-content: space-between; gap: .75rem; padding: .4rem 0; border-bottom: 1px solid var(--line); white-space: normal; }
  .tabela-rolavel tr td:last-child { border-bottom: none; }
  .tabela-rolavel td[data-label]::before { content: attr(data-label); flex: 0 0 auto; font-size: .72rem; font-weight: 700; letter-spacing: .05em; text-transform: uppercase; color: var(--ink-muted); }
  .tabela-rolavel td.vazio { justify-content: flex-start; }
  .tabela-rolavel td.td-acoes { flex-wrap: wrap; }
  .tabela-rolavel td.td-acoes .acoes { width: 100%; }
  .tabela-rolavel td.td-acoes .acoes button { flex: 1 1 auto; }

  .ordenar-mobile { display: flex; align-items: flex-end; gap: .5rem; margin-bottom: .75rem; }
  .ordenar-mobile label { flex: 1; display: flex; flex-direction: column; gap: .3rem; font-size: .78rem; font-weight: 650; letter-spacing: .03em; text-transform: uppercase; color: var(--ink-muted); }
  .ordenar-mobile button { min-width: 44px; }

  /* Chat em tela cheia (FR-010) */
  .chat-biriba { width: 100vw; max-width: 100vw; border-radius: 0; }
  .chat-biriba-composer { padding-bottom: calc(.7rem + env(safe-area-inset-bottom)); }
  .chat-fundo { display: block; position: fixed; inset: 0; z-index: 44; border: 0; border-radius: 0; padding: 0; background: var(--folha-fundo); }
  .chat-fundo:hover, .chat-fundo:active { background: var(--folha-fundo); transform: none; }
}
```

### 7. Ajustes pontuais nas regras base

- `input[type='checkbox']`: `width: 20px; height: 20px;` (era 18px).
- `.pessoa`: remover `touch-action: none` e usar `touch-action: manipulation`; adicionar `min-width: 0`.
- `.pessoa > .pessoa-nome` (novo span no `PessoaArrastavel`, ver abaixo): `min-width: 0; overflow: hidden; text-overflow: ellipsis; white-space: nowrap;`
- `.quadro`: `grid-template-columns: repeat(auto-fit, minmax(min(100%, 250px), 1fr))`.
- `.embarque-nome`, `.cartao p`, `.lista`: `overflow-wrap: anywhere`.
- `.lista`: remover `overflow-x: auto` (com `pre-wrap` + `overflow-wrap` não há mais rolagem horizontal).
- `.medalhao.grande` permanece; `.medalhao` ganha `overflow: hidden` (já tem) e o tamanho do heroi vem de `.heroi .medalhao`.

## Component: `frontend/src/pages/AlocacaoPage.tsx` (modificado)

```diff
-  DndContext,
-  KeyboardSensor,
-  PointerSensor,
+  DndContext,
+  KeyboardSensor,
+  MouseSensor,
+  TouchSensor,
...
   const sensors = useSensors(
-    useSensor(PointerSensor, { activationConstraint: { distance: 6 } }),
+    useSensor(MouseSensor, { activationConstraint: { distance: 6 } }),
+    useSensor(TouchSensor, { activationConstraint: { delay: 250, tolerance: 10 } }),
     useSensor(KeyboardSensor),
   );
```

- `PessoaArrastavel` ganha a prop `nome: string` e passa a renderizar
  `<li …><span className="pessoa-nome">{nome}</span>{children}</li>`, com `children` contendo **só** os
  selos (`.selo-rota`/`.marca`). As 3 chamadas existentes (lista da van, lista da spin e lista
  "Em espera") passam a `nome={rotuloDoParticipante(participanteId)}`, deixando os selos em `children`.
- `useSearchParams` + `useJogoDaUrl(jogos, jogoId, setJogoId)` (FR-004).
- `collisionDetection={pointerWithin}` permanece.

## Component: `frontend/src/components/ChatBiriba.tsx` (modificado)

- No fragmento já retornado (`<><aside …>…</aside>{!aberto && <button className="biriba-fab">…}`), inserir
  **antes** do `<aside>`:
  `{aberto && <button type="button" className="chat-fundo" aria-label="Fechar Biriba" onClick={() => setAberto(false)} />}`
  (o `.chat-fundo` só fica visível em `≤ 640px`; em desktop o painel continua lateral).
- O botão `Fechar` **já existe** no `.chat-biriba-topo` (`onClick={() => setAberto(false)}`): acrescentar
  `ref={refFechar}` a ele; a altura ≥ 44px vem da regra global `button { min-height: 44px }` do
  `@media (max-width: 820px)` (a regra base `.chat-biriba-topo .acoes button` não declara `min-height`,
  logo não conflita).
- `useEffect` que, quando `aberto` passa a `true` e `window.matchMedia('(max-width: 640px)').matches` é
  verdadeiro, chama `refFechar.current?.focus()`.
- `useEffect` de `keydown` fechando em `Escape` quando `aberto`; ao fechar, foco em
  `document.querySelector<HTMLButtonElement>('.biriba-fab')?.focus()`.
- Nenhuma mudança nas chamadas de API nem no estado das mensagens.

## Component: tabelas — mapa de `data-label`

| Arquivo | Colunas com `data-label` | Célula de ações |
|---|---|---|
| `GruposPage.tsx` | `Nome`, `Rota`, `Participantes` | `td.td-acoes` (Editar/Excluir) |
| `ParticipantesPage.tsx` | `Nome`, `WhatsApp`, `Rota`, `Grupo` | `td.td-acoes` |
| `JogosPage.tsx` | `Código`, `Adversário`, `Data`, `Saída`, `Embarque` | `td.td-acoes` (4 botões) |
| `PagamentosPage.tsx` | `Participante`, `Rota`, `Grupo`, `Status` | `td.td-acoes` |
| `JogoParticipantesPage.tsx` | `Vai` (checkbox em `.toque-44`), `Nome`, `Rota`, `Grupo`, `Pago` | — |

A célula de vazio (`<td colSpan className="vazio">`) **não** recebe `data-label`.
Em `JogoParticipantesPage.tsx`, remover o único `style={{ marginLeft: '0.4rem' }}` existente
(`<span className="selo selo-parcial" style={{ marginLeft: '0.4rem' }}>`) e acrescentar
`margin-left: 0.4rem;` à regra `.selo-parcial` no `index.css` (bloco base; hoje ela não tem margem).
`.selo-parcial` é usado só nesse arquivo.

## Data Flow

1. `LoginPage` → `POST /api/auth/login` → `navigate('/inicio')`.
2. `InicioPage` → `GET /api/painel` (uma chamada) → `PainelService.ObterAsync()`:
   `TimeProvider` → `hojeBrasilia`; `IJogoRepository.GetAllAsync()` → futuros ordenados;
   `AlocacaoService.ObterResumoAsync(proximo.Id)` → `rotas`;
   `ConvocacaoService.ListarAsync(proximo.Id)` → `convocacao`;
   `CheckinService.ListarAsync(proximo.Id)` → `checkin`;
   quatro `GetAllAsync` → `cadastros`.
3. `InicioPage` renderiza os painéis; cada atalho navega para `?jogo=<id>`; a tela de destino aplica
   o parâmetro uma vez (`useJogoDaUrl`) e segue com as chamadas que já faz hoje.
4. `BarraInferior`/`FolhaMais` apenas navegam entre rotas existentes.

## Data Structures

Sem alteração de schema, entidades ou migrations. Único contrato novo (`GET /api/painel`), exemplo:

```json
{
  "agoraUtc": "2026-10-07T15:00:00Z",
  "hojeBrasilia": "2026-10-07",
  "proximoJogo": {
    "id": "…", "competicaoId": "…", "competicaoNome": "Brasileirão 2026", "competicaoCodigo": "BR-26",
    "adversarioId": "…", "adversarioNome": "Vasco", "adversarioLogo": null,
    "data": "2026-10-07T00:00:00Z", "horarioSaida": "17:00:00", "pontoEmbarque": "Praça 14 bis"
  },
  "ehDiaDoJogo": true,
  "diasAteProximoJogo": 0,
  "jogosFuturos": 3,
  "proximosJogos": [{ "…": "mesmo formato de proximoJogo" }],
  "rotas": [
    {
      "rota": "Quitandinha", "confirmados": 12, "pendentes": 2,
      "capacidadeVan": 15, "ocupacaoMinimaVan": 12, "capacidadeSpin": 6,
      "vanPossivel": true, "faltamParaVan": 0,
      "mensagem": "12 confirmados: van possível."
    }
  ],
  "convocacao": { "total": 14, "pagos": 12, "naoPagos": 2 },
  "checkin": { "embarcados": 5, "total": 14 },
  "cadastros": { "participantes": 87, "grupos": 12, "adversarios": 9, "competicoes": 3 }
}
```

## File / Module Layout

**Novos (backend):**
`backend/src/CaronaAlvinegra.Application/Dtos/PainelDtos.cs`,
`backend/src/CaronaAlvinegra.Application/Services/LogoAdversario.cs`,
`backend/src/CaronaAlvinegra.Application/Services/PainelService.cs`,
`backend/src/CaronaAlvinegra.Api/Controllers/PainelController.cs`,
`backend/tests/CaronaAlvinegra.Domain.Tests/PainelServiceTests.cs`.

**Modificados (backend):** `backend/src/CaronaAlvinegra.Api/Program.cs` (2 registros) e
`backend/src/CaronaAlvinegra.Application/Services/AdversarioService.cs` (passa a usar `LogoAdversario.DataUrl`).

**Novos (frontend):**
`frontend/src/pages/InicioPage.tsx`,
`frontend/src/lib/navegacao.ts`,
`frontend/src/components/BarraInferior.tsx`,
`frontend/src/components/FolhaMais.tsx`,
`frontend/src/components/PainelCartao.tsx`,
`frontend/src/components/BarraProgresso.tsx`,
`frontend/src/components/SeletorOrdenacao.tsx`,
`frontend/src/hooks/useJogoDaUrl.ts`.

**Modificados (frontend):**
`frontend/src/App.tsx`, `frontend/src/pages/LoginPage.tsx`, `frontend/src/components/Layout.tsx`,
`frontend/src/components/Icone.tsx`, `frontend/src/components/ChatBiriba.tsx`,
`frontend/src/api/client.ts`, `frontend/src/types/index.ts`, `frontend/src/index.css`,
`frontend/src/pages/AlocacaoPage.tsx`, `frontend/src/pages/ListaPage.tsx`,
`frontend/src/pages/PagamentosPage.tsx`, `frontend/src/pages/DiaDoJogoPage.tsx`,
`frontend/src/pages/JogoParticipantesPage.tsx`, `frontend/src/pages/GruposPage.tsx`,
`frontend/src/pages/ParticipantesPage.tsx`, `frontend/src/pages/JogosPage.tsx`,
`frontend/src/pages/JogoVansPage.tsx` (só o que for necessário para `overflow-wrap` — via CSS).

**Documentação:** `management/vision.md` (V14), `management/roadmap.md` (linha 270 + grafo),
`management/specs/270-painel-inicial-e-mobile/{requirements.md,design.md,task.md}`.

**Não modificados:** `backend/src/CaronaAlvinegra.Domain/**` (inclui `Alocador` e `SugestorVeiculos`),
`backend/src/CaronaAlvinegra.Infrastructure/**` (migrations e snapshot), `frontend/public/sw.js`,
`frontend/public/manifest.webmanifest`, `frontend/package.json`, `docker-compose.yml`, `deploy*.md`.

## Testing Strategy

| # | Verificação | Comando | Espera |
|---|---|---|---|
| 1 | Build backend | `env 'PROGRAMFILES(X86)=C:\Program Files (x86)' 'PROGRAMFILES=C:\Program Files' 'PROGRAMDATA=C:\ProgramData' 'APPDATA=%APPDATA%' 'LOCALAPPDATA=%LOCALAPPDATA%' MSBUILDDISABLENODEREUSE=1 dotnet build backend/CaronaAlvinegra.sln` (Lição L1) | 0 erros |
| 2 | Testes backend | idem, `dotnet test backend/CaronaAlvinegra.sln` | 0 falhas; `PainelServiceTests` presente |
| 3 | Relógio injetado | `grep -n 'TimeProvider' backend/src/CaronaAlvinegra.Application/Services/PainelService.cs backend/src/CaronaAlvinegra.Api/Program.cs` | encontra; `grep -n 'DateTime.UtcNow\|DateTime.Now' …/PainelService.cs` **vazio** |
| 4 | Endpoint e logo | `grep -n 'api/painel' backend/src/CaronaAlvinegra.Api/Controllers/PainelController.cs`; `grep -n 'LogoAdversario.DataUrl' backend/src/CaronaAlvinegra.Application/Services/PainelService.cs backend/src/CaronaAlvinegra.Application/Services/AdversarioService.cs` | rota com `[Authorize]`; helper usado nos dois serviços |
| 5 | Typecheck | `cd frontend && npx tsc --noEmit` | exit 0 |
| 6 | Build | `cd frontend && npm run build` | exit 0 |
| 7 | Budget de CSS | `gzip -c frontend/dist/assets/*.css \| wc -c` e `wc -c < …css` | ≤ 6144 e ≤ 26624 |
| 8 | Rota inicial | `grep -n "'/inicio'" frontend/src/App.tsx frontend/src/pages/LoginPage.tsx` | encontra (rota + 2 redirecionamentos) |
| 9 | Sem dependência nova | `git diff --exit-code frontend/package.json` | exit 0 |
| 10 | `data-label` nas 5 tabelas | `grep -c 'data-label' frontend/src/pages/{GruposPage,ParticipantesPage,JogosPage,PagamentosPage,JogoParticipantesPage}.tsx` | ≥ 1 em cada |
| 11 | Sem `touch-action: none` | `grep -n 'touch-action: none' frontend/src/index.css` | vazio |
| 12 | Sensores de toque | `grep -n 'PointerSensor' frontend/src/pages/AlocacaoPage.tsx` vazio; `grep -n 'TouchSensor' …` encontra | — |
| 13 | Sem `style` inline novo | `grep -rn 'style={{' frontend/src --include=*.tsx` | só `BarraProgresso.tsx` e o `transform` de `AlocacaoPage.tsx` |
| 14 | Domínio intacto | `git diff --exit-code backend/src/CaronaAlvinegra.Domain` | exit 0 |
| 15 | Migrations e PWA intactos | `git diff --exit-code backend/src/CaronaAlvinegra.Infrastructure/Migrations frontend/public` | exit 0 |
| 16 | Rastreabilidade | `grep -n 'V14\|painel-inicial-e-mobile' management/vision.md management/roadmap.md` | encontra |

**Checklist manual (celular 360×640 e tablet 768×1024, no navegador com DevTools):**

- [ ] `scrollWidth === clientWidth` em todas as telas listadas no FR-007 (sem rolagem horizontal).
- [ ] Barra inferior com 5 abas, todas com ≥ 48px de altura; `Mais` abre a folha; `Esc`/fundo fecham e o foco volta ao botão.
- [ ] Tabelas em cartões ≤ 640px com rótulos corretos e ordenação pelo `SeletorOrdenacao`; em 641–820px a tabela rola na horizontal.
- [ ] Alocação: rolar a tela com o dedo sobre uma pessoa rola a página; segurar 250 ms inicia o arrasto.
- [ ] Chat Biriba em tela cheia ≤ 640px, com fundo clicável e botão `Fechar`.
- [ ] Login cai em `/inicio`; `/` redireciona para `/inicio`.
- [ ] Painel mostra os números do `GET /api/painel` (conferir com o DevTools → Network) e cada atalho leva o `?jogo=<id>`.

## Migration / Rollback

- **Migração:** nenhuma (sem schema novo). O endpoint é aditivo e não altera dados.
- **Rollback do backend:** remover `PainelController.cs`, `PainelService.cs`, `PainelDtos.cs`, a
  linha do `Program.cs` e o arquivo de teste; nenhuma tabela é afetada.
- **Rollback do frontend:** `git revert` do commit do spec; o `index.css` volta aos breakpoints
  1020/820 e as rotas voltam a apontar `/grupos`.
- **Compatibilidade:** o `?jogo=` é ignorado por telas antigas; a falta do `GET /api/painel` (backend
  antigo) só quebra o `/inicio` — as demais rotas continuam funcionando.
