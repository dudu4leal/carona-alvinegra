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
```
