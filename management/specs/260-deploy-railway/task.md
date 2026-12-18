<!-- PIPELINE-CONTRACT: Task completion is determined by "**Status:** [x] done" at the end of each "### Task N" section.
     Checkboxes "- [ ]" under "**Validation:**" are human verification guides — the pipeline ignores them completely.
     To mark a task as done, add "**Status:** [x] done". To mark it as pending, use "**Status:** [ ] pending". -->
# Spec 260: Deploy no Railway (backend, frontend, predictor e Postgres) — Implementation Tasks

## Task Order

Tasks MUST be executed sequentially in numerical order. Each task depends on the completion of all preceding tasks.

## Tasks

### Task 1: SDD — ADR-008, V13, roadmap e limpeza dos artefatos Render

**Objective:** Registrar a decisão arquitetural (Railway com backend, predictor, frontend e Postgres; VPS como plano B), o valor V13 e a entrada do spec 260 (`deploy-railway`) no roadmap, removendo os artefatos do plano Render.
**Requirements Covered:** FR-004
**Design References:** "Design Approach", "Architecture Decisions"
**Actions:**
1. `management/adr.md`: reescrever o `ADR-008` para Railway.
2. `management/vision.md`: atualizar o bloco `V13` (Railway) com `Delivered by: Spec 260 (deploy-railway)`.
3. `management/roadmap.md`: linha `| 260 | deploy-railway | implemented | V13, ADR-008 |` e entrada do 260 no grafo.
4. Remover `render.yaml`, `deploy-render.md` e `management/specs/260-deploy-render-neon/`.
**Validation:**
- [ ] `grep -n "ADR-008" management/adr.md` encontra o título (Railway).
- [ ] `grep -n "deploy-railway" management/vision.md management/roadmap.md` encontra as referências.
- [ ] `ls render.yaml deploy-render.md management/specs/260-deploy-render-neon` → não existem.
**Status:** [x] done

### Task 2: `railway.json` por serviço

**Objective:** Versionar a configuração de build e deploy de cada serviço Docker (Dockerfile na raiz do repo + healthcheck + restart).
**Requirements Covered:** FR-001
**Design References:** "Component: `backend/railway.json`", "Component: `predictor/railway.json`", "Component: `frontend/railway.json`"
**Actions:**
1. Criar `backend/railway.json` (dockerfilePath `backend/Dockerfile`, health `/health`).
2. Criar `predictor/railway.json` (dockerfilePath `predictor/Dockerfile`, health `/health`).
3. Criar `frontend/railway.json` (dockerfilePath `frontend/Dockerfile`, health `/`).
**Validation:**
- [ ] Os três parseiam como JSON válido.
- [ ] `grep -h dockerfilePath backend/railway.json predictor/railway.json frontend/railway.json` mostra os três caminhos.
- [ ] `grep -h healthcheckPath backend/railway.json predictor/railway.json frontend/railway.json` mostra `/health`, `/health`, `/`.
**Status:** [x] done

### Task 3: `predictor/Dockerfile` — honrar `$PORT`

**Objective:** Permitir que o predictor ouça na porta definida por ambiente, sem mudar o comportamento do Compose/VPS.
**Requirements Covered:** FR-002
**Design References:** "Component: `predictor/Dockerfile` (modificado)"
**Actions:**
1. Trocar o `CMD` para `["sh", "-c", "uvicorn app.main:app --host 0.0.0.0 --port ${PORT:-8000}"]`.
2. Manter `EXPOSE 8000` e o restante do arquivo.
**Validation:**
- [ ] `grep -n '\${PORT:-8000}' predictor/Dockerfile` encontra o `CMD`.
- [ ] `git diff --exit-code docker-compose.yml` exit 0.
**Status:** [x] done

### Task 4: `deploy-railway.md` — runbook operacional

**Objective:** Documentar passo a passo como criar o projeto, o Postgres e os três serviços no Railway, configurar variáveis/domínios e verificar, operar e diagnosticar.
**Requirements Covered:** FR-003
**Design References:** "Component: `deploy-railway.md` (novo, raiz)", "Data Structures" (tabela de variáveis)
**Actions:**
1. Criar `deploy-railway.md` na raiz com as 11 seções obrigatórias.
2. Incluir a connection string com `${{Postgres.PG*}}`, a tabela de variáveis, os `curl` de verificação, a tabela de diagnóstico e a seção de custos/limites.
**Validation:**
- [ ] `grep -n 'Postgres.PGHOST\|Postgres.PGDATABASE' deploy-railway.md` encontra as referências.
- [ ] `grep -n 'railway.internal:8000' deploy-railway.md` encontra o Previsao__BaseUrl.
- [ ] `grep -n 'Target Port\|Hobby\|spending' deploy-railway.md` encontra portas e custos.
- [ ] `grep -n 'deploy.md' deploy-railway.md` encontra a ponte para o plano B.
**Status:** [x] done

### Task 5: Verificação final do repositório

**Objective:** Confirmar que só os arquivos previstos mudaram e que nada regrediu.
**Requirements Covered:** FR-004, NFR-001, NFR-002, NFR-003
**Design References:** "File / Module Layout", "Testing Strategy"
**Actions:**
1. `git status --short` e conferir a lista contra o "File / Module Layout".
2. Rodar as verificações 1–9 da tabela do design.
3. Confirmar `docker-compose.yml`, `deploy.md` intactos e `.env` não rastreado.
**Validation:**
- [ ] `git status --short` mostra apenas: `backend/railway.json`, `predictor/railway.json`, `frontend/railway.json`, `deploy-railway.md`, `predictor/Dockerfile`, `frontend/nginx.conf`, `management/adr.md`, `management/vision.md`, `management/roadmap.md`, `management/specs/260-deploy-railway/`.
- [ ] `git diff --exit-code docker-compose.yml deploy.md` exit 0.
- [ ] `git ls-files | grep -x ".env"` vazio.
**Status:** [x] done

### Task 6: `frontend/nginx.conf` — `/api/` no backend público do Railway

**Objective:** Destravar o start do nginx no Railway (o hostname `backend` do Compose não resolve) e manter o caminho `/api/` funcional apontando para o backend público.
**Requirements Covered:** FR-005
**Design References:** "Architecture Decisions" (SPA cross-origin + proxy `/api/` do nginx no backend público)
**Actions:**
1. `frontend/nginx.conf`: `proxy_pass https://carona-alvinegra-production.up.railway.app;`, `proxy_ssl_server_name on;`, `Host $proxy_host`, `X-Forwarded-Proto https`.
2. Sem outra alteração no arquivo.
**Validation:**
- [ ] `grep -n "backend:8080" frontend/nginx.conf` vazio.
- [ ] `grep -n "proxy_ssl_server_name\|\$proxy_host" frontend/nginx.conf` encontra as linhas.
- [ ] Restante do arquivo (`location /`, `try_files`, `manifest+json`) inalterado.
**Status:** [x] done
