# Ideias futuras — backlog de produto, IA e melhorias

**Status:** rascunho — **não é spec**; nada aqui está aprovado. Serve para discutir e, quando fizer sentido,
virar `requirements.md → design.md → task.md` em `management/specs/` + linha no `management/roadmap.md`.
**Criado em:** 13/12/2026 · **Reescrito em:** 14/12/2026 (após a auditoria do Spec 230 / V12).
**Como usar:** escolher um item da seção 1, escrever o spec e registrar no roadmap.

---

## 1. Backlog aberto

| # | Ideia | Valor | Esforço | Origem |
|---|---|---|---|---|
| **I1** | Melhorar a acurácia da previsão de demanda (features de adversário/competição + calibração da faixa) | médio/alto | médio | auditoria do Spec 230 (14/12/2026) |
| **I2** | Cancelamento/reembolso — fluxo completo (a regra de 48 h já existe no cálculo) | médio | médio | backlog anterior (out of scope do 120) |
| **I3** | Demanda não atendida — usar inscritos/lista de espera como rótulo, em vez de só "embarcados" | médio | médio | auditoria do Spec 230 (14/12/2026) |
| **I4** | Itens em espera (seção 4): Pix, avisos, link do motorista, auditoria, fechamento, busca, importação do WhatsApp, solver | — | — | curadoria anterior |

---

### I1 — Melhorar a acurácia da previsão de demanda (Spec 230/V12)

**Resumo:** o modelo está correto como implementação do design (ADR-007), mas hoje **agrega pouco sobre
"tirar a média histórica"** e tem **viés sistemático** contra adversário forte/fraco. Causa: as features de
`atratividade` (média suavizada do próprio rótulo, duas colunas) são colineares e comprimidas demais.

**Evidência (backtest cronológico, mundo sintético — 14/12/2026):**
mundo gerado com efeitos lineares conhecidos (4 adversários `+3/+1/+0,5/−2`, 3 competições `+2/+1/−1`,
fim de semana `+2,5`, hora `+0,15/h`, Bingen `−1,5`, ruído σ=1,8, valores 0–15); treina só no passado
(≥ 20 observações) e prevê o jogo seguinte, nas duas rotas.

| Cenário | Modelo (MAE) | Média histórica | Último valor | Oráculo = ruído | OLS one-hot adv/comp |
|---|---|---|---|---|---|
| 30 jogos, σ=1,8 | **2,10** | 2,08 | 3,23 | 1,47 | 2,15 |
| 60 jogos, σ=1,8 | **2,26** | 2,60 | 3,65 | 1,47 | **1,81** |
| 30 jogos, **sem ruído** | **1,88** | 2,02 | 2,95 | 0,00 | **0,23** |
| com estrutura extra (tendência + interação + picos) | **2,98** | 2,60 | 3,52 | 1,35 | 1,93 |

Outros achados do mesmo teste:

- **Viés por adversário (30 jogos):** `forte` **−1,75**, `fraco` **+2,83**, `médio` +0,19, `médio2` −0,80
  → o modelo puxa tudo para a média.
- **Colinearidade:** correlação entre `atratividadeAdversario` e `atratividadeCompeticao` = **0,84**
  (0,69 com 60 jogos) → o OLS divide o peso de forma instável (ex.: coeficiente da competição ≈ 0/−0,07).
- **Cold start:** o 1º jogo tem `atratividade = 0` nas duas linhas (outliers no treino).
- **Faixa de erro otimista:** o erro declarado (±1,6 a ±2,0, MAE in-sample) **cobre só 61–68%** dos reais
  (38% no cenário com estrutura extra).
- O fallback funciona como esperado: **100%** das previsões usaram `regressao` (não caiu em `media-movel`).
- Sugestão de veículos: **0%** de casos "abriu veículo e faltou lugar"; 78–82% caem em `escalar/decidir`
  (é o comportamento da regra 12/15/6 quando a demanda prevista fica entre 7 e 11).

**Causa provável (código):** `_atratividade` em `predictor/app/modelo.py` é a média do próprio `embarcados`
encolhida para a média geral (`SUAVIZACAO = 5,0`); as duas colunas (adversário e competição) carregam quase
a mesma informação (média geral + desvio pequeno), e 6 parâmetros em 20–60 linhas ruidosas deixa o ajuste
instável.

**Propostas (validar por backtest, nesta ordem):**

1. Trocar a `atratividade` por **efeito por adversário e por competição** — one-hot ou efeito aleatório com
   regularização (ridge). Ganho medido no mesmo backtest: 2,26 → **1,81** (60 jogos) e 1,88 → **0,23** (sem ruído).
2. Rever `SUAVIZACAO = 5.0` (encolhe demais a variação) ou remover a suavização dupla.
3. Tratar o **cold start** (1º jogo com atratividade 0) — ex.: usar a média geral quando não há histórico.
4. Subir `MINIMO_OBSERVACOES` (20 = 10 jogos é pouco para 6 parâmetros).
5. **Calibrar a faixa de erro fora da amostra** (ex.: quantil do erro absoluto do backtest) em vez do MAE
   in-sample — hoje a faixa cobre 61–68% dos reais.

**Critérios de aceite sugeridos (quando virar spec):** MAE abaixo da "média histórica" com folga em backtest;
viés por adversário perto de zero; cobertura da faixa ≈ 80%; nada disso muda o contrato do endpoint, o
`SugestorVeiculos` (12/15/6), o `Alocador` nem o texto determinístico do Biriba (ADR-006/ADR-007).

---

### I2 — Cancelamento/reembolso (fluxo completo)

A regra de reembolso de 48 h já existe no cálculo (`PagamentoService`), mas **não existe o fluxo**: cancelar
um participante do jogo, remover de convocação e de alocação, aplicar a regra (reembolso total > 48 h; sem
reembolso < 48 h salvo se outra pessoa repor a vaga) e registrar o motivo. *Out of scope* do Spec 120.

---

### I3 — Demanda não atendida (rótulo alternativo para a previsão)

Hoje o rótulo é **embarcados puro** (`CheckinEmbarque.Embarcou`), que é **censurado pela oferta**: se naquele
jogo só havia uma spin de 6 lugares, o máximo registrado é 6 — mesmo que 20 pessoas quisessem ir. O modelo
aprende "coube 6", não "havia 20". Alternativas: registrar/derivar "demanda" (inscritos pagos + lista de
espera) e treinar contra isso, ou pelo menos avisar no texto do Biriba quando a previsão encosta na
capacidade ofertada daquele jogo. (Limitação documentada como *out of scope* no Spec 230.)

---

## 2. Guardrails para qualquer ideia de IA (não mudam)

- **Nunca é fonte da verdade:** toda escrita passa pelos endpoints existentes; a IA não fala com o banco.
- **Ação destrutiva ou de dinheiro exige confirmação explícita** (mostrar o diff antes de aplicar).
- **LLM interpreta/explica; motor determinístico decide.** Se o modelo cair, o sistema continua funcionando.
- **Custo e chave por configuração** (env), provider plugável — nada de chave hardcoded.
- **Determinismo e testabilidade** (`arch.md`): toda decisão precisa ser explicável e coberta por teste.

Referências: ADR-006 (LLM OpenAI-compatible + pseudonimização + degradação graciosa) e ADR-007 (sidecar
Python de previsão de demanda).

---

## 3. O que já virou spec (não repetir)

| Ideia original | Spec(s) | Status |
|---|---|---|
| Explicação da alocação em linguagem natural (IA) | 170 explicacao-alocacao | audited |
| Copiloto de operação (IA) + chat Biriba + avanços | 180 copiloto-operacao, 190 chat-biriba, 200 biriba-avancado | audited / implemented |
| Modo dia do jogo / check-in de embarque / PWA offline | 210 dia-do-jogo, 211 checkin-embarque, 212 pwa-offline | audited |
| Adversários e competições como cadastro (base da previsão) | 220 adversarios-competicoes, 240 telas, 250 logo | audited / implemented |
| Previsão de demanda por jogo/rota | 230 previsao-demanda | audited |

---

## 4. Ideias em espera (registro; voltam para a seção 1 se você quiser)

- **Pix/cobrança + conciliação** de pagamento (hoje 100% manual no WhatsApp do Jones).
- **Avisos automáticos:** lembrete 48 h, "sua van é a 2, saída 13 h", lista para o responsável da van.
- **Lista por van com link somente leitura para o motorista** (acesso multiusuário).
- **Auditoria de movimentações** (quem moveu/criou/removeu van, spin e pessoa) — *out of scope* do 120.
- **Fechamento do jogo:** relatório de pagos/devedores/cancelados + CSV.
- **Busca/filtro nas listas** por nome/rota/grupo/pago — *out of scope* do 130.
- **Importação do WhatsApp (extração assistida)** de presença/pagamento a partir da conversa do grupo.
- **Restrições configuráveis de alocação + solver determinístico** ("não juntar A com B", "irmãos sempre
  juntos", "priorizar quem pagou primeiro", "motorista já ocupa lugar").

---

## 5. O que eu **não** faria agora

- Chatbot autônomo escrevendo no WhatsApp sem confirmação (risco de registrar pagamento errado).
- Microserviços, event sourcing, CQRS (`arch.md` já veta).
- LLM **decidindo** a alocação (o `Alocador` determinístico fica; ver ADR-006/ADR-007).
- Tema escuro / biblioteca de componentes (Spec 150 já decidiu CSS puro).
- Persistir o modelo de previsão treinado (artefato versionado/ONNX) — refit em memória é suficiente para
  o tamanho do histórico (fora de escopo do 230).
