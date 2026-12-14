---
name: chat-biriba
status: implemented
references: V9
---

# Spec 190: Chat Biriba — painel lateral de IA

## Value Delivery

> **V9: Assistência por IA (explicação e copiloto)**
>
> O Jones ganha duas assistências opcionais com LLM, sempre em volta do motor determinístico:
>
> - **Explicação da alocação em linguagem natural:** resumo em pt-BR do resultado atual (confirmados/pendentes por rota, pessoas em cada van/spin, escalados), somente leitura e **sem recalcular** nada.
> - **Copiloto de operação:** interpreta um comando em pt-BR e propõe chamadas à API existente (`alocar`, criar van/spin, mover), mostrando um diff que só é aplicado depois da confirmação explícita do Jones.
>
> O LLM apenas **interpreta e explica**; o `Alocador` determinístico continua decidindo. Nomes de pessoas e grupos são **pseudonimizados** antes de sair do backend, o provider é configurado por variável de ambiente (OpenAI-compatible, com degradação graciosa) e o sistema continua funcionando normalmente sem IA configurada. No frontend, explicação e copiloto ficam no painel lateral de chat **Biriba** (botão "Situação" + conversa por mensagens).

**Esta spec entrega:** a nova apresentação de UI da V9 no frontend — um painel lateral de chat chamado **Biriba** na tela de alocação, com botão "Situação" (explicação) e conversa por mensagens (copiloto). Não altera backend, contratos de API, prompts, validações, schema nem dependências.

## Supersessions

| Spec | Apresentação substituída |
|---|---|
| 170 / 180 | Botão "Explicar alocação", cartão "Explicação" e cartão "Copiloto" da `AlocacaoPage` são removidos; as mesmas funções (mesmos endpoints) passam a ser acessadas pelo chat Biriba (botão "Situação" e caixa de mensagem) |

## Functional Requirements

### FR-001: Abertura e painel lateral

- [ ] Com o chat fechado, um botão flutuante com `🐶 Biriba` aparece no canto inferior direito da tela.
- [ ] Clicar no botão abre o painel lateral à direita da página de alocação; o conteúdo principal (`section.alocacao-conteudo`) é empurrado para a esquerda (layout flex, sem sobreposição em telas largas).
- [ ] O painel tem cabeçalho com título `🐶 Biriba` e botão `Fechar`; fechar esconde o painel e volta o botão flutuante.
- [ ] O histórico da conversa é mantido ao fechar/abrir o chat; é limpo ao trocar de jogo.
- [ ] Em telas estreitas (≤ 1020px) o painel vira uma gaveta fixa à direita.

### FR-002: Botão "Situação"

- [ ] Com o painel aberto, o cabeçalho tem o botão `Situação`.
- [ ] Clicar em `Situação` chama `explicarAlocacao(jogoId)` (mesmo endpoint do Spec 170) e adiciona a resposta como mensagem de texto do Biriba no chat.
- [ ] Erro da explicação vira mensagem de texto do Biriba com `apiErrorMessage(error)`.
- [ ] `Situação` fica desabilitado quando não há jogo selecionado ou enquanto há operação em andamento.

### FR-003: Conversa de texto

- [ ] O rodapé do chat tem input (`maxLength=500`) + botão `Enviar`; `Enter` também envia.
- [ ] Enviar adiciona a mensagem do usuário no chat, limpa a caixa imediatamente e chama `interpretarComando(jogoId, comando)` (mesmo endpoint do Spec 180).
- [ ] A resposta vira mensagem do Biriba: texto (erro, ex.: `A IA não propôs nenhuma ação.`) ou proposta com `resumo` + descrição de cada ação + botões `Aplicar`/`Descartar`.
- [ ] Enquanto aguarda resposta, aparece `Biriba está digitando…` e os controles ficam desabilitados.
- [ ] Sem jogo selecionado: o painel mostra `Selecione um jogo para conversar com o Biriba.` e input/botões ficam desabilitados.
- [ ] Resposta de jogo anterior (após troca de jogo) é descartada.

### FR-004: Aplicar/Descartar proposta no chat

- [ ] `Aplicar` executa as ações em ordem pelos endpoints existentes (`alocar`, criar van/spin, `mover`) e recarrega alocação/resumo via `onRecarregar`.
- [ ] Em sucesso a mensagem passa a exibir `Proposta aplicada.`; `Descartar` exibe `Proposta descartada.` sem executar nada.
- [ ] Em falha no meio da sequência: para, exibe `Proposta não aplicada.`, adiciona mensagem do Biriba com o erro e recarrega o estado; os botões ficam desabilitados enquanto aplica.

### FR-005: Remoção da UI antiga

- [ ] `AlocacaoPage` não renderiza mais o botão `Explicar alocação`, o cartão `Explicação` nem o cartão `Copiloto`.

## Non-Functional Requirements

- [ ] `npx tsc --noEmit` exit 0 e `npm run build` exit 0.
- [ ] Nenhuma mudança no backend, endpoints, schema ou dependências (sem novo pacote npm).
- [ ] Estilos usam os tokens do design system (Spec 150); classes novas ficam em `frontend/src/index.css`.

## Out of Scope

- Persistir histórico do chat ou do jogo; backend novo; streaming; mudar prompts/validações/contratos; chat em outras páginas.
