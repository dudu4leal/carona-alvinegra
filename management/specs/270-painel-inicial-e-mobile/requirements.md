---
name: painel-inicial-e-mobile
status: implemented
references: V14
---

# Spec 270: Painel inicial, navegação mobile e acabamento visual

## Value Delivery

> **V14: Início operacional e uso confortável no celular**
>
> O sistema abre num **painel de operação** (`/inicio`), não no cadastro de grupos: o Jones vê numa
> chamada só (`GET /api/painel`) o próximo jogo (com contagem regressiva e destaque no dia do jogo),
> a ocupação por rota, os pagamentos, o check-in, os próximos jogos e as contagens de cadastros —
> cada painel com atalho para a tela correspondente já com o jogo selecionado (`?jogo=<id>`).
> No celular, a navegação vira **barra inferior fixa** (Início, Jogos, Alocação, Pagamentos e um
> `Mais` em folha), os alvos de toque passam a ≥ 44px, as tabelas viram **cartões** com ordenação por
> seletor, o arrasto da alocação ganha sensor de toque sem bloquear a rolagem, o chat Biriba vira
> tela cheia com fundo clicável e o acabamento visual é refinado sobre a identidade alvinegra clara.

**Problema:** hoje o login cai em `/grupos` (um cadastro), o Jones precisa caçar o jogo em selects
para descobrir a situação da operação; no celular os links do topo rolam de lado com alvos de ~30px,
as tabelas só rolam na horizontal, o `touch-action: none` da alocação atrapalha a rolagem, o checkbox
de convocação tem 18px e o chat lateral cobre a tela sem fundo nem fechamento por toque.

**Escopo:** endpoint novo `GET /api/painel` (+ DTOs, serviço, controller, DI e testes xUnit), rota e
página `/inicio` com painéis, navegação mobile (barra inferior + folha `Mais`), menu `Cadastros` no
topo desktop, `?jogo=<id>` em quatro telas, folha de estilo (tokens, componentes visuais, breakpoints
820/640, tabelas em cartões, alvos de toque), sensores de arrasto por toque, ajustes do chat Biriba e
ícones novos. **Sem** alteração do `Alocador`, das regras 12/15/6, do schema, das migrations, do
`sw.js` e de qualquer contrato de endpoint existente.

## Supersessions

| Spec | Regra substituída |
|---|---|
| 150 (design-system-ui) | FR-002 (navegação): no celular a faixa de links com rolagem horizontal sai e entra a **barra inferior + folha `Mais`**; no desktop os cadastros ficam no menu `Cadastros` (`<details>`). FR-005: as tabelas passam a virar **cartões** em ≤ 640px (a rolagem horizontal continua valendo entre 641px e 820px). NFR: o limite de CSS passa a ser **≤ 26 KiB (26.624 bytes) minificado / ≤ 6 KiB (6.144 bytes) gzip** (o limite anterior de 15 kB cru já estava excedido; a base antes deste spec tinha 17,47 kB / 4,38 kB gzip e o CSS exigido pelo design soma ~8,5 kB minificado — ver NFR-002). |
| 130 (listas-ordenacao-e-edicao) | a ordenação no celular ganha também o `SeletorOrdenacao` (`<select>` + botão de direção); o `CabecalhoOrdenavel` no `thead` continua valendo no desktop. |
| 90 (frontend-react) | a rota inicial deixa de ser `/grupos` e passa a ser `/inicio`. |

## Dependencies

| Spec | O que este spec usa | Onde aparece |
|---|---|---|
| 40 (crud-participantes-grupos) | `IParticipanteRepository.GetAllAsync`, `IGrupoRepository.GetAllAsync` | `cadastros.participantes`, `cadastros.grupos` |
| 50 (gestao-jogos) | `IJogoRepository.GetAllAsync` (com `Include` de `Competicao`/`Adversario`), `Jogo.Data`, `Jogo.HorarioSaida`, `Jogo.PontoEmbarque` | seleção/ordenação do próximo jogo |
| 60 (marcacao-pagamento) | `Pagamento.Pago` (exposto em `ConvocadoResponse.Pago`) | `convocacao.pagos`, `convocacao.naoPagos` |
| 70 (algoritmo-alocacao), 120 (alocacao-manual) | `AlocacaoService.ObterResumoAsync` e `RotaResumoResponse` | `rotas` (a regra 12/15/6 **não** é reimplementada) |
| 140 (convocacao-jogo) | `ConvocacaoService.ListarAsync` e `ConvocadoResponse` | `convocacao.total` e o denominador de `checkin.total` |
| 211 (checkin-embarque) | `CheckinService.ListarAsync` e `CheckinResponse` | `checkin.embarcados` |
| 220 (adversarios-competicoes), 250 (logo-adversario) | `Jogo.Competicao`, `Jogo.Adversario`, `Adversario.Logo` + `Adversario.LogoContentType` | `competicaoCodigo`, `adversarioNome`, `adversarioLogo` |
| 90 (frontend-react), 150 (design-system-ui), 130 (listas-ordenacao-e-edicao) | `Layout`, `CabecalhoPagina`, `TabelaRolavel`, `useOrdenacao`, `CabecalhoOrdenavel`, `index.css` | navegação, estilo e ordenação (partes supersededas) |
| 190 (chat-biriba), 200 (biriba-avancado) | `ChatBiriba` montado na `AlocacaoPage` | fundo clicável, `Esc`, tela cheia em `≤ 640px` |
| 212 (pwa-offline) | `public/sw.js` | **não** é alterado: o painel não introduz cache próprio |
| 260 (deploy-railway) | Dockerfiles, `nginx.conf`, `railway.json` | **não** são alterados; o endpoint novo viaja no mesmo serviço `carona-backend` |

## Functional Requirements

### FR-001: `GET /api/painel` — leitura agregada do início

- [ ] Existe `PainelController` em `api/painel` com `[Authorize]`; `GET /api/painel` responde `200` com o
      JSON `PainelResponse` em **camelCase** (serialização padrão do ASP.NET Core).
- [ ] O contrato tem exatamente estes campos (todos presentes, mesmo quando vazios):
  - `agoraUtc` (ISO UTC), `hojeBrasilia` (`yyyy-MM-dd`), `ehDiaDoJogo` (bool),
    `diasAteProximoJogo` (int ou `null`);
  - `proximoJogo` (objeto ou `null`) e `proximosJogos` (array, **até 5**, na mesma ordem, incluindo o próximo);
  - objeto de jogo: `id`, `competicaoId`, `competicaoNome`, `competicaoCodigo`, `adversarioId`,
    `adversarioNome`, `adversarioLogo` (string ou `null`), `data`, `horarioSaida`, `pontoEmbarque`;
  - `jogosFuturos` (int);
  - `rotas`: lista de `RotaResumoResponse` do próximo jogo (contrato dos Specs 70/120 **inalterado**:
    `rota`, `confirmados`, `pendentes`, `capacidadeVan`, `ocupacaoMinimaVan`, `capacidadeSpin`,
    `vanPossivel`, `faltamParaVan`, `mensagem`);
  - `convocacao`: `{ total, pagos, naoPagos }`;
  - `checkin`: `{ embarcados, total }`;
  - `cadastros`: `{ participantes, grupos, adversarios, competicoes }`.
- [ ] Regra de "jogo futuro" (determinística, sem depender do fuso do servidor — Lição L4):
  `hojeBrasilia = DateOnly(agoraUtc − 3h)`; um jogo é **futuro** se `DateOnly(jogo.Data) >= hojeBrasilia`.
  O jogo **de hoje continua sendo o próximo** mesmo depois de o horário de saída ter passado.
- [ ] `proximoJogo` = primeiro dos jogos futuros ordenado por `(Data, HorarioSaida, Id)`; `null` se não houver.
- [ ] `diasAteProximoJogo` = `DateOnly(proximoJogo.Data) − hojeBrasilia` em dias; `null` sem próximo jogo.
      `ehDiaDoJogo` = `diasAteProximoJogo == 0`.
- [ ] `jogosFuturos` = quantidade total de jogos futuros; `proximosJogos` = os 5 primeiros futuros.
- [ ] `rotas` = resultado de `AlocacaoService.ObterResumoAsync(proximoJogo.Id)`; `[]` quando não há convocados.
- [ ] `convocacao` = a partir de `ConvocacaoService.ListarAsync(proximoJogo.Id)`: `total` = convocados,
      `pagos` = convocados com `pago == true`, `naoPagos = total − pagos`.
- [ ] `checkin` = a partir de `CheckinService.ListarAsync(proximoJogo.Id)`: `embarcados` = check-ins com
      `embarcou == true`, `total = convocacao.total`.
- [ ] `adversarioLogo` é a **data URL** do logo do adversário (Spec 250):
      `data:{Adversario.LogoContentType};base64,{Convert.ToBase64String(Adversario.Logo)}`, ou `null` quando
      `Adversario.Logo` **ou** `Adversario.LogoContentType` for `null` — exatamente o mesmo formato de
      `AdversarioResponse.Logo`. A conversão vive em **um** helper (`LogoAdversario.DataUrl`, ver design),
      consumido por `AdversarioService` e `PainelService` (não duplicar a expressão).
- [ ] Sem próximo jogo: `proximoJogo: null`, `ehDiaDoJogo: false`, `diasAteProximoJogo: null`,
      `jogosFuturos: 0`, `proximosJogos: []`, `rotas: []`, `convocacao {0,0,0}`, `checkin {0,0}`;
      `cadastros` continua preenchido com as contagens reais.
- [ ] O relógio é injetado (`TimeProvider`): `TimeProvider.System` registrado no DI e usado pelo
      `PainelService`; **nenhum** `DateTime.UtcNow`/`DateTime.Now` dentro do `PainelService`.
- [ ] O endpoint é **somente leitura**: nenhuma escrita, nenhum `SaveChanges`, nenhuma migração e nenhuma
      alteração em endpoint existente.

### FR-002: rota `/inicio` e redirecionamentos

- [ ] Existe a rota protegida `/inicio` renderizando `InicioPage` (mesmo `ProtectedRoute` das demais).
- [ ] `/` redireciona para `/inicio` (hoje redireciona para `/grupos`).
- [ ] `LoginPage` redireciona para `/inicio` tanto no envio do formulário quanto quando já existe token.
- [ ] `InicioPage` faz **uma única** chamada de dados: `GET /api/painel` (`obterPainel()` em `api/client.ts`).
- [ ] Botão `Atualizar` no cabeçalho da página refaz a chamada (e mostra o estado de carregamento).
- [ ] Estados da página: carregando (esqueleto `.esqueleto`), erro (`.erro` com `apiErrorMessage`) e
      vazio (sem próximo jogo — ver FR-003).

### FR-003: painéis do início

- [ ] A página renderiza, num grid responsivo (`.painel-grid`), os painéis abaixo, sempre nesta ordem:
  - [ ] **Próximo jogo (heroi)**: medalhão do adversário (logo ou iniciais), `Botafogo × {adversarioNome}`,
        chip `{competicaoCodigo}` + `{competicaoNome}`, data `dd/mm` com dia da semana em pt-BR,
        `Saída HH:mm`, ponto de embarque e selo de contagem regressiva (`Hoje` quando `ehDiaDoJogo`,
        `Amanhã` quando `diasAteProximoJogo == 1`, `Em N dias` quando ≥ 2). Ações (links, não botões):
        `Alocação` → `/alocacao?jogo={id}`, `Lista oficial` → `/lista?jogo={id}`,
        `Dia do jogo` → `/dia-do-jogo?jogo={id}` (destacado quando `ehDiaDoJogo`),
        `Convocação` → `/jogos/{id}/participantes`. Sem próximo jogo: `.estado-vazio` com o texto
        `Nenhum jogo futuro cadastrado.` e o link `Ver jogos` → `/jogos`.
  - [ ] **Ocupação por rota**: um bloco por item de `rotas` na ordem recebida, com nome da rota,
        `confirmados` de `capacidadeVan`, `.barra` de progresso com **marca em `ocupacaoMinimaVan` (12)**,
        selo `Van possível` quando `vanPossivel` ou `Faltam {faltamParaVan}` quando falso,
        `pendentes` e a `mensagem` vindos do backend, e o link `Abrir alocação` →
        `/alocacao?jogo={id}`. Com `rotas` vazio: `.estado-vazio` `Nenhum convocado neste jogo ainda.`
        e o link `Convocar` → `/jogos/{id}/participantes`.
  - [ ] **Pagamentos**: `pagos` de `total` convocados, `.barra`, `naoPagos` e o link `Abrir pagamentos` →
        `/pagamentos?jogo={id}`. Sem convocados: `.estado-vazio` `Nenhum convocado neste jogo ainda.`.
  - [ ] **Check-in**: `embarcados` de `total` convocados, `.barra` e o link `Abrir dia do jogo` →
        `/dia-do-jogo?jogo={id}`. Quando `ehDiaDoJogo` é falso, o painel mostra o texto auxiliar
        `O check-in começa no dia do jogo.` mantendo os números.
  - [ ] **Próximos jogos**: lista de `proximosJogos` (até 5) com data `dd/mm`, `horarioSaida`, medalhão,
        `adversarioNome` e `competicaoCodigo`; cada item navega para `/alocacao?jogo={id}`; o rodapé mostra
        `{jogosFuturos} jogos futuros` (e `… e mais {jogosFuturos − 5}` quando `jogosFuturos > 5`).
        Lista vazia → `.estado-vazio` `Nenhum jogo futuro cadastrado.`.
  - [ ] **Cadastros**: as quatro contagens (`participantes`, `grupos`, `adversarios`, `competicoes`) como
        `.kpi` numerados, cada um linkando para `/participantes`, `/grupos`, `/adversarios` e `/competicoes`.
- [ ] Os painéis não fazem nenhuma chamada própria: todos os números vêm do objeto de `GET /api/painel`.
- [ ] Nenhum painel executa escrita (ações são links de navegação).

### FR-004: `?jogo=<id>` nas telas de jogo

- [ ] `AlocacaoPage`, `ListaPage`, `PagamentosPage` e `DiaDoJogoPage` leem o parâmetro de consulta
      `?jogo=<id>` na montagem e, se o id existir na lista de jogos carregada, selecionam esse jogo
      (mesmo efeito de escolher no `<select>` da tela, disparando o carregamento que já existe).
- [ ] `DiaDoJogoPage`: `?jogo=` tem precedência sobre o valor salvo em `localStorage`
      (`carona.diaDoJogo.jogoId`) e passa a ser o valor salvo.
- [ ] `ListaPage`: `?jogo=` apenas seleciona o jogo; a geração continua dependendo do clique em `Gerar lista`.
- [ ] `?jogo=` com valor inválido/inexistente (ou jogo excluído) é **ignorado**: a tela mantém o
      comportamento atual e não mostra erro.

### FR-005: barra de navegação inferior no celular

- [ ] Em `≤ 820px` o `.topo` mostra a marca e o botão `Sair`; a `nav` do topo fica **oculta**
      (os destinos vivem na barra inferior e na folha `Mais`).
- [ ] Existe `.barra-inferior` fixa no rodapé (`position: fixed`, `z-index: 40`), com
      `padding-bottom: env(safe-area-inset-bottom)`, contendo **5 abas** com ícone + rótulo, cada uma com
      altura ≥ 48px: `Início` (`/inicio`), `Jogos` (`/jogos`), `Alocação` (`/alocacao`),
      `Pagamentos` (`/pagamentos`) e `Mais` (botão, não link).
- [ ] A aba ativa usa `aria-current="page"` (via `NavLink`) e é visualmente distinta (`.aba.ativa`).
- [ ] A aba `Mais` recebe a classe `ativa` (sem `aria-current`) quando a rota atual é um dos 6 destinos
      secundários — `location.pathname` igual a `/grupos`, `/participantes`, `/lista`, `/dia-do-jogo`,
      `/adversarios` ou `/competicoes` (comparação por igualdade, não por prefixo).
- [ ] A `.barra-inferior` é sempre renderizada (o CSS a oculta em `≥ 821px`); a `.folha-fundo` e a
      `.folha-mais` só são renderizadas quando a folha está aberta.
- [ ] A aba `Mais` tem `aria-haspopup="dialog"` e `aria-expanded` refletindo o estado; abre a
      **folha `Mais`** (`.folha-mais`) com os 6 destinos: `Grupos` (`/grupos`), `Participantes`
      (`/participantes`), `Lista oficial` (`/lista`), `Dia do jogo` (`/dia-do-jogo`),
      `Adversários` (`/adversarios`), `Competições` (`/competicoes`) — cada item com altura ≥ 48px.
- [ ] A folha tem `role="dialog"`, `aria-modal="true"`, `aria-label="Mais opções"`, um botão `Fechar`
      (≥ 44px) e um fundo clicável (`.folha-fundo`); fecha ao clicar no fundo, ao clicar em `Fechar`,
      com `Esc` e ao navegar para qualquer destino.
- [ ] Ao abrir a folha, o foco vai para o botão `Fechar`; ao fechar, o foco volta para a aba `Mais`.
- [ ] Em `≤ 820px` o `.conteudo` recebe `padding-bottom` suficiente
      (`calc(5.5rem + env(safe-area-inset-bottom))`) para a barra não cobrir conteúdo.
- [ ] Em `≥ 821px` a `.barra-inferior` e a folha ficam ocultas (desktop usa o topo).

### FR-006: cabeçalho desktop com menu `Cadastros`

- [ ] Em `≥ 821px` a `nav` do topo mostra, nesta ordem: `Início`, `Jogos`, `Alocação`, `Pagamentos`,
      `Lista oficial`, `Dia do jogo` e um `<details class="menu-cadastros">` com
      `<summary>Cadastros</summary>`.
- [ ] O menu `Cadastros` contém os links `Grupos`, `Participantes`, `Adversários` e `Competições`,
      todos com ícone, abertos por clique (elemento nativo `<details>`, sem JS adicional).
- [ ] O `<summary>` recebe a classe `ativo` quando `location.pathname` é exatamente `/grupos`,
      `/participantes`, `/adversarios` ou `/competicoes`.
- [ ] O `<details>` fecha ao clicar novamente no `<summary>` e ao clicar em qualquer link do menu (o
      `onClick` do link remove o atributo `open` do `<details>`). Clicar fora **não** fecha
      (comportamento nativo do `<details>`; nenhum listener global é adicionado).
- [ ] O botão `Sair` permanece à direita, com ícone.

### FR-007: alvos de toque e overflow

- [ ] Em `≤ 820px`, todo controle interativo (botões, inputs, selects, abas, itens da folha, botões
      compactos de tabela `.acoes.compactas button`/`td .acoes button`) tem altura ≥ 44px
      (`min-height: 44px`) e área clicável confortável.
- [ ] O checkbox de convocação (`JogoParticipantesPage`) passa a 20px de caixa dentro de um rótulo
      `.toque-44` com área clicável ≥ 44px (o `aria-label` atual é preservado).
- [ ] `.tabela-rolavel { overflow-x: auto }` vale em **qualquer** largura (hoje só existe dentro do
      `@media (max-width: 820px)`, deixando a faixa 821–1180px sem rolagem).
- [ ] Textos longos quebram em vez de estourar: `overflow-wrap: anywhere` em `.embarque-nome`,
      nas listas de nomes de `JogoVansPage` (`.cartao`), em `.lista` (`pre` da lista oficial) e em `.pessoa`.
- [ ] Em viewport de 360px de largura, nenhuma tela listada no escopo (início, jogos, alocação,
      pagamentos, lista, dia do jogo, grupos, participantes, adversários, competições, convocação)
      produz rolagem horizontal da página (`document.documentElement.scrollWidth <= 360`).

### FR-008: tabelas em cartões no celular

- [ ] Todo `<td>` de dado (não-ações) das tabelas de `GruposPage`, `ParticipantesPage`, `JogosPage`,
      `PagamentosPage` e `JogoParticipantesPage` tem `data-label` igual ao texto da coluna
      (`Nome`, `Rota`, `Participantes`, `WhatsApp`, `Grupo`, `Código`, `Adversário`, `Data`, `Saída`,
      `Embarque`, `Participante`, `Status`, `Vai`, `Pago`).
- [ ] Em `≤ 640px`: o `thead` fica **visualmente oculto** (técnica *visually hidden*, não `display: none`,
      para preservar os cabeçalhos no leitor de tela); `table`/`tbody`/`tr`/`td` viram blocos; cada `<tr>`
      é um cartão (borda, raio, sombra); cada `td[data-label]` mostra o rótulo via `::before`; a célula de
      ações (`.td-acoes`) vira uma linha de botões ≥ 44px; `td.vazio` (vazio/`colSpan`) não mostra rótulo.
- [ ] Existe o componente `SeletorOrdenacao` (`<label>Ordenar por <select>` + botão de direção `▲`/`▼`,
      ambos ≥ 44px), visível **apenas** em `≤ 640px`, usado em `GruposPage` e `ParticipantesPage` com o
      mesmo `useOrdenacao` da tabela.
- [ ] A ordenação escolhida no seletor reflete na lista e mantém o mesmo estado do `CabecalhoOrdenavel`
      (trocar o campo no seletor atualiza a seta do `thead` no desktop e vice-versa).
- [ ] Em `≥ 641px` o `SeletorOrdenacao` fica oculto e a tabela se comporta como hoje (rolagem horizontal
      entre 641px e 820px; tabela normal acima disso).

### FR-009: alocação por toque no celular

- [ ] O `DndContext` de `AlocacaoPage` passa a usar `MouseSensor` (`activationConstraint: { distance: 6 }`),
      `TouchSensor` (`activationConstraint: { delay: 250, tolerance: 10 }`) e `KeyboardSensor`;
      `PointerSensor` deixa de ser usado.
- [ ] `.pessoa` deixa de ter `touch-action: none` e passa a `touch-action: manipulation`: rolar a tela com
      o dedo sobre uma pessoa **não** inicia arrasto; segurar 250 ms inicia o arrasto.
- [ ] `.quadro` usa `repeat(auto-fit, minmax(min(100%, 250px), 1fr))`; `.pessoa` tem `min-width: 0` e o
      texto do nome truncável (não estoura a coluna em 360px).
- [ ] O `<select>` `Mover grupo inteiro…` e o `<select>` de responsável da van continuam funcionando e
      têm altura ≥ 44px em `≤ 820px`.

### FR-010: chat Biriba no celular

- [ ] Em `≤ 640px` o `.chat-biriba` ocupa a tela (`width: 100vw`, `border-radius: 0`), com:
      fundo clicável (`.chat-fundo`) que fecha o chat, botão `Fechar` (≥ 44px) no topo e o composer
      respeitando `env(safe-area-inset-bottom)`.
- [ ] Com o chat aberto, `Esc` fecha; ao fechar, o foco volta para o `.biriba-fab`.
- [ ] Em `≤ 820px` o `.biriba-fab` fica acima da barra inferior:
      `bottom: calc(4.75rem + env(safe-area-inset-bottom))` e `right: 1rem`.

### FR-011: acabamento visual (identidade alvinegra clara mantida)

- [ ] Novos tokens derivados em `:root` (nenhuma cor crua fora do bloco de tokens):
      `--heroi-fundo`, `--heroi-texto`, `--heroi-realce`, `--barra-trilha`, `--barra-marca`,
      `--esqueleto-1`, `--esqueleto-2`, `--folha-fundo`.
- [ ] Classes de componente novas: `.painel-grid`, `.painel-cartao`, `.painel-topo`, `.kpi`, `.kpi-valor`,
      `.kpi-rotulo`, `.kpis`, `.botao-link`, `.heroi`, `.heroi-topo`, `.heroi-dados`, `.barra`,
      `.barra-preenchida`, `.barra-marca`, `.estado-vazio`, `.esqueleto`, `.selo-contagem`,
      `.lista-proximos`, `.pessoa-nome`, `.barra-inferior`, `.aba`, `.aba.ativa`, `.folha-mais`,
      `.folha-mais-topo`, `.folha-fundo`, `.menu-cadastros`, `.menu-cadastros-itens`, `.ordenar-mobile`,
      `.toque-44`, `.td-acoes`, `.chat-fundo`.
- [ ] `Icone.tsx` ganha os ícones `inicio`, `mais`, `fechar` e `atualizar`, mantendo os 15 existentes.
- [ ] `style={{ … }}` inline é permitido **somente** para geometria dinâmica (largura/posição da barra de
      progresso e `transform` do arrasto); todo o resto fica em classes CSS.
- [ ] Barras de progresso têm `role="progressbar"` com `aria-valuenow`, `aria-valuemin`, `aria-valuemax`
      e `aria-label`.
- [ ] `prefers-reduced-motion` continua desligando animações e transições (bloco global do Spec 150
      preservado; o shimmer do `.esqueleto` também para).
- [ ] Nenhuma dependência nova no `package.json` (CSS puro).

## Non-Functional Requirements

### NFR-001: determinismo e testes do backend

- [ ] Existe `PainelServiceTests` cobrindo, no mínimo: sem jogos; jogo de ontem (não é próximo); jogo de hoje
      (`ehDiaDoJogo`); jogo de hoje com saída já passada (continua sendo o próximo); virada de dia em
      Brasília (`agoraUtc` em 02:00Z → `hojeBrasilia` é o dia anterior); ordenação por `(Data, HorarioSaida, Id)`;
      `diasAteProximoJogo`; limite de 5 em `proximosJogos` com `jogosFuturos` correto; contagem de
      pagos/não pagos; contagem de embarcados; `rotas` vindas do resumo (incluindo `vanPossivel`); `rotas`
      vazio sem convocados; contagens de `cadastros`; `adversarioLogo` propagado.
- [ ] Os testes usam os fakes existentes (`TestFakes.cs`) e um `RelogioFixo : TimeProvider`; nenhuma
      chamada de rede ou banco.
- [ ] `dotnet build` (0 erros/avisos) e `dotnet test` (0 falhas) verdes.

### NFR-002: build e tamanho do frontend

- [ ] `npx tsc --noEmit` e `npm run build` verdes.
- [ ] CSS compilado: `≤ 26.624 bytes` (26 KiB) minificado e `≤ 6.144 bytes` (6 KiB) gzip
      (medição com `wc -c` e `gzip -c dist/assets/*.css | wc -c`). **Substitui** o NFR do Spec 150.
      *Nota de implementação:* o limite de 24 kB do texto original deste spec era inatingível — a base
      antes do spec já tinha 17.470 bytes minificados e os blocos exigidos por `design.md` (painéis do
      início, barra inferior/folha, tabelas em cartões, alvos de toque, chat) somam ~8,5 kB: o total
      medido é 26.227 bytes (5.870 gzip) após a auditoria. O teto foi ajustado para 26 KiB mantendo o
      gzip ≤ 6 KiB.
- [ ] Nenhuma dependência nova no `package.json`.

### NFR-003: acessibilidade

- [ ] `aria-current="page"` nos links/abas ativos (via `NavLink`).
- [ ] Folha `Mais` e chat com foco gerenciado (foco inicial no botão fechar, retorno do foco ao acionador)
      e fechamento por `Esc`.
- [ ] Anel de foco dourado (`--anel`) visível em todos os controles novos.
- [ ] Nenhum estado é comunicado só por cor (selos e contadores mantêm texto).

### NFR-004: nada de regressão

- [ ] `Alocador`, `SugestorVeiculos`, a regra 12/15/6 e o texto da lista oficial ficam **inalterados**.
- [ ] Contratos dos endpoints existentes inalterados (o `GET /api/painel` é aditivo).
- [ ] Nenhuma migração nova; snapshot do EF Core inalterado.
- [ ] `public/sw.js` e `public/manifest.webmanifest` inalterados.
- [ ] Os fluxos das specs anteriores (convocação, pagamento, alocação manual, lista oficial, dia do jogo,
      Biriba) continuam acessíveis e funcionando, com as mesmas chamadas de API.

## Constraints

- **CSS puro**, sem biblioteca de componentes (Spec 150 mantido). A identidade **clara** "alvinegro premium"
  (papel claro, preto, dourado discreto) é mantida — não é tema escuro.
- **KISS/DRY:** o painel **reusa** `RotaResumoResponse`, `ConvocadoResponse`, `CheckinResponse` e os serviços
  existentes; não duplica a regra 12/15/6 nem o cálculo de grupos/confirmados.
- **Breakpoints únicos:** `1020px` (chat lateral em painel fixo — existente), `820px` (mobile: barra
  inferior, alvos ≥ 44px, nav do topo oculta) e `640px` (tabelas em cartões, chat em tela cheia).
- **Somente leitura:** o início não escreve nada; as ações são links para as telas existentes.
- **Sem Biriba no início:** o chat depende de `jogoId` + alocações + participantes e permanece na tela de
  Alocação (Specs 190/200).
- **O frontend não faz regra de calendário:** `hojeBrasilia`, `diasAteProximoJogo` e `ehDiaDoJogo` vêm do
  backend (Lição L4: horário de Brasília é UTC-3, sem horário de verão).
- **Convenção de data do jogo (Lição L3):** `Jogo.Data` é a data de calendário gravada em 00:00 UTC; a
  comparação de calendário usa `DateOnly.FromDateTime(jogo.Data)`, **não** deslocamento de fuso.

## Edge Cases & Error States

- **Sem jogos futuros** → `proximoJogo: null`; o painel heroi e a lista de próximos jogos mostram
  `.estado-vazio` com CTA para `/jogos`; os demais painéis mostram zeros coerentes.
- **Próximo jogo sem convocados** → `rotas: []`, `convocacao {0,0,0}`, `checkin {0,0}`; o painel de
  ocupação mostra `Nenhum convocado neste jogo ainda.` com link para convocar.
- **Jogo de hoje com saída já passada** → continua sendo o próximo jogo (`ehDiaDoJogo: true`), para o Jones
  ainda alcançar a tela do dia do jogo.
- **Dois jogos no mesmo dia** → ordena por `HorarioSaida`; empate pelo `Id` (ordem estável).
- **Jogo com data em outro fuso** (ex.: `2026-10-08T01:00:00Z`) → a data de calendário é a do próprio
  `Jogo.Data` (convenção do domínio), sem novo deslocamento.
- **`agoraUtc` perto da meia-noite UTC** (ex.: 02:00Z) → `hojeBrasilia` é o dia anterior (23:00 em Brasília).
- **`?jogo=` inválido/inexistente** → ignorado silenciosamente; a tela mantém o comportamento atual.
- **`GET /api/painel` responde 401** → o interceptor existente do `api/client.ts` limpa o token e
  redireciona para `/login`.
- **`GET /api/painel` fora do ar** → a página mostra `.erro` com `apiErrorMessage` e o botão `Atualizar`
  permite tentar de novo; a navegação para as outras telas continua funcionando.
- **`proximosJogos` com menos de 5** → lista apenas os existentes; o rodapé mostra o total real.
- **Alocação sem nenhum veículo** (jogo só com convocados pendentes) → `rotas` vem do resumo do backend
  (com `confirmados: 0` e a mensagem correspondente) e o painel exibe o que veio, sem recalcular.
- **Tela com tabela e viewport entre 641px e 820px** → tabela com rolagem horizontal (sem cartões).
- **Chat aberto em tela cheia e rotação** → o overlay continua ocupando `100vw`.
