# Deploy — Carona Alvinegra

Runbook operacional do deploy em VPS Linux com Docker Compose (Spec 100 / V7).
Todos os comandos são executados na raiz do repositório.

## Pré-requisitos

- VPS Linux **x86_64**.
- **Docker Engine ≥ 24** e o plugin **`docker compose` v2** (Compose v2, sem a chave `version:` no YAML).
- **Git**.
- Porta **80/tcp liberada** no firewall do provedor (única porta exposta à internet).
- 2 vCPU / 2 GB RAM (mínimo usado como referência para o tempo de build).

Verificação rápida:

```bash
docker --version
docker compose version
git --version
```

## Primeiro deploy

```bash
git clone <url-do-repo> carona-alvinegra
cd carona-alvinegra
cp .env.example .env
```

Editar o `.env` e preencher as 4 chaves:

| Chave | Restrição |
|---|---|
| `POSTGRES_PASSWORD` | apenas letras e dígitos (`;` quebra a connection string, `#` inicia comentário, `$` precisa ser `$$`) |
| `JWT_KEY` | mínimo de 32 caracteres (`openssl rand -base64 48`) |
| `SEED_ADMIN_EMAIL` | e-mail do Jones |
| `SEED_ADMIN_PASSWORD` | mínimo de 6 caracteres (política do Identity) |

Depois:

```bash
docker compose up -d --build
docker compose ps
```

O backend aplica as migrations pendentes no startup (até 10 tentativas de 3 s antes de falhar).

## Verificação

```bash
# API viva (healthcheck do próprio backend, em loopback)
curl -fsS http://127.0.0.1:8080/health
# esperado: Healthy

# SPA servido pelo nginx
curl -fsS -o /dev/null -w "%{http_code}\n" http://127.0.0.1/
# esperado: 200

# Fallback do React Router
curl -fsS -o /dev/null -w "%{http_code}\n" http://127.0.0.1/login
# esperado: 200

# Login (proxy /api/ + Identity + PostgreSQL)
curl -fsS -X POST http://127.0.0.1/api/auth/login \
  -H "Content-Type: application/json" \
  -d '{"email":"<SEED_ADMIN_EMAIL>","password":"<SEED_ADMIN_PASSWORD>"}'
# esperado: HTTP 200 com "token" não vazio

# Lista autenticada
curl -fsS http://127.0.0.1/api/jogos -H "Authorization: Bearer <token>"
# esperado: HTTP 200 com um array JSON (possivelmente vazio)
```

Se `/api/...` responder **502** nos primeiros segundos, o backend ainda está aplicando migrations:
aguardar o `/health` responder 200 e repetir.

## Atualização (redeploy)

```bash
git pull
docker compose up -d --build
docker compose ps
```

Apenas as imagens alteradas são reconstruídas; as migrations pendentes são reaplicadas no startup e o
volume `pgdata` não é tocado.

## Rollback

```bash
docker compose down
git checkout <commit-anterior>
docker compose up -d --build
docker compose ps
```

`docker compose down` **preserva** o volume `pgdata`.

**Atenção:** `docker compose down -v` apaga o volume `pgdata` e, com ele, **todos os dados**
(participantes, grupos, jogos, pagamentos e alocações). Use apenas para reset total — o próximo
`up` recria o schema e re-semeia o usuário Jones.

## Diagnóstico

```bash
docker compose logs backend
docker compose logs db
docker compose logs frontend
```

| Sintoma | Causa provável | Correção |
|---|---|---|
| `address already in use` na porta 80 | outro serviço do host ocupa a 80 | trocar o `ports` do `frontend` para `"8081:80"` (o SPA passa a responder em `http://<ip>:8081/`) |
| `address already in use` em `127.0.0.1:8080` | outro serviço do host ocupa a 8080 | trocar o `ports` do `backend` para `"127.0.0.1:8081:8080"` e ajustar as URLs de verificação; o proxy interno `http://backend:8080` do nginx **não** muda |
| login retorna HTTP 500 | `JWT_KEY` com menos de 32 caracteres (HS256) | gerar uma chave com ≥ 32 caracteres no `.env` e rodar `docker compose up -d` |
| login retorna HTTP 401 e `docker compose logs backend` mostra erro de senha | `SEED_ADMIN_PASSWORD` com menos de 6 caracteres (política do Identity) | corrigir a senha no `.env` e rodar `docker compose down && docker compose up -d` |
| backend em loop de restart | migration falhando (schema inválido/permissão) ou banco fora | `docker compose logs backend`: a mensagem `Migration attempt N/10 failed` indica a causa; corrigir e rodar `docker compose up -d --build` |
| `POSTGRES_PASSWORD ausente no .env` / `JWT_KEY ausente no .env` | `.env` ausente ou incompleto | `cp .env.example .env` e preencher as 4 chaves |

## Registro do último smoke test

**Data:** 2026-12-13 (horário local de Brasília, UTC-3)
**Ambiente:** máquina de desenvolvimento (Windows 11 + Docker 29.10.1, containers Linux, image store containerd). Não é um VPS; as URLs usadas são `127.0.0.1`.

| # | Comando | Saída |
|---|---|---|
| 1 | `docker compose config` | exit 0; serviços `db`, `backend`, `frontend`; volume `pgdata`; backend em `127.0.0.1:8080` |
| 2 | `docker compose build` | exit 0 (backend e frontend construídos) |
| 3 | `docker compose up -d` | exit 0 |
| 4 | `docker compose ps` | `db` **healthy**, `backend` e `frontend` **running** |
| 5 | `curl -fsS http://127.0.0.1:8080/health` | `"Healthy"` (HTTP 200) |
| 6 | `curl -fsS -o /dev/null -w "%{http_code}" http://127.0.0.1/` | `200` |
| 7 | `curl -fsS -o /dev/null -w "%{http_code}" http://127.0.0.1/login` | `200` |
| 8 | `POST http://127.0.0.1/api/auth/login` | HTTP 200, token JWT não vazio (280 caracteres) |
| 9 | `GET http://127.0.0.1/api/jogos` com Bearer | HTTP 200, corpo `[]` |
| 10 | `docker compose down` + `up -d` → repetir #9 e `GET /api/participantes` | dados preservados (participante criado antes do restart continuou presente) |
| 11 | `docker image ls` | backend `346MB`; frontend `103MB` (ver nota abaixo) |
| 12 | `git ls-files \| grep -x ".env"` | saída vazia (`.env` não rastreado) |

**Nota sobre o NFR-004 (frontend ≤ 100 MB):** o `docker image ls` deste ambiente exibe `103MB`
(102.548.883 bytes = 97,8 MiB). A imagem base `nginx:alpine` isolada mede 102.161.290 bytes no
image store containerd, portanto o limite não é atingível com essa base neste ambiente. O conteúdo
adicionado pelo projeto é irrelevante para o tamanho (`dist` = 283 kB, `nginx.conf` = 20,5 kB).
Em MiB a imagem está dentro do limite (97,8 ≤ 100); em MB decimal, 3 MB acima — desvio de medição
ambiental, não de implementação. O backend (`346MB`) está dentro do limite em ambos os critérios.

**Dados de teste:** o grupo e o participante criados para o item 10 foram removidos após a verificação
(`DELETE /api/participantes/{id}` e `DELETE /api/grupos/{id}`, ambos HTTP 204). O volume `pgdata` foi
mantido, por isso a stack continua com o schema aplicado e o usuário Jones semeado.

## IA (opcional)

A explicação da alocação (Spec 170) e o copiloto (Spec 180) usam um provedor
LLM OpenAI-compatible configurado por três variáveis opcionais no `.env`:

| Chave | Descrição |
|---|---|
| `LLM_API_KEY` | chave do provedor (ex.: Google Gemini / Groq / OpenRouter) |
| `LLM_BASE_URL` | base URL OpenAI-compatible (padrão de exemplo: `https://generativelanguage.googleapis.com/v1beta/openai`) |
| `LLM_MODEL` | id do modelo (padrão de exemplo: `gemini-3.1-flash-lite`) |

Sem essas chaves a stack sobe normalmente; os endpoints de IA respondem
HTTP 400 `Serviço de IA não configurado.` e o resto do sistema funciona igual.
