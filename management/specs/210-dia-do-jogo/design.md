# Spec 210: Modo dia do jogo — guarda-chuva (contrato e integração) — Design

## Design Approach

O spec 210 é um **guarda-chuva de contrato e integração**: ele não cria código de produção. A implementação vive nos dois filhos, e este design fixa a **fronteira** entre eles e o **roteiro de verificação integrada**.

```
                       Spec 210 (contrato + verificação integrada)
                                        |
             ┌──────────────────────────┴──────────────────────────┐
             │                                                     │
      Spec 211 (backend + tela online)                 Spec 212 (PWA + fila + sync)
      CheckinEmbarque · CheckinService ·                manifest · sw.js · filaCheckins.ts
      CheckinsController · DiaDoJogoPage                estado efetivo/pendente na tela
             │                                                     │
             └──────────────► contrato HTTP idempotente ◄───────────┘
              GET  /api/jogos/{jogoId}/checkins
              POST /api/jogos/{jogoId}/checkins/{participanteId}/embarcar
              POST /api/jogos/{jogoId}/checkins/{participanteId}/desembarcar
```

A fronteira tem três peças, todas definidas neste documento:

1. **Contrato HTTP idempotente** (propriedade da 211, consumido pela 212 sem alteração).
2. **Fila offline em `localStorage`** (propriedade da 212, com chave e formato fixados aqui).
3. **Estado efetivo na tela** (derivação fixada aqui: fila sobrepõe o mapa do servidor, marcando `pendente`).

## Architecture Decisions

- **Sem código no 210 (KISS, arch.md):** o guarda-chuva só orquestra; qualquer código pertence a 211 ou 212. Isso evita duas fontes de verdade para a mesma regra.
- **ADR-001 / ADR-004 preservados:** a 212 não toca backend, schema, autenticação nem `Alocador`; nenhum endpoint novo é criado.
- **`localStorage` em vez de IndexedDB (KISS):** a fila tem poucos itens (dezenas, no máximo), é JSON puro, sem consultas nem transações; `localStorage` é síncrono e determinístico.
- **Service worker escrito à mão (KISS + NFR-002):** `frontend/public/sw.js` sem `vite-plugin-pwa` e sem qualquer pacote novo; cache versionado por nome.
- **Supersede parcial da 211 FR-008:** com a PWA ativa, uma ação **sem resposta HTTP** deixa de ser erro e passa a ser otimista + enfileirada; qualquer resposta HTTP de erro (`400`/`404`/`5xx`) mantém exatamente o comportamento da 211 (nada muda no estado, mensagem exibida).
- **Idempotência como mecanismo de retry:** a 212 pode reenviar um item quantas vezes for preciso; o servidor nunca altera o `horarioCheckin` depois de embarcado.
- **Contexto seguro:** service worker, instalação do PWA e `crypto.randomUUID` só existem em HTTPS ou `http://localhost`. O deploy atual (Spec 100) serve HTTP na porta 80; na LAN por IP o app cai no modo online da 211 e a fila continua funcionando com a tela aberta (o fallback de `id` está em `novoId()`).

## Component: Contrato HTTP de check-in (propriedade: 211)

Fonte: `management/specs/211-checkin-embarque/design.md`. Resumo executável:

| Verbo | Rota | Sucesso | Erros |
|---|---|---|---|
| `GET` | `/api/jogos/{jogoId}/checkins` | `200` `CheckinResponse[]` (ordenado por `participanteId`) | `404` jogo inexistente |
| `POST` | `/api/jogos/{jogoId}/checkins/{participanteId}/embarcar` | `200` `CheckinResponse` | `404` jogo/participante inexistente; `400` `{"message":"Participante não está convocado para este jogo."}` |
| `POST` | `/api/jogos/{jogoId}/checkins/{participanteId}/desembarcar` | `200` `CheckinResponse` | `404` jogo/participante inexistente |

```json
{ "participanteId": "guid", "jogoId": "guid", "embarcou": true, "horarioCheckin": "2026-12-14T21:32:10.123Z" }
```

**Semântica de repetição (contrato que a 212 depende):**

| Chamada | Resultado |
|---|---|
| `embarcar` quando já embarcado | `200`, `embarcou: true`, `horarioCheckin` **inalterado** (o da 1ª chamada) |
| `desembarcar` quando já desembarcado | `200`, `embarcou: false`, `horarioCheckin: null` |
| `desembarcar` sem registro | `200`, `embarcou: false`, `horarioCheckin: null` (nada é gravado) |

## Component: Fila offline — `filaCheckins` (propriedade: 212; contrato aqui)

**File (previsto):** `frontend/src/pwa/filaCheckins.ts`

**Interface:**

```ts
export interface ItemFilaCheckin {
  id: string;              // novoId() — crypto.randomUUID() com fallback
  jogoId: string;
  participanteId: string;
  acao: 'embarcar' | 'desembarcar';
  criadoEm: string;        // new Date().toISOString(), ex.: "2026-12-14T21:32:10.123Z"
}

export const CHAVE_FILA_CHECKINS = 'carona.checkins.fila';

export function lerFila(): ItemFilaCheckin[];
export function enfileirar(item: ItemFilaCheckin): void;
export function removerPrimeiro(): void;
export function removerItem(id: string): void;
```

**Gerador de `id` (fallback de contexto seguro):**

```ts
export function novoId(): string {
  return typeof crypto !== 'undefined' && typeof crypto.randomUUID === 'function'
    ? crypto.randomUUID()
    : `${Date.now()}-${Math.random().toString(36).slice(2)}`;
}
```

**Internal Logic:**

- `lerFila()`: `localStorage.getItem(CHAVE_FILA_CHECKINS)`; `JSON.parse` dentro de `try/catch`; **qualquer** falha (ausente, JSON inválido, não-array) → regrava `[]` e devolve `[]`. Nunca lança.
- `enfileirar(item)`: `lerFila()` → `push(item)` no **fim** → `localStorage.setItem(CHAVE_FILA_CHECKINS, JSON.stringify(fila))`.
- `removerPrimeiro()` / `removerItem(id)`: relê, filtra, regrava.
- A fila é **global** (todos os jogos); trocar de jogo na tela não a altera.

**Flush (`sincronizarFila`):**

```ts
export interface ResultadoFlush {
  confirmados: Checkin[];   // respostas 2xx, na ordem em que foram confirmadas
  erros: string[];          // apiErrorMessage() dos itens descartados por 400
}

export async function sincronizarFila(): Promise<ResultadoFlush>;
```

1. Guarda de reentrância: se já existe um flush em andamento, retorna `{ confirmados: [], erros: [] }` imediatamente.
2. `while (lerFila().length > 0)`: pega `item = lerFila()[0]`.
3. Envia `embarcar(item.jogoId, item.participanteId)` ou `desembarcar(item.jogoId, item.participanteId)` (funções da 211 em `frontend/src/api/client.ts`).
4. `2xx`: `removerItem(item.id)`; adiciona a resposta a `confirmados`; continua o laço.
5. `400`: `removerItem(item.id)`; adiciona `apiErrorMessage(error)` a `erros`; continua o laço.
6. `401`: **para** o laço; mantém o item (o interceptor de `client.ts` já limpa o token e redireciona para `/login`).
7. `404`: **para** o laço; mantém o item (endpoint/registro ausente — rollback do backend não descarta dados).
8. Sem resposta HTTP ou `5xx`: **para** o laço; mantém o item para a próxima tentativa.
9. Em qualquer saída (`finally`), libera a guarda de reentrância e devolve `{ confirmados, erros }`.

**Gatilhos do flush:** evento `online` do `window`; carga da tela `/dia-do-jogo` quando `getToken()` não é nulo; após login bem-sucedido (`AuthContext.login`, depois de `setToken`).

## Component: Estado efetivo do check-in (propriedade: 212)

**Derivação (função pura, testável):**

```ts
// fila = estado `fila` da página (inicializado com lerFila()), filtrado por jogoId === jogoId selecionado
// ultimoItemDoPar = último item da fila (maior índice) com aquele participanteId
estadoEfetivo(participanteId) =
  ultimoItemDoPar
    ? { embarcou: ultimoItemDoPar.acao === 'embarcar', pendente: true }
    : { embarcou: checkinsDoServidor[participanteId]?.embarcou === true, pendente: false };
```

- `embarcados(participanteIds)` da 211 passa a contar `estadoEfetivo(id).embarcou`.
- `pendente === true` → botão recebe a classe `pendente` além de `embarcado` (quando `embarcou`), e `.embarque-marca` exibe `Pendente` (sem ícone e sem horário).
- Ao confirmar (`2xx`), o item sai da fila e o mapa do servidor é atualizado com a resposta; a classe `pendente` desaparece e o rótulo volta ao da 211 (`Embarcou HH:MM` / `Embarcar`).

**Ligação com a tela (`DiaDoJogoPage`) e com o `AuthContext`:**

```tsx
// DiaDoJogoPage (212)
const [fila, setFila] = useState<ItemFilaCheckin[]>(() => lerFila());

const executarFlush = useCallback(async () => {
  const { confirmados, erros } = await sincronizarFila();
  setFila(lerFila());

  if (confirmados.length > 0) {
    setCheckins((atual) => {
      const proximo = { ...atual };
      for (const checkin of confirmados) proximo[checkin.participanteId] = checkin;
      return proximo;
    });
  }

  if (erros.length > 0) setErro(erros[erros.length - 1]);
}, []);
```

- Efeito de mount (com deps `[executarFlush]`): se `getToken()` não é nulo → `void executarFlush()`; e registra `window.addEventListener('online', executarFlush)` com cleanup `removeEventListener`.
- No ramo **sem resposta HTTP** de `alternar`: `enfileirar({ id: novoId(), jogoId: alvo, participanteId, acao: embarcado ? 'desembarcar' : 'embarcar', criadoEm: new Date().toISOString() })` e `setFila(lerFila())` — sem chamar a API.
- `AuthContext.login`: depois de `setToken(data.token)`, chamar `void sincronizarFila()` (sem tocar no estado da página; ela recarrega ao montar).

**CSS (novo, na seção `/* ---------- Dia do jogo ---------- */`):**

```css
.embarque-pessoa.pendente {
  border-style: dashed;
  border-color: var(--gold);
}

.embarque-pessoa.pendente .embarque-marca {
  color: var(--dourado-texto);
}
```

## Component: PWA — manifest, ícone e service worker (propriedade: 212; contrato aqui)

**`frontend/public/manifest.webmanifest`:**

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

**`frontend/public/icone.svg`:** SVG 512×512 (`viewBox="0 0 512 512"`), fundo `#0b0b0d` (token `--ink`), estrela de cinco pontas `#c8a24a` (token `--gold`) centralizada — mesma metáfora do ícone `estrela` de `frontend/src/components/Icone.tsx`.

**`frontend/public/sw.js`:**

- `const VERSAO_CACHE = 'carona-v1';` (nome do cache versionado; a 212 pode incrementar a versão a cada release).
- `install`: `caches.open(VERSAO_CACHE)` + `addAll(['/', '/index.html', '/manifest.webmanifest', '/icone.svg'])`; `self.skipWaiting()`.
- `activate`: apaga caches com prefixo `carona-` e nome diferente de `VERSAO_CACHE`; `self.clients.claim()`.
- `fetch` (apenas `request.method === 'GET'` e `new URL(request.url).origin === self.location.origin`; o resto passa direto para a rede):
  - `request.mode === 'navigate'` → rede primeiro; em falha, `/index.html` do cache.
  - `/api/**` → rede primeiro; em falha, resposta do cache (se existir); se não existir, deixa o erro propagar (a tela trata como erro de rede).
  - demais GET same-origin → cache primeiro (com atualização em segundo plano quando há rede).
- Escritas (`POST`/`PUT`/`DELETE`) **nunca** são interceptadas nem cacheadas.

**`frontend/index.html`:** adicionar em `<head>` `<link rel="manifest" href="/manifest.webmanifest" />` e `<meta name="theme-color" content="#0b0b0d" />`.

**`frontend/src/main.tsx`:** registrar o service worker somente em produção:

```ts
if (import.meta.env.PROD && 'serviceWorker' in navigator) {
  window.addEventListener('load', () => {
    void navigator.serviceWorker.register('/sw.js').catch(() => undefined);
  });
}
```

Em origem insegura (`http://<ip-da-lan>`) o `register` rejeita (ou `navigator.serviceWorker` não existe): o `.catch` engole a rejeição, nenhum service worker é registrado e o app segue no modo online da 211. A fila offline continua funcionando com a tela aberta (depende só de `localStorage`), mas o app shell não é cacheado — recarregar sem rede falha.

## Component: Seletor de jogo persistido (propriedade: 212)

- Chave: `carona.diaDoJogo.jogoId` (`localStorage`, string).
- Ao montar `DiaDoJogoPage`: ler a chave; se o valor existir em `jogos` (após `GET /api/jogos`), aplicar `setJogoId(valor)` e carregar o jogo (`carregarJogo(valor)`); caso contrário, manter `Selecione…` e remover a chave inválida.
- Ao trocar o jogo no `<select>`: gravar o novo `jogoId` na chave (valor vazio → `removeItem`).

## Component: Verificação integrada (propriedade: 210)

Roteiro executável (é o critério de conclusão do guarda-chuva, FR-006):

| # | Passo | Resultado esperado |
|---|---|---|
| 1 | `dotnet build backend/CaronaAlvinegra.sln` | exit 0 |
| 2 | `dotnet test backend/tests/CaronaAlvinegra.Domain.Tests` | 0 falhas |
| 3 | `npx tsc --noEmit` e `npm run build` em `frontend/` | exit 0 |
| 4 | `docker compose up -d --build` e `docker compose ps` | `db` healthy, `backend` e `frontend` running |
| 5 | Online: login → `Dia do jogo` → escolher jogo → tocar pessoa → `1/N` e `Embarcou HH:MM` → tocar de novo → `0/N` | conforme 211 FR-007/FR-008 |
| 6 | Offline: no DevTools (ou modo avião), tocar pessoa → contagem muda na hora e rótulo `Pendente`, botão com borda tracejada | conforme 210 FR-004 |
| 7 | Voltar a rede → aguardar flush → `Pendente` some e vira `Embarcou HH:MM`; `GET /api/jogos/{id}/checkins` reflete o check-in | conforme 210 FR-003 |
| 8 | Recarregar a página offline: tela abre com jogos, jogo selecionado, veículos e check-ins do último carregamento | conforme 210 FR-005 |

## Data Flow

**Online (sem fila):**
`tap` → `embarcar/desembarcar` → `200` → `setCheckins` com a resposta → contagem e rótulo atualizados (`Embarcou HH:MM`).

**Offline (sem resposta HTTP):**
`tap` → `embarcar/desembarcar` rejeita sem `error.response` → `enfileirar({ id, jogoId, participanteId, acao, criadoEm })` → estado efetivo passa a `pendente` → contagem e rótulo (`Pendente`) atualizam na hora.

**Reconexão:**
`online` → `sincronizarFila()` → item 0 → `200` → `removerItem` + `setCheckins(resposta)` → próximo item → … → fila vazia.

**Abertura offline:**
service worker serve `/index.html` (cache) + assets; `GET /api/jogos`, `GET /api/participantes`, `GET /api/jogos/{id}/alocacao`, `GET /api/jogos/{id}/checkins` caem no cache; `carona.diaDoJogo.jogoId` restaura a seleção; `lerFila()` sobrepõe o estado do cache.

## Data Structures

| Chave / artefato | Onde | Formato |
|---|---|---|
| `carona.checkins.fila` | `localStorage` | JSON array de `ItemFilaCheckin`, ordem cronológica |
| `carona.diaDoJogo.jogoId` | `localStorage` | string (GUID do jogo) |
| `carona.token` | `localStorage` | já existente (211/30) |
| `manifest.webmanifest` | `frontend/public/` | JSON do manifest |
| `sw.js` | `frontend/public/` | service worker; cache `carona-v1` |

## File / Module Layout

**Propriedade da 211 (já especificados em `management/specs/211-checkin-embarque/design.md`):**
- Backend: `CheckinEmbarque.cs`, `CheckinEmbarqueConfiguration.cs`, `CheckinEmbarqueRepository.cs`, `ICheckinEmbarqueRepository.cs`, `CheckinDtos.cs`, `CheckinService.cs`, `CheckinsController.cs`, migration `AddCheckinEmbarque`.
- Frontend: `frontend/src/pages/DiaDoJogoPage.tsx`, `frontend/src/types/index.ts`, `frontend/src/api/client.ts`, `frontend/src/components/{Icone,Layout}.tsx`, `frontend/src/App.tsx`, `frontend/src/index.css`.

**Previstos para a 212 (detalhados no spec 212, respeitando este contrato):**
- Novos: `frontend/public/manifest.webmanifest`, `frontend/public/icone.svg`, `frontend/public/sw.js`, `frontend/src/pwa/filaCheckins.ts`. A pasta `frontend/public/` ainda **não existe** no repositório: a 212 a cria (o Vite copia o conteúdo de `public/` para a raiz do `dist`) e os arquivos entram no bundle `nginx` sem mudança no `frontend/Dockerfile`. O registro do service worker fica inline em `frontend/src/main.tsx` (sem módulo auxiliar).
- Modificados: `frontend/index.html`, `frontend/src/main.tsx`, `frontend/src/pages/DiaDoJogoPage.tsx` (estado efetivo/pendente + seletor persistido + flush), `frontend/src/auth/AuthContext.tsx` (`sincronizarFila()` após login), `frontend/src/index.css` (`.embarque-pessoa.pendente`).

**Documentação:** `management/roadmap.md` (status de 210/211/212), `deploy.md` (registro do smoke integrado, FR-006).

## Testing Strategy

**Contrato (211 — já coberto no filho):** testes de `CheckinService` (idempotência, 404, 400) e do endpoint por smoke `curl`.

**Contrato (212 — a detalhar no filho):**
- `filaCheckins`: `lerFila` com JSON inválido devolve `[]` e regrava `[]`; `enfileirar` preserva ordem; `removerItem` por id; `novoId()` devolve string não vazia com e sem `crypto.randomUUID`.
- `estadoEfetivo`: fila sobrepõe servidor; último item do par vence; sem item devolve o servidor com `pendente: false`.
- `sincronizarFila`: 2xx remove e acumula em `confirmados`; 400 remove e acumula em `erros`; 401/404/5xx/rede param e mantêm; guarda de reentrância devolve listas vazias quando ocupado.

**Integração (este spec):** itens 1–8 da tabela "Verificação integrada" acima, executados ao final da 212 e registrados em `deploy.md`.

## Migration / Rollback

- **Este spec:** sem alteração de banco, de API ou de dependências.
- **211:** cria a tabela `CheckinsEmbarque` (migração `AddCheckinEmbarque`); rollback = reverter o commit e `DROP TABLE "CheckinsEmbarque"`.
- **212:** apenas arquivos de frontend; rollback = reverter o commit do frontend (o check-in online da 211 continua funcionando; itens remanescentes em `carona.checkins.fila` são inertes).
- **Ordem de rollback segura:** primeiro a 212 (frontend), depois a 211 (backend). Reverter só a 211 não apaga a fila: o flush para em `404` e mantém os itens.
