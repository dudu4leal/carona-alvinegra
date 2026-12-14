---
name: copiloto-operacao
status: audited
references: V9
---

# Spec 180: Copiloto de operação (IA interpreta, Jones confirma)

## Value Delivery

> **V9: Assistência por IA (explicação e copiloto)**
>
> O Jones ganha duas assistências opcionais com LLM, sempre em volta do motor determinístico:
>
> - **Explicação da alocação em linguagem natural:** resumo em pt-BR do resultado atual (confirmados/pendentes por rota, pessoas em cada van/spin, escalados), somente leitura e **sem recalcular** nada.
> - **Copiloto de operação:** interpreta um comando em pt-BR e propõe chamadas à API existente (`alocar`, criar van/spin, mover), mostrando um diff que só é aplicado depois da confirmação explícita do Jones.
>
> O LLM **apenas** interpreta e explica; o `Alocador` determinístico continua decidindo. Nomes de pessoas e grupos são **pseudonimizados** antes de sair do backend, o provider é configurado por variável de ambiente (OpenAI-compatible, com degradação graciosa) e o sistema continua funcionando normalmente sem IA configurada.

**Esta spec entrega:** o **copiloto de operação**. Reutiliza integralmente a infraestrutura de LLM e a pseudonimização criadas no Spec 170 (`ILlmProvider`, `LlmOptions`, `OpenAiCompativelLlmProvider`, `Pseudonimizador`, `MapaPseudonimos`, configuração `Llm__*`). O LLM interpreta o comando e propõe ações estruturadas; o backend valida; o frontend mostra o diff; **nada é aplicado sem o clique em "Aplicar"**, e a aplicação usa os endpoints existentes.

## Functional Requirements

### FR-001: Endpoint `POST /api/jogos/{jogoId}/copiloto/interpretar` e contrato da proposta

**What:** Expor um endpoint autenticado que recebe um comando em pt-BR e devolve uma **proposta** (resumo + lista ordenada de ações), sem executar nada e sem gravar nada.

**Why:** É o contrato do copiloto (V9): separar interpretação (LLM) de execução (Jones confirma + endpoints existentes), mantendo o sistema auditável e sem escrita pela IA (ADR-006).

**Acceptance Criteria:**
- [ ] Existe `backend/src/CaronaAlvinegra.Api/Controllers/CopilotoController.cs` com rota `api/jogos/{jogoId}/copiloto`, `[Authorize]` e `[HttpPost("interpretar")]`.
- [ ] Request `{ "comando": "texto" }`; response 200 `{ "resumo": "texto", "acoes": [ ... ] }` com os tipos de ação abaixo.
- [ ] Jogo inexistente → HTTP 404.
- [ ] `comando` ausente (inclusive corpo vazio ou `{}`), vazio ou só espaços → 400 `{ "message": "Informe um comando." }`.
- [ ] Jogo sem nenhum convocado (ou nenhum convocado encontrado no cadastro) → 400 `{ "message": "Nenhum participante convocado para este jogo." }`.
- [ ] Sem configuração de LLM → 400 `{ "message": "Serviço de IA não configurado." }`.
- [ ] Falha do provider (HTTP não-2xx, timeout, JSON inválido, conteúdo vazio) → 400 `{ "message": "Não foi possível obter resposta da IA. Tente novamente." }`.
- [ ] Saída do LLM que não é um objeto JSON válido (após extração do primeiro `{` ao último `}`) ou sem `acoes` → 400 `{ "message": "Não foi possível interpretar o comando. Tente reformular." }`.
- [ ] Proposta com `acoes` vazia → 400 `{ "message": "A IA não propôs nenhuma ação." }`.
- [ ] A resposta nunca executa nada: o fluxo de `interpretar` não chama `SaveChanges` nem qualquer método de escrita (grep em `CopilotoService.cs` sem `SaveChanges`, `AddAsync`, `Update`, `Remove`).
- [ ] Existem em `backend/src/CaronaAlvinegra.Application/Dtos/CopilotoDtos.cs`: `InterpretarComandoRequest(string? Comando)`, `CopilotoPropostaResponse(string Resumo, List<CopilotoAcao> Acoes)` e `CopilotoAcao(string Tipo, Rota? Rota = null, string? Ref = null, List<Guid>? ParticipanteIds = null, DestinoAlocacao? Destino = null, Guid? DestinoId = null, string? DestinoRef = null)`.
- [ ] Cada item de `acoes` serializa **todos** os campos de `CopilotoAcao` em camelCase (`tipo`, `rota`, `ref`, `participanteIds`, `destino`, `destinoId`, `destinoRef`), com `null` nos campos não usados e enums como string (`JsonStringEnumConverter` já configurado). Campos preenchidos por tipo:
  - `alocar` → `tipo: "alocar"`; demais campos `null`
  - `criarVan` → `tipo: "criarVan"`, `rota: "Quitandinha"|"Bingen"`, `ref: "<ref>"`; demais campos `null`
  - `criarSpin` → `tipo: "criarSpin"`, `rota: "Quitandinha"|"Bingen"`, `ref: "<ref>"`; demais campos `null`
  - `mover` → `tipo: "mover"`, `participanteIds: ["<guid>"]`, `destino: "Van"|"Spin"|"Fora"`, `destinoId: "<guid>"|null`, `destinoRef: "<ref>"|null`; demais campos `null`

### FR-002: Snapshot pseudonimizado do jogo e do comando

**What:** Montar o contexto enviado ao LLM usando apenas a infraestrutura do Spec 170: convocados com rótulos `P#`, grupos com rótulos `G#`, veículos existentes com referências `v1`, `v2`, … (vans) e `s1`, `s2`, … (spins), ocupação/capacidade, escalados e pendentes; e pseudonimizar também o texto do comando antes do envio (nomes reais citados no comando viram rótulos).

**Why:** LGPD/ADR-006: o fornecedor externo não recebe nomes identificáveis, mesmo que o Jones digite o nome no comando. Sem pseudonimizar o comando, o nome vazaria pelo próprio comando.

**Acceptance Criteria:**
- [ ] O prompt capturado por `FakeLlmProvider` **não contém** nome de nenhum participante convocado, nome de nenhum grupo, nem WhatsApp de ninguém — mesmo quando o comando do teste cita um nome real (o comando enviado contém o rótulo `P#` no lugar do nome).
- [ ] O snapshot enviado contém as seções: `jogo`, `veiculos` (refs `v#`/`s#`, tipo, rota, número quando van, ocupação, capacidade), `nao_alocados` (por rota: escalados e pendentes em rótulos `P#`), `pessoas` (rótulo `P#`, rota, grupo `G#` ou null) e `grupos` (rótulo `G#` → quantidade de pessoas do mapa com esse grupo).
- [ ] Nenhum GUID/`Id` aparece no snapshot/prompt: ids presentes em `escalados`/`pendentes` das alocações que não estão entre os convocados encontrados são buscados no cadastro e, se existirem, entram no mapa de rótulos e na seção `pessoas`; ids sem cadastro são omitidos dessas listas.
- [ ] As referências de veículos são determinísticas: rotas ordenadas por `Rota` (Quitandinha, Bingen); vans numeradas globalmente `v1..` na ordem das alocações/vans; spins numerados globalmente `s1..`.
- [ ] O prompt de sistema contém as regras: responder apenas JSON com `resumo` + `acoes`, usar somente rótulos/refs fornecidos, nunca inventar pessoas/grupos/veículos/ids, ações permitidas `alocar`/`criarVan`/`criarSpin`/`mover`, `mover` para `Fora` exige `destinoRef: null`, `criarVan`/`criarSpin` exigem `ref` nova, e não executar nada.
- [ ] O texto do `resumo` retornado pela API tem os rótulos `P#`/`G#` restaurados para os nomes reais.

### FR-003: Validação determinística da proposta e resolução de referências

**What:** Validar estritamente o JSON devolvido pelo LLM contra um schema fechado antes de devolvê-lo ao frontend, resolvendo rótulos de pessoas para GUIDs e referências de veículos para GUIDs (veículo existente) ou mantendo a referência (veículo criado na mesma proposta).

**Why:** O LLM não é fonte da verdade (ADR-006). A validação garante que o diff mostrado ao Jones só contém ações executáveis pelos endpoints existentes, e que ids/refs nunca são inventados.

**Acceptance Criteria:**
- [ ] Extração do JSON: usa o substring do primeiro `{` ao último `}` do texto do LLM (aceita resposta entre cercas markdown ```json). Sem `{`/`}` válido → `DomainException("Não foi possível interpretar o comando. Tente reformular.")`.
- [ ] Campos extras desconhecidos na ação são ignorados; `resumo` ausente vira string vazia.
- [ ] `tipo` fora de `alocar | criarVan | criarSpin | mover` → `DomainException("Proposta de IA inválida: tipo de ação desconhecido.")`.
- [ ] `criarVan`/`criarSpin` com `rota` inválida (não é `Quitandinha` nem `Bingen`, case-insensitive; inclui valores numéricos como `"0"`) → `DomainException("Proposta de IA inválida: rota desconhecida.")`.
- [ ] `ref` de `criarVan`/`criarSpin` deve casar `^[a-z0-9]{1,8}$`, ser única entre as ações da proposta e não colidir com referências existentes (`v#`/`s#`); caso contrário → `DomainException("Proposta de IA inválida: referência de veículo inválida.")`.
- [ ] `mover` sem pessoas ou com lista vazia → `DomainException("Proposta de IA inválida: nenhuma pessoa informada.")`.
- [ ] `mover` com rótulo de pessoa desconhecido (não existe no mapa de convocados) → `DomainException("Proposta de IA inválida: participante desconhecido.")`; rótulos duplicados são deduplicados preservando a ordem.
- [ ] `mover` com `destino` fora de `Van | Spin | Fora` (inclui valores numéricos como `"0"`) → `DomainException("Proposta de IA inválida: destino desconhecido.")`.
- [ ] `mover` para `Fora` com `destinoRef` preenchido → `DomainException("Proposta de IA inválida: destino incompatível.")`; resposta com `destinoId = null` e `destinoRef = null`.
- [ ] `mover` para `Van`/`Spin` sem `destinoRef` → `DomainException("Proposta de IA inválida: destino incompatível.")`.
- [ ] `mover` cujo `destinoRef` não existe (nem veículo existente, nem `criarVan`/`criarSpin` anterior na mesma proposta) → `DomainException("Proposta de IA inválida: destino desconhecido.")`.
- [ ] `mover` cujo `destinoRef` tem tipo diferente do `destino` (ex.: `destino: "Van"` com ref de spin, ou ref de `criarSpin`) → `DomainException("Proposta de IA inválida: destino incompatível.")`.
- [ ] `mover` para veículo existente → `destinoId` = GUID do veículo e `destinoRef = null`; `mover` para veículo criado antes na proposta → `destinoId = null` e `destinoRef` = a referência criada.
- [ ] A ordem das ações é preservada na resposta; `criarVan`/`criarSpin` anteriores na ordem definem as refs válidas para `mover` posteriores (uma ref usada antes de ser criada é inválida).
- [ ] Em `mover`, as validações seguem a ordem: (1) `pessoas` não vazia; (2) cada rótulo resolvido; (3) `destino` válido; (4) `destinoRef` presente/ausente conforme o destino; (5) existência e compatibilidade do `destinoRef`. Quando mais de uma falha ocorre, vale a mensagem da primeira validação da ordem.
- [ ] Testes de unidade cobrem todas as mensagens acima.

### FR-004: Frontend — cartão "Copiloto", diff e aplicação com confirmação

**What:** Na `AlocacaoPage`, adicionar um cartão `Copiloto` (quando há jogo selecionado) com campo de comando, botão `Interpretar`, exibição do `resumo` + descrição legível de cada ação e botões `Aplicar` e `Descartar`. `Aplicar` executa as ações em ordem usando os endpoints existentes.

**Why:** É a interface e o princípio de segurança do copiloto: o Jones vê o diff e confirma explicitamente antes de qualquer alteração.

**Acceptance Criteria:**
- [ ] `frontend/src/types/index.ts` exporta `CopilotoTipoAcao = 'alocar' | 'criarVan' | 'criarSpin' | 'mover'`, `CopilotoAcao` e `CopilotoProposta { resumo: string; acoes: CopilotoAcao[] }` conforme o contrato de FR-001.
- [ ] `frontend/src/api/client.ts` exporta `interpretarComando(jogoId: string, comando: string): Promise<CopilotoProposta>` chamando `POST /api/jogos/${jogoId}/copiloto/interpretar` com corpo `{ comando }`.
- [ ] `AlocacaoPage.tsx` renderiza o cartão `Copiloto` quando há `jogoId` selecionado, com `<input>` de comando (`maxLength={500}`) e botão `Interpretar` (ou `Interpretando…`), desabilitado quando não há jogo, quando o comando está vazio/só espaços, ou quando há `interpretando`/`aplicando`/`processando`.
- [ ] Nenhuma chamada a `interpretarComando` acontece fora do clique em `Interpretar` (nenhum `useEffect`/carregamento automático); uma nova interpretação substitui a proposta anterior.
- [ ] O `<select>` de Jogo fica desabilitado enquanto `interpretando` ou `aplicando`; uma resposta de interpretação de jogo anterior que chegue depois é descartada e não altera a tela.
- [ ] A proposta mostra `resumo` e uma lista ordenada com a descrição de cada ação, gerada por função local determinística:
  - `alocar` → `Alocar: recalcula a alocação e descarta os ajustes manuais.`
  - `criarVan` → `Criar Van na rota {rota}.`
  - `criarSpin` → `Criar Spin na rota {rota}.`
  - `mover` → `Mover {nomes} para {destino}.`, com nomes separados por `, ` (nome do participante ou `(participante removido)`), `destino` = `Não alocados` quando `Fora`; `Van {n} ({rota})` ou `Spin ({rota})` quando `destinoId` (buscando na alocação carregada; fallback `veículo`); `veículo criado nesta proposta ({destinoRef})` quando `destinoRef`.
- [ ] `Descartar` limpa a proposta sem executar nada.
- [ ] `Aplicar` executa as ações na ordem com os endpoints existentes: `alocar` → `alocarJogo(jogoId)`; `criarVan` → `criarVan(jogoId, { rota })` (guarda `ref → van.id`); `criarSpin` → `criarSpin(jogoId, { rota })` (guarda `ref → spin.id`); `mover` → `moverParticipantes(jogoId, { participanteIds, destino, destinoId: acao.destinoId ?? refs[acao.destinoRef ?? ''] ?? null })`.
- [ ] Em sucesso: limpa a proposta, limpa o erro e recarrega alocação/resumo (`recarregar()`).
- [ ] Em falha no meio da sequência: para imediatamente, mostra `apiErrorMessage(error)` no bloco de erro, limpa a proposta e recarrega alocação/resumo (a aplicação parcial fica refletida na tela).
- [ ] Enquanto `aplicando`/`interpretando`, os botões do copiloto ficam desabilitados; nenhuma ação é executada sem o clique em `Aplicar`.
- [ ] Trocar de jogo limpa `comando` e `proposta`.
- [ ] `npm run build` em `frontend/` termina com exit 0.

## Non-Functional Requirements

### NFR-001: Testes e build

- [ ] `dotnet test backend/tests/CaronaAlvinegra.Domain.Tests` termina com 0 falhas, incluindo `CopilotoTests` cobrindo: jogo inexistente, comando vazio, sem convocados, prompt sem nomes reais/WhatsApp (inclusive comando com nome real), mover para van existente, mover para spin existente, criar van + mover via ref, JSON inválido, ações vazias, tipo desconhecido, rota inválida, ref inválida, participante desconhecido, destino desconhecido, destino incompatível, resumo restaurado, markdown fence aceito, escalado não convocado entrando no mapa, id sem cadastro omitido do snapshot e repositórios inalterados após interpretar.
- [ ] `dotnet build backend/src/CaronaAlvinegra.Api` termina com 0 erros.
- [ ] `npm run build` em `frontend/` termina com exit 0.

### NFR-002: Sem schema novo, sem endpoint novo de escrita, sem segredo

- [ ] Nenhuma migração nova em `backend/src/CaronaAlvinegra.Infrastructure/Migrations/`.
- [ ] Nenhuma alteração de entidade/schema do domínio.
- [ ] Nenhum endpoint além de `POST /api/jogos/{jogoId}/copiloto/interpretar` é adicionado.
- [ ] Nenhum `PackageReference` novo nos `.csproj` de `backend/src`.
- [ ] Nenhuma chave/segredo real em arquivo rastreado pelo git: `git grep -I -E "AIza[0-9A-Za-z_-]{20,}|AQ\.[0-9A-Za-z._-]{20,}|gsk_[0-9A-Za-z]{20,}"` não retorna resultados; placeholders vazios em `.env.example` são permitidos.

### NFR-003: Reutilização da infra do Spec 170

- [ ] `CopilotoService` depende de `ILlmProvider` e `Pseudonimizador` (Spec 170); nenhum novo adapter HTTP ou cliente de fornecedor é criado (`grep` sem `HttpClient` em `backend/src/CaronaAlvinegra.Application/Services/CopilotoService.cs`).
- [ ] Configuração continua exclusivamente por `Llm__*` (nenhuma variável nova de ambiente).

## Constraints

- .NET 9, DDD tático, camadas Domain / Application / Infrastructure / API (ADR-001). Sem CQRS.
- LLM nunca executa escrita nem fala com o banco: apenas propõe; execução pelos endpoints existentes após confirmação (ADR-006).
- Pseudonimização obrigatória de pessoas, grupos e do próprio comando antes da chamada externa (ADR-006).
- Determinismo na validação: mensagens exatas, ordem preservada, refs determinísticas; sem heurísticas.
- Sem SDK proprietário e sem NuGet novo (ADR-006).
- Documentos escritos para implementação 100% por IA.

## Edge Cases & Error States

- **Comando cita pessoa não convocada:** o nome não está no mapa de rótulos; o nome real vira parte do texto pseudonimizado (não é substituído) ou o modelo não encontra rótulo correspondente; a validação rejeita rótulo desconhecido/proposta inválida com mensagem determinística; nada é executado.
- **Comando sem intenção acionável:** LLM devolve `acoes: []` → 400 `A IA não propôs nenhuma ação.`.
- **LLM devolve JSON dentro de cerca markdown:** aceito via extração do primeiro `{` ao último `}`.
- **LLM devolve campos extras:** ignorados.
- **`resumo` ausente ou `null`:** resposta com `resumo: ""`.
- **`mover` com rótulos repetidos:** deduplicados preservando a primeira ocorrência.
- **`criarVan` com `ref` igual a uma ref existente (`v1`/`s1`) ou a outra ref da mesma proposta:** 400 `Proposta de IA inválida: referência de veículo inválida.`.
- **`mover` referenciando ref criada depois na ordem das ações:** 400 `Proposta de IA inválida: destino desconhecido.`.
- **`alocar` na proposta:** permitido; a descrição do diff alerta que recalcula a alocação e descarta ajustes manuais; o backend não executa nada em `interpretar`.
- **Falha no meio da aplicação no frontend:** aplicação para, erro exibido, proposta limpa, estado recarregado.
- **IA não configurada:** 400 `Serviço de IA não configurado.` (mesma mensagem do Spec 170).
- **Duas interpretações simultâneas:** independentes, sem estado compartilhado no serviço.
- **Participante escalado/pendente fora da lista de convocados:** entra no mapa de rótulos e na seção `pessoas` (rota/grupo do cadastro); pode ser referenciado por rótulo nas ações.
- **Id em `escalados`/`pendentes` sem cadastro (participante removido):** é omitido das listas do snapshot; nenhum GUID vai para o prompt.
- **Jogo alterado durante a interpretação/aplicação:** o `<select>` de jogo fica desabilitado enquanto `interpretando`/`aplicando`; respostas atrasadas de jogo anterior são descartadas.
- **Valor numérico em `rota` ou `destino` (ex.: `"0"`):** rejeitado como desconhecido; apenas os nomes dos enums (`Quitandinha`/`Bingen`, `Van`/`Spin`/`Fora`, case-insensitive) são aceitos.
- **Corpo vazio no `POST /interpretar`:** tratado como `comando` ausente → 400 `Informe um comando.`.

## Dependencies

- Spec 170 (`explicacao-alocacao`): `ILlmProvider`, `LlmOptions`, `OpenAiCompativelLlmProvider`, `Pseudonimizador`, `MapaPseudonimos`, `EntidadePseudonimizada`, configuração `Llm__*`.
- Specs 40 (participantes/grupos), 50 (jogos), 70/120 (alocação manual), 140 (convocação), 150 (design system), 100 (deploy).
- ADR-006 (integração de LLM).
- Endpoints existentes usados na aplicação: `POST /api/jogos/{id}/alocar`, `POST /api/jogos/{id}/alocacao/vans`, `POST /api/jogos/{id}/alocacao/spins`, `POST /api/jogos/{id}/alocacao/mover`.
- Serviços existentes: `AlocacaoService` (`ObterAsync`), `IJogoRepository`, `IParticipanteRepository`, `IGrupoRepository`, `IParticipanteJogoRepository`.

## Out of Scope

- Aplicar sem confirmação ou interpretar durante o carregamento da tela.
- Parser de linguagem natural no backend (sem LLM) ou regras determinísticas de comando.
- Remover vans/spins, cancelar/desconvocar participantes, alterar rotas, pagamentos ou responsável da van (não são ações do copiloto).
- Conversa multi-turno, histórico/persistência de comandos e propostas, streaming, voz, WhatsApp.
- Aplicação atômica/transacional das ações (a aplicação é sequencial pelos endpoints existentes; falha no meio pode deixar as ações anteriores aplicadas).
- Criação de provider de LLM novo ou mudança da configuração `Llm__*` (tudo vem do Spec 170).
- Envio de WhatsApp, CPF ou dados de pagamento ao LLM.
