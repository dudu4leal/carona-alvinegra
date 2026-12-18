---
name: deploy-railway
status: implemented
references: V13, ADR-008
---

# Spec 260: Deploy no Railway (backend, frontend, predictor e Postgres)

## Value Delivery

> **V13: Publicação sem servidor no Railway (PaaS)**

Coloca o sistema no ar para o Jones **sem VPS e sem operar servidor**: backend, frontend e predictor como serviços Docker no **Railway** (plano Hobby, pago por uso) e PostgreSQL gerenciado no próprio Railway (serviço `Postgres` com volume). A **rede privada** do Railway liga backend, predictor e banco; o **TLS e os domínios públicos** saem prontos do Railway; o deploy é um `git push` com configuração versionada (`railway.json` por serviço) e segredos somente no painel. O caminho VPS (`deploy.md`, Spec 100 / ADR-005) permanece como plano B, intocado.

**Escopo:** três `railway.json` (novos), `deploy-railway.md` (novo), `predictor/Dockerfile` (1 linha: honrar `$PORT`), `frontend/nginx.conf` (proxy `/api/` para o backend público do Railway), `management/adr.md` (ADR-008), `management/vision.md` (V13), `management/roadmap.md`. **Sem** alteração de código de aplicação, domínio, schema ou `docker-compose.yml`.

## Supersessions

Nenhuma. Este spec **complementa** o Spec 100 (deploy em VPS): `docker-compose.yml` e `deploy.md` permanecem válidos como plano B; a produção passa a ser o Railway (ADR-008).

## Functional Requirements

### FR-001: `railway.json` por serviço

- [ ] Existem três arquivos de configuração, um por serviço Docker, todos com `build.builder = "DOCKERFILE"` e `build.dockerfilePath` relativo à **raiz do repositório**:
  - `backend/railway.json` → `dockerfilePath: "backend/Dockerfile"`, `deploy.healthcheckPath: "/health"`;
  - `predictor/railway.json` → `dockerfilePath: "predictor/Dockerfile"`, `deploy.healthcheckPath: "/health"`;
  - `frontend/railway.json` → `dockerfilePath: "frontend/Dockerfile"`, `deploy.healthcheckPath: "/"`.
- [ ] Os três têm `deploy.restartPolicyType: "ON_FAILURE"` e `deploy.restartPolicyMaxRetries: 10`.
- [ ] Nenhum arquivo define `Root Directory`/contexto diferente da raiz (os Dockerfiles copiam `backend/`, `predictor/`, `frontend/` a partir da raiz); o caminho do arquivo de config é definido por serviço no painel do Railway (`backend/railway.json`, `predictor/railway.json`, `frontend/railway.json`).

### FR-002: `predictor/Dockerfile` honra `$PORT`

- [ ] O `CMD` do `predictor/Dockerfile` é `["sh", "-c", "uvicorn app.main:app --host 0.0.0.0 --port ${PORT:-8000}"]`, mantendo `EXPOSE 8000`.
- [ ] Sem `PORT` no ambiente (Docker Compose/VPS) → ouve em `8000`; com `PORT=8000` (Railway) → `8000`.

### FR-003: `deploy-railway.md` — runbook operacional

- [ ] Existe `deploy-railway.md` na raiz com as seções: **Pré-requisitos**, **1. Projeto e Postgres**, **2. Backend**, **3. Predictor**, **4. Frontend**, **5. Variáveis**, **6. Domínios e portas**, **7. Verificação**, **8. Operação**, **9. Diagnóstico**, **10. Custos e limites**, **11. Plano B (VPS)**.
- [ ] O runbook mostra como montar a connection string com as **variáveis de referência** do Postgres do Railway:
  `Host=${{Postgres.PGHOST}};Port=${{Postgres.PGPORT}};Database=${{Postgres.PGDATABASE}};Username=${{Postgres.PGUSER}};Password=${{Postgres.PGPASSWORD}}` — e explica que o Npgsql não aceita a URI `DATABASE_URL`.
- [ ] O runbook traz a tabela de variáveis por serviço:
  - `carona-backend`: `ASPNETCORE_ENVIRONMENT=Production`, `ConnectionStrings__DefaultConnection` (referências acima), `Jwt__Key`, `Jwt__Issuer=CaronaAlvinegra`, `Jwt__Audience=CaronaAlvinegra`, `Jwt__ExpirationMinutes=480`, `SeedAdmin__Email`, `SeedAdmin__Password`, `Previsao__BaseUrl=http://carona-predictor.railway.internal:8000`, `Llm__ApiKey`/`Llm__BaseUrl`/`Llm__Model` (opcionais);
  - `carona-predictor`: `PORT=8000`;
  - `carona-frontend`: `VITE_API_URL=https://<domínio público do carona-backend>`.
- [ ] O runbook explica os domínios e portas (`carona-backend` → target port **8080**, `carona-frontend` → **80**, `carona-predictor` → **somente rede privada**; `Postgres` → interno) e onde clicar (Settings → Networking → Generate Domain → Target Port; Settings → Config-as-Code → caminho `backend/railway.json`, com fallback de configurar Dockerfile Path e Healthcheck direto no painel).
- [ ] O runbook tem a seção de **Verificação** com `curl` exatos: `/health` do backend, `/` e `/login` do frontend, `/sw.js` e `/manifest.webmanifest` (content-type), `POST /api/auth/login`, `GET /api/jogos` com Bearer, conferência de que o bundle do frontend aponta para a URL do backend (não `localhost`), e a checagem do predictor pelos logs (`Uvicorn running on http://0.0.0.0:8000`) e pela previsão via backend.
- [ ] O runbook tem a tabela **Diagnóstico** cobrindo, no mínimo: "Application failed to respond"/target port errado, migration falhando (referências do Postgres/nome do serviço), build falhando (dockerfilePath/config path), login 401 (senha curta), login 500 (`Jwt__Key`), SPA chamando `localhost:5000` (`VITE_API_URL` não entrou no build), previsão `400` (`Previsao__BaseUrl`/predictor fora), OOM no predictor, IA `400` (sem chaves).
- [ ] O runbook tem a seção **Custos e limites**: Hobby é pago por uso (RAM/vCPU/volume), não dorme serviços (sem cold start), estimativa ~US$ 10–18/mês para os quatro serviços, conferir o painel de usage e ativar limite de gasto; preços/limites a confirmar no painel.

### FR-004: Rastreabilidade SDD

- [ ] `management/adr.md` contém o `ADR-008` (Railway: backend, predictor, frontend e Postgres; VPS como plano B).
- [ ] `management/vision.md` contém o bloco `V13` com `Delivered by: Spec 260 (deploy-railway)`.
- [ ] `management/roadmap.md` contém a linha `| 260 | deploy-railway | implemented | V13, ADR-008 |` e a entrada do 260 no grafo de dependências.
- [ ] `deploy.md`, `docker-compose.yml`, `brainstorm.md` e `decisoes.md` permanecem **inalterados**.
- [ ] Não existem artefatos do provedor anterior (`render.yaml`, `deploy-render.md`, `management/specs/260-deploy-render-neon/`).

### FR-005: `frontend/nginx.conf` — proxy `/api/` para o backend público do Railway

- [ ] Em `frontend/nginx.conf`, o bloco `location /api/` tem `proxy_pass https://carona-alvinegra-production.up.railway.app;` (sem `http://backend:8080`, que não resolve no Railway e faz o nginx falhar no start) e `proxy_ssl_server_name on;`.
- [ ] O `Host` enviado ao upstream é `$proxy_host` (não `$host`) e o `X-Forwarded-Proto` é `https` — evita a borda do Railway rotear pelo host do frontend.
- [ ] O restante do arquivo (SPA `try_files`, `manifest+json`, `/`) permanece igual.

## Non-Functional Requirements

### NFR-001: Sem mudança de aplicação

- [ ] Nenhum arquivo em `backend/` (exceto o novo `backend/railway.json`) é alterado; nenhum em `frontend/` (exceto o novo `frontend/railway.json` e o `frontend/nginx.conf` do FR-005); nenhuma migração, endpoint ou dependência novos.
- [ ] `dotnet build` (0 erros/avisos), `dotnet test` (0 falhas), `npx tsc --noEmit` e `npm run build` continuam verdes.

### NFR-002: Segredos fora do repositório

- [ ] Nenhum segredo em arquivo rastreado; `Jwt__Key`, `SeedAdmin__Email`, `SeedAdmin__Password`, `Llm__*` e a connection string ficam só no painel do Railway.
- [ ] `.env` continua não rastreado (`git ls-files | grep -x ".env"` vazio).

### NFR-003: Compatibilidade com o Compose/VPS

- [ ] `docker-compose.yml` inalterado; o serviço `predictor` sem `PORT` continua ouvindo em 8000 e o `backend` segue em 8080.
- [ ] Os `railway.json` não interferem no `docker compose` (o Compose ignora esses arquivos).
- [ ] O plano B (VPS) exige reverter o `proxy_pass` do `frontend/nginx.conf` para `http://backend:8080` (1 linha, FR-005) — documentado no `deploy-railway.md` §11.

## Constraints

- KISS: nenhuma mudança de código de aplicação; tudo é configuração (3 `railway.json` + 1 linha no Dockerfile do predictor).
- Segredos só em `.env` local e no painel do Railway — nunca no repo.
- O banco é o `Postgres` do Railway, no mesmo projeto (volume gerenciado pelo Railway), referenciado por variáveis `${{Postgres.PG*}}`.
- O SPA fala com o backend **cross-origin** (`VITE_API_URL` no build; CORS já é `AllowAnyOrigin`); o `location /api/` do `nginx.conf` aponta para o backend público do Railway (`https://carona-alvinegra-production.up.railway.app`) porque o hostname `backend` do Compose não resolve no Railway (o nginx resolveria o upstream no start e cairia).
- O predictor **não** tem domínio público (rede privada apenas): `Previsao__BaseUrl=http://carona-predictor.railway.internal:8000`.
- Sem `depends_on`/healthcheck entre serviços no Railway: migrations rodam no startup do backend com retry; a previsão degrada graciosamente (`400`) se o predictor estiver fora.

## Edge Cases & Error States

- Serviço `Postgres` renomeado no painel → as referências `${{Postgres.PG*}}` quebram; manter o nome `Postgres` (ou ajustar as referências).
- Target port diferente da porta de escuta (8080 backend, 8000 predictor, 80 frontend) → "Application failed to respond"; corrigir o target port no serviço ou a variável `PORT` do predictor.
- `VITE_API_URL` ausente/errado no build → o SPA chama `http://localhost:5000` (default do `client.ts`) e nada funciona no navegador; conferir a variável e redeployar o frontend.
- Backend subindo antes do Postgres ficar pronto → migrations tentam até 10 vezes (3 s) e falham com log claro; redeploy após o Postgres estar de pé.
- Predictor fora do ar → `POST /api/jogos/{id}/previsao-demanda` responde `400 Não foi possível obter a previsão de demanda. Tente novamente.` (o resto funciona).
- Endpoints de IA → `400 Serviço de IA não configurado.` quando `Llm__*` estão vazios (esperado).
- Domínio público: `https://<serviço>.up.railway.app` (o nome exato é gerado pelo Railway e mostrado no painel); se mudar, atualizar `VITE_API_URL`.
