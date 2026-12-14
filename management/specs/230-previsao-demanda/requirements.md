---
name: previsao-demanda
status: verified
references: V12
---

# Spec 230: Previsão de demanda — passageiros e vans por rota

## Value Delivery

> **V12: Previsão de demanda de passageiros e vans**
>
> Com base no histórico de embarques (check-ins) por jogo e rota, o sistema estima quantas pessoas vão em cada rota e sugere quantas vans/spins abrir, usando dia do jogo, horário de saída, adversário e competição numa **regressão linear determinística e explicável**. Enquanto não há histórico mínimo de check-ins, responde com a média móvel e informa qual método foi usado (`media-movel` × `regressao`). A sugestão de veículos sai das mesmas regras do domínio (van 15 com mínimo 12, spin 6, sobra 7–11 escala para o Jones) e vem com faixa de erro. A previsão é **consultiva**: o `Alocador` e as regras de van/spin continuam decidindo, e o Biriba responde à pergunta em pt-BR com os números calculados pelo backend (o LLM só narra, nunca calcula).

**Esta spec entrega:** o dataset de treino a partir de `CheckinEmbarque`, o `PrevisorDemanda` determinístico (OLS + fallbacks), o `SugestorVeiculos` (regras 12/15/6), o endpoint `GET /api/jogos/{jogoId}/previsao-demanda` e a consulta `previsao_demanda` no Biriba.

**Decisões de produto registradas (2026-12-14):** o rótulo é **embarcados puro** (contagem de `CheckinEmbarque.Embarcou` por rota); a regressão é ajustada **em memória, a cada consulta**, sobre o histórico do banco (sem artefato de modelo); a saída no chat é uma **consulta** do Biriba (o número vem do backend; o LLM só escolhe a consulta e narra).

## Supersessions

| Spec | O que é substituído |
|---|---|
| 180 / 200 | O prompt e o roteamento de consultas do `CopilotoService` passam a aceitar também `previsao_demanda` (além de `lista_oficial`) |

## Functional Requirements

### FR-001: Dataset de observações (embarcados por jogo × rota)

- [ ] `ICheckinEmbarqueRepository` ganha `Task<List<CheckinEmbarque>> GetAllAsync();` (implementado em `CheckinEmbarqueRepository` como `_context.CheckinsEmbarque.ToListAsync()`).
- [ ] Uma **observação** é o par (jogo, rota) de um **jogo observado** — jogo com pelo menos um registro em `CheckinsEmbarque` —, com `Embarcados` = quantidade de check-ins daquele jogo com `Embarcou == true` cujo participante tem `Participante.Rota == rota`.
- [ ] Todo jogo observado gera **duas** observações (uma por rota, `Quitandinha` e `Bingen`), inclusive com `Embarcados == 0`.
- [ ] Check-ins com `Embarcou == false` não entram na contagem; check-ins cujo jogo ou participante não existe são ignorados.
- [ ] O conjunto de treino de um jogo-alvo é formado pelas observações de jogos com `Jogo.Data` **estritamente anterior** à `Data` do jogo-alvo (nada de dados do próprio jogo ou de jogos futuros).
- [ ] `Observacoes` (no response) é o tamanho desse conjunto de treino.

### FR-002: `PrevisorDemanda` — regressão linear com fallbacks

- [ ] `backend/src/CaronaAlvinegra.Domain/Services/PrevisorDemanda.cs` expõe `public ResultadoPrevisao Prever(IReadOnlyList<ObservacaoDemanda> observacoes, DadosJogoAlvo alvo)` e as constantes `MinimoObservacoes = 20`, `JanelaMediaMovel = 4`, `Suavizacao = 5.0`.
- [ ] Features (6 colunas da matriz de desenho): `1` (intercepto), `fimDeSemana` (`Jogo.Data.DayOfWeek` em `Saturday`/`Sunday` → 1, senão 0), `horaSaida` (`HorarioSaida.Hour + HorarioSaida.Minute / 60.0`), `atratividadeAdversario`, `atratividadeCompeticao`, `rotaBingen` (`Rota.Bingen` → 1, `Rota.Quitandinha` → 0).
- [ ] `atratividadeAdversario` de um jogo J = `(n_adv * media_adv + Suavizacao * media_geral) / (n_adv + Suavizacao)`, onde `media_adv` e `n_adv` são calculados sobre as observações com `Data < J.Data` do mesmo `AdversarioId` e `media_geral` sobre todas as observações com `Data < J.Data` (0 quando o histórico é vazio); `atratividadeCompeticao` idem para `CompeticaoId`.
- [ ] Com `observacoes.Count >= MinimoObservacoes`: ajusta OLS por equações normais (`XᵀX·β = Xᵀy`) resolvidas por eliminação de Gauss com pivoteamento parcial; `Metodo = "regressao"`; `Previsto = max(0, round(ŷ, AwayFromZero))`; `Erro = max(1, round(MAE, AwayFromZero))` com `MAE = média(|y_i - ŷ_i|)` **in-sample**; `FaixaMin = max(0, Previsto - Erro)` e `FaixaMax = Previsto + Erro`.
- [ ] Com `1 <= observacoes.Count < MinimoObservacoes` (ou quando o sistema linear é singular): `Metodo = "media-movel"`; janela = até as últimas `JanelaMediaMovel` observações **da mesma rota** ordenadas por `Data` descendente; `Previsto = round(média(y) , AwayFromZero)`; `Erro = max(1, round(média(|y - média|), AwayFromZero))`; faixa como acima; se a rota não tiver nenhuma observação, `Previsto = FaixaMin = FaixaMax = null`.
- [ ] Com `observacoes.Count == 0`: `Metodo = "sem-historico"` e `Previsto = FaixaMin = FaixaMax = null`.
- [ ] Determinismo: a mesma entrada produz exatamente o mesmo `ResultadoPrevisao` (nenhum uso de relógio, `Random` ou ordem não determinística; ordenar por `Data` e depois por `Rota` antes de calcular).
- [ ] Limiar de singularidade: pivô `|p| < 1e-9` durante a eliminação → sistema tratado como singular.

### FR-003: `SugestorVeiculos` — das pessoas para vans/spins

- [ ] `backend/src/CaronaAlvinegra.Domain/Services/SugestorVeiculos.cs` expõe `public const int OcupacaoMinimaVan = 12;` e `public static SugestaoVeiculos Calcular(int passageiros)` devolvendo `SugestaoVeiculos(int Vans, int Spins, int Escalar)`.
- [ ] Regra (usa `Van.Capacidade = 15` e `Spin.Capacidade = 6`): `passageiros <= 0` → `(0, 0, 0)`; senão `k = ceil(passageiros / 15)`; se `12 * k <= passageiros` → `(k, 0, 0)`; senão `vans = k - 1`, `sobra = passageiros - 15 * vans` e: `sobra <= 6` → `(vans, 1, 0)`; `sobra >= 7` → `(vans, 0, sobra)`.
- [ ] O `Alocador` **não é alterado**: o `SugestorVeiculos` declara a constante 12 de forma independente.
- [ ] Tabela de referência (teste): `0 → (0,0,0)`; `5 → (0,1,0)`; `9 → (0,0,9)`; `12 → (1,0,0)`; `20 → (1,1,0)`; `24 → (2,0,0)`; `30 → (2,0,0)`.

### FR-004: Endpoint de previsão

- [ ] `backend/src/CaronaAlvinegra.Application/Dtos/PrevisaoDemandaDtos.cs` declara `PrevisaoRotaResponse(Rota Rota, int? Previsto, int? FaixaMin, int? FaixaMax, int Vans, int Spins, int Escalar, string Mensagem)` e `PrevisaoDemandaResponse(Guid JogoId, string Metodo, int Observacoes, List<PrevisaoRotaResponse> Rotas)`.
- [ ] `PrevisaoDemandaService.PreverAsync(Guid jogoId)` devolve `null` se o jogo não existe; caso contrário devolve `PrevisaoDemandaResponse` com as duas rotas **sempre nesta ordem**: `Quitandinha`, depois `Bingen`.
- [ ] `PrevisaoDemandaController` (`[Authorize]`, rota `api/jogos/{jogoId}/previsao-demanda`) expõe `GET` → `200` com `PrevisaoDemandaResponse` ou `404` quando o serviço devolve `null`.
- [ ] `Metodo` no response é exatamente um de `"regressao"`, `"media-movel"`, `"sem-historico"`.
- [ ] `Vans`, `Spins` e `Escalar` de cada rota vêm de `SugestorVeiculos.Calcular(Previsto.Value)`; quando `Previsto` é `null`, os três são `0`.
- [ ] `Program.cs` registra `PrevisorDemanda` e `PrevisaoDemandaService` como `Scoped` (`SugestorVeiculos` é classe estática — não entra no DI).

### FR-005: Texto determinístico da previsão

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
- [ ] Para `previsao_demanda`, o `CopilotoService` chama `PrevisaoDemandaService.PreverAsync(jogoId)` e devolve `CopilotoRespostaResponse("resposta", string.Empty, PrevisaoDemandaService.FormatarTexto(previsao, jogo.Competicao.Codigo, jogo.Adversario.Nome), [])`; o texto **não** passa pelo LLM.
- [ ] `CopilotoService` recebe `PrevisaoDemandaService` no construtor (último parâmetro, depois de `Pseudonimizador`); `CenarioIa` (TestFakes) e `CopilotoTests` são atualizados.
- [ ] Quando `PreverAsync` devolve `null` (jogo inexistente), o `InterpretarAsync` devolve `null` (mesmo comportamento da `lista_oficial`).

### FR-007: Nenhuma mudança no motor de alocação

- [ ] Nenhum arquivo em `backend/src/CaronaAlvinegra.Domain/Services/Alocador.cs` ou `UnidadeAlocacao.cs` é modificado.
- [ ] A previsão é somente leitura: nenhum endpoint de escrita é criado e nenhuma entidade é persistida.

## Non-Functional Requirements

### NFR-001: Build e testes

- [ ] `dotnet build backend/CaronaAlvinegra.sln` com 0 erros.
- [ ] `dotnet test backend/tests/CaronaAlvinegra.Domain.Tests` com 0 falhas.
- [ ] `npx tsc --noEmit` e `npm run build` em `frontend/` com exit 0 (o frontend não muda, mas a verificação faz parte do fechamento).

### NFR-002: Sem novas dependências

- [ ] Nenhum `PackageReference` novo nos `.csproj` do backend.
- [ ] Nenhuma entrada nova em `frontend/package.json`.

### NFR-003: Determinismo e desempenho

- [ ] A mesma base de dados produz exatamente o mesmo `PrevisaoDemandaResponse` em execuções repetidas (sem `DateTime.Now`, `Random` ou ordenação instável).
- [ ] `PreverAsync` com até 200 observações responde em menos de 100 ms (cálculo em memória; 3 consultas ao banco).

### NFR-004: Autenticação

- [ ] `GET /api/jogos/{jogoId}/previsao-demanda` exige JWT (`[Authorize]`, além do `RequireAuthorization` global de `Program.cs`).

### NFR-005: Texto e contrato

- [ ] JSON em camelCase; `Rota` serializada como string (`"Quitandinha"`/`"Bingen"`, `JsonStringEnumConverter` já configurado).
- [ ] Nenhum endpoint existente muda de rota, verbo ou corpo; apenas o prompt/roteamento de consultas do Biriba.

## Constraints

- DDD tático (ADR-001): a matemática pura fica em `Domain/Services` (`PrevisorDemanda`, `SugestorVeiculos`), sem I/O e testável isoladamente; `PrevisaoDemandaService` (Application) faz o I/O.
- ADR-006 preservado: o LLM **não calcula** — só escolhe a consulta e narra; o número vem do backend determinístico.
- KISS: OLS em ~40 linhas com eliminação de Gauss; nenhuma biblioteca de ML; nenhum artefato de modelo persistido.
- O motor de alocação (`Alocador`) e as regras de van/spin não mudam (V12).
- Comandos `dotnet` no Windows com o workaround do L1; datas em UTC (L3/L4).

## Edge Cases & Error States

- Jogo inexistente → `404` no endpoint; `null` no `InterpretarAsync` do Biriba.
- Jogo-alvo sem nenhum jogo anterior com check-in → `metodo = "sem-historico"`, `Previsto = null` nas duas rotas, mensagens `Sem histórico de embarques para esta rota.`.
- Menos de 20 observações mas ≥ 1 → `media-movel`; rota sem observação própria → `Previsto = null` só naquela rota.
- Todas as observações com o mesmo dia da semana/horário (colunas constantes) → matriz singular → cai para `media-movel` em vez de lançar.
- Jogo com check-in só de uma rota → a outra rota tem `Embarcados = 0` (observação existe, com zero).
- `Previsto` calculado negativo (reta fora da faixa) → clampado em `0`.
- Check-in com `Embarcou = false` (desembarcou) → não conta como embarcado.
- Participante do check-in sem `Participante` correspondente (removido) ou jogo removido → observação ignorada.
- Previsão para um jogo **já jogado** → usa apenas observações de jogos anteriores à data dele (não usa o próprio resultado).
- Base com 200 observações → cálculo instantâneo (NFR-003).

## Dependencies

- **Spec 211 (checkin-embarque)** — `CheckinEmbarque`, `ICheckinEmbarqueRepository` (rótulo `embarcados`) — precisa estar **implementada** antes desta spec.
- **Spec 220 (adversarios-competicoes)** — `Jogo.Competicao`/`Jogo.Adversario` (navegações usadas nas features e no texto do Biriba) — precisa estar **implementada**.
- Spec 20 / 70 — `Van.Capacidade`, `Spin.Capacidade`, `Rota`, padrão de serviço de domínio (`Alocador`).
- Spec 170 / 180 / 200 — `CopilotoService`, prompt e roteamento de consultas, chat Biriba.
- Spec 30 — JWT/`[Authorize]`.

## Out of Scope

- Notebook/script Python de exploração, ONNX ou qualquer runtime Python (o ajuste é em C#, em memória).
- Persistir o modelo treinado, versioná-lo ou re-treinar por job agendado.
- Previsão por pessoa (probabilidade de pagar/comparecer) ou classificação.
- Tratar censura pela oferta (embarcados ≤ lugares abertos) — limitação conhecida e documentada do rótulo.
- Tela dedicada de previsão no frontend (a saída é o chat Biriba) ou gráficos.
- Criar vans/spins automaticamente a partir da sugestão (o `Alocador` e o Jones continuam decidindo).
- Notificações, alertas ou sugestões proativas.
