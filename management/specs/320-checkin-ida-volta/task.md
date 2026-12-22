<!-- PIPELINE-CONTRACT: Task completion is determined by "**Status:** [x] done" at the end of each "### Task N" section.
     Checkboxes "- [ ]" under "**Validation:**" are human verification guides — the pipeline ignores them completely.
     To mark a task as done, add "**Status:** [x] done". To mark it as pending, use "**Status:** [ ] pending". -->
# Spec 320: Check-in de embarque na ida e na volta — Implementation Tasks

## Task Order

Tasks MUST be executed sequentially in numerical order. Each task depends on the completion of all preceding tasks.

Ordem justificada: o domínio e a migração vêm primeiro (e já levam junto os call sites que só mudam
de nome, para o build continuar verde); depois o sentido entra no serviço e nas rotas; em seguida o
painel perde o check-in; no frontend, tipos/client/fila e a tela do dia do jogo mudam juntos (o
`tsc` quebra se forem separados), depois o CSS e, por fim, a remoção do cartão do Início (que depende
do tipo `PainelResposta` sem `checkin`). A Task 8 fecha com build, testes, migração local e smoke.

## Tasks

### Task 1: SDD — V19 e roadmap

**Objective:** Registrar o valor V19 na vision e a entrada do spec 320 (`checkin-ida-volta`) no roadmap, com o grafo de dependências.
**Requirements Covered:** rastreabilidade de FR-001..FR-009
**Design References:** "Design Approach"
**Actions:**
1. `management/vision.md`: adicionar o bloco `V19` com `**Delivered by:** Spec 320 (checkin-ida-volta)`.
2. `management/roadmap.md`: adicionar a linha `| 320 | checkin-ida-volta | created | V19 |` e a entrada do 320 no grafo de dependências (`320 (checkin-ida-volta) [depende de 211, 212, 230, 270; supersede o check-in único de 211 e remove o cartão de check-in do painel de 270]`).
3. Criar `management/specs/320-checkin-ida-volta/{requirements.md,design.md,task.md}`.
**Validation:**
- [ ] `grep -n "V19" management/vision.md` encontra o bloco.
- [ ] `grep -n "^| 320 | checkin-ida-volta |" management/roadmap.md` encontra a linha com `V19`.
- [ ] `grep -n "320 (checkin-ida-volta)" management/roadmap.md` encontra a entrada do grafo.
- [ ] `ls management/specs/320-checkin-ida-volta` lista os três arquivos.
**Status:** [x] done

### Task 2: Backend — domínio, persistência, migração e DTO de 6 campos

**Objective:** `CheckinEmbarque` ganha os dois sentidos (ida renomeada, volta nova), a migração preserva os dados e o `CheckinResponse` passa a ter 6 campos; os call sites que só mudam de nome são atualizados no mesmo passo para o build continuar verde.
**Requirements Covered:** FR-001, FR-003 (DTO), FR-004
**Design References:** "`SentidoEmbarque.cs` (novo)", "`CheckinEmbarque.cs` (modificado)", "`CheckinEmbarqueConfiguration.cs` (modificado)", "`<ts>_AddCheckinIdaEVolta.cs`", "`CheckinDtos.cs` (modificado)"
**Actions:**
1. Criar `backend/src/CaronaAlvinegra.Domain/Enums/SentidoEmbarque.cs` com `public enum SentidoEmbarque { Ida, Volta }`.
2. Reescrever `backend/src/CaronaAlvinegra.Domain/Entities/CheckinEmbarque.cs` exatamente como no design: `EmbarcouIda`/`HorarioIda` + `EmbarcouVolta`/`HorarioVolta`, os dois construtores e os quatro métodos (`EmbarcarIda`, `DesembarcarIda`, `EmbarcarVolta`, `DesembarcarVolta`).
3. `CheckinEmbarqueConfiguration.cs`: trocar `Embarcou` por `EmbarcouIda`, acrescentar `HorarioIda`, `EmbarcouVolta` (`IsRequired()`) e `HorarioVolta`; manter o índice único e as FKs.
4. Gerar a migração `AddCheckinIdaEVolta` (prefixo da Lição L1) e conferir que o `Up` tem **apenas** os dois `RenameColumn` + os dois `AddColumn` (default `false` em `EmbarcouVolta`), sem `Sql(...)`/backfill/`AlterColumn`; `Down` com os renomes inversos e os dois `DropColumn`. **Se o gerador emitir `DropColumn` + `AddColumn` em vez de `RenameColumn`, corrigir o arquivo gerado à mão** para usar `RenameColumn` (nunca aceitar `Drop`+`Add`, que apagaria os check-ins existentes).
5. `CheckinDtos.cs`: `CheckinResponse` com os 6 campos do design.
6. Atualizar os call sites de compilação: em `CheckinService.cs`, `checkin.Embarcar(agora)` → `checkin.EmbarcarIda(agora)`, `checkin.Desembarcar()` → `checkin.DesembarcarIda()` e `ParaResponse` com os 6 campos (sem mudar as assinaturas dos métodos ainda); em `PrevisaoDemandaService.cs`, `c.Embarcou` → `c.EmbarcouIda`; em `CheckinEmbarqueTests.cs`, usar `EmbarcouIda`/`HorarioIda` e `EmbarcarIda`/`DesembarcarIda`.
**Validation:**
- [ ] `grep -n "enum SentidoEmbarque" backend/src/CaronaAlvinegra.Domain/Enums/SentidoEmbarque.cs` encontra o enum.
- [ ] `grep -n "EmbarcouIda\|HorarioIda\|EmbarcouVolta\|HorarioVolta" backend/src/CaronaAlvinegra.Domain/Entities/CheckinEmbarque.cs` encontra os quatro campos.
- [ ] `grep -rn "\bEmbarcou\b\|HorarioCheckin" backend/src backend/tests --include=*.cs | grep -v "/Migrations/" | grep -v "/bin/\|/obj/"` não encontra ocorrências (as migrações antigas mantêm os nomes históricos e ficam fora do filtro).
- [ ] A migração gerada tem 2 `RenameColumn` + 2 `AddColumn` no `Up` e nenhum `Sql(`.
- [ ] `dotnet build backend/CaronaAlvinegra.sln` (Lição L1) com 0 erros e 0 avisos.
**Status:** [x] done

### Task 3: Backend — sentido no serviço, nas rotas e testes

**Objective:** `CheckinService` e `CheckinsController` passam a receber `SentidoEmbarque`; ida e volta ficam independentes; testes cobrem os dois sentidos.
**Requirements Covered:** FR-002, FR-003, FR-009 (domínio/serviço)
**Design References:** "`CheckinService.cs` (modificado)", "`CheckinsController.cs` (modificado)", "`CheckinServiceTests.cs` (modificado)"
**Actions:**
1. `CheckinService`: `MarcarEmbarqueAsync(Guid jogoId, Guid participanteId, SentidoEmbarque sentido)` e `DesmarcarEmbarqueAsync(...)` exatamente como no design (cria com o construtor vazio e marca só o sentido pedido; desmarcar sem registro devolve os 6 campos falsos/nulos sem gravar); adicionar `using CaronaAlvinegra.Domain.Enums;`. `ListarAsync` não muda.
2. `CheckinsController`: rotas `[HttpPost("{participanteId}/embarcar/{sentido}")]` e `[HttpPost("{participanteId}/desembarcar/{sentido}")]` com o parâmetro `SentidoEmbarque sentido`; adicionar `using CaronaAlvinegra.Domain.Enums;`.
3. `CheckinServiceTests`: passar `SentidoEmbarque.Ida` em todas as chamadas existentes, ajustar asserções para `EmbarcouIda`/`HorarioIda` e acrescentar os casos novos do design (ida+volta preservam os dois horários; desmarcar a ida mantém a volta; desmarcar sem registro devolve os 6 campos sem gravar; marcar a volta sozinha).
**Validation:**
- [ ] `grep -n "SentidoEmbarque sentido" backend/src/CaronaAlvinegra.Application/Services/CheckinService.cs backend/src/CaronaAlvinegra.Api/Controllers/CheckinsController.cs` encontra os quatro parâmetros.
- [ ] `grep -n "embarcar/{sentido}\|desembarcar/{sentido}" backend/src/CaronaAlvinegra.Api/Controllers/CheckinsController.cs` encontra as duas rotas.
- [ ] `grep -n "EmbarcarVolta\|DesembarcarVolta" backend/tests/CaronaAlvinegra.Domain.Tests/CheckinServiceTests.cs` encontra os cenários.
- [ ] `dotnet test backend/CaronaAlvinegra.sln` (Lição L1) com 0 falhas.
**Status:** [x] done

### Task 4: Backend — remover o cartão "Check-in" do painel

**Objective:** `GET /api/painel` deixa de devolver `checkin`; o `PainelService` perde a dependência do `CheckinService`.
**Requirements Covered:** FR-005
**Design References:** "`PainelDtos.cs` (modificado)", "`PainelService.cs` (modificado)", "`PainelServiceTests.cs` (modificado)"
**Actions:**
1. `PainelDtos.cs`: remover `PainelCheckinResponse` e o campo `Checkin` de `PainelResponse`.
2. `PainelService.cs`: remover o campo/parâmetro `CheckinService checkin`, a leitura `_checkin.ListarAsync(...)` e as duas linhas `Checkin: new PainelCheckinResponse(...)` dos retornos.
3. `PainelServiceTests.cs`: remover `new CheckinService(...)` do `CenarioPainel.Service`, o teste `Checkin_ContaEmbarcados` e as asserções sobre `painel.Checkin`.
**Validation:**
- [ ] `grep -rn "PainelCheckinResponse" backend --include=*.cs` (fora de `bin/`/`obj/`) não encontra ocorrências.
- [ ] `grep -n "Checkin" backend/src/CaronaAlvinegra.Application/Dtos/PainelDtos.cs backend/src/CaronaAlvinegra.Application/Services/PainelService.cs` não encontra ocorrências.
- [ ] `dotnet test backend/CaronaAlvinegra.sln` (Lição L1) com 0 falhas.
**Status:** [x] done

### Task 5: Frontend — tipos, client, fila offline e `/dia-do-jogo` com duas colunas

**Objective:** A tela do dia do jogo passa a mostrar `Ida` e `Volta` por pessoa, com botões independentes, contadores duplos e fila offline com sentido.
**Requirements Covered:** FR-006, FR-007
**Design References:** "`types/index.ts`", "`api/client.ts`", "`pwa/filaCheckins.ts`", "`DiaDoJogoPage.tsx`"
**Actions:**
1. `frontend/src/types/index.ts`: acrescentar `export type Sentido = 'ida' | 'volta';` e trocar a interface `Checkin` pelos 6 campos do design (manter `checkin` em `PainelResposta` — sai na Task 7).
2. `frontend/src/api/client.ts`: `embarcar/desembarcar(jogoId, participanteId, sentido: Sentido)` com as rotas `.../embarcar/${sentido}` e `.../desembarcar/${sentido}`; importar `Sentido`.
3. `frontend/src/pwa/filaCheckins.ts`: `ItemFilaCheckin` ganha `sentido: Sentido`; `sincronizarFila` passa `item.sentido ?? 'ida'` para `embarcar/desembarcar`.
4. `frontend/src/pages/DiaDoJogoPage.tsx`: aplicar o design (incluindo o `Sentido` no import de `../types`) — `pendentePorParticipante` indexado por `` `${participanteId}|${sentido}` ``, `estadoEfetivo(participanteId, sentido)`, `horarioDe(participanteId, sentido)`, `embarcados(participanteIds, sentido)`, `alternar(participanteId, sentido)`, `renderBotao(participanteId, sentido)`, `<li className="embarque-cabecalho">` (Nome | Ida | Volta) + `<li className="embarque-linha">` com nome e os dois botões, e os títulos `Van {n} · {ida}/{ocupacao} ida · {volta}/{ocupacao} volta` / `Spin · {ida}/{ocupacao} ida · {volta}/{ocupacao} volta`.
**Validation:**
- [ ] `grep -n "embarcar/\${sentido}\|desembarcar/\${sentido}" frontend/src/api/client.ts` encontra as duas rotas.
- [ ] `grep -n "sentido" frontend/src/pwa/filaCheckins.ts` encontra o campo e o fallback `'ida'`.
- [ ] `grep -n "embarque-cabecalho\|embarque-linha\|renderBotao\|horarioDe\|} ida · " frontend/src/pages/DiaDoJogoPage.tsx` encontra os cinco.
- [ ] `npm run build` em `frontend/` exit 0.
**Status:** [x] done

### Task 6: Frontend — CSS do embarque (duas colunas)

**Objective:** Estilizar a linha e o cabeçalho das duas colunas sem estourar o teto de CSS.
**Requirements Covered:** FR-008, NFR-003
**Design References:** "`index.css` (modificado — bloco 'Dia do jogo')"
**Actions:**
1. Em `frontend/src/index.css`, no bloco `/* ---------- Dia do jogo ---------- */`, acrescentar `.embarque-linha`, `.embarque-cabecalho` e `.embarque-cabecalho span:not(:first-child)` exatamente como no design.
2. Em `.embarque-pessoa`: remover `width: 100%;` e acrescentar `justify-content: center;`.
3. Nenhuma outra regra do arquivo é tocada.
**Validation:**
- [ ] `grep -n "\.embarque-linha\|\.embarque-cabecalho" frontend/src/index.css` encontra as duas regras.
- [ ] `sed -n '/^\.embarque-pessoa {/,/^}/p' frontend/src/index.css | grep -c "width: 100%"` = 0 (a largura saiu de `.embarque-pessoa`; o arquivo tem outros `width: 100%` em regras não relacionadas).
- [ ] `npm run build` em `frontend/` exit 0 e CSS ≤ 28.672 bytes minificado / ≤ 7.168 gzip.
**Status:** [x] done

### Task 7: Frontend — remover o cartão "Check-in" do Início

**Objective:** A tela Início perde o cartão de check-in e o tipo `PainelResposta` perde o campo correspondente.
**Requirements Covered:** FR-005 (frontend)
**Design References:** "`InicioPage.tsx` (modificado)"
**Actions:**
1. `frontend/src/pages/InicioPage.tsx`: remover a função/componente `Checkin` e o seu uso `<Checkin painel={painel} />` (os outros cartões ficam).
2. `frontend/src/types/index.ts`: remover `checkin: { embarcados: number; total: number };` de `PainelResposta`.
**Validation:**
- [ ] `grep -n "painel.checkin\|<Checkin" frontend/src/pages/InicioPage.tsx` não encontra ocorrências.
- [ ] `grep -n "checkin" frontend/src/types/index.ts` não encontra `PainelResposta.checkin`.
- [ ] `npm run build` em `frontend/` exit 0.
**Status:** [x] done

### Task 8: Validação final — build, testes, migração local e smoke

**Objective:** Fechar os NFRs e provar a migração + ida/volta no Docker local.
**Requirements Covered:** FR-001..FR-009, NFR-001..NFR-004
**Design References:** "Testing Strategy", "Migration / Rollback"
**Actions:**
1. `dotnet build` e `dotnet test` em `backend/CaronaAlvinegra.sln` (Lição L1): 0 erros, 0 avisos, 0 falhas.
2. `npm run build` em `frontend/` e medir o CSS (`wc -c` e `gzip -c … | wc -c`): ≤ 28.672 / ≤ 7.168.
3. **Smoke local (obrigatório antes do push):** `docker compose up -d --build backend frontend`; conferir `\d "CheckinsEmbarque"` (`EmbarcouIda`, `HorarioIda`, `EmbarcouVolta`, `HorarioVolta`) e que um check-in antigo ficou com `EmbarcouIda = true`; pela API: marcar ida, marcar volta, desmarcar a ida mantendo a volta, `GET /api/painel` sem `checkin`, `POST .../embarcar/xyz` → 400; na tela, as duas colunas e os contadores; viewport ≤ 640px sem rolagem horizontal.
4. Conferir que `predictor/**`, `ListaOficialService` e `CopilotoService` não mudaram (`git diff --exit-code` nesses caminhos, considerando as mudanças não commitadas de specs anteriores).
5. Registrar o resultado no relatório do spec.
**Validation:**
- [ ] `dotnet build` (Lição L1) 0 erros/0 avisos; `dotnet test` (Lição L1) 0 falhas.
- [ ] `npm run build` exit 0; CSS ≤ 28.672 e ≤ 7.168.
- [ ] Migração `AddCheckinIdaEVolta` aplicada no Postgres local com as 4 colunas.
- [ ] `GET /api/painel` não contém `checkin`; rotas de check-in com `/{sentido}` respondem 200/400/404 conforme o caso.
- [ ] Roteiro visual (duas colunas, contadores, ≤ 640px) aprovado.
**Status:** [x] done

## Registro do smoke test (2026-12-22, local)

- `dotnet build backend/CaronaAlvinegra.sln` (Lição L1): **0 erros / 0 avisos**; `dotnet test`: **345 aprovados, 0 falhas**.
- `npm run build` em `frontend/`: exit 0; `npx tsc --noEmit`: exit 0; CSS `27.172` bytes / `6.026` gzip (teto 28.672 / 7.168).
- Migração `20261222020440_AddCheckinIdaEVolta` aplicada no Docker local (`RenameColumn` de `Embarcou`→`EmbarcouIda` e
  `HorarioCheckin`→`HorarioIda` + `AddColumn` de `EmbarcouVolta` com default `false` e `HorarioVolta` nullable): schema com as
  4 colunas e os 10 check-ins legados preservados (9 com `EmbarcouIda = true` e `HorarioIda` preenchido; `EmbarcouVolta = false`).
- Smoke da API: `POST .../checkins/{participanteId}/embarcar/ida` → 200 com os 6 campos; `.../embarcar/volta` → 200 com ida e
  volta preenchidas; repetir a ida (`/embarcar/Ida`) → 200 com o horário preservado; `.../desembarcar/ida` → `embarcouIda=false`
  e volta intacta; `/embarcar/xyz` → 400; jogo inexistente → 404; `GET .../checkins` devolve os 6 campos; `GET /api/painel`
  **não** contém `checkin`. A linha criada no smoke foi removida do banco ao final (voltou aos 10 check-ins originais).
- `predictor/**`, `ListaOficialService` e `CopilotoService` intocados.
- Desvio do design: o gerador do EF escolheu `Embarcou`→`EmbarcouVolta`; a migração foi editada à mão (como o design manda)
  para `Embarcou`→`EmbarcouIda`/`HorarioCheckin`→`HorarioIda` + `AddColumn` das colunas de volta. Os títulos dos veículos usam
  template literal no JSX com o mesmo texto do design.
