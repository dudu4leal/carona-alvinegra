# Spec 230: Previsão de demanda — passageiros e vans por rota — Design (Python + C#)

## Design Approach

O **modelo de ML** vive num serviço Python interno (`predictor/`, FastAPI + scikit-learn) — o sidecar do **ADR-007**. O **backend C#** continua dono do contrato e do domínio: monta o dataset a partir do PostgreSQL, chama `POST {Previsao:BaseUrl}/prever` através do port `IPrevisorDemanda` (implementado por um `HttpClient` tipado, como o adapter do LLM em ADR-006), aplica `SugestorVeiculos` (regra 12/15/6) e monta o texto determinístico. O `CopilotoService` (Biriba) só escolhe a consulta `previsao_demanda` — o texto vem do backend, nunca do LLM.

```
predictor/  (container interno, sem porta pública)
  FastAPI  POST /prever  (JSON camelCase)   GET /health
  modelo.py  OLS (scikit-learn) + atratividade + fallbacks (media-movel / sem-historico)

backend C#
  Domain         ObservacaoDemanda · DadosJogoAlvo · ResultadoPrevisao · SugestorVeiculos (12/15/6)
  Application    IPrevisorDemanda · PrevisaoDemandaService (dataset + PreverAsync + FormatarTexto)
                 PrevisaoOptions · PrevisaoDemandaDtos
  Infrastructure PrevisorDemandaPythonClient (HttpClient → predictor:8000)
  API            PrevisaoDemandaController (GET api/jogos/{jogoId}/previsao-demanda)
  Biriba         CopilotoService: consulta "previsao_demanda" → PrevisaoDemandaService

deploy  docker-compose: predictor (healthcheck, sem ports) · backend (Previsao__BaseUrl + depends_on)
```

O modelo é uma **regressão linear (OLS)** ajustada em memória a cada consulta sobre as observações (jogo × rota) extraídas de `CheckinsEmbarque` (Spec 211) e dos jogos (com `Competicao`/`Adversario` da Spec 220). O histórico é pequeno (dezenas de linhas, p = 6), então não há cache, treino assíncrono nem modelo versionado.

## Architecture Decisions

- **ADR-007 (novo):** Python/scikit-learn em sidecar interno; contrato HTTP JSON explícito; sem porta publicada; C# não duplica a matemática; degradação graciosa.
- **Contrato JSON camelCase entre C# e Python:** `data`/`horarioSaida` como strings `yyyy-MM-dd`/`HH:mm` (datas UTC do banco já reduzidas à parte de calendário — L3/L4; horário é o local de Brasília), `rota` como string, ids como GUID string. Evita fusos e números mágicos.
- **C# monta o dataset e filtra `Data < alvo.Data`; Python decide o modelo:** o C# já precisa dos dados para `Observacoes` e para o domínio; o Python recebe só as observações de treino (jogos anteriores) e aplica atratividade com filtro `data < data da observação` dentro dessa lista — matematicamente idêntico a filtrar sobre o histórico completo.
- **Fallbacks no Python:** `regressao` (≥ 20 observações e `matrix_rank(X) == 6`) → `media-movel` (janela 4 por rota) → `sem-historico`. `LinearRegression(fit_intercept=False)` (scikit-learn) com a coluna de intercepto explícita nas 6 features.
- **`SugestorVeiculos` fica em C# (Domain):** é regra de negócio determinística (12/15/6), não ML; o Python devolve só contagens e faixa.
- **Degradação graciosa (espelha ADR-006):** `Previsao:BaseUrl` ausente/inválida → `DomainException("Serviço de previsão não configurado.")`; predictor fora, timeout, não-2xx ou resposta inválida → `DomainException("Não foi possível obter a previsão de demanda. Tente novamente.")`. O resto do sistema não depende do predictor.
- **`dotnet test` não precisa de Python:** o cliente HTTP é testado com `StubHttpMessageHandler` (padrão de `LlmProviderTests`) e o serviço com `FakePrevisorDemanda`.
- **Sem artefato de modelo:** o mesmo banco + o mesmo container (deps fixadas) geram sempre o mesmo modelo e o mesmo resultado.
- **Classificação de rota pelo participante:** `Embarcados` usa `Participante.Rota` (rota de origem da pessoa), estável mesmo se a alocação mudar.
- **`Alocador` intocado:** a constante `OcupacaoMinimaVan = 12` é declarada em `SugestorVeiculos` (o `Alocador` mantém a sua).

## Component: serviço Python `predictor/`

### `predictor/requirements.txt`

```
fastapi==0.115.6
uvicorn==0.32.1
pydantic==2.10.3
scikit-learn==1.5.2
numpy==2.1.3
pytest==8.3.4
httpx==0.28.1
```

> Versões fixadas para reprodutibilidade. `pytest`/`httpx` ficam no mesmo arquivo para o teste rodar na própria imagem (`docker compose run --rm --no-deps predictor pytest -q`). Se o PyPI do ambiente não tiver a versão exata no momento da implementação, ajustar **apenas o patch** mantendo a minor.

### `predictor/Dockerfile` (build context = raiz do repositório)

```dockerfile
FROM python:3.12-slim

WORKDIR /app

ENV PYTHONDONTWRITEBYTECODE=1 \
    PYTHONUNBUFFERED=1

COPY predictor/requirements.txt ./
RUN pip install --no-cache-dir -r requirements.txt

COPY predictor/app ./app
COPY predictor/tests ./tests
COPY predictor/pytest.ini ./pytest.ini

EXPOSE 8000

CMD ["uvicorn", "app.main:app", "--host", "0.0.0.0", "--port", "8000"]
```

### `predictor/pytest.ini`

```ini
[pytest]
pythonpath = .
testpaths = tests
```

> `pythonpath = .` põe a raiz (`/app` no container, `predictor/` local) no `sys.path`, então `from app.modelo import ...` funciona tanto em `docker compose run --rm --no-deps predictor pytest -q` quanto em `cd predictor && pytest -q`. Copiar `tests/` e `pytest.ini` na imagem é o que permite rodar o pytest dentro do próprio container.

### `predictor/app/__init__.py`

Arquivo vazio.

### `predictor/app/modelo.py`

```python
"""Modelo determinístico de previsão de demanda (jogo × rota)."""

from __future__ import annotations

import math
from dataclasses import dataclass
from datetime import date

import numpy as np
from sklearn.linear_model import LinearRegression

MINIMO_OBSERVACOES = 20
JANELA_MEDIA_MOVEL = 4
SUAVIZACAO = 5.0
ROTAS = ("Quitandinha", "Bingen")


@dataclass(frozen=True)
class Observacao:
    data: str            # "YYYY-MM-DD"
    horario_saida: str   # "HH:MM"
    adversario_id: str
    competicao_id: str
    rota: str            # "Quitandinha" | "Bingen"
    embarcados: int


@dataclass(frozen=True)
class Alvo:
    data: str
    horario_saida: str
    adversario_id: str
    competicao_id: str


def _hora_em_horas(horario: str) -> float:
    horas, minutos = horario.split(":")
    return int(horas) + int(minutos) / 60.0


def _fim_de_semana(data: str) -> float:
    ano, mes, dia = (int(parte) for parte in data.split("-"))
    return 1.0 if date(ano, mes, dia).weekday() >= 5 else 0.0


def _arredondar(valor: float) -> int:
    """Meio para longe do zero (equivale ao MidpointRounding.AwayFromZero do C#)."""
    return math.floor(valor + 0.5) if valor >= 0 else math.ceil(valor - 0.5)


def _atratividade(observacoes, chave, valor_alvo, data_limite: str) -> float:
    anteriores = [o for o in observacoes if o.data < data_limite]

    if not anteriores:
        return 0.0

    media_geral = sum(o.embarcados for o in anteriores) / len(anteriores)
    do_mesmo = [o for o in anteriores if chave(o) == valor_alvo]

    if not do_mesmo:
        return media_geral

    media = sum(o.embarcados for o in do_mesmo) / len(do_mesmo)
    n = len(do_mesmo)
    return (n * media + SUAVIZACAO * media_geral) / (n + SUAVIZACAO)


def _features(observacoes, data, horario_saida, adversario_id, competicao_id, rota) -> list[float]:
    return [
        1.0,
        _fim_de_semana(data),
        _hora_em_horas(horario_saida),
        _atratividade(observacoes, lambda o: o.adversario_id, adversario_id, data),
        _atratividade(observacoes, lambda o: o.competicao_id, competicao_id, data),
        1.0 if rota == "Bingen" else 0.0,
    ]


def _rota_sem_previsao(rota: str) -> dict:
    return {"rota": rota, "previsto": None, "faixa_min": None, "faixa_max": None}


def _faixa(rota: str, previsto: int, erro: int) -> dict:
    return {
        "rota": rota,
        "previsto": previsto,
        "faixa_min": max(0, previsto - erro),
        "faixa_max": previsto + erro,
    }


def _tentar_regressao(observacoes, alvo: Alvo):
    linhas = [
        _features(observacoes, o.data, o.horario_saida, o.adversario_id, o.competicao_id, o.rota)
        for o in observacoes
    ]
    x = np.array(linhas, dtype=float)
    y = np.array([o.embarcados for o in observacoes], dtype=float)

    if np.linalg.matrix_rank(x) < x.shape[1]:
        return None

    regressao = LinearRegression(fit_intercept=False)
    regressao.fit(x, y)

    ajustados = regressao.predict(x)
    erro = max(1, _arredondar(float(np.mean(np.abs(y - ajustados)))))

    rotas = []
    for rota in ROTAS:
        features_alvo = _features(
            observacoes, alvo.data, alvo.horario_saida, alvo.adversario_id, alvo.competicao_id, rota
        )
        bruto = float(regressao.predict(np.array([features_alvo], dtype=float))[0])
        rotas.append(_faixa(rota, max(0, _arredondar(bruto)), erro))

    return {"metodo": "regressao", "rotas": rotas}


def _media_movel_da_rota(observacoes, rota: str) -> dict:
    da_rota = [o for o in observacoes if o.rota == rota]

    if not da_rota:
        return _rota_sem_previsao(rota)

    da_rota = sorted(da_rota, key=lambda o: o.data)  # estável: preserva a ordem recebida nos empates
    janela = da_rota[-JANELA_MEDIA_MOVEL:]
    valores = [o.embarcados for o in janela]
    media = sum(valores) / len(valores)
    erro = max(1, _arredondar(sum(abs(v - media) for v in valores) / len(valores)))

    return _faixa(rota, _arredondar(media), erro)


def prever(observacoes: list[Observacao], alvo: Alvo) -> dict:
    ordenadas = sorted(observacoes, key=lambda o: o.data)

    if not ordenadas:
        return {"metodo": "sem-historico", "rotas": [_rota_sem_previsao(rota) for rota in ROTAS]}

    if len(ordenadas) >= MINIMO_OBSERVACOES:
        por_regressao = _tentar_regressao(ordenadas, alvo)

        if por_regressao is not None:
            return por_regressao

    return {"metodo": "media-movel", "rotas": [_media_movel_da_rota(ordenadas, rota) for rota in ROTAS]}
```

### `predictor/app/main.py`

```python
from fastapi import FastAPI
from pydantic import BaseModel, ConfigDict
from pydantic.alias_generators import to_camel

from .modelo import Alvo, Observacao, prever

app = FastAPI(title="Carona Alvinegra — Previsão de demanda")


class ModeloBase(BaseModel):
    model_config = ConfigDict(alias_generator=to_camel, populate_by_name=True)


class ObservacaoEntrada(ModeloBase):
    data: str
    horario_saida: str
    adversario_id: str
    competicao_id: str
    rota: str
    embarcados: int


class AlvoEntrada(ModeloBase):
    data: str
    horario_saida: str
    adversario_id: str
    competicao_id: str


class PreverEntrada(ModeloBase):
    observacoes: list[ObservacaoEntrada]
    alvo: AlvoEntrada


class RotaSaida(ModeloBase):
    rota: str
    previsto: int | None
    faixa_min: int | None
    faixa_max: int | None


class PreverSaida(ModeloBase):
    metodo: str
    rotas: list[RotaSaida]


@app.get("/health")
def health():
    return {"status": "ok"}


@app.post("/prever", response_model=PreverSaida)
def prever_demanda(entrada: PreverEntrada) -> PreverSaida:
    observacoes = [Observacao(**o.model_dump()) for o in entrada.observacoes]
    alvo = Alvo(**entrada.alvo.model_dump())
    return PreverSaida(**prever(observacoes, alvo))
```

> `populate_by_name=True` aceita chaves snake_case na entrada (o C# envia camelCase, que é o alias) e o FastAPI serializa a resposta pelos **aliases** (`metodo`, `rotas[].faixaMin`/`faixaMax`). Payload malformado → `422` (comportamento padrão do FastAPI; o cliente C# trata como falha).

### `predictor/tests/test_modelo.py` e `predictor/tests/test_api.py`

Cobrem os cenários da FR-002: `sem-historico`; `media-movel` com < 20; rota sem observação → `null`; regressão recuperando `y = 10 + 5·rotaBingen` (≥ 20 observações com features variadas; Bingen 15 / Quitandinha 10; erro `1` → faixas `14–16` e `9–11`); `previsto` negativo clampado em `0`; matriz singular (todas as observações no mesmo dia da semana e horário) cai para `media-movel`; `_arredondar` (2.5 → 3, -2.5 → -3, 2.4 → 2); determinismo (duas chamadas idênticas); `GET /health` 200; `POST /prever` com o contrato camelCase e ordem das rotas.

## Component: Docker Compose (`docker-compose.yml`)

Acrescentar o serviço `predictor` (mesmo nível de `db`, `backend`, `frontend`):

```yaml
  predictor:
    build:
      context: .
      dockerfile: predictor/Dockerfile
    restart: unless-stopped
    healthcheck:
      test: ["CMD-SHELL", "python -c \"import urllib.request; urllib.request.urlopen('http://127.0.0.1:8000/health')\""]
      interval: 10s
      timeout: 5s
      retries: 5
      start_period: 10s
```

No serviço `backend`, acrescentar em `environment`:

```yaml
      Previsao__BaseUrl: http://predictor:8000
```

E em `depends_on`:

```yaml
      predictor:
        condition: service_healthy
```

Sem `ports` no `predictor` (só a rede interna do Compose).

## Component: `deploy.md` e `management/arch.md` — documentação

### `deploy.md` — acrescentar ao final (depois de `## IA (opcional)`), exatamente:

```markdown
## Previsão de demanda (Spec 230)

A previsão de demanda (V12) é calculada por um serviço Python interno (`predictor/`, FastAPI +
scikit-learn, ADR-007), chamado pelo backend em `http://predictor:8000` (`Previsao__BaseUrl`).
O `predictor` **não publica porta** no host — só a rede interna do Compose o enxerga — e tem
healthcheck próprio (`python -c "import urllib.request; urllib.request.urlopen('http://127.0.0.1:8000/health')"`);
o `backend` só inicia depois que ele fica `healthy` (`depends_on: service_healthy`).

- Consumo adicional de memória: ~250–350 MB (rever o dimensionamento do VPS de 2 GB se necessário).
- Sem `Previsao__BaseUrl` ou com o `predictor` fora do ar, `GET /api/jogos/{id}/previsao-demanda`
  (e a consulta `previsao_demanda` do Biriba) respondem HTTP 400 `Serviço de previsão não configurado.`
  ou `Não foi possível obter a previsão de demanda. Tente novamente.`; o resto do sistema funciona igual.
- Testes do modelo: `docker compose run --rm --no-deps predictor pytest -q`.
```

### `management/arch.md` — na seção `## 1. Technical Architecture`, acrescentar (depois da linha `- **Platform:** ...`):

```markdown
- **Serviço auxiliar:** Previsão de demanda em Python (**FastAPI + scikit-learn**), container interno do Compose sem porta publicada (ADR-007).
```

## Component: `frontend` — nenhuma mudança

O chat Biriba já renderiza o tipo `resposta`; `api/client.ts` e `types` ficam iguais.

## Backend C# — Domain

### `backend/src/CaronaAlvinegra.Domain/Services/PrevisaoDemanda.cs` (novo)

```csharp
using CaronaAlvinegra.Domain.Enums;

namespace CaronaAlvinegra.Domain.Services;

public record ObservacaoDemanda(
    DateTime Data,
    TimeOnly HorarioSaida,
    Guid AdversarioId,
    Guid CompeticaoId,
    Rota Rota,
    int Embarcados);

public record DadosJogoAlvo(
    DateTime Data,
    TimeOnly HorarioSaida,
    Guid AdversarioId,
    Guid CompeticaoId);

public record ResultadoPrevisaoRota(
    Rota Rota,
    int? Previsto,
    int? FaixaMin,
    int? FaixaMax);

public record ResultadoPrevisao(
    string Metodo,
    List<ResultadoPrevisaoRota> Rotas);
```

### `backend/src/CaronaAlvinegra.Domain/Services/SugestorVeiculos.cs` (novo)

```csharp
using CaronaAlvinegra.Domain.Entities;

namespace CaronaAlvinegra.Domain.Services;

public record SugestaoVeiculos(int Vans, int Spins, int Escalar);

public static class SugestorVeiculos
{
    public const int OcupacaoMinimaVan = 12;

    public static SugestaoVeiculos Calcular(int passageiros)
    {
        if (passageiros <= 0)
            return new SugestaoVeiculos(0, 0, 0);

        var k = (passageiros + Van.Capacidade - 1) / Van.Capacidade;

        if (OcupacaoMinimaVan * k <= passageiros)
            return new SugestaoVeiculos(k, 0, 0);

        var vans = k - 1;
        var sobra = passageiros - Van.Capacidade * vans;

        return sobra <= Spin.Capacidade
            ? new SugestaoVeiculos(vans, 1, 0)
            : new SugestaoVeiculos(vans, 0, sobra);
    }
}
```

> O `Alocador` não é tocado; `Van.Capacidade = 15` e `Spin.Capacidade = 6` (Spec 20/70).

## Backend C# — Application

### `backend/src/CaronaAlvinegra.Application/Interfaces/IPrevisorDemanda.cs` (novo)

```csharp
using CaronaAlvinegra.Domain.Services;

namespace CaronaAlvinegra.Application.Interfaces;

public interface IPrevisorDemanda
{
    Task<ResultadoPrevisao> PreverAsync(
        IReadOnlyList<ObservacaoDemanda> observacoes,
        DadosJogoAlvo alvo,
        CancellationToken cancellationToken = default);
}
```

### `backend/src/CaronaAlvinegra.Application/Options/PrevisaoOptions.cs` (novo)

```csharp
namespace CaronaAlvinegra.Application.Options;

public sealed class PrevisaoOptions
{
    public string BaseUrl { get; set; } = string.Empty;
    public int TimeoutSeconds { get; set; } = 10;
}
```

### `backend/src/CaronaAlvinegra.Application/Dtos/PrevisaoDemandaDtos.cs` (novo)

```csharp
using CaronaAlvinegra.Domain.Enums;

namespace CaronaAlvinegra.Application.Dtos;

public record PrevisaoRotaResponse(
    Rota Rota,
    int? Previsto,
    int? FaixaMin,
    int? FaixaMax,
    int Vans,
    int Spins,
    int Escalar,
    string Mensagem);

public record PrevisaoDemandaResponse(
    Guid JogoId,
    string Metodo,
    int Observacoes,
    List<PrevisaoRotaResponse> Rotas);
```

### `backend/src/CaronaAlvinegra.Application/Services/PrevisaoDemandaService.cs` (novo)

```csharp
using CaronaAlvinegra.Application.Dtos;
using CaronaAlvinegra.Application.Interfaces;
using CaronaAlvinegra.Domain.Entities;
using CaronaAlvinegra.Domain.Enums;
using CaronaAlvinegra.Domain.Services;

namespace CaronaAlvinegra.Application.Services;

public class PrevisaoDemandaService
{
    private static readonly Rota[] RotasAtendidas = { Rota.Quitandinha, Rota.Bingen };

    private readonly IJogoRepository _jogos;
    private readonly ICheckinEmbarqueRepository _checkins;
    private readonly IParticipanteRepository _participantes;
    private readonly IPrevisorDemanda _previsor;

    public PrevisaoDemandaService(
        IJogoRepository jogos,
        ICheckinEmbarqueRepository checkins,
        IParticipanteRepository participantes,
        IPrevisorDemanda previsor)
    {
        _jogos = jogos;
        _checkins = checkins;
        _participantes = participantes;
        _previsor = previsor;
    }

    public async Task<PrevisaoDemandaResponse?> PreverAsync(
        Guid jogoId,
        CancellationToken cancellationToken = default)
    {
        var jogo = await _jogos.GetByIdAsync(jogoId);

        if (jogo is null)
            return null;

        var observacoes = await MontarObservacoesAsync(jogo);
        var alvo = new DadosJogoAlvo(jogo.Data, jogo.HorarioSaida, jogo.AdversarioId, jogo.CompeticaoId);
        var resultado = await _previsor.PreverAsync(observacoes, alvo, cancellationToken);

        var rotas = RotasAtendidas
            .Select(rota =>
            {
                var prevista = resultado.Rotas.First(r => r.Rota == rota);
                var sugestao = SugestorVeiculos.Calcular(prevista.Previsto ?? 0);

                return new PrevisaoRotaResponse(
                    rota,
                    prevista.Previsto,
                    prevista.FaixaMin,
                    prevista.FaixaMax,
                    sugestao.Vans,
                    sugestao.Spins,
                    sugestao.Escalar,
                    MontarMensagem(prevista, sugestao));
            })
            .ToList();

        return new PrevisaoDemandaResponse(jogoId, resultado.Metodo, observacoes.Count, rotas);
    }

    private async Task<List<ObservacaoDemanda>> MontarObservacoesAsync(Jogo jogoAlvo)
    {
        var checkins = await _checkins.GetAllAsync();
        var jogos = await _jogos.GetAllAsync();
        var participantes = await _participantes.GetAllAsync();

        var rotaPorParticipante = participantes.ToDictionary(p => p.Id, p => p.Rota);
        var observacoes = new List<ObservacaoDemanda>();

        foreach (var jogo in jogos.OrderBy(j => j.Data).ThenBy(j => j.Id))
        {
            if (jogo.Data >= jogoAlvo.Data)
                continue;

            var doJogo = checkins.Where(c => c.JogoId == jogo.Id).ToList();

            if (doJogo.Count == 0)
                continue;

            foreach (var rota in RotasAtendidas)
            {
                var embarcados = doJogo.Count(c =>
                    c.Embarcou &&
                    rotaPorParticipante.TryGetValue(c.ParticipanteId, out var rotaParticipante) &&
                    rotaParticipante == rota);

                observacoes.Add(new ObservacaoDemanda(
                    jogo.Data,
                    jogo.HorarioSaida,
                    jogo.AdversarioId,
                    jogo.CompeticaoId,
                    rota,
                    embarcados));
            }
        }

        return observacoes
            .OrderBy(o => o.Data)
            .ThenBy(o => o.Rota)
            .ToList();
    }

    private static string MontarMensagem(ResultadoPrevisaoRota prevista, SugestaoVeiculos sugestao)
    {
        if (prevista.Previsto is null)
            return "Sem histórico de embarques para esta rota.";

        var previsto = prevista.Previsto.Value;
        var faixa = $"{prevista.FaixaMin}–{prevista.FaixaMax}";

        if (previsto == 0)
            return $"{previsto} embarcados ({faixa}): sem previsão de passageiros.";

        var vans = sugestao.Vans == 1 ? "1 van" : $"{sugestao.Vans} vans";
        var spins = sugestao.Spins == 1 ? "1 spin" : $"{sugestao.Spins} spins";

        if (sugestao.Vans > 0 && sugestao.Spins == 0)
            return $"{previsto} embarcados ({faixa}): abrir {vans}.";

        if (sugestao.Vans > 0 && sugestao.Spins > 0)
            return $"{previsto} embarcados ({faixa}): abrir {vans} + {spins}.";

        if (sugestao.Vans == 0 && sugestao.Spins > 0)
            return $"{previsto} embarcados ({faixa}): abrir {spins} (não fecha van).";

        return $"{previsto} embarcados ({faixa}): não fecha van nem spin — decidir.";
    }

    public static string FormatarTexto(
        PrevisaoDemandaResponse previsao,
        string competicaoCodigo,
        string adversarioNome)
    {
        var rotuloMetodo = previsao.Metodo switch
        {
            "regressao" => "regressão linear",
            "media-movel" => "média móvel",
            _ => "sem histórico"
        };

        var linhas = new List<string>
        {
            $"Previsão de demanda — {competicaoCodigo} x {adversarioNome}",
            $"Método: {rotuloMetodo} ({previsao.Observacoes} observações)"
        };

        foreach (var rota in previsao.Rotas)
            linhas.Add($"{rota.Rota}: {rota.Mensagem}");

        return string.Join("\n", linhas);
    }
}
```

## Backend C# — Infrastructure

### `backend/src/CaronaAlvinegra.Application/Interfaces/ICheckinEmbarqueRepository.cs` (alterar)

Acrescentar `Task<List<CheckinEmbarque>> GetAllAsync();` e implementar em `CheckinEmbarqueRepository`:

```csharp
    public Task<List<CheckinEmbarque>> GetAllAsync() =>
        _context.CheckinsEmbarque.ToListAsync();
```

### `backend/src/CaronaAlvinegra.Infrastructure/Services/PrevisorDemandaPythonClient.cs` (novo)

```csharp
using System.Globalization;
using System.Text;
using System.Text.Json;
using CaronaAlvinegra.Application.Interfaces;
using CaronaAlvinegra.Application.Options;
using CaronaAlvinegra.Domain.Enums;
using CaronaAlvinegra.Domain.Exceptions;
using CaronaAlvinegra.Domain.Services;
using Microsoft.Extensions.Options;

namespace CaronaAlvinegra.Infrastructure.Services;

public sealed class PrevisorDemandaPythonClient : IPrevisorDemanda
{
    private const string MensagemNaoConfigurado = "Serviço de previsão não configurado.";
    private const string MensagemFalha = "Não foi possível obter a previsão de demanda. Tente novamente.";

    private static readonly string[] MetodosValidos = { "regressao", "media-movel", "sem-historico" };

    private static readonly JsonSerializerOptions JsonOpcoes = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly HttpClient _http;
    private readonly IOptions<PrevisaoOptions> _options;

    public PrevisorDemandaPythonClient(HttpClient http, IOptions<PrevisaoOptions> options)
    {
        _http = http;
        _options = options;
        _http.Timeout = TimeSpan.FromSeconds(_options.Value.TimeoutSeconds > 0 ? _options.Value.TimeoutSeconds : 10);
    }

    public async Task<ResultadoPrevisao> PreverAsync(
        IReadOnlyList<ObservacaoDemanda> observacoes,
        DadosJogoAlvo alvo,
        CancellationToken cancellationToken = default)
    {
        var baseUrl = _options.Value.BaseUrl;

        if (string.IsNullOrWhiteSpace(baseUrl) ||
            !Uri.TryCreate($"{baseUrl.TrimEnd('/')}/prever", UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            throw new DomainException(MensagemNaoConfigurado);
        }

        var corpo = JsonSerializer.Serialize(new
        {
            observacoes = observacoes.Select(o => new
            {
                data = o.Data.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                horarioSaida = o.HorarioSaida.ToString("HH:mm", CultureInfo.InvariantCulture),
                adversarioId = o.AdversarioId,
                competicaoId = o.CompeticaoId,
                rota = o.Rota.ToString(),
                embarcados = o.Embarcados
            }),
            alvo = new
            {
                data = alvo.Data.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                horarioSaida = alvo.HorarioSaida.ToString("HH:mm", CultureInfo.InvariantCulture),
                adversarioId = alvo.AdversarioId,
                competicaoId = alvo.CompeticaoId
            }
        });

        using var request = new HttpRequestMessage(HttpMethod.Post, uri)
        {
            Content = new StringContent(corpo, Encoding.UTF8, "application/json")
        };

        try
        {
            using var response = await _http.SendAsync(request, cancellationToken);

            if (!response.IsSuccessStatusCode)
                throw new DomainException(MensagemFalha);

            var conteudo = await response.Content.ReadAsStringAsync(cancellationToken);
            var bruta = JsonSerializer.Deserialize<RespostaPrevisao>(conteudo, JsonOpcoes);

            if (bruta is null ||
                bruta.Metodo is null ||
                !MetodosValidos.Contains(bruta.Metodo) ||
                bruta.Rotas is null ||
                bruta.Rotas.Count != 2 ||
                bruta.Rotas.Any(r => r is null))
            {
                throw new DomainException(MensagemFalha);
            }

            var rotas = bruta.Rotas
                .Select(r => new ResultadoPrevisaoRota(
                    ConverterRota(r.Rota),
                    r.Previsto,
                    r.FaixaMin,
                    r.FaixaMax))
                .ToList();

            if (rotas.Select(r => r.Rota).Distinct().Count() != 2)
                throw new DomainException(MensagemFalha);

            return new ResultadoPrevisao(bruta.Metodo, rotas);
        }
        catch (HttpRequestException)
        {
            throw new DomainException(MensagemFalha);
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new DomainException(MensagemFalha);
        }
        catch (JsonException)
        {
            throw new DomainException(MensagemFalha);
        }
    }

    private static Rota ConverterRota(string? valor)
    {
        var texto = valor?.Trim();

        if (string.IsNullOrEmpty(texto) ||
            !Enum.TryParse<Rota>(texto, ignoreCase: true, out var rota) ||
            !Enum.IsDefined(typeof(Rota), rota) ||
            !string.Equals(Enum.GetName(typeof(Rota), rota), texto, StringComparison.OrdinalIgnoreCase))
        {
            throw new DomainException(MensagemFalha);
        }

        return rota;
    }

    private sealed record RespostaPrevisao(string? Metodo, List<RotaPrevisao>? Rotas);

    private sealed record RotaPrevisao(string? Rota, int? Previsto, int? FaixaMin, int? FaixaMax);
}
```

## Backend C# — API e DI

### `backend/src/CaronaAlvinegra.Api/Controllers/PrevisaoDemandaController.cs` (novo)

```csharp
using CaronaAlvinegra.Application.Dtos;
using CaronaAlvinegra.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CaronaAlvinegra.Api.Controllers;

[ApiController]
[Route("api/jogos/{jogoId}/previsao-demanda")]
[Authorize]
public class PrevisaoDemandaController : ControllerBase
{
    private readonly PrevisaoDemandaService _service;

    public PrevisaoDemandaController(PrevisaoDemandaService service)
    {
        _service = service;
    }

    [HttpGet]
    public async Task<ActionResult<PrevisaoDemandaResponse>> Obter(Guid jogoId, CancellationToken cancellationToken)
    {
        var previsao = await _service.PreverAsync(jogoId, cancellationToken);
        return previsao is null ? NotFound() : Ok(previsao);
    }
}
```

### `backend/src/CaronaAlvinegra.Api/Program.cs` (alterar)

Junto aos registros de IA/serviços:

```csharp
builder.Services.Configure<PrevisaoOptions>(builder.Configuration.GetSection("Previsao"));
builder.Services.AddHttpClient<IPrevisorDemanda, PrevisorDemandaPythonClient>();
builder.Services.AddScoped<PrevisaoDemandaService>();
```

(`SugestorVeiculos` é classe estática — não é registrada no DI.)

## Component: `CopilotoService` — consulta `previsao_demanda`

**File:** `backend/src/CaronaAlvinegra.Application/Services/CopilotoService.cs`

1. Construtor ganha, como **último** parâmetro, `PrevisaoDemandaService previsaoDemanda` (campo `_previsaoDemanda`).
2. `PromptSistema`: substituir o bloco "Escolha UMA das respostas" por (a opção de previsão entra como **3** e a de ação passa a **4**):

```
        Escolha UMA das respostas:
        1. Se o comando atual for uma PERGUNTA ou pedido de informação, responda:
        {"resposta":"<resposta curta em pt-BR>"}
        2. Se o comando pedir a lista oficial do jogo, responda:
        {"consulta":"lista_oficial"}
        3. Se o comando pedir previsão de demanda (quantas pessoas vão no jogo ou quantas vans abrir), responda:
        {"consulta":"previsao_demanda"}
        4. Se o comando pedir uma AÇÃO, proponha (não execute):
        {"resumo":"<frase curta em pt-BR>","acoes":[ ... ]}
```

   E acrescentar uma linha em "Regras obrigatórias":

```
        - Para previsão de demanda, responda somente {"consulta":"previsao_demanda"}; nunca calcule nem estime números.
```

3. Substituir o bloco `if (temConsulta) { ... }` por:

```csharp
        if (temConsulta)
        {
            var consulta = bruta.Consulta!.Trim();

            if (string.Equals(consulta, "lista_oficial", StringComparison.OrdinalIgnoreCase))
            {
                var lista = await _listaOficial.GerarAsync(jogoId);

                if (lista is null)
                    return null;

                return new CopilotoRespostaResponse("resposta", string.Empty, lista.Texto, new List<CopilotoAcao>());
            }

            if (string.Equals(consulta, "previsao_demanda", StringComparison.OrdinalIgnoreCase))
            {
                var previsao = await _previsaoDemanda.PreverAsync(jogoId, cancellationToken);

                if (previsao is null)
                    return null;

                var texto = PrevisaoDemandaService.FormatarTexto(
                    previsao,
                    jogo.Competicao.Codigo,
                    jogo.Adversario.Nome);

                return new CopilotoRespostaResponse("resposta", string.Empty, texto, new List<CopilotoAcao>());
            }

            throw new DomainException("Proposta de IA inválida: consulta desconhecida.");
        }
```

> `jogo` é a variável local já carregada no início de `InterpretarAsync` (`var jogo = await _jogos.GetByIdAsync(jogoId); … if (jogo is null) return null;`) — **não redeclarar** `var jogo` dentro do `if` (C# rejeita sombreamento de local, CS0136). A única dependência nova é `_previsaoDemanda`.

## Data Flow

**Consulta via Biriba:**
1. Frontend `ChatBiriba` → `POST /api/jogos/{id}/copiloto/interpretar { comando }`.
2. `CopilotoService` monta o snapshot (jogo, rotas, veículos, pessoas pseudonimizadas) e chama o LLM.
3. LLM responde `{"consulta":"previsao_demanda"}`.
4. `CopilotoService` → `PrevisaoDemandaService.PreverAsync(jogoId, cancellationToken)`:
   - `GetByIdAsync(jogoId)` (com `Competicao`/`Adversario` — Spec 220) → `null` ⇒ 404 / resposta nula;
   - `GetAllAsync` de check-ins (Spec 211), jogos e participantes;
   - monta as observações (jogo × rota) dos jogos com `Data < alvo.Data` e com check-in;
   - `IPrevisorDemanda.PreverAsync` → `POST {Previsao:BaseUrl}/prever` → Python calcula e devolve `{metodo, rotas}`;
   - `SugestorVeiculos.Calcular(previsto ?? 0)` → `vans/spins/escalar`;
   - monta `Mensagem` e `PrevisaoDemandaResponse`.
5. `CopilotoService` devolve `CopilotoRespostaResponse("resposta", "", FormatarTexto(...), [])`.
6. `ChatBiriba` renderiza o texto como mensagem do Biriba (sem `Aplicar`/`Descartar`).

**Endpoint direto:** `GET /api/jogos/{jogoId}/previsao-demanda` → mesmo `PreverAsync` → `200` com o JSON ou `404`; falha do predictor → `400` com a mensagem (via `DomainExceptionMiddleware`).

## Data Structures

**Contrato Python (`POST /prever`):**

```json
{
  "observacoes": [
    { "data": "2026-10-07", "horarioSaida": "17:00", "adversarioId": "guid", "competicaoId": "guid",
      "rota": "Quitandinha", "embarcados": 12 }
  ],
  "alvo": { "data": "2026-12-24", "horarioSaida": "12:00", "adversarioId": "guid", "competicaoId": "guid" }
}
```

Resposta: `{"metodo":"regressao","rotas":[{"rota":"Quitandinha","previsto":18,"faixaMin":15,"faixaMax":21},{"rota":"Bingen","previsto":9,"faixaMin":7,"faixaMax":11}]}`.

**`PrevisaoDemandaResponse` (JSON camelCase):**

```json
{
  "jogoId": "guid",
  "metodo": "regressao",
  "observacoes": 34,
  "rotas": [
    { "rota": "Quitandinha", "previsto": 18, "faixaMin": 15, "faixaMax": 21, "vans": 1, "spins": 1, "escalar": 0,
      "mensagem": "18 embarcados (15–21): abrir 1 van + 1 spin." },
    { "rota": "Bingen", "previsto": null, "faixaMin": null, "faixaMax": null, "vans": 0, "spins": 0, "escalar": 0,
      "mensagem": "Sem histórico de embarques para esta rota." }
  ]
}
```

**Texto do Biriba (`FormatarTexto`):**

```
Previsão de demanda — BR-26 x Vasco
Método: regressão linear (34 observações)
Quitandinha: 18 embarcados (15–21): abrir 1 van + 1 spin.
Bingen: 9 embarcados (7–11): não fecha van nem spin — decidir.
```

## File / Module Layout

**Novos:**
- `predictor/Dockerfile`, `predictor/requirements.txt`, `predictor/pytest.ini`, `predictor/app/__init__.py`, `predictor/app/modelo.py`, `predictor/app/main.py`, `predictor/tests/test_modelo.py`, `predictor/tests/test_api.py`
- `backend/src/CaronaAlvinegra.Domain/Services/PrevisaoDemanda.cs`, `SugestorVeiculos.cs`
- `backend/src/CaronaAlvinegra.Application/Interfaces/IPrevisorDemanda.cs`, `Options/PrevisaoOptions.cs`, `Dtos/PrevisaoDemandaDtos.cs`, `Services/PrevisaoDemandaService.cs`
- `backend/src/CaronaAlvinegra.Infrastructure/Services/PrevisorDemandaPythonClient.cs`
- `backend/src/CaronaAlvinegra.Api/Controllers/PrevisaoDemandaController.cs`
- Testes: `PrevisaoDemandaServiceTests.cs`, `SugestorVeiculosTests.cs`, `PrevisorDemandaPythonClientTests.cs`

**Modificados:** `ICheckinEmbarqueRepository.cs`, `CheckinEmbarqueRepository.cs`, `CopilotoService.cs`, `Program.cs`, `docker-compose.yml`, `deploy.md`, `management/adr.md` (ADR-007), `management/arch.md`, `TestFakes.cs` (`FakePrevisorDemanda`, `FakeCheckinEmbarqueRepository.GetAllAsync`, `CenarioAlocacao.Checkins`, `CenarioIa`), `CopilotoTests.cs`.

**Não modificados:** `Alocador.cs`, `UnidadeAlocacao.cs` (FR-008), `frontend/**`, `backend/Dockerfile`, `frontend/Dockerfile`, `frontend/package.json`, `.csproj`.

## Testing Strategy

**Fakes (`TestFakes.cs`):**
- `FakeCheckinEmbarqueRepository` ganha `public Task<List<CheckinEmbarque>> GetAllAsync() => Task.FromResult(Checkins.ToList());`.
- Novo `FakePrevisorDemanda : IPrevisorDemanda` com `public ResultadoPrevisao Resultado { get; set; } = ...` (as duas rotas com `null`, método `sem-historico`), `public List<ObservacaoDemanda>? UltimasObservacoes { get; private set; }` e `public DadosJogoAlvo? UltimoAlvo { get; private set; }`.
- `CenarioAlocacao` ganha `public FakeCheckinEmbarqueRepository Checkins { get; } = new();`.
- `CenarioIa` ganha `public FakePrevisorDemanda Previsor { get; } = new();` e `public PrevisaoDemandaService Previsao { get; }` (construído com `Base.Jogos`, `Base.Checkins`, `Base.Participantes`, `Previsor`) e passa `Previsao` como último argumento do `CopilotoService`.

**Python (`pytest`, dentro do container):**

| # | Arquivo | Teste | Espera |
|---|---|---|---|
| P1 | `test_modelo.py` | `test_sem_historico` | `metodo == "sem-historico"`, previsto/faixa `None` nas duas rotas |
| P2 | `test_modelo.py` | `test_media_movel_menos_de_20` | janela de 4 por rota, `previsto`/faixa/erro conforme fórmulas |
| P3 | `test_modelo.py` | `test_media_movel_rota_sem_observacao_retorna_null` | Bingen `None` quando só há Quitandinha |
| P4 | `test_modelo.py` | `test_regressao_recupera_coeficientes` | y = 10 + 5·rotaBingen → `regressao`, Bingen 15, Quitandinha 10, erro 1 |
| P5 | `test_modelo.py` | `test_regressao_clampa_previsto_negativo` | `previsto == 0` |
| P6 | `test_modelo.py` | `test_matriz_singular_cai_para_media_movel` | `metodo == "media-movel"` |
| P7 | `test_modelo.py` | `test_arredondar_meio_para_longe_do_zero` | 2.5→3, -2.5→-3, 2.4→2 |
| P8 | `test_modelo.py` | `test_determinismo` | duas chamadas idênticas → dicionários iguais |
| P9 | `test_api.py` | `test_health` | 200 `{"status":"ok"}` |
| P10 | `test_api.py` | `test_prever_contrato_camel_case` | request camelCase → response com `metodo`/`rotas[].faixaMin` e rotas na ordem Quitandinha, Bingen |

**C# (`dotnet test`, sem Python):**

| # | Arquivo | Teste | Espera |
|---|---|---|---|
| C1 | `SugestorVeiculosTests` | `Calcular_TabelaDeReferencia` (`[Theory]` com 7 `[InlineData(passageiros, vans, spins, escalar)]`) | 0→(0,0,0); 5→(0,1,0); 9→(0,0,9); 12→(1,0,0); 20→(1,1,0); 24→(2,0,0); 30→(2,0,0) |
| C2 | `PrevisaoDemandaServiceTests` | `PreverAsync_JogoInexistente_RetornaNull` | `null` |
| C3 | `PrevisaoDemandaServiceTests` | `PreverAsync_MontaObservacoesDuasPorJogoObservado` | fake recebe 2 obs por jogo anterior, ordem Quitandinha depois Bingen, `Observacoes == 2` |
| C4 | `PrevisaoDemandaServiceTests` | `PreverAsync_IgnoraJogoAtualEFuturo` | só jogos com `Data < alvo.Data` |
| C5 | `PrevisaoDemandaServiceTests` | `PreverAsync_IgnoraDesembarcouEParticipanteRemovido` | `Embarcados == 0` |
| C6 | `PrevisaoDemandaServiceTests` | `PreverAsync_JogoSemCheckinNaoEntra` | jogo sem check-in não gera observação |
| C7 | `PrevisaoDemandaServiceTests` | `PreverAsync_CalculaSugestaoEMensagens` | 18 → (1,1,0) "abrir 1 van + 1 spin"; 9 → (0,0,9) "não fecha van nem spin — decidir." |
| C8 | `PrevisaoDemandaServiceTests` | `PreverAsync_PrevistoZero_MensagemSemPrevisao` | `0 embarcados (0–1): sem previsão de passageiros.` |
| C9 | `PrevisaoDemandaServiceTests` | `PreverAsync_RotaSemPrevisao_RetornaNullSugestaoZero` | `Previsto == null`, vans/spins/escalar 0, mensagem de sem histórico |
| C10 | `PrevisaoDemandaServiceTests` | `FormatarTexto_Regressao_TextoExato` | 4 linhas exatas, `regressão linear (N observações)` |
| C11 | `PrevisaoDemandaServiceTests` | `FormatarTexto_MediaMovelESemHistorico_Rotulos` | `média móvel` / `sem histórico` |
| C12 | `PrevisorDemandaPythonClientTests` | `PreverAsync_SemBaseUrl_LancaDomainException` | `Serviço de previsão não configurado.` |
| C13 | `PrevisorDemandaPythonClientTests` | `PreverAsync_EnviaContratoEParseiaResposta` | `POST .../prever`, corpo com `observacoes`/`alvo`/`data` `yyyy-MM-dd`/`horarioSaida` `HH:mm`/`rota`; resposta camelCase → `ResultadoPrevisao` |
| C14 | `PrevisorDemandaPythonClientTests` | `PreverAsync_FalhasELancaDomainException` (um `[Fact]` que percorre, em sequência, os dez cenários: não-2xx, `HttpRequestException`, timeout, JSON inválido, método desconhecido, rota faltando, rota duplicada, rota desconhecida, rota numérica (`"0"`/`"1"`) e rota nula (`[null,null]`)) | `Não foi possível obter a previsão de demanda. Tente novamente.` |
| C15 | `CopilotoTests` | `InterpretarAsync_ConsultaPrevisaoDemanda_DevolveTextoDeterministico` | `resposta` com o texto de `FormatarTexto` e `acoes` vazio; LLM só escolheu a consulta |
| C16 | `CopilotoTests` | `InterpretarAsync_ConsultaDesconhecida_LancaDomainException` | `consulta desconhecida` |
| C17 | `PrevisaoDemandaServiceTests` | `PreverAsync_SomenteVansOuSomenteSpin_MensagensEPluralizacao` | 30 → (2,0,0) `30 embarcados (28–32): abrir 2 vans.`; 5 → (0,1,0) `5 embarcados (4–6): abrir 1 spin (não fecha van).` |
| C18 | `PrevisorDemandaPythonClientTests` | `PreverAsync_BaseUrlInvalida_LancaDomainException` (`[Theory]`: `nao-e-url`, `ftp://predictor:8000`) | `Serviço de previsão não configurado.`, sem requisição HTTP |

**Verificações de comando:**

| # | Comando | Espera |
|---|---|---|
| V1 | `dotnet build backend/CaronaAlvinegra.sln` | 0 erros, 0 avisos |
| V2 | `dotnet test backend/tests/CaronaAlvinegra.Domain.Tests` | 0 falhas |
| V3 | `docker compose build predictor` | exit 0 |
| V4 | `docker compose run --rm --no-deps predictor pytest -q` | 0 falhas |
| V5 | `npx tsc --noEmit` e `npm run build` em `frontend/` | exit 0 |
| V6 | `docker compose up -d --build` e `docker compose ps` | `db` healthy, `predictor` healthy, `backend` e `frontend` running |
| V7 | `curl -fsS http://127.0.0.1/api/jogos/{id}/previsao-demanda -H "Authorization: Bearer <token>"` | 200 com `metodo`, `observacoes` e as 2 rotas |
| V8 | `curl -fsS -o /dev/null -w "%{http_code}" http://127.0.0.1/api/jogos/<guid-inexistente>/previsao-demanda -H "Authorization: Bearer <token>"` | 404 |
| V9 | `curl -fsS -o /dev/null -w "%{http_code}" http://127.0.0.1/api/jogos/{id}/previsao-demanda` (sem token) | 401 |
| V10 | `git diff --name-only -- backend/src/CaronaAlvinegra.Domain/Services/Alocador.cs backend/src/CaronaAlvinegra.Domain/Services/UnidadeAlocacao.cs` | vazio |

## Migration / Rollback

- **Sem migração de banco** (nenhuma entidade/tabela nova) e sem alteração de esquema de API existente.
- **Rollback:** reverter o commit e remover o serviço `predictor` do Compose (`docker compose down --remove-orphans`); o endpoint `/previsao-demanda` e a consulta do Biriba deixam de existir; o resto do sistema não é afetado (o LLM volta a ter só `lista_oficial`).
- **Operação:** `docker compose up -d --build` reconstrói/sobe o `predictor`; o `backend` só inicia depois do `predictor` ficar `healthy` (`depends_on: service_healthy`). Se o `predictor` cair depois, o backend continua de pé e o endpoint responde `400` com a mensagem de indisponibilidade.
