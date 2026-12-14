# Ideias futuras — backlog de produto e IA

**Status:** rascunho (não é spec). Nada aqui está aprovado; serve para discutirmos e transformarmos em specs.
**Criado em:** 13/12/2026 · **Atualizado em:** 13/12/2026 (backlog curado; ideias de IA incorporadas ao backlog).
**Contexto:** após o Spec 160 (mover pessoa manualmente para van/spin de outra rota).
**Como usar:** escolher um item, escrever `requirements → design → task` em `management/specs/` e registrar no `management/roadmap.md`.

> **Atualização 2026-12-14:** o item *Modo dia do jogo / check-in de embarque* foi promovido a spec: **211 (checkin-embarque)** criado e **212 (pwa-offline)** planejado, sob o guarda-chuva **210 (dia-do-jogo)** — value block **V10**. O item *Previsão de demanda* está em discussão para virar o próximo spec (220).

---

## 1. Opinião sobre "IA que faz a alocação"

**Resumo: não colocar um LLM para *decidir* a alocação.** Manter o `Alocador` determinístico e usar IA em volta dele.

Por quê:

- O problema é pequeno e bem definido (~30–40 pessoas, 2 rotas, van 15, spin 6, regra 12/7–11, grupo não se divide). É bin-packing: o `Alocador` resolve em milissegundos.
- LLM introduziria: resultado **diferente para a mesma entrada**, custo por clique, latência, e risco de violar restrição dura (capacidade, grupo dividido, "sem pagamento não entra").
- Ficaria impossível responder "por que o fulano ficou de fora?" e impossível cobrir com `dotnet test`.
- O `management/arch.md` fixa **determinismo e testabilidade** como princípios do projeto; alocação não determinística brigaria com o resto do sistema.

**Se o objetivo é "alocar melhor"**, o caminho é restrições configuráveis + solver determinístico (ex.: OR-Tools/CP-SAT): "não juntar A com B", "irmãos sempre juntos", "priorizar quem pagou primeiro", "motorista já ocupa lugar", "quem mora no Cascatinha junto". Explicável, repetível, testável.

**Padrão híbrido recomendado:** LLM **interpreta e explica**; o motor determinístico **decide**; o Jones **confirma**.

> **Nota:** o solver com restrições configuráveis **não está no backlog** hoje (ver seção 7). Ele só entra se o objetivo for "alocar melhor"; as ideias de IA abaixo são sobre *operar* o sistema, não sobre substituir o algoritmo.

---

## 2. Guardrails para qualquer IA neste projeto

- **Nunca é fonte da verdade:** toda escrita passa pelos endpoints existentes (a IA não fala com o banco).
- **Ação destrutiva ou de dinheiro exige confirmação explícita:** mostrar o que vai ser feito (diff) antes de aplicar.
- **Toda decisão continua auditável e explicável:** se a IA não consegue justificar, a resposta está errada.
- **LLM interpreta/explica; motor determinístico decide.** Se o modelo cair, o sistema continua funcionando sem IA.
- **Custo e chave por configuração** (env), com um provider plugável — nada de chave hardcoded nem dependência obrigatória.

---

## 3. Backlog de ideias por valor × esforço

| Ideia | Valor | Esforço | Observação |
|---|---|---|---|
| **Modo dia do jogo / check-in de embarque**: marcar quem embarcou, contagem ao vivo por van, PWA offline | alto | médio | resolve o dia do jogo, onde o celular não pega |
| **Copiloto de operação (IA)**: o Jones escreve "coloca o pessoal de Bingen em 2 vans, menos o João que vai de Quitandinha" e a IA interpreta e chama os endpoints que já existem (`/alocar`, `/alocacao/vans`, `/alocacao/mover`), mostrando o diff antes de aplicar | alto | médio/alto | precisa da infra de LLM (chave, custo por uso, provider) — entra junto do spec 180 |
| **Cancelamento/reembolso** (o cálculo 48h já existe, falta o fluxo) | médio | médio | *out of scope* do 120 |
| **Explicação da alocação em linguagem natural (IA)**: "por que a spin de Bingen ficou com 5?" → a IA explica o resultado do algoritmo sem recalcular | médio | baixo | menor risco; valida a infra de LLM antes do copiloto |
| **Previsão de demanda** por jogo/rota para decidir quantas vans abrir | médio | médio/alto | ML clássico; só faz sentido depois de acumular histórico |

---

## 4. O que eu **não** faria agora

- Chatbot autônomo escrevendo no WhatsApp sem confirmação (risco de registrar pagamento errado).
- Microserviços, event sourcing, CQRS (o `arch.md` já veta).
- IA como caminho **padrão** de alocação (ver seção 1).
- Tema escuro / biblioteca de componentes (Spec 150 já decidiu CSS puro).

---

## 5. Ordem sugerida (para virar spec amanhã)

1. **Validar a IA pelo caminho barato:** explicação da alocação em linguagem natural (spec 170) — cria a infra de LLM (chave, custo, provider) com risco mínimo de produto.
2. **Copiloto de operação** (spec 180) — reusa a infra do 170; obrigatoriamente com diff + confirmação antes de aplicar.
3. **Modo dia do jogo / check-in** (spec 190) — alto valor operacional e não depende de IA.
4. **Cancelamento/reembolso** (spec 200).
5. **Previsão de demanda** (spec 210) — por último, quando houver histórico suficiente.

### Candidatos a spec (numeração livre a partir de 170)

| # sugerido | Nome | Escopo mínimo |
|---|---|---|
| 170 | explicacao-alocacao | serviço que recebe `jogoId` (e opcionalmente `rota`) e devolve em pt-BR a explicação do resultado da alocação (resumo por rota, unidades confirmadas/pendentes, escalados), **sem recalcular**; provider de LLM plugável por env; não grava nada |
| 180 | copiloto-operacao | LLM interpreta comando em pt-BR → propõe chamadas à API (`alocar`, criar van/spin, mover) → tela com o diff → Jones confirma → executa; nenhuma ação aplica sem confirmação; usa a infra do 170 |
| 190 | dia-do-jogo | check-in de embarque por pessoa, contagem ao vivo por van, PWA offline |
| 200 | cancelamento-reembolso | cancelar participante do jogo, remover de convocação e alocação, aplicar a regra de reembolso de 48h e registrar motivo |
| 210 | previsao-demanda | histórico por jogo/rota → sugestão de quantas vans abrir |

---

## 6. Perguntas em aberto (decidir antes de escrever o spec)

1. Qual é a maior dor hoje: **tempo do Jones**, **erro de alocação** ou **inadimplência**?
2. Quando falamos "IA", é **LLM/chat** ou "o sistema decidir melhor sozinho" (solver)?
3. O copiloto deve **aplicar direto** ou **sempre mostrar e pedir confirmação**?
4. Existe restrição financeira/operacional para API de LLM (custo por uso) e para dependência externa no VPS?

---

## 7. Ideias que ficaram de fora por ora (registro, **não** é backlog)

Saiíram da curadoria do backlog. Ficam aqui só para não se perderem; voltam para a seção 3 se você quiser.

- **Pix/cobrança + conciliação** de pagamento (hoje 100% manual).
- **Avisos automáticos**: lembrete 48h, "sua van é a 2, saída 13h", lista para o responsável da van.
- **Lista por van com link somente leitura para o motorista** (acesso multiusuário).
- **Auditoria de movimentações** (quem moveu/criou/removeu van, spin e pessoa) — *out of scope* do 120.
- **Fechamento do jogo**: relatório pagos/devedores/cancelados + CSV.
- **Busca/filtro nas listas** por nome/rota/grupo/pago — *out of scope* do 130.
- **Importação do WhatsApp (extração assistida)** de presença/pagamento a partir da conversa do grupo.
- **Restrições configuráveis de alocação + solver determinístico** ("não juntar", "sempre juntos", "priorizar pagos").
