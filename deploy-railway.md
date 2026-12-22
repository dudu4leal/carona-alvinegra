# Deploy — Carona Alvinegra (Railway)

Runbook operacional da produção no **Railway** (Spec 260 / V13 / ADR-008).
Nada aqui exige SSH, Docker ou servidor: o Railway builda a partir do GitHub, hospeda os serviços e o Postgres, e emite TLS e domínios prontos.

O plano B (VPS Linux + Docker Compose, Spec 100) continua documentado em `deploy.md` e não foi alterado.

## Pré-requisitos

- Repositório no GitHub: `dudu4leal/carona-alvinegra` (privado).
- Conta no **Railway** (login pelo GitHub) com o **GitHub App do Railway** autorizado neste repositório.
- Plano **Hobby** ativo (pago por uso; ver seção 10).
- Docker/SSH **não** são necessários.

## 1. Projeto e Postgres

1. Railway → **New Project** → **Deploy from GitHub repo** → `dudu4leal/carona-alvinegra` (cria o projeto e um primeiro serviço; ele pode ser renomeado para `carona-backend` — ver seção 2).
2. No projeto, **New → Database → Add PostgreSQL**.
   - Mantenha o nome do serviço como **`Postgres`** (as variáveis de referência do backend dependem desse nome).
   - O Railway cria o Postgres e o volume automaticamente. As variáveis expostas pelo serviço incluem `PGHOST`, `PGPORT`, `PGUSER`, `PGPASSWORD`, `PGDATABASE` e `DATABASE_URL`.
   - Não é preciso criar database: o template já provisiona o database `railway` (é o valor de `PGDATABASE`).

## 2. Backend (`carona-backend`)

1. No projeto: **New → GitHub Repo** → o mesmo repositório. Nomeie o serviço como `carona-backend`.
2. **Configuração de build:** em Settings do serviço → Config-as-Code, aponte o arquivo **`backend/railway.json`**.
   - *Fallback (se o campo não existir na sua interface):* Dockerfile Path = `backend/Dockerfile`, Healthcheck Path = `/health`.
   - **Não** defina Root Directory (os Dockerfiles copiam `backend/`, `predictor/`, `frontend/` a partir da raiz do repositório).
3. **Variáveis** (Settings → Variables): as da seção 5.
4. **Domínio:** Settings → Networking → **Generate Domain**, informe o **Target Port 8080**. Anote a URL gerada (`https://<algo>.up.railway.app`) — ela será o `VITE_API_URL` do frontend.

## 3. Predictor (`carona-predictor`)

1. **New → GitHub Repo** → o mesmo repositório. Nomeie o serviço como `carona-predictor`.
2. **Configuração de build:** Config-as-Code = **`predictor/railway.json`** (fallback: Dockerfile Path = `predictor/Dockerfile`, Healthcheck Path = `/health`).
3. **Variável:** `PORT=8000`.
4. **Sem domínio público.** O backend o acessa pela rede privada: `http://carona-predictor.railway.internal:8000`.

## 4. Frontend (`carona-frontend`)

1. **New → GitHub Repo** → o mesmo repositório. Nomeie o serviço como `carona-frontend`.
2. **Configuração de build:** Config-as-Code = **`frontend/railway.json`** (fallback: Dockerfile Path = `frontend/Dockerfile`, Healthcheck Path = `/`).
3. **Variável:** `VITE_API_URL=https://<domínio público do carona-backend>` (a URL gerada no passo 2.4).
   - O `VITE_API_URL` entra **no build** (o `frontend/Dockerfile` declara `ARG VITE_API_URL`). Garanta que a variável esteja salva antes do primeiro build; se mudar depois, faça um novo deploy do frontend.
4. **Domínio:** Settings → Networking → **Generate Domain**, **Target Port 80**. Essa é a URL que o Jones vai abrir.

## 5. Variáveis

| Serviço | Variável | Valor |
|---|---|---|
| `carona-backend` | `ASPNETCORE_ENVIRONMENT` | `Production` |
| `carona-backend` | `ConnectionStrings__DefaultConnection` | `Host=${{Postgres.PGHOST}};Port=${{Postgres.PGPORT}};Database=${{Postgres.PGDATABASE}};Username=${{Postgres.PGUSER}};Password=${{Postgres.PGPASSWORD}}` |
| `carona-backend` | `Jwt__Key` | mínimo 32 caracteres (`openssl rand -base64 48`) |
| `carona-backend` | `Jwt__Issuer` | `CaronaAlvinegra` |
| `carona-backend` | `Jwt__Audience` | `CaronaAlvinegra` |
| `carona-backend` | `Jwt__ExpirationMinutes` | `480` |
| `carona-backend` | `SeedAdmin__Email` | e-mail do Jones |
| `carona-backend` | `SeedAdmin__Password` | mínimo 6 caracteres (política do Identity) |
| `carona-backend` | `Previsao__BaseUrl` | `http://carona-predictor.railway.internal:8000` |
| `carona-backend` | `Llm__ApiKey` | **opcional** — vazio desativa a IA (`400 Serviço de IA não configurado.`) |
| `carona-backend` | `Llm__BaseUrl` | **opcional** — ex.: `https://generativelanguage.googleapis.com/v1beta/openai` |
| `carona-backend` | `Llm__Model` | **opcional** — ex.: `gemini-3.1-flash-lite` |
| `carona-predictor` | `PORT` | `8000` |
| `carona-frontend` | `VITE_API_URL` | `https://<domínio público do carona-backend>` |
| `Postgres` | — | variáveis do próprio template (`PGHOST`, `PGPORT`, `PGUSER`, `PGPASSWORD`, `PGDATABASE`, `DATABASE_URL`) |

Notas:

- As referências `${{Postgres.PGHOST}}` etc. são **variáveis de referência** do Railway (interpoladas na execução). O Npgsql não aceita a URI `DATABASE_URL`, por isso a string é montada com as `PG*`.
- Se o serviço do banco for renomeado, as referências quebram: ajuste os nomes ou mantenha `Postgres`.
- Os segredos (`Jwt__Key`, `SeedAdmin__*`, `Llm__*`) são preenchidos **somente** no painel — nunca no repositório.

## 6. Domínios e portas

| Serviço | Público? | Porta de escuta | Target Port do domínio |
|---|---|---|---|
| `carona-frontend` | sim (`https://<...>.up.railway.app`) | 80 (nginx) | **80** |
| `carona-backend` | sim (`https://<...>.up.railway.app`) | 8080 (Kestrel) | **8080** |
| `carona-predictor` | **não** (rede privada) | 8000 (uvicorn) | — |
| `Postgres` | **não** (rede privada; proxy público só se habilitar) | 5432 | — |

O SPA fala com o backend **cross-origin** direto pela URL pública do backend (o CORS do backend já libera qualquer origem). **Atenção ao `frontend/nginx.conf`:** o bloco `location /api/` usa `proxy_pass ${API_PROXY_PASS};` (e `X-Forwarded-Proto ${API_PROXY_PROTO};`), substituídos no start do container pelo `envsubst` do entrypoint do nginx (o `frontend/Dockerfile` copia o arquivo para `/etc/nginx/templates/default.conf.template`). O **padrão do `frontend/Dockerfile`** é o backend público do Railway (`API_PROXY_PASS=https://carona-alvinegra-production.up.railway.app`, `API_PROXY_PROTO=https`) — o hostname `backend:8080` do Compose não resolve no Railway e faria o nginx falhar no start (`host not found in upstream`). O `docker-compose.yml` sobrescreve as duas variáveis com `http://backend:8080` e `http`. Se o domínio público do backend mudar, atualize o `ENV API_PROXY_PASS` do `frontend/Dockerfile`.

## 7. Verificação

Substitua `<BACKEND_URL>` e `<FRONTEND_URL>` pelas URLs geradas no painel. O primeiro deploy de cada serviço precisa terminar o build (o do `.NET` é o mais longo).

```bash
# Backend vivo
curl -fsS <BACKEND_URL>/health
# esperado: Healthy

# Frontend (nginx)
curl -fsS -o /dev/null -w "%{http_code}\n" <FRONTEND_URL>/
# esperado: 200

# Fallback do React Router
curl -fsS -o /dev/null -w "%{http_code}\n" <FRONTEND_URL>/login
# esperado: 200

# PWA
curl -fsS -o /dev/null -w "%{content_type}\n" <FRONTEND_URL>/sw.js
# esperado: application/javascript (ou text/javascript)

curl -fsS -o /dev/null -w "%{content_type}\n" <FRONTEND_URL>/manifest.webmanifest
# esperado: application/manifest+json (ou application/json)

# O bundle do frontend aponta para a URL do backend (e não localhost:5000)
ASSET=$(curl -fsS <FRONTEND_URL>/ | grep -o 'assets/index-[^"]*\.js' | head -1)
curl -fsS "<FRONTEND_URL>/$ASSET" | grep -o 'https://[a-z0-9.-]*\.up\.railway\.app' | sort -u
# esperado: a URL do backend

# Login (backend + Postgres + Identity)
curl -fsS -X POST <BACKEND_URL>/api/auth/login \
  -H "Content-Type: application/json" \
  -d '{"email":"<SEED_ADMIN_EMAIL>","password":"<SEED_ADMIN_PASSWORD>"}'
# esperado: HTTP 200 com "token" não vazio

# Lista autenticada
curl -fsS <BACKEND_URL>/api/jogos -H "Authorization: Bearer <token>"
# esperado: HTTP 200 com um array JSON (possivelmente vazio)
```

**Predictor:** em Deployments/Logs do `carona-predictor`, a última linha deve ser `Uvicorn running on http://0.0.0.0:8000`. Funcionalmente, `POST <BACKEND_URL>/api/jogos/{id}/previsao-demanda` (com Bearer, para um jogo existente) deve responder 200 — não `400 Serviço de previsão não configurado.` nem `400 Não foi possível obter a previsão de demanda. Tente novamente.`.

**No navegador (celular/PC):** abrir `<FRONTEND_URL>`, fazer login, conferir em DevTools → Application → Service Workers que o PWA registrou (HTTPS), e testar o modo offline do "Dia do jogo" (Spec 212).

## 8. Operação

| Ação | Como |
|---|---|
| Deploy | `git push` para `main` — o Railway redeploya os serviços (opcionalmente com **Watch Paths** por serviço: `backend/**`, `predictor/**`, `frontend/**`) |
| Redeploy manual | serviço → **Redeploy** / novo **Deployment** |
| Rollback | serviço → **Deployments** → escolher um deployment anterior → **Redeploy** |
| Logs | serviço → **Logs** (não há SSH) |
| Variáveis | serviço → **Variables**; mudanças em variável de runtime exigem redeploy; `VITE_API_URL` exige **rebuild** do frontend |
| Uso/custo | **Usage** do projeto (RAM/vCPU/volume por minuto) e limite de gasto |

## 9. Diagnóstico

| Sintoma | Causa provável | Correção |
|---|---|---|
| Build falha: "Dockerfile not found" / contexto errado | Config-as-Code/Dockerfile Path apontando errado, ou Root Directory definido | o repositório está na raiz: Config-as-Code = `backend/railway.json` (ou Dockerfile Path = `backend/Dockerfile`), **sem** Root Directory |
| "Application failed to respond" / 502 | Target Port do domínio≠ porta em que o serviço ouve | backend ouve 8080, predictor 8000, frontend 80 — ajuste o Target Port (Settings → Networking) ou a variável `PORT` do predictor |
| Backend em crash loop: `Migration attempt N/10 failed` | connection string mal montada: referência `${{Postgres.*}}` quebrada (serviço renomeado), typo nas `PG*` | conferir `ConnectionStrings__DefaultConnection` e o nome do serviço `Postgres`; redeploy |
| Login `401` e log com erro de senha | `SeedAdmin__Password` com menos de 6 caracteres | corrigir e redeployar |
| Login `500` | `Jwt__Key` com menos de 32 caracteres | gerar nova chave e redeployar |
| SPA chama `http://localhost:5000` e nada funciona | `VITE_API_URL` não entrou no build do frontend | definir `VITE_API_URL` no serviço `carona-frontend` e **redeployar** (é build-time) |
| Previsão responde `400 Não foi possível obter a previsão de demanda. Tente novamente.` | `Previsao__BaseUrl` errado (deve ser `http://carona-predictor.railway.internal:8000`) ou predictor fora do ar | conferir variável e logs do predictor; confirmar que o nome do serviço é `carona-predictor` |
| Endpoints de IA respondem `400 Serviço de IA não configurado.` | `Llm__*` vazios | esperado sem chaves; preencher se quiser IA |
| Serviço do predictor reinicia por memória (OOM) | uso acima do limite do serviço | aumentar o limite de memória do serviço no Railway ou reduzir uso |
| Frontend serve 404 em rotas do React Router | nginx com fallback alterado? | o `frontend/nginx.conf` já tem `try_files ... /index.html`; conferir se o build rodou com esse arquivo |
| Frontend em crash loop: `host not found in upstream "backend"` | `API_PROXY_PASS` com o hostname do Compose dentro do Railway | conferir o `ENV API_PROXY_PASS` do `frontend/Dockerfile` (padrão `https://carona-alvinegra-production.up.railway.app`) e redeployar; o `http://backend:8080` do `docker-compose.yml` só vale no stack local/VPS |

## 10. Custos e limites

- **Plano Hobby é pago por uso:** você paga pelo consumo dos serviços — memória (GB por minuto), CPU (vCPU por minuto) e armazenamento do volume do Postgres. O Hobby tem uma base mensal com crédito de uso; acima do crédito, cobra o consumo.
- **Estimativa para os quatro serviços:** backend .NET (~200–300 MB em repouso), predictor (~250–350 MB), nginx (~10–30 MB), Postgres (~100–250 MB) e volume pequeno → algo em torno de **US$ 10–18/mês**, dependendo do uso. **Confira o número real no painel de Usage e ative um limite de gasto** (spending limit) na sua conta.
- **Sem sleep:** o Railway (Hobby) não dorme os serviços — não há cold start. O `restartPolicyType: ON_FAILURE` dos `railway.json` reinicia o serviço se ele cair.
- **Preços e limites mudam:** conferir a página de pricing e a documentação oficiais do Railway.
- **Sem SSH:** diagnóstico é feito por logs e métricas do painel.
- **Backups do banco:** conferir no painel do Postgres do Railway o que está disponível no seu plano; para garantia, agendar um `pg_dump` periódico (pode rodar da sua máquina apontando para a URL pública do Postgres, se habilitada).

## 11. Plano B (VPS)

O deploy em VPS (Spec 100, `deploy.md`) continua válido sem nenhuma alteração: `docker-compose.yml` + `deploy.md`. Use o VPS se quiser custo fixo (~R$ 35/mês) e controle total. O `predictor/Dockerfile` alterado neste spec mantém o comportamento antigo quando `PORT` não está definido (fallback `8000`). O `frontend/nginx.conf` **não** precisa ser editado: o `docker-compose.yml` já define `API_PROXY_PASS=http://backend:8080` e `API_PROXY_PROTO=http` no serviço `frontend`, sobrescrevendo o padrão do `frontend/Dockerfile` (Railway) — assim o nginx fala com o backend pela rede interna do Compose sem alterar o arquivo usado no deploy.

## Registro do smoke test

Pendente: preencher com data, comandos executados e saídas após o primeiro deploy real no Railway (seção 7).
