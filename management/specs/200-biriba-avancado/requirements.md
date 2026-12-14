---
name: biriba-avancado
status: implemented
references: V9, ADR-006
---

# Spec 200: Biriba avançado — perguntas, memória, atalhos e mais ações

## Value Delivery

> **V9: Assistência por IA (explicação e copiloto)**
>
> O Jones ganha duas assistências opcionais com LLM, sempre em volta do motor determinístico:
>
> - **Explicação da alocação em linguagem natural:** resumo em pt-BR do resultado atual (confirmados/pendentes por rota, pessoas em cada van/spin, escalados), somente leitura e **sem recalcular** nada.
> - **Copiloto de operação:** interpreta um comando em pt-BR e propõe chamadas à API existente (`alocar`, criar van/spin, mover), mostrando um diff que só é aplicado depois da confirmação explícita do Jones.
>
> O LLM apenas **interpreta e explica**; o `Alocador` determinístico continua decidindo. Nomes de pessoas e grupos são **pseudonimizados** antes de sair do backend, o provider é configurado por variável de ambiente (OpenAI-compatible, com degradação graciosa) e o sistema continua funcionando normalmente sem IA configurada. No frontend, explicação e copiloto ficam no painel lateral de chat **Biriba** (botão "Situação" + conversa por mensagens).

**Esta spec entrega:** o Biriba passa a (1) responder perguntas sobre o estado do jogo a partir de um retrato completo pseudonimizado, (2) propor mais ações operacionais usando endpoints existentes (`removerVan`, `removerSpin`, `definirResponsavel`, `convocar`, `desconvocar`, `marcarPagamento`, `desmarcarPagamento`) e a consulta determinística da lista oficial, (3) usar memória curta de conversa (últimas mensagens), e (4) oferecer atalhos (chips) no chat, incluindo "Situação" por rota.

## Supersessions

| Spec | O que muda |
|---|---|
| 180 | Contrato de `POST /api/jogos/{jogoId}/copiloto/interpretar`: request ganha `historico` opcional; response vira `{ tipo, resumo, texto, acoes }` (`proposta` ou `resposta`); snapshot ganha `rotas`, `pessoas` completas (`convocado`/`pago`), `pessoas` e `responsavel` por veículo; pseudonimização passa a usar todo o cadastro (pessoas e grupos); novas ações e mensagens de validação. Comportamentos de 180 permanecem válidos (mesmos testes). |
| 190 | Chat Biriba ganha chips de atalho, histórico enviado ao backend, respostas de texto (perguntas) além de propostas, e descrições/aplicação das novas ações. Layout e navegação permanecem. |

## Functional Requirements

### FR-001: Contexto ampliado e pseudonimização global

- [ ] O snapshot enviado ao LLM contém: `jogo`; `rotas` (por rota: `confirmados`, `pendentes`, `faltamParaVan`, `vanPossivel`, `mensagem`); `veiculos` (`ref`, `tipo`, `rota`, `numero`, `ocupacao`, `capacidade`, `pessoas` em rótulos `P#`, `responsavel` em rótulo `P#` ou `null`); `nao_alocados` (por rota: `escalados` e `pendentes` em rótulos); `pessoas` (uma entrada por participante do cadastro, ordenado por `Nome` ordinal + `Id`: `rotulo`, `rota`, `grupo`, `convocado`, `pago`); `grupos` (`G#` → quantidade de convocados no grupo, só grupos com quantidade > 0, ordem numérica dos rótulos).
- [ ] A pseudonimização usa **todo o cadastro** de participantes e grupos (rótulos `P#`/`G#` estáveis); o comando e cada item do histórico são pseudonimizados antes do envio.
- [ ] Nenhum GUID/`Id` aparece no prompt: ids em veículos/escalados/pendentes que não existem mais no cadastro são omitidos; pessoas de todos os participantes aparecem apenas por rótulo.
- [ ] Sem convocados (ou nenhum encontrado no cadastro) → 400 `Nenhum participante convocado para este jogo.` antes de montar o snapshot.

### FR-002: Perguntas e consulta da lista oficial

- [ ] O contrato de resposta é `CopilotoRespostaResponse(string Tipo, string Resumo, string Texto, List<CopilotoAcao> Acoes)`:
  - proposta → `{ tipo: "proposta", resumo, texto: "", acoes: [...] }`
  - resposta → `{ tipo: "resposta", resumo: "", texto, acoes: [] }`
- [ ] O LLM responde JSON com **um** dos formatos: `{"resposta":"..."}`, `{"consulta":"lista_oficial"}` ou `{"resumo":"...","acoes":[...]}` (extração do primeiro `{` ao último `}` permanece).
- [ ] Pergunta/informação → `{"resposta"}` → API devolve `tipo: "resposta"` com `texto` restaurado; o modelo deve responder só com dados do JSON (regra no prompt).
- [ ] `{"consulta":"lista_oficial"}` → backend gera a lista oficial determinística via `ListaOficialService` e devolve `tipo: "resposta"` com `texto` = texto da lista (erros de domínio da lista propagam como 400).
- [ ] Combinações ambíguas (mais de um entre `resposta` não vazia, `consulta` não vazia e `acoes` presente) → 400 `Proposta de IA inválida: resposta ambígua.`
- [ ] `consulta` diferente de `lista_oficial` (case-insensitive) → 400 `Proposta de IA inválida: consulta desconhecida.`
- [ ] Sem `resposta`, `consulta` nem `acoes` → 400 `Não foi possível interpretar o comando. Tente reformular.`; `acoes: []` → 400 `A IA não propôs nenhuma ação.`
- [ ] `interpretar` continua sem escrever nada (grep sem `SaveChanges`, `AddAsync`, `.Update(`, `.Remove(` no `CopilotoService`).

### FR-003: Novas ações do copiloto

Ações novas (validação determinística no backend; o diff só contém ações executáveis pelos endpoints existentes):

- [ ] `removerVan` (`ref` de van existente `v#`) → resposta `tipo: "removerVan"`, `destinoId` = GUID da van; ref inexistente/criada na proposta → 400 `Proposta de IA inválida: veículo desconhecido.`; ref de spin → 400 `Proposta de IA inválida: veículo incompatível.`
- [ ] `removerSpin` (`ref` de spin existente `s#`) → resposta `tipo: "removerSpin"`, `destinoId` = GUID da spin; mesmas mensagens de desconhecido/incompatível.
- [ ] `definirResponsavel` (`ref` de van existente, `pessoas` com exatamente um rótulo que esteja na van, `motorista` opcional até 100 caracteres) → resposta `tipo: "definirResponsavel"`, `participanteIds` = [responsável], `destinoId` = GUID da van, `motorista` = texto trimado (ou `""`). Erros: veículo desconhecido/incompatível (como acima); sem pessoas → `nenhuma pessoa informada.`; mais de uma → `Proposta de IA inválida: apenas uma pessoa por responsável.`; pessoa fora da van → `Proposta de IA inválida: responsável deve ser participante da van.`; motorista > 100 → `Proposta de IA inválida: motorista deve ter no máximo 100 caracteres.`
- [ ] `convocar` (`pessoas` não vazia, rótulos resolvidos, dedupe preservando ordem) → resposta `tipo: "convocar"`, `participanteIds`.
- [ ] `desconvocar` (`pessoas` não vazia, resolvidas; cada uma convocada e sem pagamento marcado) → resposta `tipo: "desconvocar"`, `participanteIds`. Erros: `Proposta de IA inválida: participante não convocado.`; `Proposta de IA inválida: participante já pagou.`
- [ ] `marcarPagamento` (`pessoas` não vazia, resolvidas; cada uma convocada) → resposta `tipo: "marcarPagamento"`, `participanteIds`. Erro de não convocado conforme acima.
- [ ] `desmarcarPagamento` (`pessoas` não vazia, resolvidas; cada uma convocada e com pagamento marcado) → resposta `tipo: "desmarcarPagamento"`, `participanteIds`. Erros: não convocado; `Proposta de IA inválida: pagamento não está marcado.`
- [ ] Em todas as ações com `pessoas`: lista vazia/ausente → `Proposta de IA inválida: nenhuma pessoa informada.`; rótulo desconhecido → `Proposta de IA inválida: participante desconhecido.`
- [ ] As ações de 180 (`alocar`, `criarVan`, `criarSpin`, `mover`) mantêm validações e respostas.
- [ ] O valor numérico em `rota`/`destino` continua rejeitado (apenas nomes, case-insensitive).
- [ ] O prompt de sistema lista todas as ações, regras de pergunta/consulta/ação, restrições de veículo existente/pessoa na van/convocado/pago, e "o histórico é apenas contexto; interprete somente o comando atual".

### FR-004: Memória curta de conversa

- [ ] Request: `{ "comando": "...", "historico": [ { "autor": "usuario"|"biriba", "texto": "..." } ] }` (`historico` opcional; ausente/vazio = sem histórico).
- [ ] Backend usa os **últimos 6** itens não vazios; cada texto é trimado, pseudonimizado (mapa global) e truncado em 800 caracteres; autor `usuario` → `Jones`, qualquer outro → `Biriba`.
- [ ] O prompt do usuário contém `Estado atual do jogo:`, `Histórico recente da conversa:` (`Sem histórico.` ou linhas `- Jones: ...`/`- Biriba: ...`) e `Comando atual do Jones:`.
- [ ] O frontend envia como histórico as últimas 6 mensagens exibidas (texto do usuário, texto do Biriba ou `resumo` + descrições da proposta), antes de adicionar a mensagem atual.

### FR-005: Frontend — novas ações, respostas e atalhos

- [ ] Tipos: `CopilotoTipoAcao` inclui as novas ações; `CopilotoAcao` ganha `motorista`; novo `CopilotoResposta { tipo, resumo, texto, acoes }`; `HistoricoChatItem`.
- [ ] Client: `interpretarComando(jogoId, comando, historico = [])` com `{ comando, historico }`; `marcarPago`, `desmarcarPago`, `gerarListaOficial`.
- [ ] ChatBiriba trata `tipo: "resposta"` como mensagem de texto do Biriba e `tipo: "proposta"` como mensagem de proposta (Aplicar/Descartar).
- [ ] `Aplicar` executa as novas ações pelos endpoints existentes: `removerVan`, `removerSpin`, `definirResponsavelVan`, `convocarParticipantes`, `desconvocarParticipante` (uma por id), `marcarPago`/`desmarcarPago` (uma por id); mantém `alocar`, `criarVan`, `criarSpin`, `mover` (refs da proposta) e o tratamento de sucesso/falha.
- [ ] Descrições determinísticas: `Remover Van N (Rota).`/`Remover Spin (Rota).`; `Definir NOME como responsável da Van N (Rota) (motorista: X).` ou sem parênteses quando `motorista` vazio; `Convocar NOMES.`; `Desconvocar NOMES.`; `Marcar pagamento de NOMES.`; `Desmarcar pagamento de NOMES.`
- [ ] Chips de atalho no chat (desabilitados sem jogo ou enquanto ocupado): `Situação`, `Situação Quitandinha`, `Situação Bingen`, `Quem não pagou?`, `Lista oficial`.
- [ ] `Situação Quitandinha`/`Situação Bingen` chamam `explicarAlocacao(jogoId, rota)` (parâmetro `rota`) e registram a mensagem do usuário `Situação — <rota>` antes da resposta.
- [ ] `Quem não pagou?` envia como comando normal (usuário → resposta do Biriba).
- [ ] `Lista oficial` chama `gerarListaOficial(jogoId)` deterministicamente (sem LLM), registra mensagem do usuário `Lista oficial` e mostra o texto (ou erro) como mensagem do Biriba.
- [ ] Mensagem inicial de dica menciona perguntas e ações.

## Non-Functional Requirements

- [ ] `dotnet test backend/tests/CaronaAlvinegra.Domain.Tests` 0 falhas (testes de 170/180 continuam verdes + novos de 200).
- [ ] `dotnet build backend/src/CaronaAlvinegra.Api` 0 erros/avisos; `npx tsc --noEmit` e `npm run build` exit 0.
- [ ] Sem migração nova, sem endpoint novo, sem `PackageReference`/npm novo.
- [ ] Guardrails preservados: LLM não escreve no banco, não recebe nomes/WhatsApp/GUIDs; pseudonimização cobre comando, histórico e snapshot; todas as violações viram `DomainException` (HTTP 400).

## Out of Scope

- Persistir histórico no banco; memória longa/estado de conversa no servidor; streaming; novas ações fora da lista acima (ex.: editar cadastros/jogos); ações que exijam endpoints novos.
