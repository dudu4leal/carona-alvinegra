---
name: previsao-demanda
status: verified
references: V12
---

# Spec 230: Previsão de demanda — passageiros e vans por rota (Python + C#)

## Value Delivery

> **V12: Previsão de demanda de passageiros e vans**
>
> Com base no histórico de embarques (check-ins) por jogo e rota, o sistema estima quantas pessoas vão em cada rota e sugere quantas vans/spins abrir, usando dia do jogo, horário de saída, adversário e competição numa **regressão linear determinística e explicável**. Enquanto não há histórico mínimo de check-ins, responde com a média móvel e informa qual método foi usado (`media-movel` × `regressao`). A sugestão de veículos sai das mesmas regras do domínio (van 15 com mínimo 12, spin 6, sobra 7–11 escala para o Jones) e vem com faixa de erro. A previsão é **consultiva**: o `Alocador` e as regras de van/spin continuam decidindo, e o Biriba responde à pergunta em pt-BR com os números calculados pelo backend (o LLM só narra, nunca calcula).

**Esta spec entrega:**
- um **serviço Python** interno (`predictor/`, FastAPI + scikit-learn) que ajusta a regressão linear (OLS) em memória e aplica os fallbacks (`media-movel`, `sem-historico`);
- no backend C#: o dataset de treino a partir de `CheckinEmbarque`, o port `IPrevisorDemanda` + cliente HTTP interno, o `SugestorVeiculos` (regras 12/15/6), o `PrevisaoDemandaService`/`FormatarTexto`, o endpoint `GET /api/jogos/{jogoId}/previsao-demanda` e a consulta `previsao_demanda` no Biriba;
- no deploy: o serviço `predictor` no Docker Compose (rede interna, sem porta publicada) e o registro em `deploy.md`.

**Decisões de produto registradas (2026-12-14):** o rótulo é **embarcados puro** (contagem de `CheckinEmbarque.Embarcou` por rota); a regressão é ajustada **em memória, a cada consulta**, sobre o histórico do banco (sem artefato de modelo); a saída no chat é uma **consulta** do Biriba (o número vem do backend; o LLM só escolhe a consulta e narra).

**Decisão arquitetural registrada (2026-12-14):** **ADR-007** — o modelo de ML vive em Python (scikit-learn) num **sidecar interno**; o backend C# mantém o contrato, o domínio e o texto; o C# não duplica a matemática.

## Supersessions

| Spec | O que é substituído |
|---|---|
| 180 / 200 | O prompt e o roteamento de consultas do `CopilotoService` passam a aceitar também `previsao_demanda` (além de `lista_oficial`) |
| 100 | `docker-compose.yml` ganha o serviço `predictor`; `backend` ganha `Previsao__BaseUrl` e `depends_on: predictor (service_healthy)`; `deploy.md` documenta o serviço |
| — (design anterior da 230, C# OLS em memória) | O modelo deixa de ser OLS em C# e passa a ser OLS em **Python/scikit-learn** num serviço interno. O que NÃO muda: contrato do endpoint, formato das mensagens, fallbacks, `SugestorVeiculos`, texto do Biriba e determinismo |

## Functional Requirements

### FR-001: Dataset de observações (embarcados por jogo × rota) — backend C#

- [ ] `ICheckinEmbarqueRepository` ganha `Task<List<CheckinEmbarque>> GetAllAsync();` (implementado em `CheckinEmbarqueRepository` como `_context.CheckinsEmbarque.ToListAsync()`).
- [ ] Uma **observação** é o par (jogo, rota) de um **jogo observado** — jogo com pelo menos um registro em `CheckinsEmbarque` —, com `Embarcados` = quantidade de check-ins daquele jogo com `Embarcou == true` cujo participante tem `Participante.Rota == rota`.
- [ ] Todo jogo observado gera **duas** observações (uma por rota, `Quitandinha` e `Bingen`), inclusive com `Embarcados == 0`.
- [ ] Check-ins com `Embarcou == false` não entram na contagem; check-ins cujo jogo ou participante não existe são ignorados.
- [ ] O conjunto de treino de um jogo-alvo é formado pelas observações de jogos com `Jogo.Data` **estritamente anterior** à `Data` do jogo-alvo (nada de dados do próprio jogo ou de jogos futuros).
- [ ] Determinismo da ordem: os jogos são percorridos por `(Data, Id)` e as observações enviadas ao previsor são ordenadas por `(Data, Rota)`.
- [ ] `Observacoes` (no response) é o tamanho desse conjunto de treino.

### FR-002: Serviço Python `predictor/` — modelo de regressão linear

- [ ] Existe a pasta `predictor/` na raiz do repositório com: `Dockerfile`, `requirements.txt`, `pytest.ini`, `app/__init__.py`, `app/modelo.py`, `app/main.py`, `tests/test_modelo.py`, `tests/test_api.py`.
- [ ] `predictor/requirements.txt` fixa as versões: `fastapi==0.115.6`, `uvicorn==0.32.1`, `pydantic==2.10.3`, `scikit-learn==1.5.2`, `numpy==2.1.3`, `pytest==8.3.4`, `httpx==0.28.1`. Se alguma versão fixada não existir no PyPI no momento da implementação, trocar **apenas o número de patch** (mesma minor) e atualizar esta lista na mesma alteração.
- [ ] `predictor/Dockerfile`: base `python:3.12-slim`, instala `requirements.txt`, copia `app/` para `/app/app`, `tests/` para `/app/tests` e `pytest.ini` para `/app/pytest.ini`, expõe `8000` e executa `uvicorn app.main:app --host 0.0.0.0 --port 8000`. Build context: raiz do repositório.
- [ ] `predictor/pytest.ini` contém exatamente `[pytest]`, `pythonpath = .` e `testpaths = tests`, de modo que `pytest -q` rode na raiz de `predictor/` (local) e em `/app` (container) importando `app.modelo`/`app.main`.
- [ ] `app/main.py` expõe `GET /health` → `200 {"status":"ok"}` e `POST /prever` (JSON em **camelCase**):
  - request: `{"observacoes":[{"data":"YYYY-MM-DD","horarioSaida":"HH:MM","adversarioId":"...","competicaoId":"...","rota":"Quitandinha"|"Bingen","embarcados":int}],"alvo":{"data":"YYYY-MM-DD","horarioSaida":"HH:MM","adversarioId":"...","competicaoId":"..."}}`;
  - response: `{"metodo":"regressao"|"media-movel"|"sem-historico","rotas":[{"rota":"Quitandinha","previsto":int|null,"faixaMin":int|null,"faixaMax":int|null},{"rota":"Bingen",...}]}` — sempre as duas rotas, nesta ordem.
  - O FastAPI responde `422` para payload malformado (comportamento padrão — não é validado pelo backend).
- [ ] `app/modelo.py` expõe `prever(observacoes, alvo)` (função pura, determinística) com:
  - `MinimoObservacoes = 20`, `JanelaMediaMovel = 4`, `Suavizacao = 5.0`;
  - 6 features na ordem: `1` (intercepto), `fimDeSemana` (`date.weekday() >= 5` → 1, senão 0), `horaSaida` (`hora + minuto/60`), `atratividadeAdversario`, `atratividadeCompeticao`, `rotaBingen` (1 para `Bingen`, 0 para `Quitandinha`);
  - `atratividade` de um jogo J = `(n * media + Suavizacao * media_geral) / (n + Suavizacao)`, com `media`/`n` das observações com `Data < J.Data` do mesmo adversário (ou competição) e `media_geral` de todas as observações com `Data < J.Data`; sem observação anterior do mesmo adversário/competição → `n = 0` → devolve `media_geral`; sem nenhuma observação anterior → `0`;
  - `observacoes` vazias → `metodo = "sem-historico"`, `previsto = faixaMin = faixaMax = null` nas duas rotas;
  - `len(observacoes) >= 20` e matriz de desenho com posto completo (`numpy.linalg.matrix_rank(X) == 6`) → `LinearRegression(fit_intercept=False)` (scikit-learn), `metodo = "regressao"`, `Previsto = max(0, round_away_from_zero(ŷ))`, `Erro = max(1, round_away_from_zero(MAE in-sample))`, `FaixaMin = max(0, Previsto - Erro)`, `FaixaMax = Previsto + Erro`;
  - `len(observacoes) >= 20` mas matriz singular (posto < 6) → cai para média móvel (não lança);
  - `1 <= len(observacoes) < 20` → `metodo = "media-movel"`: por rota, últimas `4` observações daquela rota ordenadas por `data` (ordenação estável sobre a lista recebida), `Previsto = round_away_from_zero(média)`, `Erro = max(1, round_away_from_zero(desvio médio absoluto))`, faixa como acima; rota sem observação → `previsto = faixaMin = faixaMax = null`;
  - **arredondamento** meio para longe do zero (não usar `round()` do Python, que é "banker's"): `floor(x + 0.5)` para `x >= 0`, `ceil(x - 0.5)` para `x < 0`;
  - determinismo: mesma entrada → mesma saída (sem relógio, `random` ou ordem instável; ordenar por `data` antes de calcular).
- [ ] `predictor/tests/` cobre (via `pytest`): `sem-historico`; `media-movel` com < 20; rota sem observação → `null`; regressão recuperando `y = 10 + 5·rotaBingen` (Bingen 15 / Quitandinha 10, erro 1); `previsto` negativo clampado em 0; matriz singular cai para `media-movel`; arredondamento meio-para-longe-do-zero; determinismo (duas chamadas idênticas); `GET /health` 200; `POST /prever` com o contrato camelCase e ordem das rotas.

### FR-003: `SugestorVeiculos` — das pessoas para vans/spins (backend C#, inalterado)

- [ ] `backend/src/CaronaAlvinegra.Domain/Services/SugestorVeiculos.cs` expõe `public const int OcupacaoMinimaVan = 12;` e `public static SugestaoVeiculos Calcular(int passageiros)` devolvendo `SugestaoVeiculos(int Vans, int Spins, int Escalar)`.
- [ ] Regra (usa `Van.Capacidade = 15` e `Spin.Capacidade = 6`): `passageiros <= 0` → `(0, 0, 0)`; senão `k = ceil(passageiros / 15)`; se `12 * k <= passageiros` → `(k, 0, 0)`; senão `vans = k - 1`, `sobra = passageiros - 15 * vans` e: `sobra <= 6` → `(vans, 1, 0)`; `sobra >= 7` → `(vans, 0, sobra)`.
- [ ] O `Alocador` **não é alterado**: o `SugestorVeiculos` declara a constante 12 de forma independente.
- [ ] Tabela de referência (teste): `0 → (0,0,0)`; `5 → (0,1,0)`; `9 → (0,0,9)`; `12 → (1,0,0)`; `20 → (1,1,0)`; `24 → (2,0,0)`; `30 → (2,0,0)`.

### FR-004: Backend C# — port, cliente HTTP do previsor, serviço, endpoint e DI

- [ ] `backend/src/CaronaAlvinegra.Domain/Services/PrevisaoDemanda.cs` declara os records `ObservacaoDemanda(DateTime Data, TimeOnly HorarioSaida, Guid AdversarioId, Guid CompeticaoId, Rota Rota, int Embarcados)`, `DadosJogoAlvo(DateTime Data, TimeOnly HorarioSaida, Guid AdversarioId, Guid CompeticaoId)`, `ResultadoPrevisaoRota(Rota Rota, int? Previsto, int? FaixaMin, int? FaixaMax)` e `ResultadoPrevisao(string Metodo, List<ResultadoPrevisaoRota> Rotas)`.
- [ ] `backend/src/CaronaAlvinegra.Application/Interfaces/IPrevisorDemanda.cs` declara `Task<ResultadoPrevisao> PreverAsync(IReadOnlyList<ObservacaoDemanda> observacoes, DadosJogoAlvo alvo, CancellationToken cancellationToken = default);`.
- [ ] `backend/src/CaronaAlvinegra.Application/Options/PrevisaoOptions.cs` declara `BaseUrl` (string, padrão vazio) e `TimeoutSeconds` (int, padrão `10`).
- [ ] `backend/src/CaronaAlvinegra.Infrastructure/Services/PrevisorDemandaPythonClient.cs` implementa `IPrevisorDemanda` (espelhando `OpenAiCompativelLlmProvider`):
  - sem `BaseUrl` (ou URL inválida) → `DomainException("Serviço de previsão não configurado.")`;
  - `POST {BaseUrl}/prever` com JSON camelCase (`observacoes[].data` em `yyyy-MM-dd`, `horarioSaida` em `HH:mm`, `rota` como string; `alvo` com data/horário/ids);
  - resposta não-2xx, falha de rede, timeout (não do chamador), JSON inválido, `metodo` fora de `regressao|media-movel|sem-historico` ou resposta sem exatamente as duas rotas `Quitandinha` e `Bingen` → `DomainException("Não foi possível obter a previsão de demanda. Tente novamente.")`.
- [ ] `backend/src/CaronaAlvinegra.Application/Dtos/PrevisaoDemandaDtos.cs` declara `PrevisaoRotaResponse(Rota Rota, int? Previsto, int? FaixaMin, int? FaixaMax, int Vans, int Spins, int Escalar, string Mensagem)` e `PrevisaoDemandaResponse(Guid JogoId, string Metodo, int Observacoes, List<PrevisaoRotaResponse> Rotas)`.
- [ ] `PrevisaoDemandaService` (Application) recebe `IJogoRepository`, `ICheckinEmbarqueRepository`, `IParticipanteRepository`, `IPrevisorDemanda` (nesta ordem):
  - `PreverAsync(Guid jogoId, CancellationToken = default)` devolve `null` se o jogo não existe;
  - monta as observações de treino por FR-001, chama `IPrevisorDemanda.PreverAsync` com o `DadosJogoAlvo` do jogo, e devolve `PrevisaoDemandaResponse` com as rotas **Quitandinha e depois Bingen**;
  - `Vans`/`Spins`/`Escalar` de cada rota vêm de `SugestorVeiculos.Calcular(Previsto ?? 0)`; `Previsto == null` → os três são `0`.
- [ ] `backend/src/CaronaAlvinegra.Api/Controllers/PrevisaoDemandaController.cs` (`[ApiController]`, `[Authorize]`, rota `api/jogos/{jogoId}/previsao-demanda`) expõe `GET` → `200` com `PrevisaoDemandaResponse` ou `404` quando o serviço devolve `null`.
- [ ] `Program.cs`: `Configure<PrevisaoOptions>(GetSection("Previsao"))`, `AddHttpClient<IPrevisorDemanda, PrevisorDemandaPythonClient>()` e `AddScoped<PrevisaoDemandaService>()` (o `SugestorVeiculos` é estático — não entra no DI).

### FR-005: Texto determinístico da previsão (backend C#)

- [ ] `PrevisaoDemandaService.FormatarTexto(PrevisaoDemandaResponse previsao, string competicaoCodigo, string adversarioNome)` (estático) devolve exatamente:

```
Previsão de demanda — {competicaoCodigo} x {adversarioNome}
Método: {rotuloMetodo} ({observacoes} observações)
Quitandinha: {mensagem da rota Quitandinha}
Bingen: {mensagem da rota Bingen}
```

- [ ] `rotuloMetodo` é `"regressão linear"` para `regressao`, `"média móvel"` para `media-movel` e `"sem histórico"` para `sem-historico`.
- [ ] `Mensagem` de cada rota segue exatamente uma das formas (com `vans`/`spins` pluralizados: `1 van`/`N vans`, `1 spin`/`N spins`):
  - `Previsto == null` → `Sem histórico de embarques para esta rota.`
  - `Previsto == 0` → `{Previsto} embarcados ({FaixaMin}–{FaixaMax}): sem previsão de passageiros.`
  - `Vans > 0` e `Spins == 0` → `{Previsto} embarcados ({FaixaMin}–{FaixaMax}): abrir {vans}.`
  - `Vans > 0` e `Spins > 0` → `{Previsto} embarcados ({FaixaMin}–{FaixaMax}): abrir {vans} + {spins}.`
  - `Vans == 0` e `Spins > 0` → `{Previsto} embarcados ({FaixaMin}–{FaixaMax}): abrir {spins} (não fecha van).`
  - `Vans == 0`, `Spins == 0` e `Escalar > 0` → `{Previsto} embarcados ({FaixaMin}–{FaixaMax}): não fecha van nem spin — decidir.`

### FR-006: Consulta no Biriba

- [ ] `PromptSistema` do `CopilotoService` ganha a opção `{"consulta":"previsao_demanda"}` para comandos que pedem previsão de demanda / quantas vans abrir (mantendo `{"consulta":"lista_oficial"}`).
- [ ] O roteamento de consulta aceita `lista_oficial` **e** `previsao_demanda`; qualquer outro valor continua lançando `DomainException("Proposta de IA inválida: consulta desconhecida.")`.
- [ ] Para `previsao_demanda`, o `CopilotoService` chama `PrevisaoDemandaService.PreverAsync(jogoId, cancellationToken)` e devolve `CopilotoRespostaResponse("resposta", string.Empty, PrevisaoDemandaService.FormatarTexto(previsao, jogo.Competicao.Codigo, jogo.Adversario.Nome), [])`; o texto **não** passa pelo LLM.
- [ ] `CopilotoService` recebe `PrevisaoDemandaService` no construtor (último parâmetro, depois de `Pseudonimizador`); `CenarioIa` (TestFakes) e `CopilotoTests` são atualizados.
- [ ] Quando `PreverAsync` devolve `null` (jogo inexistente), o `InterpretarAsync` devolve `null` (defensivo; o jogo já é validado no início do fluxo).

### FR-007: Deploy — serviço `predictor` no Compose

- [ ] `docker-compose.yml` ganha o serviço `predictor` (build `predictor/Dockerfile`, `restart: unless-stopped`, **sem `ports`** — só rede interna), com `healthcheck` que consulta `http://127.0.0.1:8000/health` a cada 10 s (timeout 5 s, 5 retries, start_period 10 s).
- [ ] O serviço `backend` no Compose ganha `Previsao__BaseUrl: http://predictor:8000` e `depends_on: predictor: condition: service_healthy` (além do `db`).
- [ ] `deploy.md` ganha, ao final (depois de `## IA (opcional)`), uma seção "## Previsão de demanda (Spec 230)" explicando: o `predictor` é interno (sem porta publicada), o healthcheck, a variável `Previsao__BaseUrl`, o custo de memória adicional (~300 MB) e a degradação (sem configuração/serviço fora → `400` com mensagem; resto do sistema igual) — texto exato no design.
- [ ] `management/arch.md` registra, na seção `## 1. Technical Architecture`, a linha `- **Serviço auxiliar:** Previsão de demanda em Python (**FastAPI + scikit-learn**), container interno do Compose sem porta publicada (ADR-007).`
- [ ] Em desenvolvimento local sem o `predictor` no ar, os endpoints de previsão respondem `400` com `Serviço de previsão não configurado.` (sem `Previsao:BaseUrl`) ou `Não foi possível obter a previsão de demanda. Tente novamente.` (com URL inalcançável); o resto do sistema funciona.

### FR-008: Nenhuma mudança no motor de alocação

- [ ] Nenhum arquivo em `backend/src/CaronaAlvinegra.Domain/Services/Alocador.cs` ou `UnidadeAlocacao.cs` é modificado.
- [ ] A previsão é somente leitura: nenhum endpoint de escrita é criado e nenhuma entidade é persistida.

## Non-Functional Requirements

### NFR-001: Build e testes

- [ ] `dotnet build backend/CaronaAlvinegra.sln` com 0 erros e 0 avisos.
- [ ] `dotnet test backend/tests/CaronaAlvinegra.Domain.Tests` com 0 falhas (sem precisar de Python rodando — o cliente HTTP é testado com `StubHttpMessageHandler` e o serviço com `FakePrevisorDemanda`).
- [ ] `pytest -q` com 0 falhas, executado de uma destas duas formas: na pasta `predictor/` (Python 3.12 com o `requirements.txt` instalado) ou no container (`docker compose run --rm --no-deps predictor pytest -q`, ou `docker run --rm <imagem-do-predictor> pytest -q`).
- [ ] `npx tsc --noEmit` e `npm run build` em `frontend/` com exit 0 (o frontend não muda, mas a verificação faz parte do fechamento).

### NFR-002: Dependências

- [ ] Nenhum `PackageReference` novo nos `.csproj` do backend; nenhuma entrada nova em `frontend/package.json`.
- [ ] Dependências Python existem **somente** em `predictor/requirements.txt` (versões fixas).

### NFR-003: Determinismo e desempenho

- [ ] A mesma base de dados, com o mesmo container do `predictor`, produz exatamente o mesmo `PrevisaoDemandaResponse` em execuções repetidas (sem `DateTime.Now`, `Random`, `round()` do Python ou ordenação instável).
- [ ] `PreverAsync` com até 200 observações responde em menos de 2 s ponta a ponta (3 consultas ao banco + 1 chamada HTTP local + OLS em memória).

### NFR-004: Autenticação e rede

- [ ] `GET /api/jogos/{jogoId}/previsao-demanda` exige JWT (`[Authorize]`, além do `RequireAuthorization` global de `Program.cs`).
- [ ] O serviço `predictor` não publica portas no host; apenas a rede interna do Compose enxerga `predictor:8000`.

### NFR-005: Texto e contrato

- [ ] JSON em camelCase; `Rota` serializada como string (`"Quitandinha"`/`"Bingen"`, `JsonStringEnumConverter` já configurado).
- [ ] Nenhum endpoint existente muda de rota, verbo ou corpo; apenas o prompt/roteamento de consultas do Biriba.

## Constraints

- **ADR-007:** Python (scikit-learn) num sidecar interno; C# mantém contrato, domínio (`SugestorVeiculos`) e texto; a matemática não é duplicada em C#.
- ADR-001: a regra de veículos (`SugestorVeiculos`) e os records do domínio ficam em `Domain/Services`; `PrevisaoDemandaService` (Application) só orquestra I/O; o cliente HTTP fica na Infrastructure.
- ADR-006 preservado: o LLM **não calcula** — só escolhe a consulta e narra; o número vem do backend determinístico (Python → C#).
- KISS: sem artefato de modelo persistido, sem job de treino, sem porta pública, sem autenticação extra entre backend e predictor (rede interna); OLS via `LinearRegression(fit_intercept=False)` (scikit-learn) com features explícitas.
- Comandos `dotnet` no Windows com o workaround do L1; datas em UTC (L3/L4) — o modelo usa apenas a data (`yyyy-MM-dd`) e o horário local (`HH:mm`).

## Edge Cases & Error States

- Jogo inexistente → `404` no endpoint; `null` no `InterpretarAsync` do Biriba.
- Jogo-alvo sem nenhum jogo anterior com check-in → `metodo = "sem-historico"`, `Previsto = null` nas duas rotas, mensagens `Sem histórico de embarques para esta rota.` (o endpoint ainda chama o `predictor` com 0 observações).
- Menos de 20 observações mas ≥ 1 → `media-movel`; rota sem observação própria → `Previsto = null` só naquela rota.
- Todas as observações com o mesmo dia da semana/horário (colunas constantes) → matriz singular → `media-movel` (não lança).
- Jogo com check-in só de uma rota → a outra rota tem `Embarcados = 0` (observação existe, com zero).
- `Previsto` calculado negativo (reta fora da faixa) → clampado em `0`.
- Check-in com `Embarcou = false` (desembarcou) → não conta como embarcado.
- Participante do check-in sem `Participante` correspondente (removido) ou jogo removido → observação ignorada.
- Previsão para um jogo **já jogado** → usa apenas observações de jogos anteriores à data dele (não usa o próprio resultado).
- `predictor` fora do ar / resposta inválida / timeout → `400` `Não foi possível obter a previsão de demanda. Tente novamente.`; nenhum outro endpoint é afetado.
- `Previsao:BaseUrl` ausente → `400` `Serviço de previsão não configurado.`.
- Payload com tipo errado no `/prever` (ex.: `embarcados` string) → `422` do FastAPI; o cliente C# trata como falha (`MensagemFalha`).

## Dependencies

- **Spec 211 (checkin-embarque)** — `CheckinEmbarque`, `ICheckinEmbarqueRepository` (rótulo `embarcados`) — **audited**.
- **Spec 220 (adversarios-competicoes)** — `Jogo.Competicao`/`Jogo.Adversario` (navegações usadas no texto do Biriba) — **audited**.
- Spec 20 / 70 — `Van.Capacidade`, `Spin.Capacidade`, `Rota`.
- Spec 170 / 180 / 200 — `CopilotoService`, prompt e roteamento de consultas, chat Biriba.
- Spec 30 — JWT/`[Authorize]`; Spec 100 — Docker Compose/`deploy.md`.

## Out of Scope

- Persistir o modelo treinado, versioná-lo ou re-treinar por job agendado.
- Treino offline em notebook; ONNX; runtime Python no backend C#.
- Previsão por pessoa (probabilidade de pagar/comparecer) ou classificação.
- Tratar censura pela oferta (embarcados ≤ lugares abertos) — limitação conhecida e documentada do rótulo.
- Tela dedicada de previsão no frontend (a saída é o chat Biriba) ou gráficos.
- Criar vans/spins automaticamente a partir da sugestão (o `Alocador` e o Jones continuam decidindo).
- Notificações, alertas ou sugestões proativas.
