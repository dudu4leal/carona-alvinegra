# Spec 190: Chat Biriba — painel lateral de IA — Design

## Design Approach

Novo componente `ChatBiriba` (frontend) concentra o estado e a UI do chat; a `AlocacaoPage` passa a renderizar o conteúdo em uma coluna flex ao lado do chat e deixa de renderizar a UI antiga (botão "Explicar alocação" e cartões "Explicação"/"Copiloto"). Nenhuma chamada nova de backend: o chat usa `explicarAlocacao` (Spec 170) e `interpretarComando` + endpoints existentes (Spec 180).

```
AlocacaoPage
└── div.alocacao-layout (flex)
    ├── section.alocacao-conteudo   (conteúdo atual, sem os cartões de IA)
    └── ChatBiriba (aside.chat-biriba + botão flutuante .biriba-fab)
```

## Component: `ChatBiriba`

**File:** `frontend/src/components/ChatBiriba.tsx`

**Props:**

```ts
interface Props {
  jogoId: string;
  alocacoes: Alocacao[];
  participantes: Participante[];
  onRecarregar: () => Promise<void>;
}
```

**Estado:**

- `aberto: boolean` (inicia `false`) — controla visibilidade do painel e do botão flutuante; o componente permanece montado, preservando o histórico ao fechar/abrir.
- `texto: string` — conteúdo do input.
- `mensagens: Mensagem[]` — histórico da conversa (tipos abaixo).
- `pensando: boolean` — aguardando resposta do LLM (`Situação`/`Enviar`).
- `aplicando: boolean` — executando uma proposta.
- `jogoAtualRef = useRef(jogoId)` — guarda contra resposta atrasada após troca de jogo.
- `proximoId = useRef(1)` — id incremental das mensagens.
- `mensagensRef` — rolagem automática para o fim.

**Tipos:**

```ts
type StatusProposta = 'pendente' | 'aplicada' | 'descartada' | 'falhou';

interface MensagemUsuario { id: number; autor: 'usuario'; texto: string; }
interface MensagemBiribaTexto { id: number; autor: 'biriba'; tipo: 'texto'; texto: string; }
interface MensagemBiribaProposta {
  id: number; autor: 'biriba'; tipo: 'proposta';
  resumo: string; acoes: CopilotoAcao[];
  descricoes: string[]; // descrições congeladas na criação (não recalculadas no render)
  status: StatusProposta;
}
type Mensagem = MensagemUsuario | MensagemBiribaTexto | MensagemBiribaProposta;
```

**Efeitos:**

1. `[jogoId]`: `jogoAtualRef.current = jogoId; setMensagens([]); setTexto('');`
2. `[aberto, mensagens, pensando]`: se aberto e `mensagensRef.current` existir, `scrollTop = scrollHeight`.

**Funções:**

- `adicionarMensagem(mensagem)` — adiciona com `id` incremental.
- `marcarStatus(id, status)` — atualiza `status` da mensagem de proposta correspondente.
- `descricaoDaAcao(acao)` — mesma lógica determinística do Spec 180 (`alocar`, `criarVan`, `criarSpin`, `mover` com nomes do `participantePorId` e destino `Não alocados`/`Van N (Rota)`/`Spin (Rota)`/`veículo criado nesta proposta (ref)`/fallback `veículo`).
- `situacao()`:
  1. guarda `!jogoId || ocupado`;
  2. `alvo = jogoId`, `setPensando(true)`;
  3. `explicarAlocacao(alvo)` → se `jogoAtualRef.current === alvo`, adiciona `{ autor: 'biriba', tipo: 'texto', texto: resposta.texto }`;
  4. erro → se mesmo jogo, adiciona `{ autor: 'biriba', tipo: 'texto', texto: apiErrorMessage(error) }`;
  5. `finally setPensando(false)`.
- `enviar(event)` (submit do form):
  1. `preventDefault`; `comando = texto.trim()`; guarda `!jogoId || comando === '' || ocupado`;
  2. `alvo = jogoId`; `setTexto('')`; adiciona mensagem `usuario`; `setPensando(true)`;
  3. `interpretarComando(alvo, comando)` → se mesmo jogo, adiciona proposta `{ resumo, acoes, status: 'pendente' }`;
  4. erro → se mesmo jogo, adiciona texto com `apiErrorMessage(error)`;
  5. `finally setPensando(false)`.
- `aplicar(mensagem)`:
  1. guarda `!jogoId || ocupado`; `alvo = jogoId`; `setAplicando(true)`; `refs = {}`;
  2. percorre `mensagem.acoes` na ordem: `alocar` → `alocarJogo(alvo)`; `criarVan` → `criarVan(alvo, { rota })` (guarda `ref → id`); `criarSpin` → idem; `mover` → `moverParticipantes(alvo, { participanteIds, destino, destinoId: acao.destinoId ?? refs[destinoRef] ?? null (null quando Fora) })`;
  3. em sucesso: se mesmo jogo, `marcarStatus(id, 'aplicada')`; `await onRecarregar().catch(() => undefined)` (as ações já foram aplicadas: falha no reload **não** pode virar `'falhou'`);
  4. erro: se mesmo jogo, `marcarStatus(id, 'falhou')` e adiciona texto com o erro; `await onRecarregar().catch(() => undefined)`;
  5. `finally setAplicando(false)`.

`ocupado = pensando || aplicando`.

**Renderização:**

- `<aside className={aberto ? 'chat-biriba' : 'chat-biriba fechado'} aria-label="Chat Biriba">`:
  - header `.chat-biriba-topo`: `<h2><span aria-hidden="true">🐶</span>Biriba</h2>` + `.acoes` com botão `Situação` (`disabled={!jogoId || ocupado}`, `title="Explicar a situação atual da alocação"`) e botão `Fechar` (`setAberto(false)`);
  - `.chat-biriba-mensagens` (ref para scroll):
    - sem jogo: `<p className="chat-biriba-vazio">Selecione um jogo para conversar com o Biriba.</p>`;
    - com jogo, sem mensagens e sem `pensando`: dica com exemplo de comando;
    - lista de mensagens: usuário → `.chat-msg.usuario` com `<p>`; texto do Biriba → `.chat-msg.biriba` com `<p>` (CSS `white-space: pre-wrap`); proposta → `.chat-msg.biriba` com resumo (se houver), `<ol>` de `descricoes` (congeladas na criação da mensagem; `descricaoDaAcao` é aplicada uma vez ao receber a proposta), e `status === 'pendente'` → botões `Aplicar`/`Descartar` (`.acoes.compactas`, `disabled={ocupado}`) ou rótulo de status (`Proposta aplicada.` / `Proposta descartada.` / `Proposta não aplicada.`);
    - `pensando` → `.chat-msg.biriba.chat-digitando` com `Biriba está digitando…`;
  - `<form className="chat-biriba-composer">`: input (`value={texto}`, `maxLength=500`, `disabled={!jogoId}`, placeholder conforme jogo, `aria-label="Mensagem para o Biriba"`) + `<button type="submit" disabled={!jogoId || ocupado || texto.trim() === ''}>Enviar</button>`.
- Fora do `<aside>`: `{!aberto && <button type="button" className="biriba-fab" onClick={() => setAberto(true)}><span aria-hidden="true">🐶</span>Biriba</button>}`.

## Component: `AlocacaoPage`

**File:** `frontend/src/pages/AlocacaoPage.tsx`

- Remover estados `explicacao`, `gerandoExplicacao`, `comando`, `interpretando`, `aplicando`, `proposta`; `jogoAtualRef` e os dois `useEffect` de limpeza correspondentes; funções `explicar`, `descricaoDaAcao`, `interpretar`, `aplicarProposta`; imports `explicarAlocacao`, `interpretarComando`, `CopilotoAcao`, `CopilotoProposta`.
- Remover o botão `Explicar alocação` do primeiro formulário e o `disabled={interpretando || aplicando}` do `<select>` de Jogo.
- Remover os cartões `Explicação` e `Copiloto` (bloco `{explicacao && ...}` / `{jogoId && ...}`).
- Envolver o retorno:

```tsx
  return (
    <div className="alocacao-layout">
      <section className="alocacao-conteudo">
        {/* conteúdo existente */}
      </section>

      <ChatBiriba
        jogoId={jogoId}
        alocacoes={alocacoes}
        participantes={participantes}
        onRecarregar={recarregar}
      />
    </div>
  );
```

## CSS

**File:** `frontend/src/index.css` — nova seção `/* ---------- Chat Biriba ---------- */` antes de `/* ---------- Responsivo ---------- */`, usando tokens existentes:

- `.alocacao-layout` (flex, gap, `align-items: flex-start`), `.alocacao-conteudo` (`flex: 1 1 auto; min-width: 0`).
- `.biriba-fab` (fixo bottom/right, pílula `--ink`, texto `--ink-contraste`, `box-shadow: --sombra-3`, `z-index: 35`).
- `.chat-biriba` (coluna, `flex: 0 0 360px`, `position: sticky; top: 1rem; height: calc(100vh - 7rem)`, borda/raio/sombra do design system); `.chat-biriba.fechado { display: none; }`.
- `.chat-biriba-topo`, `.chat-biriba-mensagens` (rolagem vertical), `.chat-biriba-vazio`, `.chat-msg` (+ `.usuario` alinhada à direita com fundo `--ink`, `.biriba` à esquerda estilo cartão), `.chat-msg p { white-space: pre-wrap }`, `.chat-msg ol`, `.chat-msg .acoes`, `.chat-status`, `.chat-digitando`, `.chat-biriba-composer` (+ input flex).
- `@media (max-width: 1020px)`: `.chat-biriba` vira gaveta fixa à direita (`position: fixed; top: 0; right: 0; bottom: 0; z-index: 45; width: min(380px, 100vw); height: auto; border-radius: 0`).

## File / Module Layout

**Novos:**
- `frontend/src/components/ChatBiriba.tsx`

**Modificados:**
- `frontend/src/pages/AlocacaoPage.tsx`
- `frontend/src/index.css`
- `management/roadmap.md`, `management/vision.md`

## Testing Strategy

| # | Verificação | Resultado esperado |
|---|---|---|
| 1 | `npx tsc --noEmit` em `frontend/` | exit 0 |
| 2 | `npm run build` em `frontend/` | exit 0 |
| 3 | `grep -n "ChatBiriba" frontend/src/pages/AlocacaoPage.tsx` | import + uso presentes |
| 4 | `grep -n "Explicar alocação\|Copiloto" frontend/src/pages/AlocacaoPage.tsx` | ausentes na página (UI antiga removida) |
| 5 | `dotnet test backend/tests/CaronaAlvinegra.Domain.Tests` | 0 falhas (backend inalterado) |
| 6 | Manual: abrir alocação → botão `🐶 Biriba` → painel à direita; `Situação` traz explicação; enviar comando traz proposta; `Aplicar`/`Descartar` funcionam | conforme FR-001..FR-004 |

## Migration / Rollback

- Sem migração de banco e sem mudança de backend.
- Rollback: reverter o commit do frontend (os endpoints e serviços do backend permanecem).
