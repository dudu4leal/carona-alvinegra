# Spec 240: Telas de Adversários e Competições — Design

## Design Approach

Duas páginas irmãs e independentes (`AdversariosPage`, `CompeticoesPage`) substituem a `CadastrosPage`. Cada uma é: **cabeçalho com ação `+ Novo`** → **formulário sob demanda** → **contagem** → **grid de fichas**. A identidade visual vem de dois elementos novos e puramente CSS: o **medalhão** (iniciais do adversário em círculo preto/dourado) e o **chip de código** (pílula dourada da competição). Todo o resto reutiliza componentes e classes do design system (Spec 150): `CabecalhoPagina`, `formulario`, `acoes`, `acoes compactas`, `cartao`, `vazio`, `carregando`, `erro`.

```
Layout (nav) ── /adversarios ──► AdversariosPage   ── Editar ──► AdversarioFormPage (/adversarios/:id)
             └─ /competicoes ──► CompeticoesPage   ── Editar ──► CompeticaoFormPage (/competicoes/:id)
             └─ /cadastros/* ──► Navigate to /adversarios (legado)
```

## Architecture Decisions

- **Sem código de backend, sem dependências (KISS):** a spec é 100% `frontend/src`; os dados vêm dos endpoints já existentes da Spec 220 e a contagem de uso deriva da lista de `GET /api/jogos` (que o frontend já tipa e usa em `JogosPage`).
- **Formulário sob demanda:** o formulário de criação deixa de existir o tempo todo. `+ Novo` alterna `mostrandoForm`; `Cancelar` fecha; `Criar` faz `POST`, fecha e recarrega. Enquanto aberto, o botão `+ Novo` do cabeçalho não é renderizado (o formulário tem o seu próprio `Cancelar`).
- **Duas páginas independentes em vez de componente genérico:** `AdversariosPage` e `CompeticoesPage` divergem em identidade (medalhão × chip), campos do formulário (1 × 2) e navegação. Um componente parametrizado seria abstração de uso único duplo; a duplicação é pequena e explícita (KISS > DRY).
- **Uso de jogos no cliente:** `GET /api/jogos` já devolve `adversarioId` e `competicaoId`; a contagem é `jogos.filter(...).length`. Sem endpoint novo.
- **Supersede da Spec 220 apenas nas telas:** `CadastrosPage` é removida; `/cadastros/*` redireciona para `/adversarios` para não quebrar atalhos.
- **Identidade sem imagens:** sem escudo nem assets novos — o medalhão usa `--ink` (fundo) e `--gold` (texto), tokens já existentes; o chip usa `--gold-soft`/`--dourado-texto`/`--linha-dourada`.

## Component: `AdversariosPage`

**File:** `frontend/src/pages/AdversariosPage.tsx` (novo)

```tsx
import CabecalhoPagina from '../components/CabecalhoPagina';
import { useCallback, useEffect, useState } from 'react';
import type { FormEvent } from 'react';
import { useNavigate } from 'react-router-dom';
import axios from 'axios';
import { api, apiErrorMessage } from '../api/client';
import type { Adversario, Jogo } from '../types';

function iniciais(nome: string): string {
  const partes = nome.trim().split(/\s+/).filter(Boolean);

  if (partes.length === 0) {
    return '?';
  }

  if (partes.length === 1) {
    return partes[0].slice(0, 2).toUpperCase();
  }

  return (partes[0][0] + partes[1][0]).toUpperCase();
}

function textoUso(quantidade: number): string {
  if (quantidade === 0) {
    return 'não usado em jogos';
  }

  return quantidade === 1 ? 'usado em 1 jogo' : `usado em ${quantidade} jogos`;
}

export default function AdversariosPage() {
  const navigate = useNavigate();
  const [adversarios, setAdversarios] = useState<Adversario[]>([]);
  const [jogos, setJogos] = useState<Jogo[]>([]);
  const [nome, setNome] = useState('');
  const [mostrandoForm, setMostrandoForm] = useState(false);
  const [erro, setErro] = useState('');
  const [carregando, setCarregando] = useState(true);

  const carregar = useCallback(async () => {
    setCarregando(true);

    try {
      const [adversariosRes, jogosRes] = await Promise.all([
        api.get<Adversario[]>('/api/adversarios'),
        api.get<Jogo[]>('/api/jogos'),
      ]);

      setAdversarios(adversariosRes.data);
      setJogos(jogosRes.data);
      setErro('');
    } catch (error) {
      setErro(apiErrorMessage(error));
    } finally {
      setCarregando(false);
    }
  }, []);

  useEffect(() => {
    void carregar();
  }, [carregar]);

  function abrirForm() {
    setNome('');
    setMostrandoForm(true);
  }

  async function criar(event: FormEvent) {
    event.preventDefault();

    try {
      await api.post('/api/adversarios', { nome });
      setMostrandoForm(false);
      await carregar();
    } catch (error) {
      setErro(apiErrorMessage(error));
    }
  }

  async function excluir(adversario: Adversario) {
    if (!window.confirm(`Excluir "${adversario.nome}"? Esta ação não pode ser desfeita.`)) {
      return;
    }

    try {
      await api.delete(`/api/adversarios/${adversario.id}`);
      await carregar();
    } catch (error) {
      if (axios.isAxiosError(error) && error.response?.status === 409) {
        setErro('Não é possível excluir um adversário que possui jogos.');
      } else {
        setErro(apiErrorMessage(error));
      }
    }
  }

  return (
    <section>
      <CabecalhoPagina titulo="Adversários" subtitulo="Times que o Botafogo enfrenta nos jogos.">
        {!mostrandoForm && (
          <button type="button" onClick={abrirForm}>
            + Novo
          </button>
        )}
      </CabecalhoPagina>

      {erro && <p className="erro">{erro}</p>}

      {mostrandoForm && (
        <form onSubmit={(event) => void criar(event)} className="formulario">
          <label>
            Nome
            <input
              value={nome}
              onChange={(event) => setNome(event.target.value)}
              autoFocus
              required
            />
          </label>

          <div className="acoes">
            <button type="submit">Criar</button>
            <button type="button" onClick={() => setMostrandoForm(false)}>
              Cancelar
            </button>
          </div>
        </form>
      )}

      {carregando ? (
        <p className="carregando">Carregando…</p>
      ) : adversarios.length === 0 ? (
        !erro && (
          <article className="cartao">
            <p className="vazio">Nenhum adversário cadastrado.</p>

            {!mostrandoForm && (
              <div className="acoes">
                <button type="button" onClick={abrirForm}>
                  Cadastrar o primeiro
                </button>
              </div>
            )}
          </article>
        )
      ) : (
        <>
          <p className="contagem-cadastros">
            {adversarios.length} {adversarios.length === 1 ? 'adversário' : 'adversários'}
          </p>

          <ul className="fichas">
            {adversarios.map((adversario) => {
              const usados = jogos.filter((jogo) => jogo.adversarioId === adversario.id).length;

              return (
                <li key={adversario.id} className="ficha">
                  <div className="ficha-topo">
                    <span className="medalhao" aria-hidden="true">
                      {iniciais(adversario.nome)}
                    </span>
                    <strong className="ficha-nome">{adversario.nome}</strong>
                  </div>

                  <div className="ficha-rodape">
                    <span className="ficha-uso">{textoUso(usados)}</span>

                    <div className="acoes compactas">
                      <button
                        type="button"
                        onClick={() => navigate(`/adversarios/${adversario.id}`)}
                      >
                        Editar
                      </button>
                      <button
                        type="button"
                        className="perigo"
                        onClick={() => void excluir(adversario)}
                      >
                        Excluir
                      </button>
                    </div>
                  </div>
                </li>
              );
            })}
          </ul>
        </>
      )}
    </section>
  );
}
```

## Component: `CompeticoesPage`

**File:** `frontend/src/pages/CompeticoesPage.tsx` (novo)

Mesma estrutura de `AdversariosPage`, com estas diferenças:

| Ponto | Adversários | Competições |
|---|---|---|
| Título | `Adversários` | `Competições` |
| Subtítulo | `Times que o Botafogo enfrenta nos jogos.` | `Campeonatos e torneios dos jogos.` |
| Endpoint da lista | `GET /api/adversarios` | `GET /api/competicoes` |
| Identidade no `.ficha-topo` | `<span className="medalhao">` com `iniciais(nome)` | `<span className="chip-codigo">{codigo}</span>` |
| Uso (`n`) | `jogo.adversarioId === adversario.id` | `jogo.competicaoId === competicao.id` |
| Estado vazio (somente quando `erro === ''`) | `Nenhum adversário cadastrado.` + `Cadastrar o primeiro` | `Nenhuma competição cadastrada.` + `Cadastrar a primeira` |
| Contagem | `N adversário` / `N adversários` | `N competição` / `N competições` |
| Formulário | label `Nome` (`autoFocus`, `required`) | labels `Nome` e `Código` (`placeholder="BR-26"`), ambos `required` |
| POST | `/api/adversarios { nome }` | `/api/competicoes { nome, codigo }` |
| Editar | `/adversarios/{id}` | `/competicoes/{id}` |
| DELETE | `/api/adversarios/{id}` | `/api/competicoes/{id}` |
| Mensagem 409 | `Não é possível excluir um adversário que possui jogos.` | `Não é possível excluir uma competição que possui jogos.` |

Estados com `nome` e `codigo` no formulário de competição:
`const [nome, setNome] = useState(''); const [codigo, setCodigo] = useState('');`
`abrirForm` zera os dois; `Criar` envia `{ nome, codigo }` e fecha.

## Component: Navegação, ícones, rotas e páginas de edição

### `frontend/src/components/Icone.tsx`

Remover de `NomeIcone`/`CAMINHOS`:

```ts
| 'cadastros';
```

```ts
cadastros: 'M4 4h16v16H4zM4 9h16M4 14h16M9 4v16',
```

Acrescentar:

```ts
| 'adversarios'
| 'competicoes';
```

```ts
adversarios: 'M12 22s8-4 8-10V5l-8-3-8 3v7c0 6 8 10 8 10Z',
competicoes: 'M8 21h8M12 17v4M7 4h10v5a5 5 0 0 1-10 0V4ZM7 6H4v1a3 3 0 0 0 3 3M17 6h3v1a3 3 0 0 1-3 3',
```

### `frontend/src/components/Layout.tsx`

Trocar o item de `NAVEGACAO`:

```ts
  { para: '/cadastros', label: 'Cadastros', icone: 'cadastros' },
```

por:

```ts
  { para: '/adversarios', label: 'Adversários', icone: 'adversarios' },
  { para: '/competicoes', label: 'Competições', icone: 'competicoes' },
```

### `frontend/src/App.tsx`

Imports: remover `CadastrosPage`; acrescentar `AdversariosPage` e `CompeticoesPage` (mantendo `AdversarioFormPage` e `CompeticaoFormPage`).

Rotas (dentro da rota protegida com `Layout`, no lugar das três `/cadastros*`):

```tsx
        <Route path="/adversarios" element={<AdversariosPage />} />
        <Route path="/adversarios/:id" element={<AdversarioFormPage />} />
        <Route path="/competicoes" element={<CompeticoesPage />} />
        <Route path="/competicoes/:id" element={<CompeticaoFormPage />} />
        <Route path="/cadastros/*" element={<Navigate to="/adversarios" replace />} />
```

### `frontend/src/pages/CadastrosPage.tsx`

Removido.

### `frontend/src/pages/AdversarioFormPage.tsx` e `CompeticaoFormPage.tsx`

Trocar `navigate('/cadastros')` por `navigate('/adversarios')` (adversário) e `navigate('/competicoes')` (competição) — ocorre em: botão `Voltar` do estado 404, `Cancelar` e após o `PUT` bem-sucedido.

## Component: CSS — Fichas de cadastro

**File:** `frontend/src/index.css` — nova seção inserida **antes** de `/* ---------- Responsivo ---------- */` (depois de `/* ---------- Dia do jogo ---------- */`):

```css
/* ---------- Fichas de cadastro ---------- */

.contagem-cadastros {
  margin: 0 0 0.7rem;
  color: var(--ink-muted);
  font-size: 0.82rem;
  font-weight: 600;
}

.fichas {
  list-style: none;
  margin: 0;
  padding: 0;
  display: grid;
  grid-template-columns: repeat(auto-fill, minmax(240px, 1fr));
  gap: 0.8rem;
}

.ficha {
  display: flex;
  flex-direction: column;
  gap: 0.7rem;
  background: var(--surface);
  border: 1px solid var(--line);
  border-radius: var(--raio-g);
  padding: 0.85rem 0.95rem;
  box-shadow: var(--sombra-1);
}

.ficha-topo {
  display: flex;
  align-items: center;
  gap: 0.7rem;
  min-width: 0;
}

.medalhao {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  flex: 0 0 auto;
  width: 40px;
  height: 40px;
  border-radius: 999px;
  background: var(--ink);
  color: var(--gold);
  font-size: 0.82rem;
  font-weight: 700;
  letter-spacing: 0.03em;
}

.chip-codigo {
  display: inline-flex;
  align-items: center;
  flex: 0 0 auto;
  padding: 0.28rem 0.6rem;
  border-radius: 999px;
  border: 1px solid var(--linha-dourada);
  background: var(--gold-soft);
  color: var(--dourado-texto);
  font-family: var(--mono);
  font-size: 0.78rem;
  font-weight: 700;
  white-space: nowrap;
}

.ficha-nome {
  flex: 1;
  min-width: 0;
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
  font-weight: 650;
}

.ficha-rodape {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 0.5rem;
  flex-wrap: wrap;
}

.ficha-uso {
  color: var(--ink-muted);
  font-size: 0.78rem;
}
```

## Data Flow

1. Montou `AdversariosPage` → `Promise.all([GET /api/adversarios, GET /api/jogos])` → conta uso por `adversarioId` → renderiza fichas.
2. `+ Novo` → formulário inline (input focado) → `POST /api/adversarios` → fecha e recarrega a lista.
3. `Editar` → `/adversarios/{id}` (`AdversarioFormPage`, inalterada exceto destino do `navigate`) → `PUT` → volta para `/adversarios`.
4. `Excluir` → `confirm` → `DELETE /api/adversarios/{id}` → `204` recarrega; `409` mostra a mensagem específica.
5. Idem para competições trocando o endpoint e os campos (`nome`, `codigo`).

## Data Structures

Nenhuma nova — apenas `Adversario`, `Competicao`, `Jogo` de `frontend/src/types/index.ts` (inalterado).

## File / Module Layout

**Novos:** `frontend/src/pages/AdversariosPage.tsx`, `frontend/src/pages/CompeticoesPage.tsx`.
**Modificados:** `frontend/src/App.tsx`, `frontend/src/components/Layout.tsx`, `frontend/src/components/Icone.tsx`, `frontend/src/pages/AdversarioFormPage.tsx`, `frontend/src/pages/CompeticaoFormPage.tsx`, `frontend/src/index.css`.
**Removido:** `frontend/src/pages/CadastrosPage.tsx`.
**Não modificados:** `backend/**`, `frontend/src/api/client.ts`, `frontend/src/types/index.ts`, `frontend/package.json`, `frontend/nginx.conf`, `frontend/Dockerfile`.

## Testing Strategy

Não há runner de testes no frontend (Vitest não instalado; NFR-002 da 212/220 proíbe dependência nova). Verificações determinísticas:

| # | Verificação | Esperado |
|---|---|---|
| 1 | `grep -rn "CadastrosPage" frontend/src` | vazio |
| 2 | `grep -n "adversarios\|competicoes" frontend/src/components/Layout.tsx` | os dois itens de menu |
| 3 | `grep -n "cadastros/\*" frontend/src/App.tsx` | redirect legado presente |
| 4 | `grep -rn "cadastros" frontend/src/pages/AdversarioFormPage.tsx frontend/src/pages/CompeticaoFormPage.tsx` | vazio |
| 5 | `npx tsc --noEmit` em `frontend/` | exit 0 |
| 6 | `npm run build` em `frontend/` | exit 0 |
| 7 | `docker compose up -d --build frontend` + `curl -o /dev/null -w "%{http_code}" http://127.0.0.1/adversarios` | `200` |
| 8 | Smoke manual (navegador): `/adversarios` mostra fichas com medalhão e "usado em N jogos"; `+ Novo` cria e fecha o formulário; `Editar`/`Excluir` funcionam; `/competicoes` idem com chip; `/cadastros` cai em `/adversarios` | conforme FR-001..FR-004 |

## Migration / Rollback

- Sem banco, sem API, sem dependência. Rollback = reverter o commit do frontend: a `CadastrosPage` e o item "Cadastros" voltam; nenhuma rota de API muda.
