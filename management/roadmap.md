# DsCode Roadmap

## Spec Statuses

| Status | Meaning |
|---|---|---|---|
| `proposed` | Idea stage, no spec written yet |
| `planned` | Roadmap entry created via /spec-plan |
| `created` | Spec documents created via /spec-new |
| `verified` | Spec documents verified via /spec-verify |
| `implemented` | Code implemented via /spec-implement |
| `in-progress` | Under active development on a feature branch |
| `audited` | Final stage — implementation audited via /spec-audit. Feature is live. |
| `discarded` | Intentionally abandoned |

---

## Specs

| # | Name | Status | References |
|---|---|---|---|
| 10 | fundacao-backend | audited | V5 |
| 20 | modelo-dominio | audited | V5 |
| 30 | autenticacao | audited | V4 |
| 40 | crud-participantes-grupos | audited | V1 |
| 50 | gestao-jogos | audited | V1 |
| 60 | marcacao-pagamento | audited | V1 |
| 70 | algoritmo-alocacao | audited | V2 |
| 80 | lista-oficial | audited | V3 |
| 90 | frontend-react | audited | V6 |
| 100 | deploy | implemented | V7 |
| 110 | atribuicao-responsavel-van | audited | V3 |
| 120 | alocacao-manual | audited | V8 |
| 130 | listas-ordenacao-e-edicao | audited | V1 |
| 140 | convocacao-jogo | audited | V1, V2 |
| 150 | design-system-ui | audited | V6 |
| 160 | alocacao-manual-outra-rota | audited | V8 |
| 170 | explicacao-alocacao | audited | V9, ADR-006 |
| 180 | copiloto-operacao | audited | V9, ADR-006 |
| 190 | chat-biriba | audited | V9 |
| 200 | biriba-avancado | audited | V9, ADR-006 |
| 210 | dia-do-jogo | audited | V10 |
| 211 | checkin-embarque | audited | V10 (child of 210) |
| 212 | pwa-offline | audited | V10 (child of 210) |
| 220 | adversarios-competicoes | audited | V11 |
| 230 | previsao-demanda | audited | V12 |
| 240 | telas-adversarios-competicoes | audited | V11 |
| 250 | logo-adversario | audited | V11 |
| 260 | deploy-railway | implemented | V13, ADR-008 |
| 270 | painel-inicial-e-mobile | audited | V14 |
| 280 | busca-e-ordenacao-nas-listas | audited | V15 |
| 290 | marcar-e-desmarcar-todos | audited | V16 |
| 300 | pre-listas | audited | V17 |
| 310 | pessoas-do-grupo | audited | V18 |
| 320 | checkin-ida-volta | audited | V19 |
| 330 | cpf-participante | audited | V20 |
| 340 | pdf-vans-cpf | audited | V21 |
| 350 | estadios | audited | V22 |
| 360 | finalizar-jogo-premiacao | audited | V23 |
| 370 | login-responsavel-van | audited | V24 |
| 380 | financas | audited | V25 |
| 390 | credito-participante | implemented | V26 |

> Backlog ainda **não especificado** (ideias de produto, IA e melhorias): `management/ideias-futuras/ideias.md`.

---

## Dependency Graph

```
10 (fundacao-backend)
  └─> 20 (modelo-dominio)
        ├─> 30 (autenticacao)
        ├─> 40 (crud-participantes-grupos)
        ├─> 50 (gestao-jogos)
        │     └─> 60 (marcacao-pagamento)
        │           └─> 70 (algoritmo-alocacao)
        │                 └─> 80 (lista-oficial)
        └─> 90 (frontend-react)  [depende de 30, 40, 50, 60, 70, 80]
              └─> 110 (atribuicao-responsavel-van)  [depende de 40, 70, 80, 90]
                    ├─> 100 (deploy)                [depende de 10..110]
                    └─> 120 (alocacao-manual)       [depende de 20, 40, 70, 80, 90, 110; supersede partes de 20/40/70/80/90]
                          ├─> 130 (listas-ordenacao-e-edicao) [depende de 40, 90; supersede a edição inline de 40/90]
                          └─> 160 (alocacao-manual-outra-rota) [depende de 120; libera mover manualmente para van/spin de outra rota]
                                └─> 140 (convocacao-jogo)     [depende de 50, 60, 70, 90, 130; supersede o escopo de pagamentos/alocação de 60/70]
                                      └─> 150 (design-system-ui) [depende de 90, 130, 140; supersede o estilo visual de 90/130/140]
                                            └─> 170 (explicacao-alocacao) [depende de 70, 120, 140, 150; cria a infra de LLM (ADR-006)]
                                                  └─> 180 (copiloto-operacao) [depende de 120, 140, 150, 170]
                                                        └─> 190 (chat-biriba) [depende de 150, 170, 180; nova UI de chat no frontend]
                                                              └─> 200 (biriba-avancado) [depende de 170, 180, 190; perguntas, memória, atalhos e mais ações]

210 (dia-do-jogo) [depende de 120, 140, 150, 190; check-in de embarque + PWA offline]
  ├─> 211 (checkin-embarque) [depende de 120, 140, 150, 190; tela "Dia do jogo" + API de check-in]
  └─> 212 (pwa-offline)    [depende de 211; instalável, service worker, fila local e sync]

220 (adversarios-competicoes) [depende de 20, 50, 80, 90; supersede o texto livre de competição/adversário em 20/50/80]
  └─> 230 (previsao-demanda) [depende de 220, 211 (checkin-embarque) como rótulo, 180/190 (consulta no Biriba)]

260 (deploy-railway) [alternativa PaaS ao 100: Railway (3 serviços Docker + Postgres); depende de 10..250 concluídos]

270 (painel-inicial-e-mobile) [depende de 40, 50, 60, 70, 130, 140, 150, 190, 211, 220, 250; supersede a navegação/tabelas do 150, a ordenação no celular do 130 e a rota inicial do 90]

280 (busca-e-ordenacao-nas-listas) [depende de 130, 140, 150, 240, 270; supersede a ausência de busca textual (130), a ordem crua da convocação (140) e a ordem/contagem das fichas (240)]
  └─> 290 (marcar-e-desmarcar-todos) [depende de 60, 140, 150, 270, 280; endpoints em lote de desconvocação e pagamento + botões de marcar/desmarcar todos nas telas de convocação e pagamentos]

300 (pre-listas) [depende de 20, 60, 80, 140, 220, 270, 280, 290; pré-lista de pagos na ordem de pagamento, blocos de 15 + nova coluna Pagamentos.PagoEm (migração aditiva)]

310 (pessoas-do-grupo) [depende de 40, 150, 280; tela de editar grupo com pessoas, adicionar/remover e busca — somente frontend]

320 (checkin-ida-volta) [depende de 211, 212, 230, 270; supersede o check-in único de 211 e remove o cartão de check-in do painel de 270]

330 (cpf-participante) [depende de 10, 20, 40, 150, 280; CPF obrigatório, validado (módulo 11) e único no participante]

340 (pdf-vans-cpf) [depende de 20, 70, 120, 150, 270, 330; PDF das vans (nome + CPF formatado) gerado no backend (QuestPDF) + botões em Vans do jogo e no Início; supersede parcialmente a restrição de exibição do CPF do 330]

350 (estadios) [depende de 20, 50, 80, 90, 140, 150, 220, 240, 270, 280, 300, 320, 340; cadastro de estádios (nome + cidade), escolha no jogo e exibição na lista oficial, pré-lista, PDF das vans e telas (Jogos, Início, Dia do jogo, Vans do jogo)]

360 (finalizar-jogo-premiacao) [depende de 20, 50, 60, 120, 140, 160, 211, 212, 270, 280, 320, 350; congela o jogo ao finalizar (toda escrita rejeitada, irreversível) e cria a Premiação do Carona (ranking por ano derivado do check-in de ida em jogos finalizados)]

370 (login-responsavel-van) [depende de 30, 40, 120, 150, 211, 212, 270, 280, 320, 360; perfis Admin/Responsável (Identity roles + AuthorizationPolicy padrão Admin), vínculo login do responsável → participante, gestão de Acessos, tela Dia do jogo restrita à van do responsável e revogação de token na exclusão]

380 (financas) [depende de 20, 50, 60, 70, 120, 150, 190, 200, 270, 280, 360, 370; financeiro por jogo e no geral (receita = valor do participante × pagos, com o responsável da van isento; van 800 e spin 460 configuráveis com snapshot no jogo; custos variáveis nome + valor lançados antes de finalizar; custos variáveis não rateados), telas /financas (ano e história toda) e /jogos/:id/financas e a consulta "financas" no Biriba]

390 (credito-participante) [depende de 20, 60, 120, 140, 150, 180, 190, 200, 211, 270, 290, 300, 320, 360, 370, 380; crédito de 1 viagem quando o pago cancela (cancelar = sai da convocação/alocação/check-in e escolhe devolver o dinheiro ou gerar crédito), uso do crédito no jogo seguinte como pagamento sem receita, Pagamento.Origem, liberação do crédito ao desmarcar, extrato em Participante, financeiro com receita só em dinheiro (pagantesComCredito, creditosGerados, creditosUsados, creditosEmAberto) e consulta "creditos" + ação "usarCredito" no Biriba]
```
