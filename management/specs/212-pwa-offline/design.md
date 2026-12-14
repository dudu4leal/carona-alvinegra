# Spec 212: PWA offline — fila local de check-ins e sincronização — Design

## Design Approach

Tudo é frontend e aditivo sobre a Spec 211: um módulo puro (`frontend/src/pwa/filaCheckins.ts`) concentra a fila e o flush; a `DiaDoJogoPage` passa a derivar o **estado efetivo** (fila sobre o mapa do servidor) e a enfileirar no ramo "sem resposta HTTP"; o `AuthContext` dispara o flush após o login; e três arquivos estáticos em `frontend/public/` (manifest, ícone SVG, service worker) dão instalabilidade e cache do app shell.

```
frontend/src/pwa/filaCheckins.ts       fila (localStorage) + sincronizarFila + novoId
        │  enfileirar/lerFila/removerItem/sincronizarFila
        ▼
frontend/src/pages/DiaDoJogoPage.tsx   estado `fila` · estadoEfetivo · executarFlush · alternar
        ▲
        │  login → void sincronizarFila()
frontend/src/auth/AuthContext.tsx

frontend/public/manifest.webmanifest + icone.svg + sw.js   (estáticos; Vite copia para dist/)
frontend/index.html (link manifest + theme-color) · frontend/src/main.tsx (registro do SW)
frontend/src/index.css (.embarque-pessoa.pendente)
```

## Architecture Decisions

- **Contrato do Spec 210 é imutável:** `carona.checkins.fila`, `carona.diaDoJogo.jogoId`, `ItemFilaCheckin`, `ResultadoFlush`, `novoId()`, `estadoEfetivo` e os caminhos dos arquivos estáticos vêm do guarda-chuva e não são renegociados aqui.
- **Um único dono do `localStorage`:** só `filaCheckins.ts` escreve `carona.checkins.fila`; a persistência do jogo selecionado (`carona.diaDoJogo.jogoId`) fica em `DiaDoJogoPage` (é estado de UI, não de fila).
- **Sem `vite-plugin-pwa` (KISS + NFR-002):** service worker escrito à mão em `public/sw.js`; cache versionado por nome (`carona-v1`). `sw.js` não passa pelo TypeScript (`tsconfig.json` inclui apenas `src`), então é JS de service worker puro (sem `import`/`export`).
- **Fila em `localStorage` (KISS):** JSON simples, síncrono, sem IndexedDB.
- **Sem otimismo em sucesso:** o fluxo online continua idêntico ao da 211; o único ramo novo é "sem resposta HTTP", que enfileira e deixa o estado efetivo mostrar `Pendente`.
- **Degradação em origem insegura:** `register('/sw.js')` com `.catch(() => undefined)`; sem service worker o app segue online e a fila ainda funciona com a tela aberta.
- **`embarcar`/`desembarcar` vêm de `client.ts` (211):** nenhuma alteração em `client.ts`, `types/index.ts` ou no backend.

## Component: `filaCheckins` — fila e sincronização

**File:** `frontend/src/pwa/filaCheckins.ts` (novo; a pasta `frontend/src/pwa/` é criada por esta spec)

```ts
import axios from 'axios';
import { apiErrorMessage, desembarcar, embarcar } from '../api/client';
import type { Checkin } from '../types';

export interface ItemFilaCheckin {
  id: string;
  jogoId: string;
  participanteId: string;
  acao: 'embarcar' | 'desembarcar';
  criadoEm: string;
}

export interface ResultadoFlush {
  confirmados: Checkin[];
  erros: string[];
}

export const CHAVE_FILA_CHECKINS = 'carona.checkins.fila';

let sincronizando = false;

export function novoId(): string {
  return typeof crypto !== 'undefined' && typeof crypto.randomUUID === 'function'
    ? crypto.randomUUID()
    : `${Date.now()}-${Math.random().toString(36).slice(2)}`;
}

function gravarFila(fila: ItemFilaCheckin[]): void {
  try {
    localStorage.setItem(CHAVE_FILA_CHECKINS, JSON.stringify(fila));
  } catch {
    // localStorage indisponível (modo privado/cota): a fila fica vazia em memória.
  }
}

export function lerFila(): ItemFilaCheckin[] {
  try {
    const bruto = localStorage.getItem(CHAVE_FILA_CHECKINS);

    if (bruto === null) {
      gravarFila([]);
      return [];
    }

    const dados: unknown = JSON.parse(bruto);

    if (!Array.isArray(dados)) {
      throw new Error('Fila inválida.');
    }

    return dados as ItemFilaCheckin[];
  } catch {
    gravarFila([]);
    return [];
  }
}

export function enfileirar(item: ItemFilaCheckin): void {
  const fila = lerFila();
  fila.push(item);
  gravarFila(fila);
}

export function removerPrimeiro(): void {
  gravarFila(lerFila().slice(1));
}

export function removerItem(id: string): void {
  gravarFila(lerFila().filter((item) => item.id !== id));
}

export async function sincronizarFila(): Promise<ResultadoFlush> {
  const confirmados: Checkin[] = [];
  const erros: string[] = [];

  if (sincronizando) {
    return { confirmados, erros };
  }

  sincronizando = true;

  try {
    while (lerFila().length > 0) {
      const item = lerFila()[0];

      try {
        const resposta =
          item.acao === 'embarcar'
            ? await embarcar(item.jogoId, item.participanteId)
            : await desembarcar(item.jogoId, item.participanteId);

        removerItem(item.id);
        confirmados.push(resposta);
      } catch (error) {
        const status = axios.isAxiosError(error) ? error.response?.status : undefined;

        if (status === 400) {
          removerItem(item.id);
          erros.push(apiErrorMessage(error));
          continue;
        }

        break;
      }
    }
  } finally {
    sincronizando = false;
  }

  return { confirmados, erros };
}
```

**Error handling (resumo executável):**

| Situação no envio do item | Ação | Estado da fila | Continua o laço? |
|---|---|---|---|
| `2xx` | remove item; `confirmados.push(resposta)` | item removido | sim |
| `400` | remove item; `erros.push(apiErrorMessage(error))` | item removido | sim |
| `401` / `404` / `5xx` | nada | item mantido | **não** |
| sem resposta HTTP (`!error.response`) | nada | item mantido | **não** |
| guarda ocupada | devolve listas vazias | inalterada | — |

## Component: `DiaDoJogoPage` — estado efetivo, flush e persistência da seleção

**File:** `frontend/src/pages/DiaDoJogoPage.tsx` (modificado; parte do código vem da 211)

**Imports (substituir o bloco de imports da 211 por):**

```tsx
import { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import axios from 'axios';
import {
  api,
  apiErrorMessage,
  desembarcar,
  embarcar,
  getToken,
  obterAlocacao,
  obterCheckins,
} from '../api/client';
import CabecalhoPagina from '../components/CabecalhoPagina';
import Icone from '../components/Icone';
import { enfileirar, lerFila, novoId, sincronizarFila } from '../pwa/filaCheckins';
import type { ItemFilaCheckin } from '../pwa/filaCheckins';
import type { Alocacao, Checkin, Jogo, Participante, Rota } from '../types';

const ROTAS: Rota[] = ['Quitandinha', 'Bingen'];
const CHAVE_JOGO_SELECIONADO = 'carona.diaDoJogo.jogoId';
```

**Estado (adicionar aos existentes da 211):**

- `fila: ItemFilaCheckin[]` — `useState<ItemFilaCheckin[]>(() => lerFila())`

**Derivado (adicionar):**

```tsx
const pendentePorParticipante = useMemo(() => {
  const mapa = new Map<string, ItemFilaCheckin>();

  for (const item of fila) {
    if (item.jogoId === jogoId) {
      mapa.set(item.participanteId, item);
    }
  }

  return mapa;
}, [fila, jogoId]);
```

(O `Map` guarda o **último** item do par no array, pois iterações posteriores sobrescrevem a chave.)

**Funções (substituir `embarcados` e `alternar` da 211 e adicionar as demais):**

```tsx
function estadoEfetivo(participanteId: string): { embarcou: boolean; pendente: boolean } {
  const pendente = pendentePorParticipante.get(participanteId);

  if (pendente) {
    return { embarcou: pendente.acao === 'embarcar', pendente: true };
  }

  return { embarcou: checkins[participanteId]?.embarcou === true, pendente: false };
}

function embarcados(participanteIds: string[]): number {
  return participanteIds.filter((participanteId) => estadoEfetivo(participanteId).embarcou).length;
}

const executarFlush = useCallback(async () => {
  const { confirmados, erros } = await sincronizarFila();
  setFila(lerFila());

  const doJogoAtual = confirmados.filter((checkin) => checkin.jogoId === jogoAtualRef.current);

  if (doJogoAtual.length > 0) {
    setCheckins((atual) => {
      const proximo = { ...atual };

      for (const checkin of doJogoAtual) {
        proximo[checkin.participanteId] = checkin;
      }

      return proximo;
    });
  }

  if (erros.length > 0) {
    setErro(erros[erros.length - 1]);
  }
}, []);

async function alternar(participanteId: string) {
  const alvo = jogoId;

  if (!alvo || ocupado) {
    return;
  }

  const { embarcou, pendente } = estadoEfetivo(participanteId);
  const acao: ItemFilaCheckin['acao'] = embarcou ? 'desembarcar' : 'embarcar';

  if (pendente) {
    enfileirar({
      id: novoId(),
      jogoId: alvo,
      participanteId,
      acao,
      criadoEm: new Date().toISOString(),
    });
    setFila(lerFila());
    setErro('');

    if (navigator.onLine) {
      void executarFlush();
    }

    return;
  }

  setSalvandoId(participanteId);

  try {
    const resposta =
      acao === 'embarcar'
        ? await embarcar(alvo, participanteId)
        : await desembarcar(alvo, participanteId);

    if (jogoAtualRef.current === alvo) {
      setCheckins((atual) => ({ ...atual, [participanteId]: resposta }));
      setErro('');
    }
  } catch (error) {
    if (axios.isAxiosError(error) && !error.response) {
      enfileirar({
        id: novoId(),
        jogoId: alvo,
        participanteId,
        acao,
        criadoEm: new Date().toISOString(),
      });
      setFila(lerFila());

      if (navigator.onLine) {
        void executarFlush();
      }

      return;
    }

    if (jogoAtualRef.current === alvo) {
      setErro(apiErrorMessage(error));
    }
  } finally {
    setSalvandoId(null);
  }
}

async function selecionarJogo(valor: string) {
  if (valor) {
    localStorage.setItem(CHAVE_JOGO_SELECIONADO, valor);
  } else {
    localStorage.removeItem(CHAVE_JOGO_SELECIONADO);
  }

  setJogoId(valor);
  setAlocacoes([]);
  setCheckins({});
  setErro('');
  jogoAtualRef.current = valor;

  if (valor) {
    await carregarJogo(valor);
  }
}
```

**Efeitos (adicionar aos da 211):**

```tsx
useEffect(() => {
  if (getToken()) {
    void executarFlush();
  }

  const aoVoltarOnline = () => {
    void executarFlush();
  };

  window.addEventListener('online', aoVoltarOnline);

  return () => window.removeEventListener('online', aoVoltarOnline);
}, [executarFlush]);

useEffect(() => {
  if (jogos.length === 0 || jogoId !== '') {
    return;
  }

  const salvo = localStorage.getItem(CHAVE_JOGO_SELECIONADO);

  if (!salvo) {
    return;
  }

  if (!jogos.some((jogo) => jogo.id === salvo)) {
    localStorage.removeItem(CHAVE_JOGO_SELECIONADO);
    return;
  }

  setJogoId(salvo);
  jogoAtualRef.current = salvo;
  void carregarJogo(salvo);
}, [jogos, jogoId]);
```

**Render (`renderPessoa` substituído):**

```tsx
function renderPessoa(participanteId: string, responsavel: boolean) {
  const { embarcou, pendente } = estadoEfetivo(participanteId);
  const checkin = checkins[participanteId];
  const horario = checkin?.horarioCheckin
    ? new Date(checkin.horarioCheckin).toLocaleTimeString('pt-BR', {
        hour: '2-digit',
        minute: '2-digit',
      })
    : '';

  const classes = ['embarque-pessoa'];

  if (embarcou) {
    classes.push('embarcado');
  }

  if (pendente) {
    classes.push('pendente');
  }

  return (
    <button
      type="button"
      className={classes.join(' ')}
      aria-pressed={embarcou}
      disabled={ocupado}
      onClick={() => void alternar(participanteId)}
    >
      <span className="embarque-nome">
        {nome(participanteId)}
        {responsavel ? ' (Resp)' : ''}
      </span>
      <span className="embarque-marca">
        {pendente ? (
          'Pendente'
        ) : embarcou ? (
          <>
            <Icone nome="embarque" tamanho={16} /> Embarcou {horario}
          </>
        ) : (
          'Embarcar'
        )}
      </span>
    </button>
  );
}
```

O restante da renderização (`<section>`, `<select>`, `Atualizar`, cartões de rota/van/spin) não muda.

## Component: `AuthContext` — flush após o login

**File:** `frontend/src/auth/AuthContext.tsx` (modificado)

1. Adicionar `import { sincronizarFila } from '../pwa/filaCheckins';`.
2. Dentro de `login`, depois de `setToken(data.token); setTokenState(data.token);`, adicionar `void sincronizarFila();`.

```tsx
const login = useCallback(async (email: string, senha: string) => {
  const { data } = await api.post<LoginResponse>('/api/auth/login', {
    email,
    password: senha,
  });

  setToken(data.token);
  setTokenState(data.token);
  void sincronizarFila();
}, []);
```

## Component: PWA — manifest, ícone, `index.html`

**`frontend/public/manifest.webmanifest` (novo):**

```json
{
  "name": "Carona Alvinegra",
  "short_name": "Carona",
  "start_url": "/",
  "display": "standalone",
  "background_color": "#0b0b0d",
  "theme_color": "#0b0b0d",
  "lang": "pt-BR",
  "icons": [
    { "src": "/icone.svg", "sizes": "any", "type": "image/svg+xml", "purpose": "any" }
  ]
}
```

**`frontend/public/icone.svg` (novo):**

```svg
<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 512 512" width="512" height="512">
  <rect width="512" height="512" rx="96" fill="#0b0b0d" />
  <polygon
    points="256,66 300.7,194.5 436.7,197.3 328.3,279.5 367.7,409.7 256,332 144.3,409.7 183.7,279.5 75.3,197.3 211.3,194.5"
    fill="#c8a24a"
  />
</svg>
```

**`frontend/index.html` (modificado) — `<head>` completo:**

```html
<head>
  <meta charset="UTF-8" />
  <meta name="viewport" content="width=device-width, initial-scale=1.0" />
  <meta name="theme-color" content="#0b0b0d" />
  <link rel="manifest" href="/manifest.webmanifest" />
  <title>Carona Alvinegra</title>
</head>
```

## Component: `sw.js` — service worker

**File:** `frontend/public/sw.js` (novo; JS sem módulos)

```js
const VERSAO_CACHE = 'carona-v1';
const PRECACHE = ['/', '/index.html', '/manifest.webmanifest', '/icone.svg'];

self.addEventListener('install', (event) => {
  event.waitUntil(
    caches
      .open(VERSAO_CACHE)
      .then((cache) => cache.addAll(PRECACHE))
      .then(() => self.skipWaiting()),
  );
});

self.addEventListener('activate', (event) => {
  event.waitUntil(
    caches
      .keys()
      .then((chaves) =>
        Promise.all(
          chaves
            .filter((chave) => chave.startsWith('carona-') && chave !== VERSAO_CACHE)
            .map((chave) => caches.delete(chave)),
        ),
      )
      .then(() => self.clients.claim()),
  );
});

self.addEventListener('fetch', (event) => {
  const { request } = event;

  if (request.method !== 'GET') {
    return;
  }

  const url = new URL(request.url);

  if (url.origin !== self.location.origin) {
    return;
  }

  if (request.mode === 'navigate') {
    event.respondWith(
      fetch(request)
        .then((resposta) => {
          const copia = resposta.clone();
          caches.open(VERSAO_CACHE).then((cache) => cache.put('/index.html', copia));
          return resposta;
        })
        .catch(() =>
          caches.match('/index.html').then((cacheada) => cacheada ?? Response.error()),
        ),
    );
    return;
  }

  if (url.pathname.startsWith('/api/')) {
    event.respondWith(
      fetch(request)
        .then((resposta) => {
          if (resposta.ok) {
            const copia = resposta.clone();
            caches.open(VERSAO_CACHE).then((cache) => cache.put(request, copia));
          }

          return resposta;
        })
        .catch(() => caches.match(request).then((cacheada) => cacheada ?? Response.error())),
    );
    return;
  }

  event.respondWith(
    caches.match(request).then((cacheada) => {
      const daRede = fetch(request)
        .then((resposta) => {
          if (resposta.ok) {
            const copia = resposta.clone();
            caches.open(VERSAO_CACHE).then((cache) => cache.put(request, copia));
          }

          return resposta;
        })
        .catch(() => cacheada ?? Response.error());

      return cacheada ?? daRede;
    }),
  );
});
```

## Component: `main.tsx` — registro do service worker

**File:** `frontend/src/main.tsx` (modificado) — depois do `createRoot(...).render(...)`:

```tsx
if (import.meta.env.PROD && 'serviceWorker' in navigator) {
  window.addEventListener('load', () => {
    void navigator.serviceWorker.register('/sw.js').catch(() => undefined);
  });
}
```

## Component: `nginx.conf` — MIME do manifest

**File:** `frontend/nginx.conf` (modificado)

Dentro do bloco `server`, antes de `location /api/`, acrescentar:

```nginx
  include /etc/nginx/mime.types;
  types {
    application/manifest+json webmanifest;
  }
```

**Por quê:** o `mime.types` da imagem `nginx:alpine` não mapeia `.webmanifest`; sem isso o arquivo sai como `application/octet-stream` (`default_type`) e o navegador recusa o manifest (PWA não instalável). O `include` repõe o mapa padrão e o bloco `types` acrescenta apenas a extensão. Verificado em `nginx:alpine`: `GET /manifest.webmanifest` → `application/manifest+json`; `GET /sw.js` → `application/javascript`.

**Atenção:** `include /etc/nginx/mime.types;` **não** pode ficar dentro do bloco `types` — o arquivo incluído já é um bloco `types` e o nginx falha com `unexpected "{"`. Os dois ficam no mesmo nível (`server`).

**Error handling:** configuração inválida impede o `frontend` de subir; validar com `docker compose up -d --build` + `curl -fsS -I http://127.0.0.1/manifest.webmanifest` (espera `application/manifest+json`).

## Component: Estilos da pendência

**File:** `frontend/src/index.css` — acrescentar ao final da seção `/* ---------- Dia do jogo ---------- */` (depois de `.embarque-pessoa.embarcado`):

```css
.embarque-pessoa.pendente {
  border-style: dashed;
  border-color: var(--gold);
}

.embarque-pessoa.pendente .embarque-marca {
  color: var(--dourado-texto);
}
```

## Data Flow

**Toque online (sem pendência):**
`tap` → `alternar` → `embarcar`/`desembarcar` → `200` → `setCheckins(resposta)` → contagem e rótulo (`Embarcou HH:MM`).

**Toque offline (sem resposta HTTP):**
`tap` → `alternar` → chamada rejeita com `axios.isAxiosError(error) && !error.response` → `enfileirar({ id: novoId(), jogoId, participanteId, acao, criadoEm: new Date().toISOString() })` → `setFila(lerFila())` → `estadoEfetivo` retorna `pendente: true` → botão `.pendente` + rótulo `Pendente` + contagem atualizada.

**Toque com erro HTTP (`400`/`404`/`5xx`):**
`tap` → chamada rejeita com `error.response` → `setErro(apiErrorMessage(error))` → `checkins` inalterado (211).

**Reconexão (`online`) ou login:**
`sincronizarFila()` → item 0 → `200` → `removerItem` + `confirmados.push` → … → fila vazia → `setFila(lerFila())` + merge dos `confirmados` em `checkins` → `pendente` some.

**Abertura offline (com service worker instalado):**
SW serve `/index.html` do cache → assets same-origin do cache → `GET /api/jogos`, `/api/participantes`, `/api/jogos/{id}/alocacao`, `/api/jogos/{id}/checkins` respondem do cache → efeito de restauração aplica `carona.diaDoJogo.jogoId` → `estadoEfetivo` combina `checkins` (cache) com `fila` (pendentes).

## Data Structures

| Artefato | Onde | Formato / conteúdo |
|---|---|---|
| `carona.checkins.fila` | `localStorage` | JSON array de `ItemFilaCheckin` em ordem cronológica |
| `carona.diaDoJogo.jogoId` | `localStorage` | string (GUID do jogo) |
| `ItemFilaCheckin` | TS | `{ id: string; jogoId: string; participanteId: string; acao: 'embarcar' \| 'desembarcar'; criadoEm: string }` |
| `ResultadoFlush` | TS | `{ confirmados: Checkin[]; erros: string[] }` |
| `manifest.webmanifest` | `frontend/public/` | JSON do manifest (chaves na ordem do componente acima) |
| `sw.js` | `frontend/public/` | service worker; caches `carona-*` |
| `VERSAO_CACHE` | `sw.js` | `'carona-v1'` |

## File / Module Layout

**Novos:**
- `frontend/src/pwa/filaCheckins.ts`
- `frontend/public/manifest.webmanifest`
- `frontend/public/icone.svg`
- `frontend/public/sw.js`

**Modificados:**
- `frontend/src/pages/DiaDoJogoPage.tsx`
- `frontend/src/auth/AuthContext.tsx`
- `frontend/src/main.tsx`
- `frontend/index.html`
- `frontend/nginx.conf`
- `frontend/src/index.css`

**Não modificados (nenhum arquivo):** `backend/**`, `frontend/src/api/client.ts`, `frontend/src/types/index.ts`, `frontend/package.json`, `frontend/vite.config.ts`, `frontend/Dockerfile`.

## Testing Strategy

**Testes unitários (Vitest não está instalado — NFR-002 proíbe dependências novas):** as funções puras de `filaCheckins.ts` são verificadas por um script descartável em Node durante a implementação (não commitado), descrito nos itens 1–5:

| # | Cenário | Esperado |
|---|---|---|
| 1 | `lerFila()` com chave ausente | devolve `[]` e grava `[]` |
| 2 | `lerFila()` com JSON inválido (`'{'`) | devolve `[]` e regrava `[]`, sem lançar |
| 3 | `enfileirar` A, B, C e `removerItem(B.id)` | fila `[A, C]`; `removerPrimeiro()` → `[C]` |
| 4 | `novoId()` com e sem `crypto.randomUUID` | string não vazia nos dois casos |
| 5 | `sincronizarFila` com dois gatilhos concorrentes | a 2ª chamada devolve `{ confirmados: [], erros: [] }` sem enviar |

**Verificações de build e artefatos:**

| # | Comando | Esperado |
|---|---|---|
| 6 | `npx tsc --noEmit` em `frontend/` | exit 0 |
| 7 | `npm run build` em `frontend/` | exit 0 |
| 8 | `ls frontend/dist \| grep -E "sw.js\|manifest.webmanifest\|icone.svg"` | os três arquivos |
| 9 | `docker compose up -d --build` + `curl -fsS -I http://127.0.0.1/manifest.webmanifest` | `Content-Type: application/manifest+json` |
| 10 | `curl -fsS -I http://127.0.0.1/sw.js` | `200` e `Content-Type: application/javascript` |

**Verificações manuais (navegador, `http://localhost` — contexto seguro):**

| # | Passo | Esperado |
|---|---|---|
| 11 | DevTools → Application → Manifest | manifest lido; nome `Carona Alvinegra`; ícone carregado |
| 12 | DevTools → Application → Service Workers | `sw.js` ativado, controlando o escopo `/` |
| 13 | Offline (Network throttling) → tocar pessoa | `Pendente` + borda tracejada; `X` do veículo incrementa; `localStorage["carona.checkins.fila"]` com 1 item |
| 14 | Voltar online | item sai da fila; rótulo vira `Embarcou HH:MM`; `GET /api/jogos/{id}/checkins` reflete |
| 15 | Recarregar offline | tela abre com jogos, jogo selecionado, veículos e check-ins do último carregamento |
| 16 | Abrir por `http://<ip-da-lan>` (origem insegura) | app online normal; nenhum service worker; console sem exceção não tratada |

## Migration / Rollback

- **Sem migração de banco** e sem alteração de API.
- **Rollback:** reverter o commit do frontend. O check-in online da 211 continua funcionando; itens remanescentes em `carona.checkins.fila` ficam inertes (o código que os lê deixa de existir) e podem ser removidos manualmente com `localStorage.removeItem('carona.checkins.fila')`.
- **Compatibilidade:** `carona.diaDoJogo.jogoId` e `carona.checkins.fila` são chaves novas; nenhuma chave existente (`carona.token`) é alterada.
