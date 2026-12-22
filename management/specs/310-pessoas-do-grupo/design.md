# Spec 310: Pessoas do grupo (ver, adicionar, remover e buscar) — Design

## Design Approach

Um único arquivo de produção muda: `frontend/src/pages/GrupoFormPage.tsx`. A tela já carrega o grupo
(`GET /api/grupos/{id}`, que **já devolve `participantes`**) e o backend já expõe
`PUT /api/participantes/{id}` com `grupoId` (entrar/sair do grupo, com validação de rota e de
capacidade). Então tudo é frontend: duas listas com busca, reusando `CampoBusca`, `useBusca`,
`TabelaRolavel` e `compararPorNome`.

```
┌─ GrupoFormPage (/grupos/:id) ────────────────────────────────────────────────────────┐
│ form  Nome / Rota  [Salvar] [Cancelar]              (inalterado)                     │
│                                                                                      │
│ h2 Pessoas do grupo (3/15)                                                           │
│ CampoBusca (buscaGrupo) → useBusca → sort(compararPorNome)                           │
│ TabelaRolavel: Nome | Ações[Remover]  ──┐                                            │
│                                          ├─ PUT /api/participantes/{id} {…, grupoId}  │
│ h2 Adicionar pessoas                     │   grupoId: null  (remover)                │
│ (cheio? → aviso de capacidade)           │   grupoId: grupo.id (adicionar)           │
│ CampoBusca (buscaCandidatos) → useBusca  │                                            │
│ TabelaRolavel: Nome | Ações[Adicionar] ──┘  → await carregar() → aviso               │
└──────────────────────────────────────────────────────────────────────────────────────┘
```

## Architecture Decisions

**DA-001 — Nenhuma mudança de backend.**
`GrupoResponse` já traz `Participantes` (`GrupoRepository` faz `Include(g => g.Participantes)`) e
`PUT /api/participantes/{id}` já grava `GrupoId`. `ParticipanteService.ValidarGrupoAsync` já valida
rota, existência do grupo e capacidade (15). KISS: não criar endpoint novo.

**DA-002 — Remover = desvincular (`grupoId: null`).**
Decisão de produto: o cadastro do participante nunca é apagado por esta tela. Remover é
`PUT /api/participantes/{id}` com `grupoId: null`; adicionar é o mesmo `PUT` com `grupoId: grupo.id`.
Uma única função (`alterarGrupoDoParticipante`) cobre os dois casos.

**DA-003 — Candidatos filtrados no cliente.**
`GET /api/participantes` já devolve a lista completa (usada por outras telas). Candidato =
`p.rota === grupo.rota && p.grupoId !== grupo.id` — inclui quem está sem grupo e quem está em outro
grupo da mesma rota. A rota comparada é a **do grupo salvo** (`grupo.rota`), não a do formulário.

**DA-004 — Recarga sem "piscar" a tela.**
`carregar` é extraído para `useCallback(async () => …)` e passa a buscar grupo + participantes em
paralelo (`Promise.all`). O formulário deixa de depender de `carregando` e passa a depender de
`grupo`: `{carregando && !grupo ? <p className="carregando">…</p> : grupo && (…)}` (mesmo padrão do
`InicioPage`). Assim, chamar `carregar()` depois de adicionar/remover não esconde o formulário.

**DA-005 — Reuso, zero CSS.**
`CampoBusca` (Spec 280) para as duas buscas, `useBusca`/`filtrarPorBusca` para o filtro sem
acento/caixa, `TabelaRolavel` (Spec 150) para as listas — inclusive o layout de cartões em ≤ 640px.
`textosDoParticipante` é declarado uma vez no módulo (função estável para o memo do `useBusca`).

**DA-006 — Ordem alfabética fixa.**
As duas listas são ordenadas com `compararPorNome` (`pt-BR`, `sensitivity: 'base'`). Não há
seletor de ordenação nesta tela (não foi pedido; KISS).

**DA-007 — Confirmação só no remover.**
`Remover` pede `window.confirm(\`Remover "${p.nome}" do grupo?\`)` (padrão das exclusões do app).
`Adicionar` não pede confirmação (ação não destrutiva). `processando` desabilita todos os botões
enquanto a chamada está em voo.

## Component / Module Breakdown

### `frontend/src/pages/GrupoFormPage.tsx` (modificado — único arquivo de produção)

> **Ordem no arquivo:** todos os hooks (`useState`, `useCallback`, `useEffect`, `useMemo` e as duas
> chamadas de `useBusca`) ficam **antes** do `if (naoEncontrado) { return … }` que já existe na
> página (hoje na linha ~77) — a regra dos hooks do React proíbe hook depois de um `return`
> condicional. Os handlers (`remover`, `adicionar`, `alterarGrupoDoParticipante`) e o `salvar`
> podem ficar depois desse `if`.

**Imports novos:** `useCallback`, `useMemo` (de `react`), `CabecalhoOrdenavel` **não** entra;
entram `CampoBusca`, `TabelaRolavel`, `useBusca`, `compararPorNome`, e os tipos `Participante`
(já existe `Grupo`, `GrupoRequest`, `Rota`).

```tsx
import { useCallback, useEffect, useMemo, useState } from 'react';
import type { FormEvent } from 'react';
import { useNavigate, useParams } from 'react-router-dom';
import axios from 'axios';
import { api, apiErrorMessage } from '../api/client';
import CampoBusca from '../components/CampoBusca';
import TabelaRolavel from '../components/TabelaRolavel';
import { useBusca } from '../hooks/useBusca';
import { compararPorNome } from '../hooks/useOrdenacao';
import type { Grupo, GrupoRequest, Participante, Rota } from '../types';

const ROTAS: Rota[] = ['Quitandinha', 'Bingen'];
const CAPACIDADE_GRUPO = 15; // Grupo.CapacidadeMaxima
const textosDoParticipante = (p: Participante) => [p.nome];
```

**Estados** (além dos atuais `nome`, `rota`, `erro`, `carregando`, `naoEncontrado`):

```tsx
const [grupo, setGrupo] = useState<Grupo | null>(null);
const [participantes, setParticipantes] = useState<Participante[]>([]);
const [buscaGrupo, setBuscaGrupo] = useState('');
const [buscaCandidatos, setBuscaCandidatos] = useState('');
const [processando, setProcessando] = useState(false);
const [aviso, setAviso] = useState('');
```

**Carga** (substitui o `useEffect` atual com flag `ativo`):

```tsx
const carregar = useCallback(async () => {
  if (!id) {
    setNaoEncontrado(true);
    setCarregando(false);
    return;
  }

  setCarregando(true);

  try {
    const [grupoRes, participantesRes] = await Promise.all([
      api.get<Grupo>(`/api/grupos/${id}`),
      api.get<Participante[]>('/api/participantes'),
    ]);

    setGrupo(grupoRes.data);
    setParticipantes(participantesRes.data);
    setNome(grupoRes.data.nome);
    setRota(grupoRes.data.rota);
    setErro('');
  } catch (error) {
    if (axios.isAxiosError(error) && error.response?.status === 404) {
      setNaoEncontrado(true);
    } else {
      setErro(apiErrorMessage(error));
    }
  } finally {
    setCarregando(false);
  }
}, [id]);

useEffect(() => {
  void carregar();
}, [carregar]);
```

**Derivados:**

```tsx
const candidatos = useMemo(() => {
  if (!grupo) {
    return [];
  }

  return participantes
    .filter((p) => p.rota === grupo.rota && p.grupoId !== grupo.id)
    .sort(compararPorNome);
}, [participantes, grupo]);

const doGrupoVisiveis = useBusca(grupo?.participantes ?? [], buscaGrupo, textosDoParticipante);
const doGrupoOrdenados = useMemo(() => [...doGrupoVisiveis].sort(compararPorNome), [doGrupoVisiveis]);
const candidatosVisiveis = useBusca(candidatos, buscaCandidatos, textosDoParticipante);
```

**Mutações:**

```tsx
async function alterarGrupoDoParticipante(
  participante: Participante,
  grupoId: string | null,
  mensagem: string,
) {
  setErro('');
  setAviso('');
  setProcessando(true);

  try {
    await api.put(`/api/participantes/${participante.id}`, {
      nome: participante.nome,
      whatsApp: participante.whatsApp,
      rota: participante.rota,
      grupoId,
    });

    await carregar();
    setAviso(mensagem);
  } catch (error) {
    setErro(apiErrorMessage(error));
  } finally {
    setProcessando(false);
  }
}

async function remover(participante: Participante) {
  if (!window.confirm(`Remover "${participante.nome}" do grupo?`)) {
    return;
  }

  await alterarGrupoDoParticipante(participante, null, 'Participante removido do grupo.');
}

async function adicionar(participante: Participante) {
  if (!grupo) {
    return;
  }

  await alterarGrupoDoParticipante(participante, grupo.id, 'Participante adicionado ao grupo.');
}
```

`salvar` ganha `setAviso('')` no início (mantém o resto: `PUT /api/grupos/${id}` + `navigate('/grupos')`).

**JSX** — o `{erro && <p className="erro">{erro}</p>}` ganha o irmão
`{aviso && <p className="aviso">{aviso}</p>}`; o bloco `{carregando ? … : <form>…</form>}` vira:

```tsx
{carregando && !grupo ? (
  <p className="carregando">Carregando…</p>
) : (
  grupo && (
    <>
      <form onSubmit={(event) => void salvar(event)} className="formulario">
        {/* Nome, Rota, Salvar, Cancelar — exatamente como hoje */}
      </form>

      <h2>{`Pessoas do grupo (${grupo.participantes.length}/${CAPACIDADE_GRUPO})`}</h2>

      <CampoBusca valor={buscaGrupo} onChange={setBuscaGrupo} placeholder="Pesquisar por nome" />

      {grupo.participantes.length === 0 ? (
        <p className="vazio">Nenhum participante neste grupo.</p>
      ) : (
        <TabelaRolavel>
          <thead>
            <tr>
              <th>Nome</th>
              <th>Ações</th>
            </tr>
          </thead>
          <tbody>
            {doGrupoOrdenados.length === 0 && (
              <tr>
                <td colSpan={2} className="vazio">{`Nenhum resultado para "${buscaGrupo.trim()}".`}</td>
              </tr>
            )}

            {doGrupoOrdenados.map((p) => (
              <tr key={p.id}>
                <td data-label="Nome">{p.nome}</td>
                <td className="td-acoes">
                  <div className="acoes">
                    <button
                      type="button"
                      className="perigo"
                      disabled={processando}
                      onClick={() => void remover(p)}
                    >
                      Remover
                    </button>
                  </div>
                </td>
              </tr>
            ))}
          </tbody>
        </TabelaRolavel>
      )}

      <h2>Adicionar pessoas</h2>

      {grupo.participantes.length >= CAPACIDADE_GRUPO ? (
        <p className="vazio">Grupo atingiu a capacidade máxima de 15 participantes.</p>
      ) : candidatos.length === 0 ? (
        <p className="vazio">{`Nenhum participante de ${grupo.rota} fora deste grupo.`}</p>
      ) : (
        <>
          <CampoBusca
            valor={buscaCandidatos}
            onChange={setBuscaCandidatos}
            placeholder="Pesquisar por nome"
          />

          <TabelaRolavel>
            <thead>
              <tr>
                <th>Nome</th>
                <th>Ações</th>
              </tr>
            </thead>
            <tbody>
              {candidatosVisiveis.length === 0 && (
                <tr>
                  <td colSpan={2} className="vazio">{`Nenhum resultado para "${buscaCandidatos.trim()}".`}</td>
                </tr>
              )}

              {candidatosVisiveis.map((p) => (
                <tr key={p.id}>
                  <td data-label="Nome">{p.nome}</td>
                  <td className="td-acoes">
                    <div className="acoes">
                      <button type="button" disabled={processando} onClick={() => void adicionar(p)}>
                        Adicionar
                      </button>
                    </div>
                  </td>
                </tr>
              ))}
            </tbody>
          </TabelaRolavel>
        </>
      )}
    </>
  )
)}
```

## Data Flow

```
montagem → carregar() → GET /api/grupos/{id}  +  GET /api/participantes   (Promise.all)
                              │                        │
                        grupo.participantes      lista completa
                              │                        │
        useBusca(…, buscaGrupo)              filter(rota === grupo.rota && grupoId !== grupo.id)
        → sort(compararPorNome)              → useBusca(…, buscaCandidatos)
                              │                        │
                        Tabela [Remover]         Tabela [Adicionar]
                              └──────────┬─────────────┘
                                         ▼
                PUT /api/participantes/{id} {nome, whatsApp, rota, grupoId}
                                         ▼
                              await carregar()  → setAviso('Participante removido/adicionado…')
```

## Data Structures

Nenhum tipo novo. Usa os existentes em `frontend/src/types/index.ts`:

```ts
export interface Participante { id: string; nome: string; whatsApp: string; rota: Rota; grupoId: string | null; }
export interface Grupo { id: string; nome: string; rota: Rota; participantes: Participante[]; }
```

Corpo enviado no `PUT` (contrato já existente `ParticipanteUpdateRequest`):
`{ nome: string, whatsApp: string, rota: Rota, grupoId: string | null }`.

## File / Module Layout

**Modificados:** `frontend/src/pages/GrupoFormPage.tsx`, `management/vision.md`,
`management/roadmap.md`, `management/specs/310-pessoas-do-grupo/*`.

**Novos:** `management/specs/310-pessoas-do-grupo/{requirements,design,task}.md`.

**Não modificados:** todo `backend/**`, `frontend/src/index.css`, `frontend/package.json`,
`frontend/src/components/**`, `frontend/src/hooks/**`, `frontend/src/types/index.ts`,
`frontend/src/api/client.ts`, `frontend/src/pages/GruposPage.tsx`.

## Error Handling

| Situação | Comportamento |
|---|---|
| `GET /api/grupos/{id}` 404 | `naoEncontrado` → tela "Registro não encontrado." (atual) |
| Erro em qualquer `GET` da carga | `setErro(apiErrorMessage(error))` |
| `PUT` de adicionar/remover retorna 400/401/rede | `setErro(apiErrorMessage(error))`, sem `aviso` |
| `window.confirm` cancelado | retorna sem chamar a API, sem erro e sem aviso |
| Grupo cheio (15) | a seção "Adicionar pessoas" mostra só a mensagem de capacidade máxima |
| Busca sem resultado | linha `Nenhum resultado para "termo".` (colspan 2) na tabela correspondente |

## Testing Strategy

Não há testes de frontend no projeto (o `frontend` não tem runner de testes). A verificação é:

1. `npm run build` em `frontend/` (inclui `tsc --noEmit`) → exit 0.
2. `wc -c frontend/dist/assets/*.css` e `gzip -c … | wc -c` → **26.800 / 5.969** (inalterados).
3. `git diff --exit-code backend frontend/src/index.css frontend/package.json` → exit 0.
4. **Roteiro manual no Docker local** (frontend + backend já no ar):
   - abrir `/grupos` → `Editar` num grupo com participantes → conferir o título `Pessoas do grupo (N/15)`
     e a lista em ordem alfabética;
   - digitar parte de um nome na busca do grupo → filtra sem acento/caixa; `Limpar` restaura;
   - `Remover` uma pessoa → confirma, a pessoa sai da lista, o contador cai, aparece
     `Participante removido do grupo.`; conferir em `/participantes` que o cadastro continua (sem grupo);
   - na busca de candidatos, digitar parte do nome → filtra; `Adicionar` → a pessoa entra na lista do
     grupo e some dos candidatos; contador sobe; aparece `Participante adicionado ao grupo.`;
   - grupo com 15 → a seção de adicionar mostra a mensagem de capacidade máxima;
   - viewport ≤ 640px → as duas tabelas viram cartões (`TabelaRolavel`) sem rolagem horizontal.

## Migration / Rollback

Nenhuma migração (sem alteração de schema). Rollback = reverter o commit de
`frontend/src/pages/GrupoFormPage.tsx`; nenhum dado é afetado (a tela só usa endpoints existentes).
