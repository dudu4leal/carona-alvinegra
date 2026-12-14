---
name: explicacao-alocacao
status: audited
references: V9
---

# Spec 170: Explicar a alocação em linguagem natural (IA)

## Value Delivery

> **V9: Assistência por IA (explicação e copiloto)**
>
> O Jones ganha duas assistências opcionais com LLM, sempre em volta do motor determinístico:
>
> - **Explicação da alocação em linguagem natural:** resumo em pt-BR do resultado atual (confirmados/pendentes por rota, pessoas em cada van/spin, escalados), somente leitura e **sem recalcular** nada.
> - **Copiloto de operação:** interpreta um comando em pt-BR e propõe chamadas à API existente (`alocar`, criar van/spin, mover), mostrando um diff que só é aplicado depois da confirmação explícita do Jones.
>
> O LLM apenas **interpreta e explica**; o `Alocador` determinístico continua decidindo. Nomes de pessoas e grupos são **pseudonimizados** antes de sair do backend, o provider é configurado por variável de ambiente (OpenAI-compatible, com degradação graciosa) e o sistema continua funcionando normalmente sem IA configurada.

**Esta spec entrega:** a infraestrutura compartilhada de LLM (ADR-006) e a assistência de **explicação** da alocação (serviço, endpoint, pseudonimização, tela e configuração de deploy). O copiloto é entregue pelo Spec 180, reutilizando a infra criada aqui.

## Functional Requirements

### FR-001: Infraestrutura de LLM configurável (compartilhada com Spec 180)

**What:** Criar a abstração `ILlmProvider` (Application), as opções `LlmOptions`, e o adapter `OpenAiCompativelLlmProvider` (Infrastructure) que chama um endpoint OpenAI-compatible (`POST {BaseUrl}/chat/completions`) usando `HttpClient` puro, com timeout e `max_tokens` configuráveis. A ausência de configuração não pode impedir o boot da aplicação; a chamada sem configuração falha com mensagem determinística.

**Why:** É a base da V9 (ADR-006): permite usar Gemini/DeepSeek/Groq/OpenRouter sem SDK proprietário e sem acoplar o domínio ao provedor. O sistema precisa continuar funcionando sem IA configurada.

**Acceptance Criteria:**
- [ ] Existe `backend/src/CaronaAlvinegra.Application/Interfaces/ILlmProvider.cs` com `Task<string> GerarAsync(string promptSistema, string promptUsuario, CancellationToken cancellationToken = default)`.
- [ ] Existe `backend/src/CaronaAlvinegra.Application/Options/LlmOptions.cs` com propriedades `ApiKey` (string, default `""`), `BaseUrl` (string, default `""`), `Model` (string, default `""`), `MaxTokens` (int, default `1024`) e `TimeoutSeconds` (int, default `30`).
- [ ] Existe `backend/src/CaronaAlvinegra.Infrastructure/Services/OpenAiCompativelLlmProvider.cs` implementando `ILlmProvider`.
- [ ] O adapter envia `POST {BaseUrl.TrimEnd('/')}/chat/completions` com header `Authorization: Bearer {ApiKey}` e corpo JSON com `model`, `messages` (system + user), `temperature` = `0.2` e `max_tokens` = `MaxTokens` (teste de unidade com `HttpMessageHandler` falso capturando a requisição).
- [ ] Com `ApiKey`, `BaseUrl` ou `Model` vazio/ausente, `GerarAsync` lança `DomainException` com mensagem `Serviço de IA não configurado.` **sem** fazer requisição HTTP (teste de unidade).
- [ ] Resposta HTTP não-2xx, timeout, JSON inválido ou `choices[0].message.content` ausente/vazio lançam `DomainException` com mensagem `Não foi possível obter resposta da IA. Tente novamente.` (testes de unidade).
- [ ] `Program.cs` faz o binding da seção `Llm` e registra `ILlmProvider` → `OpenAiCompativelLlmProvider` via `AddHttpClient`; a aplicação sobe normalmente sem nenhuma variável `Llm__*` definida.
- [ ] Nenhum `PackageReference` novo é adicionado aos `.csproj` de `backend/src` (usa `HttpClient` e `System.Text.Json` do framework).

### FR-002: Pseudonimização de pessoas e grupos na borda

**What:** Antes de montar qualquer prompt, nomes de participantes e de grupos são substituídos por rótulos determinísticos (`P1`, `P2`, … e `G1`, `G2`, …). Depois da resposta do LLM, os rótulos conhecidos são substituídos de volta pelos nomes reais. Rótulos desconhecidos são mantidos como vieram. Dados não usados pela explicação (ex.: WhatsApp) nunca entram no prompt.

**Why:** LGPD (minimização) e ADR-006: o provedor externo não deve receber nomes identificáveis. Mantém também o determinismo e a testabilidade do prompt.

**Acceptance Criteria:**
- [ ] Existem `Pseudonimizador` e `MapaPseudonimos` em `backend/src/CaronaAlvinegra.Application/Services/Pseudonimizador.cs` (e `EntidadePseudonimizada` record `(Guid Id, string Nome)`).
- [ ] A ordenação dos rótulos é determinística: pessoas por `Nome` (`StringComparer.Ordinal`) e depois `Id`; grupos por `Nome` (`StringComparer.Ordinal`) e depois `Id`; numeração começa em 1 (`P1`, `G1`).
- [ ] `RotularPessoa(id)` devolve o rótulo quando o id está no mapa e `id.ToString()` quando não está; `RotularGrupo(null)` devolve `null` e `RotularGrupo(id)` devolve o rótulo ou `null` se o id não estiver no mapa.
- [ ] `Restaurar(string texto)` substitui todos os rótulos conhecidos (`\bP<n>\b`, `\bG<n>\b`) pelos nomes reais em uma única passada e mantém rótulos desconhecidos (ex.: `P99` permanece `P99`) — testes de unidade.
- [ ] `Pseudonimizar(string texto)` substitui nomes reais conhecidos (pessoas e grupos) por seus rótulos, case-insensitive, respeitando limite de palavra Unicode, priorizando nomes mais longos — testes de unidade.
- [ ] O prompt capturado pelo `FakeLlmProvider` em um teste do serviço de explicação **não contém** o nome de nenhum participante nem de nenhum grupo convocado, e **não contém** o número de WhatsApp de nenhum participante.
- [ ] O texto retornado pela API contém os nomes reais no lugar dos rótulos que o LLM devolveu — teste de unidade.

### FR-003: Serviço de explicação da alocação (sem recalcular, sem gravar)

**What:** Criar `ExplicacaoAlocacaoService` (Application) que monta um snapshot determinístico do jogo/alocação/resumo (rotas, vans/spin, escalados, pendentes), pseudonimiza as pessoas e grupos, chama `ILlmProvider` com prompt fixo e devolve o texto em pt-BR com os rótulos restaurados. Não recalcula a alocação e não persiste nada.

**Why:** É o núcleo da V9 para explicar o resultado atual ao Jones sem alterar dados nem bloquear o serviço por causa da IA.

**Acceptance Criteria:**
- [ ] Existe `backend/src/CaronaAlvinegra.Application/Services/ExplicacaoAlocacaoService.cs` com `Task<ExplicacaoAlocacaoResponse?> ExplicarAsync(Guid jogoId, Rota? rota, CancellationToken cancellationToken = default)`.
- [ ] O serviço reutiliza `AlocacaoService.ObterAsync` e `AlocacaoService.ObterResumoAsync`, `IJogoRepository.GetByIdAsync`, `IParticipanteRepository` e `IGrupoRepository`; não referencia `Alocador` nem `AlocarJogoAsync` (grep em `ExplicacaoAlocacaoService.cs` sem `Alocador` e sem `AlocarJogoAsync`).
- [ ] `ExplicacaoAlocacaoService.cs` não chama `SaveChanges` (grep sem `SaveChanges`).
- [ ] Jogo inexistente → `ExplicarAsync` retorna `null`.
- [ ] Sem nenhuma alocação para o jogo → `DomainException("Nenhuma alocação encontrada para o jogo. Rode a alocação antes de pedir a explicação.")`.
- [ ] Com `rota` informada e sem alocação para aquela rota → `DomainException("Não há alocação para a rota informada.")`.
- [ ] O snapshot contém: dados do jogo; uma entrada por rota alocada (ordenadas por `Rota`) com resumo (quando existir), vans numeradas (1..n) com ocupação/capacidade/pessoas/responsável, spin (quando existir), escalados e pendentes; todas as pessoas representadas por rótulo (`P#`) e grupos por rótulo (`G#`).
- [ ] Todo id de pessoa presente nas alocações filtradas recebe um rótulo no mapa, mesmo quando o participante foi removido do cadastro: nesse caso o nome associado ao rótulo é `(participante removido)`.
- [ ] O prompt de sistema contém as regras: responder em pt-BR, usar apenas os dados fornecidos, não recalcular, não inventar, não sugerir alterações e usar os rótulos fornecidos.
- [ ] Existem `ExplicarAlocacaoRequest(Rota? Rota)` e `ExplicacaoAlocacaoResponse(string Texto)` em `backend/src/CaronaAlvinegra.Application/Dtos/ExplicacaoDtos.cs`.
- [ ] Testes de unidade cobrem: jogo inexistente, sem alocação, rota sem alocação, snapshot com dados da alocação, prompt sem nomes reais/WhatsApp, restauração de rótulos e rótulo desconhecido mantido.

### FR-004: Endpoint `POST /api/jogos/{jogoId}/alocacao/explicacao`

**What:** Expor o serviço por um controller autenticado, aceitando corpo opcional `{}` ou `{ "rota": "Quitandinha" | "Bingen" }` e devolvendo `{ "texto": "..." }`.

**Why:** Contrato HTTP consumido pelo frontend; segue o padrão REST/autenticado do projeto (ADR-004) e o tratamento de erros por `DomainExceptionMiddleware` (400 com `{ "message": "..." }`).

**Acceptance Criteria:**
- [ ] Existe `backend/src/CaronaAlvinegra.Api/Controllers/ExplicacaoAlocacaoController.cs` com rota `api/jogos/{jogoId}/alocacao/explicacao`, atributo `[Authorize]` e `[HttpPost]`.
- [ ] Corpo vazio, `{}` ou `{ "rota": "Bingen" }` são aceitos; `rota` é opcional.
- [ ] Jogo inexistente → HTTP 404.
- [ ] Erros de domínio (sem alocação, rota sem alocação, IA não configurada, falha da IA) → HTTP 400 `{ "message": "<mensagem>" }` via `DomainExceptionMiddleware`.
- [ ] Sucesso → HTTP 200 com `{ "texto": "<explicação>" }`.
- [ ] Nenhum outro endpoint é adicionado na API.

### FR-005: Frontend — botão "Explicar alocação" e exibição

**What:** Na tela de alocação (`AlocacaoPage`), adicionar um botão que pede a explicação do jogo selecionado e exibe o texto retornado, com estados de carregando/erro e limpeza ao trocar de jogo.

**Why:** É a interface do Jones para a funcionalidade (vertical slice da V9).

**Acceptance Criteria:**
- [ ] `frontend/src/types/index.ts` exporta `ExplicacaoAlocacao { texto: string }`.
- [ ] `frontend/src/api/client.ts` exporta `explicarAlocacao(jogoId: string, rota?: Rota): Promise<ExplicacaoAlocacao>` chamando `POST /api/jogos/${jogoId}/alocacao/explicacao` com corpo `rota ? { rota } : {}`.
- [ ] `frontend/src/pages/AlocacaoPage.tsx` renderiza um botão com texto `Explicar alocação` (ou `Gerando explicação…` enquanto carrega), desabilitado quando não há jogo selecionado, quando há processamento em andamento ou enquanto a explicação está sendo gerada.
- [ ] A chamada só acontece no clique do botão (nenhum `useEffect` chama `explicarAlocacao`).
- [ ] Sucesso exibe o texto em `<pre className="lista">` (reaproveitando o estilo do Spec 150) dentro de um bloco/cartão com título `Explicação`.
- [ ] Erro exibe a mensagem de `apiErrorMessage(error)` no bloco de erro existente da página.
- [ ] Ao trocar de jogo, a explicação exibida é limpa.
- [ ] Ao iniciar uma explicação, o texto exibido anteriormente é limpo; uma resposta de jogo anterior que chegue depois da troca de jogo é descartada e não altera a tela.
- [ ] `npm run build` em `frontend/` termina com exit 0.

### FR-006: Configuração de deploy e documentação

**What:** Permitir configurar o LLM no deploy por variáveis de ambiente opcionais, documentando que o sistema funciona sem elas.

**Why:** O deploy (Spec 100) precisa suportar a nova dependência opcional sem exigir chaves para subir a stack.

**Acceptance Criteria:**
- [ ] `docker-compose.yml` (serviço `backend`, bloco `environment`) inclui `Llm__ApiKey: ${LLM_API_KEY:-}`, `Llm__BaseUrl: ${LLM_BASE_URL:-}` e `Llm__Model: ${LLM_MODEL:-}` (todas opcionais).
- [ ] `.env.example` documenta `LLM_API_KEY=`, `LLM_BASE_URL=https://generativelanguage.googleapis.com/v1beta/openai` e `LLM_MODEL=gemini-3.1-flash-lite`, com comentários de que são opcionais.
- [ ] `deploy.md` tem a seção `## IA (opcional)` explicando as três variáveis e que, sem elas, o backend sobe e apenas os endpoints de IA respondem `Serviço de IA não configurado.`.
- [ ] `.env` continua não rastreado pelo git (`git ls-files .env` vazio).

## Non-Functional Requirements

### NFR-001: Testes e build

- [ ] `dotnet test backend/tests/CaronaAlvinegra.Domain.Tests` termina com 0 falhas (inclui os testes novos com `FakeLlmProvider` e os testes do adapter com `HttpMessageHandler` falso).
- [ ] `dotnet build backend/src/CaronaAlvinegra.Api` termina com 0 erros.
- [ ] `npm run build` em `frontend/` termina com exit 0.

### NFR-002: Sem mudança de schema e sem segredo em arquivo rastreado

- [ ] Nenhuma migração nova em `backend/src/CaronaAlvinegra.Infrastructure/Migrations/`.
- [ ] Nenhuma entidade/schema do domínio é alterado.
- [ ] Nenhuma chave real de API aparece em arquivo rastreado pelo git: `git grep -I -E "AIza[0-9A-Za-z_-]{20,}|AQ\.[0-9A-Za-z._-]{20,}|gsk_[0-9A-Za-z]{20,}"` não retorna resultados; placeholders vazios em `.env.example` são permitidos.

### NFR-003: Resiliência e tempo

- [ ] Timeout do `HttpClient` do provider é `TimeoutSeconds` (default 30 s).
- [ ] Falha do provider nunca gera HTTP 500: vira `DomainException` (HTTP 400) com a mensagem definida em FR-001.
- [ ] A explicação é somente leitura: o teste do serviço comprova que os repositórios permanecem inalterados após `ExplicarAsync`.

## Constraints

- .NET 9, DDD tático, camadas Domain / Application / Infrastructure / API (ADR-001). Sem CQRS/event sourcing.
- Sem SDK proprietário e sem pacote NuGet novo (ADR-006).
- Segredos apenas por configuração de ambiente / .NET User Secrets (ADR-006).
- O LLM nunca decide alocação nem grava dados; apenas explica (ADR-006).
- Pseudonimização obrigatória antes de qualquer chamada externa (ADR-006).
- Documentos escritos para implementação 100% por IA, com comportamento determinístico.

## Edge Cases & Error States

- **Jogo existe, mas não há alocação:** 400 `Nenhuma alocação encontrada para o jogo. Rode a alocação antes de pedir a explicação.`.
- **`rota` informada sem alocação para ela:** 400 `Não há alocação para a rota informada.`.
- **Alocação existe e está vazia (sem vans/spin/escalados/pendentes):** não é erro; o snapshot é enviado com listas vazias e o texto é devolvido.
- **Participante referenciado na alocação mas removido do cadastro:** aparece nos rótulos com nome `(participante removido)`; não lança exceção.
- **LLM devolve rótulo desconhecido (ex.: `P99`):** permanece como veio no texto final.
- **LLM devolve markdown ou bloco de código:** o texto é devolvido como veio (é texto livre; não se faz parse).
- **IA não configurada:** 400 `Serviço de IA não configurado.`; nenhuma requisição HTTP é feita.
- **`Llm:BaseUrl` inválida ou com esquema diferente de `http`/`https`:** 400 `Serviço de IA não configurado.`; nenhuma requisição HTTP é feita.
- **Resposta do provider sem corpo (`Content` nulo):** tratada como conteúdo vazio → 400 `Não foi possível obter resposta da IA. Tente novamente.`.
- **Provider fora do ar / timeout / HTTP 5xx / JSON inválido:** 400 `Não foi possível obter resposta da IA. Tente novamente.`.
- **Sem internet no servidor:** igual ao item anterior; o restante do sistema continua normal.
- **Duas chamadas simultâneas:** independentes, sem estado compartilhado (serviço sem campos mutáveis).
- **Troca de jogo durante a explicação:** a resposta da requisição do jogo anterior é descartada; a tela não exibe explicação de outro jogo.
- **Nomes repetidos:** rótulos distintos por `Id`; desempate por `Id` na ordenação.

## Dependencies

- Specs 40 (participantes/grupos), 50 (jogos), 70 (alocação), 120 (alocação manual), 140 (convocação), 150 (design system), 100 (deploy/Compose).
- ADR-006 (integração de LLM).
- Serviços existentes: `AlocacaoService` (`ObterAsync`, `ObterResumoAsync`), `JogoService`/`IJogoRepository`, `IParticipanteRepository`, `IGrupoRepository`.
- Configuração externa: provedor OpenAI-compatible com saída HTTPS do backend (ex.: Gemini via `https://generativelanguage.googleapis.com/v1beta/openai`).

## Out of Scope

- Copiloto de operação e qualquer execução de ações (Spec 180).
- Recalcular ou alterar a alocação.
- Persistir explicações ou histórico.
- Streaming de resposta, conversa multi-turno, voz ou WhatsApp.
- Cache de respostas ou limite de uso/cota.
- SDK nativo do provedor, embeddings, fine-tuning ou múltiplos provedores simultâneos.
- Envio de WhatsApp, CPF, dados de pagamento ou qualquer dado além de rótulos/rotas/contagens.
