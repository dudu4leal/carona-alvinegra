# Spec 200: Biriba avançado — perguntas, memória, atalhos e mais ações — Design

## Design Approach

Evolução incremental do `CopilotoService` (Spec 180) e do componente `ChatBiriba` (Spec 190), sem novos endpoints, sem migração e sem novas dependências. O LLM continua apenas interpretando/respondendo/propondo; toda validação é determinística no backend e toda escrita segue pela confirmação (`Aplicar`) usando endpoints existentes.

## Backend

### DTOs — `backend/src/CaronaAlvinegra.Application/Dtos/CopilotoDtos.cs`

```csharp
public record HistoricoChatRequest(string? Autor, string? Texto);

public record InterpretarComandoRequest(string? Comando, List<HistoricoChatRequest>? Historico);

public record CopilotoRespostaResponse(string Tipo, string Resumo, string Texto, List<CopilotoAcao> Acoes);

public record CopilotoAcao(
    string Tipo, Rota? Rota = null, string? Ref = null, List<Guid>? ParticipanteIds = null,
    DestinoAlocacao? Destino = null, Guid? DestinoId = null, string? DestinoRef = null,
    string? Motorista = null);
```

`Tipo` ∈ `"proposta" | "resposta"`. Proposta: `Resumo` preenchido, `Texto = ""`; resposta: `Texto` preenchido, `Resumo = ""`, `Acoes = []`.

### `CopilotoService` — `backend/src/CaronaAlvinegra.Application/Services/CopilotoService.cs`

**Dependências adicionadas no construtor:** `IPagamentoRepository pagamentos`, `ListaOficialService listaOficial` (ambos já registrados no DI).

**Assinatura:**
`Task<CopilotoRespostaResponse?> InterpretarAsync(Guid jogoId, string? comando, IReadOnlyList<HistoricoChatRequest>? historico = null, CancellationToken cancellationToken = default)`

**Ordem do fluxo:**

1. Jogo inexistente → `null`; `comando` vazio/só espaços → 400 `Informe um comando.`.
2. Convocados: `convocacoes.GetParticipanteIdsAsync` + `participantes.GetByIdsAsync`; 0 encontrados → 400 `Nenhum participante convocado para este jogo.`.
3. `alocacoes = alocacoes.ObterAsync(jogoId) ?? []`; `resumoRotas = (alocacoes.ObterResumoAsync(jogoId) ?? []).OrderBy(r => r.Rota)`; `pagos` = `pagamentos.GetByJogoAsync(jogoId)` onde `Pago`; `convocadosIdsConjunto` = ids dos convocados encontrados.
4. **Mapa global:** `todosParticipantes = participantes.GetAllAsync()`, `todosGrupos = grupos.GetAllAsync()`, `mapa = pseudonimizador.Criar(todosParticipantes..., todosGrupos...)`; `idsConhecidos = todosParticipantes.Id`.
5. `pessoasOrdenadas` = todos os participantes ordenados por `Nome` (`StringComparer.Ordinal`) + `Id`.
6. **Veículos:** refs `v1..`/`s1..` por `alocacoes.OrderBy(Rota)` (vans na ordem, depois spin); `VeiculoReferenciado(Ref, Tipo, Rota, Numero, Ocupacao, Capacidade, Id, ParticipanteIds, ResponsavelId)`; `veiculosPorRef` `Ordinal`.
7. `grupos` snapshot: grupos com `Quantidade = convocados.Count(p => p.GrupoId == g.Id) > 0`, ordenados pelo número do rótulo (`G1`, `G2`, ...), `Dictionary<string,int>`.
8. **Snapshot:**
   - `jogo`: `competicao`, `adversario`, `data` (`yyyy-MM-dd`), `horarioSaida` (`HH:mm`);
   - `rotas`: `{ rota, confirmados, pendentes, faltamParaVan, vanPossivel, mensagem }`;
   - `veiculos`: `{ ref, tipo, rota, numero, ocupacao, capacidade, pessoas: [P# conhecidos], responsavel: P# se ResponsavelId ∈ ParticipanteIds e conhecido, senão null }`;
   - `nao_alocados`: por rota, `escalados`/`pendentes` filtrados por `idsConhecidos` e rotulados;
   - `pessoas`: por participante do cadastro, `{ rotulo, rota, grupo, convocado, pago }`;
   - `grupos`.
9. **Comando e histórico:** `comandoEnviado = mapa.Pseudonimizar(comando.Trim())`; `MontarHistorico`: filtrar texto não vazio, `TakeLast(6)`, trim + `mapa.Pseudonimizar`, truncar em 800 caracteres, `autor == "usuario"` (case-insensitive) → `"Jones"`, senão `"Biriba"`.
10. **Prompt do usuário:** `Estado atual do jogo:\n{json}\n\nHistórico recente da conversa:\n{itens ou "Sem histórico."}\n\nComando atual do Jones:\n{comandoEnviado}`.
11. **`PromptSistema`** (texto exato no código): persona Biriba; responder apenas JSON; escolher UMA entre `{"resposta":"..."}`, `{"consulta":"lista_oficial"}` e `{"resumo":"...","acoes":[...]}`; lista de 11 ações (`alocar`, `criarVan`, `criarSpin`, `mover`, `removerVan`, `removerSpin`, `definirResponsavel`, `convocar`, `desconvocar`, `marcarPagamento`, `desmarcarPagamento`); regras de rótulos/refs, perguntas só com dados do JSON, `destinoRef`, refs novas, veículos existentes para remover/definir responsável, pessoa na van, convocado/pago, `alocar` warning, resumo com rótulos, histórico apenas contexto, não executar.
12. **Parsing:** extrai do primeiro `{` ao último `}`; `JsonException`/JSON nulo/sem campos → `Não foi possível interpretar o comando. Tente reformular.`. `RespostaBruta(Resposta, Consulta, Resumo, Acoes)`.
13. **Roteamento:**
    - `temResposta = !IsNullOrWhiteSpace(Resposta)`, `temConsulta = !IsNullOrWhiteSpace(Consulta)`;
    - conflito (`temResposta` com `temConsulta` ou `Acoes is not null`; `temConsulta` com `Acoes is not null`) → 400 `Proposta de IA inválida: resposta ambígua.`;
    - `temResposta` → `("resposta", "", mapa.Restaurar(Resposta.Trim()), [])`;
    - `temConsulta`: diferente de `lista_oficial` (case-insensitive) → 400 `Proposta de IA inválida: consulta desconhecida.`; senão `listaOficial.GerarAsync(jogoId)` → `("resposta", "", lista.Texto, [])` (null → `null`; `DomainException` da lista propaga);
    - `Acoes is null` → 400 `Não foi possível interpretar o comando. Tente reformular.`; `Acoes.Count == 0` → 400 `A IA não propôs nenhuma ação.`;
    - valida ações na ordem → `("proposta", mapa.Restaurar(Resumo ?? ""), "", acoes)`.

**Validação de ações (`ValidarAcao(acao, mapa, veiculosPorRef, criadas, convocados, pagos)`):**

| `tipo` normalizado | Validações e resposta |
|---|---|
| `alocar` | `CopilotoAcao("alocar")` |
| `criarvan`/`criarspin` | rota por nome (`TentarParsearNome<Rota>`), ref `^[a-z0-9]{1,8}$` nova e não colidente com `veiculosPorRef`/`criadas`; registra em `criadas` |
| `mover` | `ResolverPessoas` (não vazia; cada rótulo resolvido; dedupe) → destino por nome (`TentarParsearNome<DestinoAlocacao>`) → regras de `destinoRef` (Fora sem ref; Van/Spin exige ref existente de mesmo tipo ou criada de mesmo tipo) |
| `removervan` | `ResolverVeiculoExistente(ação, Van)`: ref fora de `veiculosPorRef` (inclusive criadas) → `Proposta de IA inválida: veículo desconhecido.`; tipo diferente → `Proposta de IA inválida: veículo incompatível.`; resposta `("removerVan", DestinoId: id)` |
| `removerspin` | idem com `Spin`; resposta `("removerSpin", DestinoId: id)` |
| `definirresponsavel` | (1) `ResolverVeiculoExistente(..., Van)`; (2) `ResolverPessoas`; (3) `Count != 1` → `Proposta de IA inválida: apenas uma pessoa por responsável.`; (4) pessoa ∉ `veiculo.ParticipanteIds` → `Proposta de IA inválida: responsável deve ser participante da van.`; (5) `Motorista` trimado > 100 → `Proposta de IA inválida: motorista deve ter no máximo 100 caracteres.`; resposta `("definirResponsavel", ParticipanteIds: [id], DestinoId: idVan, Motorista: texto)` |
| `convocar` | `ResolverPessoas`; resposta `("convocar", ParticipanteIds: ids)` |
| `desconvocar` | `ResolverPessoas`; cada id: não convocado → `Proposta de IA inválida: participante não convocado.`; pago → `Proposta de IA inválida: participante já pagou.`; resposta `("desconvocar", ParticipanteIds: ids)` |
| `marcarpagamento` | `ResolverPessoas`; cada id convocado (senão `Proposta de IA inválida: participante não convocado.`); resposta `("marcarPagamento", ParticipanteIds: ids)` |
| `desmarcarpagamento` | `ResolverPessoas`; cada id convocado; se não pago → `Proposta de IA inválida: pagamento não está marcado.`; resposta `("desmarcarPagamento", ParticipanteIds: ids)` |
| outro | `Proposta de IA inválida: tipo de ação desconhecido.` |

Helpers: `ResolverPessoas` (vazia → `Proposta de IA inválida: nenhuma pessoa informada.`; rótulo desconhecido → `Proposta de IA inválida: participante desconhecido.`), `ResolverVeiculoExistente`, `TentarParsearNome<TEnum>` (nome do enum apenas, case-insensitive; numéricos rejeitados), `MontarHistorico`.

### `CopilotoController`

`Interpretar` passa `request?.Historico` e retorna `ActionResult<CopilotoRespostaResponse>`; rota, `[Authorize]` e `EmptyBodyBehavior.Allow` inalterados.

## Frontend

- **`types/index.ts`**: `CopilotoTipoAcao` com as 11 ações; `CopilotoAcao.motorista`; `CopilotoResposta { tipo, resumo, texto, acoes }`; `HistoricoChatItem { autor, texto }`.
- **`api/client.ts`**: `interpretarComando(jogoId, comando, historico = [])` envia `{ comando, historico }`; `marcarPago(jogoId, participanteId)`; `desmarcarPago(jogoId, participanteId)`; `gerarListaOficial(jogoId)`.
- **`components/ChatBiriba.tsx`**:
  - `montarHistorico()`: últimas 6 mensagens → `{ autor, texto }` (proposta: `resumo` + linhas de `descricaoDaAcao`); usado por `enviarTexto` antes de adicionar a mensagem atual.
  - `rotuloDoVeiculo(id)`: `Van N (Rota)` / `Spin (Rota)` / `veículo`.
  - `descricaoDaAcao`: novas descrições (`Remover ...`, `Definir ... como responsável da ... (motorista: ...)`, `Convocar ...`, `Desconvocar ...`, `Marcar pagamento de ...`, `Desmarcar pagamento de ...`).
  - `situacao(rota?)`: opcionalmente registra mensagem `Situação — <rota>` e chama `explicarAlocacao(alvo, rota)`.
  - `listaOficial()`: determinística via `gerarListaOficial(alvo)` (sem LLM).
  - `enviarTexto(comando)` / `enviar(event)`: trata `resposta.tipo === 'resposta'` (mensagem de texto) vs `'proposta'` (mensagem com Aplicar/Descartar).
  - `aplicar`: novas ramificações (`removerVan`, `removerSpin`, `definirResponsavelVan`, `convocarParticipantes`, `desconvocarParticipante`, `marcarPago`, `desmarcarPago`), mantendo `refs` para `mover` e status/erro.
  - Chips `.chat-biriba-chips` abaixo do cabeçalho: `Situação`, `Situação Quitandinha`, `Situação Bingen`, `Quem não pagou?`, `Lista oficial`; desabilitados sem jogo/ocupado.
- **`index.css`**: `.chat-biriba-chips` (linha horizontal com rolagem) e botões em pílula.

## File / Module Layout

**Modificados (backend):**
- `backend/src/CaronaAlvinegra.Application/Dtos/CopilotoDtos.cs`
- `backend/src/CaronaAlvinegra.Application/Services/CopilotoService.cs`
- `backend/src/CaronaAlvinegra.Api/Controllers/CopilotoController.cs`
- `backend/tests/CaronaAlvinegra.Domain.Tests/TestFakes.cs` (`CenarioIa` com `ListaOficialService` e `Base.Pagamentos`)
- `backend/tests/CaronaAlvinegra.Domain.Tests/CopilotoTests.cs` (teste de tipo desconhecido ajustado para `arquivarJogo`; 27 casos novos)

**Modificados (frontend):**
- `frontend/src/types/index.ts`
- `frontend/src/api/client.ts`
- `frontend/src/components/ChatBiriba.tsx`
- `frontend/src/index.css`

**Novos (documentação):**
- `management/specs/200-biriba-avancado/{requirements.md,design.md,task.md}`

## Testing Strategy

| # | Teste / verificação | Comportamento esperado |
|---|---|---|
| 1 | `CopilotoTests.InterpretarAsync_Pergunta_RetornaRespostaDeTexto` | `tipo: "resposta"`, `texto` restaurado, `acoes` vazio |
| 2 | `CopilotoTests.InterpretarAsync_ConsultaListaOficial_RetornaTextoDaLista` | consulta retorna texto contendo `LISTA OFICIAL` |
| 3 | `CopilotoTests.InterpretarAsync_ConsultaDesconhecida_LancaDomainException` | `Proposta de IA inválida: consulta desconhecida.` |
| 4 | `CopilotoTests.InterpretarAsync_RespostaAmbigua_LancaDomainException` | `Proposta de IA inválida: resposta ambígua.` (2 casos) |
| 5 | `CopilotoTests.InterpretarAsync_SnapshotCompleto_ContemEstadoDePessoasERotas` | prompt contém `rotas`, `convocado/pago`, `responsavel`, participante não convocado, sem GUID |
| 6 | `CopilotoTests.InterpretarAsync_ComHistorico_IncluiHistoricoPseudonimizado` | histórico vira `- Jones: ...`/`- Biriba: ...` com rótulos; sem nomes reais |
| 7 | `CopilotoTests.InterpretarAsync_Historico_LimitaUltimos6Itens` | só os 6 últimos itens entram no prompt |
| 8 | `CopilotoTests.InterpretarAsync_Convocar_ResolveParticipantes` | ação `convocar` com GUID resolvido |
| 9 | `CopilotoTests.InterpretarAsync_Desconvocar_ResolveParticipantes` | ação `desconvocar` |
| 10 | `CopilotoTests.InterpretarAsync_AcaoParaNaoConvocado_LancaDomainException` | `participante não convocado.` (desconvocar/marcar/desmarcar) |
| 11 | `CopilotoTests.InterpretarAsync_DesconvocarQuemPagou_LancaDomainException` | `participante já pagou.` |
| 12 | `CopilotoTests.InterpretarAsync_MarcarPagamento_ResolveParticipantes` | ação `marcarPagamento` |
| 13 | `CopilotoTests.InterpretarAsync_DesmarcarPagamento_ResolveParticipantes` | ação `desmarcarPagamento` |
| 14 | `CopilotoTests.InterpretarAsync_DesmarcarPagamentoNaoMarcado_LancaDomainException` | `pagamento não está marcado.` |
| 15 | `CopilotoTests.InterpretarAsync_RemoverVan_ResolveDestinoId` / `RemoverSpin_ResolveDestinoId` | `destinoId` correto |
| 16 | `CopilotoTests.InterpretarAsync_RemoverVeiculoDesconhecido...` / `RemoverSpinComRefDeVan...` / `RemoverVanComRefDeSpin...` | `veículo desconhecido.` / `veículo incompatível.` |
| 17 | `CopilotoTests.InterpretarAsync_DefinirResponsavel_ResolveIdsEMotorista` | `participanteIds`, `destinoId`, `motorista` trimado |
| 18 | `CopilotoTests.InterpretarAsync_DefinirResponsavel_PessoaForaDaVan...` / `MultiplasPessoas...` / `MotoristaLongo...` / `RefCriadaNaMesmaProposta...` | mensagens exatas |
| 19 | Testes de 180 (`CopilotoTests`) | continuam verdes (com `tipo: "proposta"` e snapshot ampliado) |
| 20 | `dotnet test backend/tests/CaronaAlvinegra.Domain.Tests` | 0 falhas (199 testes) |
| 21 | `dotnet build backend/src/CaronaAlvinegra.Api` | 0 erros/avisos |
| 22 | `npx tsc --noEmit` e `npm run build` em `frontend/` | exit 0 |
| 23 | Manual (Docker): chips, pergunta "Quem não pagou?", Situação por rota, Lista oficial, comando novo (ex.: `convoca o Px`) | conforme FR-002..FR-005 |

## Migration / Rollback

- Sem migração de banco, sem novo endpoint, sem novas dependências.
- Rollback: reverter os commits de backend/frontend dessa spec; 170/180/190 continuam íntegros.
