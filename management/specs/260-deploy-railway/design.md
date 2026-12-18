# Spec 260: Deploy no Railway (backend, frontend, predictor e Postgres) — Design

## Design Approach

A produção vive num **projeto único do Railway** (plano Hobby), com quatro serviços:

```
                    Railway project (plano Hobby)
┌───────────────────────────────────────────────────────────────────────┐
│  carona-frontend  (Docker: nginx :80)   ── domínio público (target 80) │
│        │  SPA chama https://<carona-backend>.up.railway.app/api/*      │
│        │  (cross-origin; CORS AllowAnyOrigin já configurado)           │
│        ▼                                                              │
│  carona-backend   (Docker: .NET :8080)  ── domínio público (target 8080)│
│        ├──► Postgres (serviço do Railway, volume)  ── rede privada     │
│        └──► carona-predictor (Docker: uvicorn :8000) ── rede privada   │
│              http://carona-predictor.railway.internal:8000             │
│              (SEM domínio público)                                     │
└───────────────────────────────────────────────────────────────────────┘
```

O TLS e os domínios `*.up.railway.app` são emitidos pelo Railway; o deploy é automático no push para `main`. O `docker-compose.yml` + `deploy.md` (Spec 100 / ADR-005) permanecem intocados como plano B.

## Architecture Decisions

- **Railway Hobby (pago por uso):** o dono aceitou custo variável em troca de zero operação de servidor. Diferente do plano free do Render, o Hobby **não dorme** os serviços — não há cold start.
- **Quatro serviços no mesmo projeto:** `carona-backend`, `carona-predictor`, `carona-frontend` (todos Docker via os Dockerfiles existentes) e `Postgres` (banco gerenciado do Railway, com volume). Manter o nome do banco como `Postgres` (as referências `${{Postgres.PG*}}` dependem disso).
- **Configuração versionada por serviço:** um `railway.json` em cada pasta de serviço (`backend/`, `predictor/`, `frontend/`), apontando `build.builder: "DOCKERFILE"` e o `dockerfilePath` **relativo à raiz do repositório** (os Dockerfiles copiam `backend/`, `predictor/`, `frontend/` a partir da raiz, e esse mesmo layout serve o `docker compose`). No painel, cada serviço é configurado com o caminho do seu `railway.json` (Config-as-Code); se o painel/plano não expuser esse campo, configurar **Dockerfile Path** (`backend/Dockerfile`, etc.) e **Healthcheck** (`/health`, `/health`, `/`) diretamente nas configurações do serviço — o resultado é o mesmo.
- **Portas explícitas:** `carona-backend` ouve em 8080 (já fixado em `backend/Dockerfile` via `ASPNETCORE_URLS`), `carona-predictor` em 8000 (`predictor/Dockerfile` honra `$PORT` com fallback 8000; no Railway setar `PORT=8000`), `carona-frontend` em 80 (nginx). O domínio público é gerado com o **target port** correspondente (8080 / 80).
- **Rede privada para o banco e o predictor:** `Previsao__BaseUrl=http://carona-predictor.railway.internal:8000`. O predictor **não** ganha domínio público. A connection string do banco usa **variáveis de referência**:
  `Host=${{Postgres.PGHOST}};Port=${{Postgres.PGPORT}};Database=${{Postgres.PGDATABASE}};Username=${{Postgres.PGUSER}};Password=${{Postgres.PGPASSWORD}}`
  — o Npgsql não aceita a URI `DATABASE_URL` do Railway.
- **SPA cross-origin + proxy `/api/` do nginx no backend público:** o frontend já lê `VITE_API_URL` (`frontend/src/api/client.ts`) e o `frontend/Dockerfile` já declara `ARG VITE_API_URL=/` + `ENV` + `npm run build`. No Railway, as variáveis do serviço são repassadas ao build Docker como build args; basta setar `VITE_API_URL=https://<domínio público do carona-backend>` no serviço `carona-frontend` antes do build. O backend já aceita qualquer origem (`AddCors`/`AllowAnyOrigin`), inclusive preflight. Como o hostname `backend` do Compose não resolve no Railway (o nginx resolve upstreams no boot e cairia), o `location /api/` do `frontend/nginx.conf` passa a apontar para o backend público: `proxy_pass https://carona-alvinegra-production.up.railway.app;`, `proxy_ssl_server_name on;`, `Host $proxy_host` e `X-Forwarded-Proto https`. O `location /api/` vira um caminho same-origin alternativo; o SPA continua usando o `VITE_API_URL`.
- **Segredos apenas no painel:** `ConnectionStrings__DefaultConnection` (montada com referências), `Jwt__Key`, `SeedAdmin__Email`, `SeedAdmin__Password` e `Llm__*` não aparecem em nenhum arquivo rastreado.
- **Detecção de mudanças por serviço (opcional):** Watch Paths no Railway (`backend/**`, `predictor/**`, `frontend/**`) evita rebuildar os três a cada push.

> **Campos a confirmar no painel do Railway:** não houve acesso à documentação online nesta sessão. Os nomes usados nos `railway.json` (`build.builder`, `build.dockerfilePath`, `deploy.healthcheckPath`, `deploy.healthcheckTimeout`, `deploy.restartPolicyType`, `deploy.restartPolicyMaxRetries`) são o schema de config-as-code do Railway; se algum for rejeitado/ignorado, o painel mostra o erro e o fallback é configurar o mesmo valor em Settings do serviço. O mesmo vale para o nome da seção de Config-as-Code e para o campo de Target Port em Settings → Networking.

## Component: `backend/railway.json` (novo)

```json
{
  "build": {
    "builder": "DOCKERFILE",
    "dockerfilePath": "backend/Dockerfile"
  },
  "deploy": {
    "healthcheckPath": "/health",
    "healthcheckTimeout": 300,
    "restartPolicyType": "ON_FAILURE",
    "restartPolicyMaxRetries": 10
  }
}
```

## Component: `predictor/railway.json` (novo)

```json
{
  "build": {
    "builder": "DOCKERFILE",
    "dockerfilePath": "predictor/Dockerfile"
  },
  "deploy": {
    "healthcheckPath": "/health",
    "healthcheckTimeout": 300,
    "restartPolicyType": "ON_FAILURE",
    "restartPolicyMaxRetries": 10
  }
}
```

## Component: `frontend/railway.json` (novo)

```json
{
  "build": {
    "builder": "DOCKERFILE",
    "dockerfilePath": "frontend/Dockerfile"
  },
  "deploy": {
    "healthcheckPath": "/",
    "healthcheckTimeout": 300,
    "restartPolicyType": "ON_FAILURE",
    "restartPolicyMaxRetries": 10
  }
}
```

## Component: `predictor/Dockerfile` (modificado)

```diff
-CMD ["uvicorn", "app.main:app", "--host", "0.0.0.0", "--port", "8000"]
+CMD ["sh", "-c", "uvicorn app.main:app --host 0.0.0.0 --port ${PORT:-8000}"]
```

Sem `PORT` (Compose/VPS) → 8000; com `PORT=8000` (Railway) → 8000.

## Component: `deploy-railway.md` (novo, raiz)

Runbook operacional da produção no Railway. Estrutura obrigatória:

1. **Pré-requisitos** — conta Railway (login GitHub, plano Hobby ativo), GitHub App do Railway autorizado no repo privado `dudu4leal/carona-alvinegra`; Docker/SSH **não** são necessários.
2. **1. Projeto e Postgres** — New Project → Deploy from GitHub repo; adicionar **Database → PostgreSQL** (serviço `Postgres`, com volume). Manter o nome `Postgres`.
3. **2. Backend** — novo serviço do mesmo repo, nome `carona-backend`, config path `backend/railway.json`; variáveis (tabela da seção 5); Networking → Generate Domain → **Target Port 8080**; anotar a URL `https://<...>.up.railway.app`.
4. **3. Predictor** — novo serviço, nome `carona-predictor`, config path `predictor/railway.json`; variável `PORT=8000`; **sem** domínio público.
5. **4. Frontend** — novo serviço, nome `carona-frontend`, config path `frontend/railway.json`; variável `VITE_API_URL=https://<domínio do carona-backend>`; Networking → Generate Domain → **Target Port 80**.
6. **5. Variáveis** — tabela completa (ver abaixo).
7. **6. Domínios e portas** — resumo do que é público e do que é privado.
8. **7. Verificação** — smoke tests `curl` (backend `/health`, frontend `/` e `/login`, `/sw.js` e `/manifest.webmanifest`, login, `/api/jogos` com Bearer), checagem de que o bundle do frontend aponta para a URL do backend (e não `localhost`), logs do predictor (`Uvicorn running on http://0.0.0.0:8000`), e previsão via backend.
9. **8. Operação** — push em `main` → deploy automático; redeploy/rollback pelo histórico de deployments; logs; variáveis; Watch Paths; usage/spending limit.
10. **9. Diagnóstico** — tabela Sintoma / Causa provável / Correção.
11. **10. Custos e limites** — Hobby pago por uso (RAM/vCPU/volume somados), sem sleep, estimativa ~US$ 10–18/mês para os quatro serviços, conferir usage e ativar limite de gasto; confirmar preços no painel.
12. **11. Plano B (VPS)** — ponteiro para `deploy.md` (Spec 100), sem alterações.

## Data Flow

1. **Frontend:** browser carrega `https://<carona-frontend>.up.railway.app` → nginx serve o bundle (`VITE_API_URL` embutido no build).
2. **API:** o SPA chama `https://<carona-backend>.up.railway.app/api/*` (cross-origin, CORS `AllowAnyOrigin`) com `Authorization: Bearer <jwt>`.
3. **Backend → banco:** connection string montada com `${{Postgres.PG*}}` (rede privada do Railway); migrations aplicadas no startup (até 10 tentativas de 3 s).
4. **Backend → previsão:** `POST /api/jogos/{id}/previsao-demanda` → `http://carona-predictor.railway.internal:8000/prever` (rede privada; timeout default de 10 s, sem cold start no Hobby).
5. **IA:** sem `Llm__ApiKey`/`Llm__BaseUrl`/`Llm__Model` → `400 Serviço de IA não configurado.` (ADR-006).

## Data Structures

Sem alteração de schema, entidades ou contratos HTTP. Configurações novas: os três `railway.json`.

**Variáveis por serviço:**

| Serviço | Variável | Valor |
|---|---|---|
| `carona-backend` | `ASPNETCORE_ENVIRONMENT` | `Production` |
| `carona-backend` | `ConnectionStrings__DefaultConnection` | `Host=${{Postgres.PGHOST}};Port=${{Postgres.PGPORT}};Database=${{Postgres.PGDATABASE}};Username=${{Postgres.PGUSER}};Password=${{Postgres.PGPASSWORD}}` |
| `carona-backend` | `Jwt__Key` | segredo (mín. 32 chars) |
| `carona-backend` | `Jwt__Issuer` / `Jwt__Audience` | `CaronaAlvinegra` |
| `carona-backend` | `Jwt__ExpirationMinutes` | `480` |
| `carona-backend` | `SeedAdmin__Email` / `SeedAdmin__Password` | e-mail do Jones / senha (mín. 6) |
| `carona-backend` | `Previsao__BaseUrl` | `http://carona-predictor.railway.internal:8000` |
| `carona-backend` | `Llm__ApiKey` / `Llm__BaseUrl` / `Llm__Model` | opcionais (vazios = IA desligada) |
| `carona-predictor` | `PORT` | `8000` |
| `carona-frontend` | `VITE_API_URL` | `https://<domínio público do carona-backend>` |
| `Postgres` | — | variáveis do próprio template (`PGHOST`, `PGPORT`, `PGUSER`, `PGPASSWORD`, `PGDATABASE`, `DATABASE_URL`) |

## File / Module Layout

**Novos:** `backend/railway.json`, `predictor/railway.json`, `frontend/railway.json`, `deploy-railway.md`, `management/specs/260-deploy-railway/{requirements.md,design.md,task.md}`.
**Modificados:** `predictor/Dockerfile` (CMD), `frontend/nginx.conf` (proxy `/api/` → backend público do Railway), `management/adr.md` (ADR-008), `management/vision.md` (V13), `management/roadmap.md` (linha 260 + grafo).
**Removidos:** `render.yaml`, `deploy-render.md`, `management/specs/260-deploy-render-neon/` (artefatos do plano Render).
**Não modificados:** todo `backend/**` (exceto `railway.json`), todo `frontend/**` (exceto `railway.json` e `nginx.conf`), `docker-compose.yml`, `deploy.md`, `brainstorm.md`, `decisoes.md`.

## Testing Strategy

Sem testes de unidade novos (não há código de aplicação). Verificações determinísticas no repositório:

| # | Verificação | Comando | Espera |
|---|---|---|---|
| 1 | Três `railway.json` válidos | `python3 -c "import json;[json.load(open(p)) for p in ['backend/railway.json','predictor/railway.json','frontend/railway.json']]"` | exit 0 |
| 2 | Dockerfile paths corretos | `grep -h dockerfilePath backend/railway.json predictor/railway.json frontend/railway.json` | 3 caminhos |
| 3 | Healthchecks | `grep -h healthcheckPath backend/railway.json predictor/railway.json frontend/railway.json` | `/health`, `/health`, `/` |
| 4 | Predictor honra `PORT` | `grep -n '\${PORT:-8000}' predictor/Dockerfile` | encontra o `CMD` |
| 5 | Sem artefatos Render | `ls render.yaml deploy-render.md management/specs/260-deploy-render-neon` | não existem |
| 6 | Compose/`deploy.md` intactos | `git diff --exit-code docker-compose.yml deploy.md` | exit 0 |
| 7 | Sem regressão de build | `dotnet build`, `dotnet test`, `npx tsc --noEmit`, `npm run build` | verdes |
| 8 | `.env` não rastreado | `git ls-files \| grep -x ".env"` | vazio |
| 9 | Rastreabilidade | `grep -n "ADR-008" management/adr.md`; `grep -n "deploy-railway\|V13" management/vision.md management/roadmap.md` | encontra tudo |
| 10 | nginx sem `backend:8080` | `grep -n "backend:8080" frontend/nginx.conf` | vazio; `grep -n "proxy_ssl_server_name\|\$proxy_host" frontend/nginx.conf` encontra |

**Validação ao vivo (manual, exige conta Railway — feita pelo dono com o `deploy-railway.md`):** criar projeto, Postgres, os 3 serviços, variáveis e domínios; rodar a seção 7 do runbook. É o que permite mover o spec de `implemented` para `audited`.

## Migration / Rollback

- **Migração:** nenhuma (sem schema novo). O backend aplica as migrations existentes no Postgres do Railway no primeiro startup.
- **Rollback da aplicação:** histórico de Deployments do Railway (redeploy de um deployment anterior) ou `git revert` do commit deste spec.
- **Rollback do banco:** Railway `Postgres` aceita backup/snapshot pelo painel (conferir disponibilidade no plano); `pg_dump` manual via conexão pública.
- **Remoção total do PaaS:** excluir o projeto no Railway; o `docker-compose.yml` + `deploy.md` (VPS) continuam prontos para uso — **exceção:** reverter o `proxy_pass` do `frontend/nginx.conf` para `http://backend:8080` (1 linha, FR-005) antes de usar o Compose/VPS.
