<!-- PIPELINE-CONTRACT: Task completion is determined by "**Status:** [x] done" at the end of each "### Task N" section.
     Checkboxes "- [ ]" under "**Validation:**" are human verification guides — the pipeline ignores them completely.
     To mark a task as done, add "**Status:** [x] done". To mark it as pending, use "**Status:** [ ] pending". -->
# Spec 120: Alocação manual e participante com rota — Implementation Tasks

## Task Order

Tasks MUST be executed sequentially in numerical order. Each task depends on the completion of all preceding tasks.

Ordem justificada: domínio antes de application; application antes de infraestrutura (o schema reflete o domínio);
infraestrutura antes da API; API antes do frontend; testes depois de tudo que eles exercitam; validação E2E e
fechamento no fim. Compilar a solução só é possível a partir da Task 7 (quando API e Application convergem),
por isso as validações de build aparecem nas Tasks 6, 7, 10 e 11.

## Tasks

### Task 1: Domínio — `Participante` com rota e grupo opcional

**Objective:** Permitir participante sem grupo e com rota própria.
**Requirements Covered:** FR-001, FR-002
**Design References:** "Domínio: `Participante`", "Domínio: `Grupo`"
**Actions:**
1. Em `Participante.cs`, adicionar `public Rota Rota { get; private set; }` e trocar `Guid GrupoId` por `Guid? GrupoId`.
2. Ajustar o construtor para `(string nome, string whatsApp, Rota rota, Guid? grupoId = null)` e `Atualizar` para `(string nome, string whatsApp, Rota rota, Guid? grupoId)`.
3. Em `Grupo.AdicionarParticipante`, lançar `DomainException("Rota do participante deve ser a mesma do grupo.")` quando `participante.Rota != Rota`, **depois** da checagem de capacidade.
4. Em `Grupo.Atualizar`, lançar `DomainException("Não é possível mudar a rota: há participantes com rota diferente.")` quando algum participante tiver rota diferente da nova.
**Validation:**
- [ ] `grep -n "public Rota Rota" backend/src/CaronaAlvinegra.Domain/Entities/Participante.cs` retorna 1 ocorrência.
- [ ] `grep -n "Guid? GrupoId" backend/src/CaronaAlvinegra.Domain/Entities/Participante.cs` retorna 1 ocorrência.
- [ ] `Grupo.AdicionarParticipante` contém as duas checagens (capacidade e rota).
**Status:** [x] done

### Task 2: Domínio — unidades de alocação e persistência por participante

**Objective:** Alocador recebe unidades; van/spin armazenam `ParticipanteIds`.
**Requirements Covered:** FR-003, FR-004
**Design References:** "Domínio: `UnidadeAlocacao`", "Domínio: `Alocador`", "Domínio: `VanAlocada`", "Domínio: `SpinAlocado`", "Domínio: `Alocacao`"
**Actions:**
1. Criar `Services/UnidadeAlocacao.cs` com o record do design.
2. Reescrever `VanAlocada` conforme o design (`ParticipanteIds`, `Ocupacao` derivada, `DefinirParticipantes`, `AdicionarParticipantes`, `RemoverParticipantes`, validação de capacidade e limpeza do responsável removido).
3. Reescrever `SpinAlocado` conforme o design (capacidade 6).
4. Em `Alocacao`: renomear `GruposEscalados`/`_gruposEscalados`/`Escalar(Guid grupoId)` para `ParticipantesEscalados`/`_participantesEscalados`/`Escalar(IEnumerable<Guid>)`; adicionar `RemoverVan`, `RemoverSpin`, `RemoverEscalado`, `ObterVan`, `RemoverParticipantes`.
5. Reescrever `Alocador.Alocar` com a assinatura e o algoritmo do design.
**Validation:**
- [ ] `grep -rn "GrupoIds" backend/src/CaronaAlvinegra.Domain` retorna vazio.
- [ ] `grep -n "ParticipantesEscalados" backend/src/CaronaAlvinegra.Domain/Entities/Alocacao.cs` retorna 1 ocorrência.
- [ ] `Alocador.Alocar` recebe `IReadOnlyList<UnidadeAlocacao>` e `IReadOnlyList<Guid> participantesListaEspera`.
- [ ] `dotnet build` do projeto Domain compila isoladamente (`dotnet build backend/src/CaronaAlvinegra.Domain`).
**Status:** [x] done

### Task 3: Application — DTOs e `ParticipanteService`

**Objective:** Contratos de participante com rota/grupo opcional e validação de coerência.
**Requirements Covered:** FR-001, FR-002
**Design References:** "Application: DTOs", "Application: `ParticipanteService`"
**Actions:**
1. Atualizar `ParticipanteDtos.cs` conforme o design.
2. Em `ParticipanteService`, substituir `ValidarGrupoComCapacidadeAsync(Guid grupoId)` por `ValidarGrupoAsync(Rota rota, Guid? grupoId)`, retornando sem validação quando `grupoId` é `null`.
3. Em `AtualizarAsync`, calcular a contagem do grupo **excluindo o próprio participante** quando `participante.GrupoId == request.GrupoId` (não deve bloquear ao salvar o mesmo grupo).
4. `ParaResponse` inclui `Rota` e `GrupoId` anulável.
**Validation:**
- [ ] `grep -n "Guid? GrupoId" backend/src/CaronaAlvinegra.Application/Dtos/ParticipanteDtos.cs` retorna 2 ocorrências (create e update) e `ParticipanteResponse` contém `Rota Rota, Guid? GrupoId`.
- [ ] `ParticipanteService` não contém mais `ValidarGrupoComCapacidadeAsync`.
- [ ] Nenhum caminho do service chama `_grupos.GetByIdAsync` quando `grupoId` é `null`.
**Status:** [x] done

### Task 4: Application — `AlocacaoService` com unidades, resumo e mutações

**Objective:** Alocar por participante, expor viabilidade e permitir edição manual.
**Requirements Covered:** FR-004, FR-005, FR-007, FR-008, FR-009, FR-010
**Design References:** "Application: `AlocacaoService`"
**Actions:**
1. Adicionar `IParticipanteRepository` ao construtor e ao registro de DI (Program.cs).
2. Implementar `ConstruirUnidades` e usar em `AlocarJogoAsync` e `ObterAsync`; pendentes passam a ser IDs de participantes.
3. Implementar `ObterResumoAsync` com a tabela de mensagens do design.
4. Implementar `CriarVanAsync`, `RemoverVanAsync`, `CriarSpinAsync`, `RemoverSpinAsync` e `MoverAsync` na ordem exata do design.
5. Em `DefinirResponsavelVanAsync`, validar o responsável por `van.ParticipanteIds.Contains(responsavelId)`.
6. Atualizar `ParaResponse` para o novo contrato.
**Validation:**
- [ ] `grep -n "ConstruirUnidades\|ObterResumoAsync\|MoverAsync\|CriarVanAsync\|CriarSpinAsync" backend/src/CaronaAlvinegra.Application/Services/AlocacaoService.cs` encontra todos os métodos.
- [ ] `grep -n "ParticipantesEscalados" backend/src/CaronaAlvinegra.Application/Services/AlocacaoService.cs` retorna ao menos 1 ocorrência.
- [ ] Nenhum uso de `GrupoIds` permanece no arquivo.
**Status:** [x] done

### Task 5: Application — `ListaOficialService` por participante

**Objective:** Lista oficial resolve nomes direto dos participantes.
**Requirements Covered:** FR-011
**Design References:** "Application: `ListaOficialService`"
**Actions:**
1. Trocar a dependência `IGrupoRepository` por `IParticipanteRepository` e ajustar o registro de DI (Program.cs não muda se o serviço já é resolvido pelo container — apenas o construtor).
2. Substituir `ResolverParticipantes(grupoIds, grupos)` por resolução por `ParticipanteIds` com dicionário `Dictionary<Guid, Participante>`.
3. Manter responsável primeiro, limites de capacidade e o `throw` quando não há nada alocado.
**Validation:**
- [ ] `grep -n "IGrupoRepository\|GrupoIds" backend/src/CaronaAlvinegra.Application/Services/ListaOficialService.cs` retorna vazio.
- [ ] `grep -n "ParticipanteIds" backend/src/CaronaAlvinegra.Application/Services/ListaOficialService.cs` retorna ao menos 2 ocorrências.
**Status:** [x] done

### Task 6: Infrastructure — configurações EF, repositório e migração

**Objective:** Persistir o novo modelo sem perder dados de negócio.
**Requirements Covered:** FR-003, NFR-001
**Design References:** "Infrastructure: configurações EF", "Infrastructure: migração"
**Actions:**
1. Atualizar `ParticipanteConfiguration` (`Rota` obrigatória, `GrupoId` opcional).
2. Em `VanAlocadaConfiguration` e `SpinAlocadoConfiguration`, trocar `GrupoIds` por `ParticipanteIds` e ignorar `Ocupacao`.
3. Em `AlocacaoConfiguration`, mapear `_participantesEscalados` para a coluna `ParticipantesEscalados`.
4. Adicionar `GetByIdsAsync` em `IParticipanteRepository` e `ParticipanteRepository`.
5. Gerar a migration com
   `env 'PROGRAMFILES(X86)=C:\Program Files (x86)' 'PROGRAMFILES=C:\Program Files' 'PROGRAMDATA=C:\ProgramData' "APPDATA=$HOME/AppData/Roaming" "LOCALAPPDATA=$HOME/AppData/Local" MSBUILDDISABLENODEREUSE=1 dotnet ef migrations add AddParticipanteRotaEAlocacaoPorParticipante --project backend/src/CaronaAlvinegra.Infrastructure --startup-project backend/src/CaronaAlvinegra.Api`
   e renomear o arquivo/comentário para `AddParticipanteRotaEAlocacaoPorParticipante` se necessário.
6. Substituir o `Up`/`Down` gerados pelo SQL exato do design (preservando as operações de schema equivalentes).
**Validation:**
- [ ] A migration contém `ALTER COLUMN "GrupoId" DROP NOT NULL` e `UPDATE "Participantes" p SET "Rota" = g."Rota"`.
- [ ] A migration contém `DELETE FROM "Alocacoes"` **antes** do `DROP COLUMN "GrupoIds"`.
- [ ] `grep -rn "Ocupacao" backend/src/CaronaAlvinegra.Infrastructure/Data/Configurations/VanAlocadaConfiguration.cs` retorna vazio.
- [ ] `dotnet build backend/CaronaAlvinegra.sln` conclui com 0 erros.
**Status:** [x] done

### Task 7: API — endpoints de alocação

**Objective:** Expor resumo e as mutações manuais.
**Requirements Covered:** FR-005, FR-007, FR-008, FR-009
**Design References:** "API: endpoints"
**Actions:**
1. Em `AlocacoesController`, adicionar `GET alocacao/resumo`, `POST alocacao/vans`, `DELETE alocacao/vans/{vanId}`, `POST alocacao/spins`, `DELETE alocacao/spins/{spinId}` e `POST alocacao/mover`.
2. Mapear retornos: `null` → 404; `bool false` → 404; `204` para remoções bem-sucedidas; `201` para criações (`CreatedAtAction` não é necessário; usar `StatusCode(201, response)`).
3. Manter `PUT alocacao/vans/{vanId}` e os endpoints existentes.
**Validation:**
- [ ] `grep -n "alocacao/resumo\|alocacao/mover\|alocacao/spins" backend/src/CaronaAlvinegra.Api/Controllers/AlocacoesController.cs` encontra as 4 rotas.
- [ ] `dotnet build backend/CaronaAlvinegra.sln` conclui com 0 erros.
- [ ] `dotnet test backend/CaronaAlvinegra.sln` compila (falhas de teste são tratadas na Task 10).
**Status:** [x] done

### Task 8: Frontend — tipos e tela de participantes

**Objective:** Cadastro com rota e grupo opcional.
**Requirements Covered:** FR-012
**Design References:** "Frontend: `types/index.ts`", "Frontend: `ParticipantesPage`"
**Actions:**
1. Atualizar `types/index.ts` conforme o design (participante, van, spin, alocação, resumo, destino).
2. Em `ParticipantesPage`, adicionar o estado `rota`, tornar o grupo opcional, filtrar grupos pela rota, limpar grupo ao trocar de rota, adicionar coluna Rota e ajustar payload/edição.
**Validation:**
- [ ] `grep -n "rota" frontend/src/types/index.ts` retorna `Participante.rota` e `ParticipanteRequest.rota`.
- [ ] O select de grupo não tem `required` e possui a opção `Sem grupo`.
- [ ] `npm run typecheck` em `frontend/` passa (após a Task 9, que atualiza a AlocacaoPage).
**Status:** [x] done

### Task 9: Frontend — tela de alocação por pessoas

**Objective:** Vans/spin com nomes, viabilidade e edição manual.
**Requirements Covered:** FR-006, FR-007, FR-008, FR-009, FR-010
**Design References:** "Frontend: `AlocacaoPage`"
**Actions:**
1. Reescrever `AlocacaoPage` conforme a estrutura do design: cartão por rota com mensagem do resumo, vans com nomes numerados, spin com nomes, bloco de não alocados (pendentes e escalados).
2. Implementar ações: criar/remover van, criar/remover spin, mover pessoa e mover grupo (envia todos os IDs), salvar responsável/motorista, alocar com `window.confirm` quando já há van/spin.
3. Após cada mutação, recarregar alocação e resumo em paralelo.
4. Adicionar as funções de API que faltarem em `api/client.ts` (mover, criar/remover van e spin, resumo).
**Validation:**
- [ ] `grep -n "participanteIds" frontend/src/pages/AlocacaoPage.tsx` retorna ao menos 1 ocorrência e `grep -n "grupoIds" frontend/src/pages/AlocacaoPage.tsx` retorna vazio.
- [ ] A tela exibe `mensagem` do resumo e uma seção `Não alocados`.
- [ ] `npm run build` em `frontend/` conclui com exit 0.
**Status:** [x] done

### Task 10: Testes — atualizar existentes e cobrir o novo comportamento

**Objective:** Suíte verde refletindo o novo domínio.
**Requirements Covered:** FR-001, FR-002, FR-003, FR-004, FR-005, FR-009, FR-011, NFR-003
**Design References:** "Testing Strategy"
**Actions:**
1. Atualizar `GrupoTests`, `AlocadorTests`, `AlocacaoServiceTests`, `ListaOficialServiceTests`, `ParticipanteServiceTests`, `AlocacaoResponsavelTests` para o novo contrato (participante com rota, `ParticipanteIds`).
2. Adicionar testes: rota obrigatória; participante sem grupo é aceito; rota divergente do grupo é rejeitada; grupo de 8 não é dividido; 6 solos viram spin; 7 solos escalam; grupo 3 + 9 solos = van de 12; resumo nas 4 faixas; mover para van lotada; mover para outra rota; mover para fora; remover responsável movido.
3. `JogoServiceTests`, `PagamentoServiceTests`, `JwtTokenServiceTests` e `SmokeTest` não devem precisar de mudança; ajustar apenas se a compilação exigir.
**Validation:**
- [ ] `dotnet test backend/CaronaAlvinegra.sln` → 0 falhas, total ≥ 80 testes.
- [ ] Existe teste cujo nome contém `SemGrupo` ou `ParticipanteSemGrupo`.
- [ ] Existe teste cujo nome contém `Resumo`.
**Status:** [x] done

### Task 11: Validação E2E no Docker

**Objective:** Provar o fluxo completo com o banco real migrado.
**Requirements Covered:** FR-005, FR-006, FR-007, FR-008, FR-009, FR-011, NFR-001, NFR-002
**Design References:** "Testing Strategy"
**Actions:**
1. `docker compose up -d --build` e aguardar `/health` = 200.
2. Via API (curl com token): criar participante sem grupo; confirmar `rota` no `GET`; tentar participante com rota divergente do grupo (esperar 400); rodar `GET /alocacao/resumo`; rodar `POST /alocar`; criar van manual; mover participante para a van; recarregar `GET /alocacao` e confirmar persistência; gerar `GET /lista`.
3. Registrar as saídas no corpo da task (substituir os checkboxes por linhas com o resultado real).
**Validation:**
- [ ] Migration aplicada no startup (logs sem erro de migration).
- [ ] Participante sem grupo criado e retornado com `grupoId: null`.
- [ ] Rota divergente retorna HTTP 400.
- [ ] `POST /alocar` retorna alocações com `participanteIds` não vazio.
- [ ] Van criada manualmente e movimentação persistem após novo `GET`.
- [ ] `GET /lista` retorna 200 com nomes.
**Status:** [x] done

### Task 12: Fechamento SDD

**Objective:** Atualizar o estado do projeto e commitar.
**Requirements Covered:** —
**Design References:** —
**Actions:**
1. Marcar todas as tasks anteriores como `[x] done`.
2. Atualizar `management/roadmap.md`: status do spec 120 para `implemented` e o grafo de dependências.
3. Atualizar `management/vision.md` apenas se o texto do V8 divergir do entregue (não reescrever blocos entregues).
4. Commit em branch `spec-120-alocacao-manual` e merge em `main`.
**Validation:**
- [ ] `management/roadmap.md` contém `| 120 | alocacao-manual | implemented | V8 |`.
- [ ] `git log --oneline -1` mostra o commit do spec.
- [ ] `git status --short` limpo.
**Status:** [x] done

### Task 13: Quadro lado a lado + arrastar e soltar

**Objective:** Vans, spin e "Não alocados" lado a lado, movimentação por arrasto com bloqueio de regra inválida.
**Requirements Covered:** FR-006, FR-009
**Design References:** "Frontend: `AlocacaoPage`"
**Actions:**
1. Adicionar `@dnd-kit/core` ao `frontend/package.json` (`npm install @dnd-kit/core --save`).
2. Em `AlocacaoPage`, envolver as rotas em `DndContext` com `PointerSensor` (distância 6) e `KeyboardSensor`,
   colisão `pointerWithin`.
3. Criar os componentes `PessoaArrastavel` (useDraggable, `data = { rota, containerId }`) e `Coluna`
   (useDroppable, cálculo de validade + classes de feedback).
4. Trocar a lista vertical por um grid `.quadro` com colunas `Van N`, `Spin` e `Não alocados`.
5. Em `onDragEnd`, bloquear sem requisição quando o destino está lotado ou é de outra rota, exibindo a mensagem.
6. Manter o seletor `Mover grupo inteiro…` para grupos e os pendentes como itens não arrastáveis.
7. Adicionar as classes de layout/estado em `index.css` (`.quadro`, `.coluna`, `.alvo-*`, `.pessoa`).
**Validation:**
- [x] `grep -n "DndContext\|useDraggable\|useDroppable" frontend/src/pages/AlocacaoPage.tsx` encontra os três.
- [x] `grep -n "@dnd-kit/core" frontend/package.json` retorna a dependência.
- [x] `npm run build` em `frontend/` conclui com exit 0 (tsc + vite).
- [ ] Interação manual no navegador: arrastar pessoa entre colunas, ver bloqueio de van lotada e de outra rota.
**Status:** [x] done
