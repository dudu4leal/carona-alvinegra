---
name: pwa-offline
status: verified
references: V10
---

# Spec 212: PWA offline — fila local de check-ins e sincronização

## Value Delivery

> **V10: Modo dia do jogo (check-in de embarque e uso offline)**
>
> No dia do jogo, o Jones abre uma tela dedicada no celular para marcar quem embarcou em cada van/spin e acompanhar a contagem ao vivo (X/Y embarcados). O check-in é por pessoa, binário e com horário registrado (UTC). O fluxo funciona mesmo sem sinal: o app é instalável (PWA) e os check-ins feitos offline entram numa fila local e sincronizam quando a conexão volta. O motor de alocação (`Alocador`) e as regras de van/spin não mudam: o modo dia do jogo é uma camada de operação sobre a alocação já existente.

**Esta spec entrega:** a metade **offline** da V10 — manifest instalável, service worker (app shell + cache), fila local de check-ins, estado efetivo com marcação de pendência, sincronização FIFO e persistência do jogo selecionado.

**Guarda-chuva:** Spec 210 (dia-do-jogo) — contrato de integração e verificação integrada entre 211 e 212. As chaves de `localStorage`, o formato de `ItemFilaCheckin`, a assinatura de `sincronizarFila`, a derivação de `estadoEfetivo` e os arquivos do service worker vêm do contrato do 210 e **não podem divergir**.

**Escopo de código:** 100% frontend. Nenhum arquivo de backend, schema, autenticação ou dependência é alterado.

## Functional Requirements

### FR-001: Módulo de fila persistente (`filaCheckins`)

- [ ] `frontend/src/pwa/filaCheckins.ts` existe e exporta `CHAVE_FILA_CHECKINS = 'carona.checkins.fila'`, `interface ItemFilaCheckin { id: string; jogoId: string; participanteId: string; acao: 'embarcar' | 'desembarcar'; criadoEm: string }`, `interface ResultadoFlush { confirmados: Checkin[]; erros: string[] }`.
- [ ] Exporta `novoId(): string` — usa `crypto.randomUUID()` quando disponível e cai para `` `${Date.now()}-${Math.random().toString(36).slice(2)}` `` quando `crypto` ou `crypto.randomUUID` não existem.
- [ ] Exporta `lerFila(): ItemFilaCheckin[]` — lê `localStorage.getItem(CHAVE_FILA_CHECKINS)`; valor ausente, `JSON.parse` inválido ou resultado não-array → grava `[]` na chave e devolve `[]`, **sem lançar exceção**.
- [ ] Exporta `enfileirar(item: ItemFilaCheckin): void` — acrescenta o item ao **fim** do array persistido, preservando a ordem dos anteriores.
- [ ] Exporta `removerItem(id: string): void` e `removerPrimeiro(): void` — removem por `id` e o primeiro elemento, respectivamente, regravando a chave.
- [ ] A fila é **global** (todos os jogos) e nunca é limpa ao trocar de jogo na tela.
- [ ] `filaCheckins.ts` não importa React nem componentes de UI; depende apenas de `axios` (somente `axios.isAxiosError`), de `frontend/src/api/client.ts` (`embarcar`, `desembarcar`, `apiErrorMessage`) e de `frontend/src/types` (`Checkin`).

### FR-002: Sincronização FIFO (`sincronizarFila`)

- [ ] `filaCheckins.ts` exporta `sincronizarFila(): Promise<ResultadoFlush>`.
- [ ] Guarda de reentrância: se já existe um flush em andamento, devolve `{ confirmados: [], erros: [] }` imediatamente, sem enviar nada.
- [ ] Processa a fila do índice 0, um item por vez: `acao === 'embarcar'` → `embarcar(item.jogoId, item.participanteId)`; `acao === 'desembarcar'` → `desembarcar(item.jogoId, item.participanteId)`.
- [ ] Resposta `2xx`: remove o item (`removerItem(item.id)`), acrescenta a resposta a `confirmados` e continua o laço.
- [ ] Resposta `400`: remove o item, acrescenta `apiErrorMessage(error)` a `erros` e continua o laço (nada é reenviado em loop).
- [ ] Resposta `401`: **para** o laço e mantém o item na fila.
- [ ] Resposta `404`: **para** o laço e mantém o item na fila.
- [ ] Resposta `5xx` ou ausência de resposta HTTP (`!error.response`): **para** o laço e mantém o item na fila.
- [ ] Ao final (sucesso, parada ou exceção), a guarda de reentrância é liberada e o resultado acumulado é devolvido.

### FR-003: Estado efetivo e marcação de pendência na tela

- [ ] `DiaDoJogoPage` mantém a fila em estado React: `const [fila, setFila] = useState<ItemFilaCheckin[]>(() => lerFila())`.
- [ ] `estadoEfetivo(participanteId)` na tela: se existe item na `fila` com `jogoId === jogoId` selecionado para aquele `participanteId` → `embarcou = (último item desse participante no array).acao === 'embarcar'` e `pendente = true`; caso contrário → `embarcou = checkins[participanteId]?.embarcou === true` e `pendente = false`.
- [ ] A contagem `X/Y embarcados` de cada van/spin usa `estadoEfetivo(id).embarcou` (inclui os pendentes).
- [ ] Pessoa com `pendente === true`: o botão recebe a classe `pendente` (além de `embarcado` quando `embarcou === true`) e `.embarque-marca` exibe exatamente `Pendente` (sem ícone e sem horário).
- [ ] Pessoa sem pendência mantém exatamente o rótulo da 211 (`Embarcou HH:MM` quando embarcada; `Embarcar` quando não).
- [ ] `aria-pressed` continua refletindo `embarcou` (estado efetivo) e `disabled={ocupado}` continua igual ao da 211.
- [ ] `frontend/src/index.css`, na seção `/* ---------- Dia do jogo ---------- */`, contém `.embarque-pessoa.pendente { border-style: dashed; border-color: var(--gold); }` e `.embarque-pessoa.pendente .embarque-marca { color: var(--dourado-texto); }`.

### FR-004: Toque offline no `alternar`

- [ ] Em `alternar(participanteId)`, quando a chamada a `embarcar`/`desembarcar` falha **sem resposta HTTP** (`axios.isAxiosError(error) && !error.response`), o item é enfileirado (`id: novoId()`, `jogoId: alvo`, `participanteId`, `acao`, `criadoEm: new Date().toISOString()`), a fila em estado é atualizada (`setFila(lerFila())`) e **nenhuma** mensagem de erro é exibida.
- [ ] Quando a chamada falha **com resposta HTTP** (`400`, `404`, `500`…), o comportamento é exatamente o da 211: `setErro(apiErrorMessage(error))` e o mapa `checkins` não muda.
- [ ] Quando a pessoa já tem item pendente na fila para o jogo selecionado, o toque **apenas enfileira** a nova ação (sem chamar a API), mantendo a ordem: o estado efetivo passa a refletir o último item do par.
- [ ] Em sucesso (`2xx`), o comportamento é o da 211: `setCheckins` com a resposta, `setErro('')`, `finally setSalvandoId(null)`.

### FR-005: Gatilhos e ligação com o `AuthContext`

- [ ] `DiaDoJogoPage` executa o flush ao montar quando `getToken()` não é nulo, e registra `window.addEventListener('online', …)` que dispara o flush; o listener é removido no cleanup do efeito.
- [ ] A função `executarFlush` (na página) faz: `sincronizarFila()` → `setFila(lerFila())`; se `confirmados.length > 0`, mescla em `checkins` **somente** os `Checkin` com `jogoId === jogoAtualRef.current` (chave = `participanteId`); se `erros.length > 0`, `setErro(erros[erros.length - 1])`.
- [ ] `frontend/src/auth/AuthContext.tsx`, em `login`, chama `void sincronizarFila()` depois de `setToken(data.token)`.
- [ ] Os gatilhos não duplicam envios (a guarda de reentrância de FR-002 cobre chamadas concorrentes).
- [ ] Depois de enfileirar em `alternar` (nos dois ramos: já pendente e sem resposta HTTP), se `navigator.onLine` for verdadeiro, o flush é disparado (`void executarFlush()`); com `navigator.onLine` falso, nenhuma tentativa é feita.

### FR-006: Manifest, ícone e `index.html`

- [ ] `frontend/public/manifest.webmanifest` existe com exatamente: `name: "Carona Alvinegra"`, `short_name: "Carona"`, `start_url: "/"`, `display: "standalone"`, `background_color: "#0b0b0d"`, `theme_color: "#0b0b0d"`, `lang: "pt-BR"`, `icons: [{ "src": "/icone.svg", "sizes": "any", "type": "image/svg+xml", "purpose": "any" }]`.
- [ ] `frontend/public/icone.svg` existe: SVG com `viewBox="0 0 512 512"`, fundo `#0b0b0d` (`rect` ocupando 512×512, `rx="96"`) e estrela de cinco pontas `#c8a24a` centralizada.
- [ ] `frontend/index.html` contém, no `<head>`, `<link rel="manifest" href="/manifest.webmanifest" />` e `<meta name="theme-color" content="#0b0b0d" />`.
- [ ] `npm run build` copia os três arquivos para a raiz de `frontend/dist/` (`dist/manifest.webmanifest`, `dist/icone.svg`, `dist/sw.js`).
- [ ] `frontend/nginx.conf` contém, dentro do bloco `server`, `include /etc/nginx/mime.types;` seguido de `types { application/manifest+json webmanifest; }`, de modo que `GET /manifest.webmanifest` responda `Content-Type: application/manifest+json` (o `mime.types` do `nginx:alpine` não conhece a extensão `webmanifest` e sem isso o arquivo sairia como `application/octet-stream`, sendo recusado pelo navegador) e `GET /sw.js` continue respondendo `application/javascript`.

### FR-007: Service worker (`sw.js`)

- [ ] `frontend/public/sw.js` existe, é JavaScript sem módulos (`import`/`export`), e declara `const VERSAO_CACHE = 'carona-v1';`.
- [ ] `install`: abre `VERSAO_CACHE`, faz `cache.addAll(['/', '/index.html', '/manifest.webmanifest', '/icone.svg'])` e chama `self.skipWaiting()`.
- [ ] `activate`: apaga os caches cujo nome começa com `carona-` e é diferente de `VERSAO_CACHE`; chama `self.clients.claim()`.
- [ ] `fetch`: só intercepta `request.method === 'GET'` de mesma origem (`new URL(request.url).origin === self.location.origin`); qualquer outro caso retorna sem `respondWith` (passa direto para a rede).
- [ ] `request.mode === 'navigate'` → rede primeiro; em falha devolve `/index.html` do cache; em sucesso atualiza `/index.html` no cache.
- [ ] `/api/**` → rede primeiro; em sucesso (`resposta.ok`) guarda uma cópia no cache; em falha devolve a resposta do cache ou `Response.error()` quando não há cache.
- [ ] Demais `GET` de mesma origem → cache primeiro (se existir), com atualização em segundo plano pela rede; sem cache, vai à rede.
- [ ] Nenhuma resposta de `POST`/`PUT`/`DELETE` é interceptada ou armazenada em cache.

### FR-008: Registro do service worker e degradação em origem insegura

- [ ] `frontend/src/main.tsx` registra o service worker **apenas** quando `import.meta.env.PROD` e `'serviceWorker' in navigator`, dentro de `window.addEventListener('load', …)`, com `.catch(() => undefined)` em `navigator.serviceWorker.register('/sw.js')`.
- [ ] Em origem insegura (`http://<ip-da-lan>`, onde `register` rejeita ou `navigator.serviceWorker` não existe) o app não lança exceção não tratada e continua no modo online da 211.
- [ ] Em `npm run dev` (`import.meta.env.PROD === false`) nenhum service worker é registrado.

### FR-009: Seletor de jogo persistido

- [ ] `DiaDoJogoPage` grava o jogo selecionado em `localStorage` sob a chave `carona.diaDoJogo.jogoId` ao trocar o `<select>`; valor vazio remove a chave.
- [ ] Ao carregar a lista de jogos, se a chave existe e o valor corresponde a um jogo da lista, a página seleciona esse jogo (`setJogoId`) e carrega seus dados (`carregarJogo`).
- [ ] Se a chave existe e o valor **não** corresponde a nenhum jogo da lista, a chave é removida e o seletor permanece em `Selecione…`.
- [ ] A restauração acontece uma única vez por carga da página (não sobrescreve uma escolha manual do Jones).

## Non-Functional Requirements

### NFR-001: Build e tipos

- [ ] `npx tsc --noEmit` em `frontend/` com exit 0 (o `tsconfig.json` tem `noUnusedLocals` e `noUnusedParameters`: sem imports/variáveis não usados).
- [ ] `npm run build` em `frontend/` com exit 0.

### NFR-002: Sem novas dependências e sem backend

- [ ] `frontend/package.json` sem entradas novas em `dependencies`/`devDependencies` (proibido `vite-plugin-pwa`).
- [ ] Nenhum arquivo em `backend/` é criado ou modificado.

### NFR-003: Rede e privacidade

- [ ] O service worker só trata requisições same-origin (nenhum domínio externo).
- [ ] Nenhuma resposta de escrita HTTP é armazenada em cache.
- [ ] Nenhum dado é enviado para fora do backend.

### NFR-004: Datas em UTC

- [ ] `ItemFilaCheckin.criadoEm` é gravado com `new Date().toISOString()` (sufixo `Z`).
- [ ] `Checkin.horarioCheckin` vindo do backend é apenas lido/exibido, nunca reescrito pela 212.

### NFR-005: Compatibilidade com a 211

- [ ] O contrato HTTP da 211 não muda: a 212 não cria endpoint, não altera `client.ts` e não altera o formato de `Checkin`.
- [ ] Sem fila, o fluxo online da tela `/dia-do-jogo` é indistinguível do da 211 (mesmos rótulos, mesma contagem, mesmos erros).

## Constraints

- Contrato do Spec 210 é **imutável**: `carona.checkins.fila`, `carona.diaDoJogo.jogoId`, `ItemFilaCheckin`, `ResultadoFlush`, `novoId()`, `estadoEfetivo` e os nomes de arquivo (`frontend/public/{manifest.webmanifest,icone.svg,sw.js}`, `frontend/src/pwa/filaCheckins.ts`).
- KISS/DRY (arch.md): service worker escrito à mão, sem biblioteca; fila em `localStorage` com JSON simples; sem abstração nova.
- A pasta `frontend/public/` **não existe** hoje — é criada por esta spec (o Vite copia `public/` para a raiz do `dist`; o `frontend/Dockerfile` não muda).
- **Contexto seguro:** service worker, instalação do PWA e `crypto.randomUUID` só existem em HTTPS ou `http://localhost`; o deploy atual (Spec 100) serve HTTP na porta 80 — na LAN por IP o app opera no modo online da 211 e a fila funciona com a tela aberta.
- `sw.js` não é compilado pelo TypeScript (`tsconfig.json` inclui só `src`) — precisa ser JavaScript válido de service worker (sem `import`/`export`).
- Tokens de CSS existentes (Spec 150): `--gold`, `--dourado-texto`, `--ink`.

## Edge Cases & Error States

- `carona.checkins.fila` com JSON inválido ou não-array → `lerFila()` regrava `[]` e devolve `[]`; a tela abre normalmente.
- `localStorage` indisponível (modo privado/cota estourada) → `gravarFila` engole a exceção; a fila fica vazia em memória e o app não quebra.
- Fila com itens de outro jogo → permanecem no array e continuam sendo enviados; `estadoEfetivo` só considera os do jogo selecionado.
- Ação pendente seguida da ação contrária para a mesma pessoa → dois itens na fila, na ordem; o estado efetivo usa o **último**; o flush envia ambos em ordem.
- Item que recebe `400` (participante desconvocado) → item removido, mensagem exibida, flush segue para o próximo.
- `401` no meio do flush → para, mantém o item; o interceptor de `client.ts` limpa o token e redireciona para `/login`; após novo login (FR-005) o flush é retentado.
- `404` no meio do flush (endpoint ausente após rollback do backend) → para, mantém o item.
- Sem resposta HTTP ou `5xx` → para, mantém o item; nova tentativa no próximo evento `online` ou carga da tela.
- Dois gatilhos simultâneos (mount + `online`) → a guarda de reentrância devolve `{ confirmados: [], erros: [] }` na segunda chamada.
- App nunca carregado online e aberto offline → o service worker não tem cache; as chamadas de leitura falham e a tela mostra `apiErrorMessage` (211), sem quebrar.
- Origem insegura (`http://<ip>`) → nenhum SW registrado; com a tela aberta a fila funciona; recarregar sem rede falha.
- Jogo persistido em `carona.diaDoJogo.jogoId` inexistente na lista → chave removida, seletor em `Selecione…`.
- `crypto.randomUUID` ausente → `novoId()` usa o fallback e a fila funciona igual.
- Requisição de navegação para rota do React Router (ex.: `/dia-do-jogo`) sem rede → SW devolve `/index.html` do cache e o Router resolve a rota.

## Dependencies

- Spec 210 (dia-do-jogo) — guarda-chuva: contrato de fila, estado efetivo, PWA e verificação integrada.
- Spec 211 (checkin-embarque) — endpoints, `embarcar`/`desembarcar`/`apiErrorMessage` em `client.ts`, `DiaDoJogoPage` e `getToken()`.
- Spec 150 (design-system-ui) — tokens de CSS.
- Spec 100 (deploy) — nginx/Docker servindo `dist`; pré-requisito de HTTPS para a PWA em produção.

## Out of Scope

- Backend, schema, autenticação e `Alocador` (intocados).
- Push notifications, `Background Sync API`, periodic sync.
- Fila compartilhada entre dispositivos ou resolução de conflitos multiusuário.
- Cache de imagens/recursos de terceiros; CDN.
- Instalação automática do PWA (banner/prompt) e tela de onboarding.
- Mudanças visuais na tela além da marcação `Pendente` e do estilo `.embarque-pessoa.pendente`.
