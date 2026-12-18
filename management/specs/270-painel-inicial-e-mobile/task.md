<!-- PIPELINE-CONTRACT: Task completion is determined by "**Status:** [x] done" at the end of each "### Task N" section.
     Checkboxes "- [ ]" under "**Validation:**" are human verification guides — the pipeline ignores them completely.
     To mark a task as done, add "**Status:** [x] done". To mark it as pending, use "**Status:** [ ] pending". -->
# Spec 270: Painel inicial, navegação mobile e acabamento visual — Implementation Tasks

## Task Order

Tasks MUST be executed sequentially in numerical order. Each task depends on the completion of all preceding tasks.

## Tasks

### Task 1: SDD — V14 e roadmap

**Objective:** Registrar o valor V14 na vision e a entrada do spec 270 (`painel-inicial-e-mobile`) no roadmap, com o grafo de dependências.
**Requirements Covered:** FR-002 (rastreabilidade), NFR-004
**Design References:** "Design Approach"
**Actions:**
1. `management/vision.md`: adicionar o bloco `V14` com `**Delivered by:** Spec 270 (painel-inicial-e-mobile)`.
2. `management/roadmap.md`: adicionar a linha `| 270 | painel-inicial-e-mobile | created | V14 |` e a entrada do 270 no grafo de dependências.
3. Criar `management/specs/270-painel-inicial-e-mobile/{requirements.md,design.md,task.md}`.
**Validation:**
- [ ] `grep -n "V14" management/vision.md` encontra o bloco.
- [ ] `grep -n "^| 270 | painel-inicial-e-mobile | created | V14 |" management/roadmap.md` encontra a linha.
- [ ] `grep -n "270 (painel-inicial-e-mobile)" management/roadmap.md` encontra a entrada do grafo.
- [ ] `ls management/specs/270-painel-inicial-e-mobile` lista os três arquivos.
**Status:** [x] done

### Task 2: Backend — `GET /api/painel` (DTOs, serviço, controller, DI e testes)

**Objective:** Entregar a leitura agregada do início no backend, determinística e testada, sem tocar em domínio, schema ou endpoints existentes.
**Requirements Covered:** FR-001, NFR-001, NFR-004
**Design References:** "Component: `LogoAdversario.cs`", "Component: `AdversarioService.cs` (modificado)", "Component: `PainelDtos.cs`", "Component: `PainelService.cs`", "Component: `PainelController.cs`", "Component: `Program.cs`", "Component: `PainelServiceTests.cs`"
**Actions:**
1. Criar `backend/src/CaronaAlvinegra.Application/Services/LogoAdversario.cs` (`public static string? DataUrl(Adversario)`) e trocar a expressão de `AdversarioService.ParaResponse` por `LogoAdversario.DataUrl(adversario)` (comportamento idêntico).
2. Criar `backend/src/CaronaAlvinegra.Application/Dtos/PainelDtos.cs` com os records `JogoPainelResponse`, `PainelConvocacaoResponse`, `PainelCheckinResponse`, `PainelCadastrosResponse` e `PainelResponse` exatamente como no design.
3. Criar `backend/src/CaronaAlvinegra.Application/Services/PainelService.cs` com `ObterAsync()` (relógio via `TimeProvider`, `FusoBrasilia = -3h`, futuro por `DateOnly(jogo.Data) >= hojeBrasilia`, ordem `(Data, HorarioSaida, Id)`, `Take(5)`, reuso de `AlocacaoService.ObterResumoAsync` / `ConvocacaoService.ListarAsync` / `CheckinService.ListarAsync`, contagens de cadastros) e `ParaJogo` usando `LogoAdversario.DataUrl(jogo.Adversario)`.
4. Criar `backend/src/CaronaAlvinegra.Api/Controllers/PainelController.cs` (`[Route("api/painel")]`, `[Authorize]`, `[HttpGet]`).
5. `Program.cs`: registrar `builder.Services.AddSingleton<TimeProvider>(TimeProvider.System);` e `builder.Services.AddScoped<PainelService>();`.
6. Criar `backend/tests/CaronaAlvinegra.Domain.Tests/PainelServiceTests.cs` com `RelogioFixo`, `CenarioPainel` e os 14 casos da tabela do design (sem tocar em `TestFakes.cs`).
**Validation:**
- [ ] `dotnet build backend/CaronaAlvinegra.sln` (com as variáveis da Lição L1) com 0 erros e 0 avisos.
- [ ] `dotnet test backend/CaronaAlvinegra.sln` com 0 falhas, incluindo os 14 testes de `PainelServiceTests`.
- [ ] `grep -n "TimeProvider" backend/src/CaronaAlvinegra.Application/Services/PainelService.cs backend/src/CaronaAlvinegra.Api/Program.cs` encontra os dois; `grep -n "DateTime.UtcNow\|DateTime.Now" backend/src/CaronaAlvinegra.Application/Services/PainelService.cs` vazio.
- [ ] `grep -n "api/painel" backend/src/CaronaAlvinegra.Api/Controllers/PainelController.cs` encontra a rota e `grep -n "\[Authorize\]" backend/src/CaronaAlvinegra.Api/Controllers/PainelController.cs` encontra o atributo.
- [ ] `grep -n "LogoAdversario.DataUrl" backend/src/CaronaAlvinegra.Application/Services/PainelService.cs backend/src/CaronaAlvinegra.Application/Services/AdversarioService.cs` encontra os dois usos.
- [ ] `git diff --exit-code backend/src/CaronaAlvinegra.Domain backend/src/CaronaAlvinegra.Infrastructure/Migrations` exit 0.
**Status:** [x] done

### Task 3: Frontend — tipos, client, ícones e tokens

**Objective:** Preparar a base do frontend: contrato tipado do painel, chamada `obterPainel()`, ícones novos e os tokens derivados do design system.
**Requirements Covered:** FR-001 (contrato no cliente), FR-011
**Design References:** "Component: `types/index.ts`", "Component: `api/client.ts`", "Component: `Icone.tsx`", "Component: `index.css` (1. Tokens)"
**Actions:**
1. `frontend/src/types/index.ts`: adicionar `JogoPainel` e `PainelResposta`.
2. `frontend/src/api/client.ts`: adicionar `obterPainel()`.
3. `frontend/src/components/Icone.tsx`: adicionar `inicio`, `mais`, `fechar`, `atualizar` ao union `NomeIcone` e a `CAMINHOS`.
4. `frontend/src/index.css`: adicionar os tokens `--heroi-fundo`, `--heroi-texto`, `--heroi-realce`, `--barra-trilha`, `--barra-marca`, `--esqueleto-1`, `--esqueleto-2`, `--folha-fundo` ao `:root`.
**Validation:**
- [ ] `grep -n "interface PainelResposta\|interface JogoPainel" frontend/src/types/index.ts` encontra os dois.
- [ ] `grep -n "obterPainel" frontend/src/api/client.ts` encontra a função chamando `/api/painel`.
- [ ] `grep -n "'inicio'\|'mais'\|'fechar'\|'atualizar'" frontend/src/components/Icone.tsx` encontra os quatro nomes.
- [ ] `grep -n -- "--heroi-fundo\|--folha-fundo\|--esqueleto-1" frontend/src/index.css` encontra os tokens dentro do `:root`.
- [ ] `cd frontend && npx tsc --noEmit` exit 0.
**Status:** [x] done

### Task 4: Frontend — `SeletorOrdenacao` e `useJogoDaUrl`

**Objective:** Criar os dois componentes reutilizáveis que as tasks seguintes consomem (ordenação mobile e aplicação do `?jogo=`).
**Requirements Covered:** FR-004, FR-008
**Design References:** "Component: `SeletorOrdenacao.tsx`", "Component: `useJogoDaUrl.ts`", "Component: `index.css` (6. `@media 640px` — `.ordenar-mobile`)"
**Actions:**
1. Criar `frontend/src/components/SeletorOrdenacao.tsx` (genérico em `C extends string`, `<select>` + botão de direção `▲`/`▼`, `aria-label` `Ordem crescente`/`Ordem decrescente`).
2. Criar `frontend/src/hooks/useJogoDaUrl.ts` (aplica `?jogo=<id>` uma única vez quando `jogos` chega; ignora id inexistente).
3. `index.css`: adicionar `.ordenar-mobile { display: none; }` na base e as regras de exibição no `@media (max-width: 640px)`.
**Validation:**
- [ ] `ls frontend/src/components/SeletorOrdenacao.tsx frontend/src/hooks/useJogoDaUrl.ts` encontra os dois.
- [ ] `grep -n "useSearchParams" frontend/src/hooks/useJogoDaUrl.ts` encontra o import.
- [ ] `grep -n "aria-label" frontend/src/components/SeletorOrdenacao.tsx` encontra o rótulo do botão de direção.
- [ ] `cd frontend && npx tsc --noEmit` exit 0.
**Status:** [x] done

### Task 5: Frontend — `InicioPage`, painéis e redirecionamentos

**Objective:** Entregar a tela inicial com os seis painéis, a rota `/inicio` e os redirecionamentos de login/raiz.
**Requirements Covered:** FR-002, FR-003, FR-011
**Design References:** "Component: `InicioPage.tsx`", "Component: `PainelCartao.tsx`", "Component: `BarraProgresso.tsx`", "Component: `index.css` (2. Componentes)", "Component: `App.tsx` e `LoginPage.tsx`"
**Actions:**
1. Criar `frontend/src/components/PainelCartao.tsx` e `frontend/src/components/BarraProgresso.tsx` (com `role="progressbar"` e `aria-valuenow/min/max/label`).
2. Criar `frontend/src/pages/InicioPage.tsx` com estado/efeito (`painel`, `carregando`, `erro`, `carregar` com `useCallback` + `useEffect`), `CabecalhoPagina` + botão `Atualizar`, esqueleto (`.esqueleto`), `.erro` e os seis painéis do FR-003 com os textos literais, os links `?jogo=<id>` e as contagens de Cadastros dentro de `<div className="kpis">` com 4 `<Link className="kpi">`.
3. `App.tsx`: `<Route path="/" element={<Navigate to="/inicio" replace />} />` e `<Route path="/inicio" element={<InicioPage />} />`.
4. `LoginPage.tsx`: redirecionar para `/inicio` (com token e após o login).
5. `index.css`: adicionar o bloco `/* ---------- Início / painéis ---------- */` (`.painel-grid`, `.painel-cartao`, `.painel-topo`, `.kpi*`, `.barra*`, `.heroi*`, `.selo-contagem`, `.botao-link`, `.estado-vazio`, `.esqueleto`, `@keyframes brilhar`, `.lista-proximos`).
**Validation:**
- [ ] `grep -n "'/inicio'" frontend/src/App.tsx frontend/src/pages/LoginPage.tsx` encontra a rota e os dois redirecionamentos.
- [ ] `grep -n "obterPainel()" frontend/src/pages/InicioPage.tsx` encontra exatamente uma chamada de dados.
- [ ] `grep -n "role=\"progressbar\"" frontend/src/components/BarraProgresso.tsx` encontra o papel ARIA.
- [ ] `grep -rn "style={{" frontend/src --include=*.tsx` lista apenas `BarraProgresso.tsx` e o `transform` de `AlocacaoPage.tsx`.
- [ ] `cd frontend && npx tsc --noEmit && npm run build` exit 0.
**Status:** [x] done

### Task 6: Frontend — `?jogo=<id>` em Alocação, Lista, Pagamentos e Dia do jogo

**Objective:** Fazer os atalhos do painel abrirem a tela de destino já com o jogo selecionado.
**Requirements Covered:** FR-004
**Design References:** "Component: `useJogoDaUrl.ts`" (tabela de aplicação por tela)
**Actions:**
1. `AlocacaoPage.tsx`: `useJogoDaUrl(jogos, jogoId, setJogoId)`.
2. `PagamentosPage.tsx`: `useJogoDaUrl(jogos, jogoId, setJogoId)`.
3. `ListaPage.tsx`: `useJogoDaUrl(jogos, jogoId, setJogoId)` (sem gerar a lista).
4. `DiaDoJogoPage.tsx`: `useSearchParams`; o efeito do valor salvo passa a retornar quando `params.get('jogo')` existe; `useJogoDaUrl(jogos, jogoId, selecionarJogo)` (que persiste no `localStorage`).
**Validation:**
- [ ] `grep -n "useJogoDaUrl" frontend/src/pages/{AlocacaoPage,ListaPage,PagamentosPage,DiaDoJogoPage}.tsx` encontra as quatro chamadas.
- [ ] `grep -n "params.get('jogo')" frontend/src/pages/DiaDoJogoPage.tsx` encontra a guarda de precedência.
- [ ] `cd frontend && npx tsc --noEmit && npm run build` exit 0.
- [ ] Manual: com `?jogo=<id>` válido, cada tela seleciona o jogo; com id inválido, nenhuma mensagem de erro aparece.
**Status:** [x] done

### Task 7: Frontend — navegação (barra inferior, folha `Mais` e menu `Cadastros`)

**Objective:** Trocar a faixa de links com rolagem horizontal do celular pela barra inferior + folha e agrupar os cadastros no desktop.
**Requirements Covered:** FR-005, FR-006, NFR-003
**Design References:** "Component: `lib/navegacao.ts`", "Component: `BarraInferior.tsx`", "Component: `FolhaMais.tsx`", "Component: `Layout.tsx`", "Component: `index.css` (3. Navegação e 5. `@media 820px`)"
**Actions:**
1. Criar `frontend/src/lib/navegacao.ts` com `ItemNav`, `NAVEGACAO_PRINCIPAL` (6 itens, na ordem do FR-006), `CADASTROS` (4), `ABAS_MOBILE` e `DESTINOS_MAIS` (6, na ordem do FR-005).
2. Criar `frontend/src/components/BarraInferior.tsx` (um `NavLink` por item de `ABAS_MOBILE` + botão `Mais` com `className` `aba ativa` quando `rotaSecundaria`, `aria-haspopup="dialog"`, `aria-expanded={aberta}`, `ref={refMais}`).
3. Criar `frontend/src/components/FolhaMais.tsx` (fundo clicável, `role="dialog"`, `aria-modal="true"`, `aria-label="Mais opções"`, botão `Fechar` com foco inicial, `Esc` fecha, itens de `DESTINOS_MAIS` com 48px, fecha ao navegar).
4. `Layout.tsx`: usar `NAVEGACAO_PRINCIPAL` e `CADASTROS` de `lib/navegacao`; `<details className="menu-cadastros">` com `<summary className={cadastroAtivo ? 'ativo' : undefined}>`; estado `maisAberto`, `refMais`, `useLocation`, foco de volta ao botão `Mais`, fechar o `<details>` ao navegar.
5. `index.css`: bloco `/* ---------- Barra inferior / folha ---------- */` (`.barra-inferior`, `.aba`, `.folha-*`, `.menu-cadastros*`), com `display: none` na base e o `@media (max-width: 820px)` do design (barra, folha, `nav` do topo oculta, `padding-bottom` do `.conteudo`).
**Validation:**
- [ ] `ls frontend/src/lib/navegacao.ts frontend/src/components/BarraInferior.tsx frontend/src/components/FolhaMais.tsx` encontra os três.
- [ ] `grep -n "ABAS_MOBILE\|DESTINOS_MAIS" frontend/src/lib/navegacao.ts frontend/src/components/BarraInferior.tsx frontend/src/components/FolhaMais.tsx` mostra o consumo pelos componentes.
- [ ] `grep -n "barra-inferior" frontend/src/components/BarraInferior.tsx frontend/src/index.css` encontra a classe nos dois.
- [ ] `grep -n "aria-modal\|aria-haspopup" frontend/src/components/FolhaMais.tsx frontend/src/components/BarraInferior.tsx` encontra os atributos.
- [ ] `grep -n "menu-cadastros" frontend/src/components/Layout.tsx` encontra o `<details>`.
- [ ] `grep -n "rotaSecundaria" frontend/src/components/BarraInferior.tsx` encontra a classe `ativa` da aba `Mais`.
- [ ] `grep -n "display: none" frontend/src/index.css` inclui `.topo nav` dentro do `@media (max-width: 820px)`.
- [ ] `cd frontend && npx tsc --noEmit && npm run build` exit 0.
- [ ] Manual: em 360px, as 5 abas aparecem com ≥ 48px; `Mais` abre a folha; `Esc` e o fundo fecham; o foco volta ao botão.
**Status:** [x] done

### Task 8: Frontend — alvos de toque, overflow e tabelas em cartões

**Objective:** Tornar as listas utilizáveis no celular: alvos ≥ 44px, sem rolagem horizontal, tabelas em cartões ≤ 640px com ordenação por seletor.
**Requirements Covered:** FR-007, FR-008, NFR-002, NFR-003
**Design References:** "Component: `index.css` (4. `.tabela-rolavel` base, 5. `@media 820px`, 6. `@media 640px`, 7. ajustes base)", "Component: tabelas — mapa de `data-label`"
**Actions:**
1. `index.css`: mover `.tabela-rolavel { overflow-x: auto }` para a base; aplicar as regras de alvos ≥ 44px do `@media (max-width: 820px)` e o bloco de cartões do `@media (max-width: 640px)`; `input[type='checkbox']` 20px; `.pessoa` sem `touch-action: none`; `.quadro` com `minmax(min(100%, 250px), 1fr)`; `overflow-wrap: anywhere` em `.embarque-nome`, `.cartao p` e `.lista`; remover `overflow-x: auto` de `.lista`.
2. Adicionar `data-label` em cada `<td>` de dado das cinco tabelas conforme o mapa do design e a classe `td-acoes` nas células de ações; não rotular as células de vazio.
3. `JogoParticipantesPage.tsx`: envolver o checkbox em `<label className="toque-44">` e remover o `style={{ marginLeft: '0.4rem' }}`; `index.css`: acrescentar `margin-left: 0.4rem;` à regra `.selo-parcial` do bloco base.
4. `GruposPage.tsx` e `ParticipantesPage.tsx`: renderizar `<SeletorOrdenacao>` antes do `TabelaRolavel`, com os campos do hook.
**Validation:**
- [ ] `grep -c "data-label" frontend/src/pages/{GruposPage,ParticipantesPage,JogosPage,PagamentosPage,JogoParticipantesPage}.tsx` ≥ 1 em cada.
- [ ] `grep -n "touch-action: none" frontend/src/index.css` vazio; `grep -n "touch-action: manipulation" frontend/src/index.css` encontra `.pessoa`.
- [ ] `grep -n "@media (max-width: 640px)" frontend/src/index.css` encontra o bloco com `.tabela-rolavel td[data-label]::before`.
- [ ] `grep -n "SeletorOrdenacao" frontend/src/pages/GruposPage.tsx frontend/src/pages/ParticipantesPage.tsx` encontra os dois usos.
- [ ] `grep -rn "style={{" frontend/src --include=*.tsx` não lista nenhum `marginLeft`.
- [ ] `grep -n "margin-left: 0.4rem" frontend/src/index.css` encontra a margem em `.selo-parcial`.
- [ ] `cd frontend && npx tsc --noEmit && npm run build` exit 0.
- [ ] Manual em 360px: nenhuma tela do escopo tem rolagem horizontal (`scrollWidth === clientWidth`).
**Status:** [x] done

### Task 9: Frontend — arrasto por toque na Alocação

**Objective:** Permitir arrastar pessoas pelo toque sem bloquear a rolagem da página.
**Requirements Covered:** FR-009
**Design References:** "Component: `AlocacaoPage.tsx`"
**Actions:**
1. `AlocacaoPage.tsx`: trocar `PointerSensor` por `MouseSensor` (`distance: 6`) + `TouchSensor` (`delay: 250`, `tolerance: 10`), mantendo `KeyboardSensor`.
2. `PessoaArrastavel`: ganha a prop `nome: string`, renderiza `<span className="pessoa-nome">{nome}</span>` antes de `{children}` e as 3 chamadas existentes (van, spin e "Em espera") passam `nome={rotuloDoParticipante(participanteId)}`, deixando os selos `.selo-rota`/`.marca` em `children`.
3. `index.css`: `.pessoa-nome` com `min-width: 0; overflow: hidden; text-overflow: ellipsis; white-space: nowrap;`.
**Validation:**
- [ ] `grep -n "PointerSensor" frontend/src/pages/AlocacaoPage.tsx` vazio; `grep -n "MouseSensor\|TouchSensor" frontend/src/pages/AlocacaoPage.tsx` encontra os dois.
- [ ] `grep -n "delay: 250\|tolerance: 10" frontend/src/pages/AlocacaoPage.tsx` encontra a restrição do `TouchSensor`.
- [ ] `grep -n "pessoa-nome" frontend/src/pages/AlocacaoPage.tsx frontend/src/index.css` encontra o span e a regra.
- [ ] `cd frontend && npx tsc --noEmit && npm run build` exit 0.
- [ ] Manual em 360px: rolar a tela com o dedo sobre uma pessoa rola a página; segurar 250 ms inicia o arrasto.
**Status:** [x] done

### Task 10: Frontend — chat Biriba no celular

**Objective:** Dar fundo clicável, botão de fechar, tela cheia e `Esc` ao chat no celular, sem tocar nas chamadas de API.
**Requirements Covered:** FR-010, NFR-003
**Design References:** "Component: `ChatBiriba.tsx`", "Component: `index.css` (6. `@media 640px` — chat)"
**Actions:**
1. `ChatBiriba.tsx`: inserir `{aberto && <button type="button" className="chat-fundo" aria-label="Fechar Biriba" onClick={() => setAberto(false)} />}` antes do `<aside className="chat-biriba">`; acrescentar `ref={refFechar}` ao botão `Fechar` **já existente** no `.chat-biriba-topo` e focá-lo quando o chat abre em `≤ 640px` (`window.matchMedia('(max-width: 640px)').matches`); `Esc` fecha; ao fechar, focar `.biriba-fab`.
2. `index.css`: `.chat-fundo` (`display: none` na base; no `@media (max-width: 640px)` em tela cheia) e `.chat-biriba { width: 100vw; max-width: 100vw; border-radius: 0; }` + `padding-bottom` do composer com `env(safe-area-inset-bottom)`.
3. `index.css`: `.biriba-fab { bottom: calc(4.75rem + env(safe-area-inset-bottom)); right: 1rem; }` dentro do `@media (max-width: 820px)`.
**Validation:**
- [ ] `grep -n "chat-fundo" frontend/src/components/ChatBiriba.tsx frontend/src/index.css` encontra os dois.
- [ ] `grep -n "Escape" frontend/src/components/ChatBiriba.tsx` encontra o listener.
- [ ] `grep -n "100vw" frontend/src/index.css` encontra a regra do chat em `≤ 640px`.
- [ ] `grep -n "biriba-fab" frontend/src/index.css` encontra o `bottom` com `env(safe-area-inset-bottom)` no `@media (max-width: 820px)`.
- [ ] `cd frontend && npx tsc --noEmit && npm run build` exit 0.
- [ ] Manual em 360px: o chat ocupa a tela; o fundo e o botão fecham; `Esc` fecha e o foco volta ao FAB; o FAB não cobre a barra inferior.
**Status:** [x] done

### Task 11: Validação final

**Objective:** Confirmar que o build, os testes, o budget de CSS, as verificações do design e a ausência de regressões estão verdes.
**Requirements Covered:** NFR-001, NFR-002, NFR-003, NFR-004
**Design References:** "Testing Strategy"
**Actions:**
1. Rodar as verificações 1–16 da tabela do design.
2. Rodar o checklist manual (360×640 e 768×1024).
3. Conferir `git status --short` contra o "File / Module Layout".
**Validation:**
- [ ] `dotnet build` e `dotnet test` verdes (0 erros / 0 falhas).
- [ ] `npx tsc --noEmit` e `npm run build` verdes.
- [ ] `gzip -c frontend/dist/assets/*.css | wc -c` ≤ 6144 e `wc -c` ≤ 26624.
- [ ] `git diff --exit-code frontend/package.json backend/src/CaronaAlvinegra.Domain backend/src/CaronaAlvinegra.Infrastructure/Migrations frontend/public` exit 0.
- [ ] `grep -n "V14\|painel-inicial-e-mobile" management/vision.md management/roadmap.md` encontra tudo.
- [ ] Checklist manual do design 100% marcado.
**Status:** [x] done
