# Architecture Decision Records (ADR)

This file records architecture decisions that affect the project. Each ADR describes a decision, its context, the rationale behind it, and its consequences. ADRs are numbered sequentially (ADR-001, ADR-002, ...) and never renumbered after creation.

---

## ADR-001: Backend em C# .NET 9 com DDD tático

**Date:** 2026-10-08
**Status:** accepted

**Context:** Back-office web para alocar torcedores em vans, com um algoritmo de alocação como núcleo. É preciso um backend com modelo de domínio rico (regras de van/spin/promoção) e persistência relacional.

**Decision:** Backend em C# .NET 9 + Entity Framework Core, estruturado em DDD tático (camadas Domain / Application / Infrastructure / API). Sem CQRS/event sourcing.

**Rationale:** DDD tático modela bem as regras de negócio (aggregates de Grupo/Van/Spin/Jogo). .NET 9 + EF Core é estável e bem suportado para o tamanho do projeto. CQRS/event sourcing seria complexidade desnecessária.

**Consequences:** Camadas claras e testáveis; curva de estrutura um pouco maior em relação a um CRUD simples, mas justificada pelo algoritmo de alocação.

---

## ADR-002: Frontend em React + TypeScript

**Date:** 2026-10-08
**Status:** accepted

**Context:** O Jones precisa de uma interface responsiva (celular e PC) para o back-office.

**Decision:** Frontend em React + TypeScript, consumindo a API REST.

**Rationale:** React + TS é maduro, tipado e produtivo; atende responsividade sem app nativo.

**Consequences:** Build/transpilação adicional; tipagem compartilhada entre camadas via contratos de API.

---

## ADR-003: PostgreSQL como banco de dados

**Date:** 2026-10-08
**Status:** accepted

**Context:** Persistência relacional de participantes, grupos, jogos, pagamentos e alocações.

**Decision:** PostgreSQL, acessado via EF Core.

**Rationale:** Relacional robusto, com integridade referencial e suporte no EF Core; adequado ao domínio (poucas entidades, forte consistência).

**Consequences:** Requer instância PostgreSQL no deploy (Docker Compose).

---

## ADR-004: Autenticação com ASP.NET Core Identity + JWT

**Date:** 2026-10-08
**Status:** accepted

**Context:** A v1 precisa de login com usuário e senha para o Jones (único usuário).

**Decision:** ASP.NET Core Identity (login/senha) + JWT para autorização nas rotas da API.

**Rationale:** Identity fornece login/hash de senha pronto; JWT é o padrão para APIs REST stateless.

**Consequences:** Rotas protegidas por token; usuário único semeado na inicialização.

---

## ADR-005: Deploy em VPS Linux + Docker

**Date:** 2026-10-08
**Status:** accepted

**Context:** O app precisa ser publicado para uso real do Jones.

**Decision:** Deploy em VPS Linux via Docker (Docker Compose para backend + frontend + PostgreSQL).

**Rationale:** Docker simplifica o empacotamento e a reprodutibilidade; VPS Linux é suficiente para a v1 (poucos usuários).

**Consequences:** Infraestrutura mínima gerenciada por Docker Compose; sem orquestração (Kubernetes) na v1.

---

## ADR-006: Integração de LLM via provedor OpenAI-compatible, com pseudonimização e degradação graciosa

**Date:** 2026-12-14
**Status:** accepted

**Context:** Os Specs 170 e 180 introduzem assistência por IA (explicação da alocação e copiloto de operação). É preciso integrar um LLM sem colocar em risco o determinismo do `Alocador`, sem depender de um único fornecedor, sem hardcoding de chave e sem quebrar o sistema quando a IA não estiver configurada. A LGPD exige minimização de dados pessoais.

**Decision:**
- O LLM **apenas interpreta e explica**; toda decisão de alocação continua no motor determinístico (`Alocador`). Nenhuma escrita ocorre pelo LLM: o copiloto propõe ações e o Jones confirma; a execução usa os endpoints existentes.
- Integração por uma abstração própria (`ILlmProvider`, na camada Application), implementada na Infrastructure por um adapter `HttpClient` que fala o formato **OpenAI-compatible** (`/chat/completions`). O fornecedor/modelo é escolhido só por configuração (`Llm:BaseUrl`, `Llm:Model`, `Llm:ApiKey`), sem SDK proprietário e sem pacote NuGet extra.
- Chave e endpoint vêm de configuração por ambiente (`Llm__ApiKey`, `Llm__BaseUrl`, `Llm__Model`); em desenvolvimento, de .NET User Secrets. Nunca em arquivo rastreado nem no frontend.
- **Pseudonimização na borda:** nomes de pessoas e grupos são substituídos por rótulos (`P1`, `P2`, … / `G1`, `G2`, …) antes de qualquer chamada ao LLM e restaurados no backend na resposta; veículos são referenciados por `v1`/`s1`, nunca por GUID.
- **Degradação graciosa:** sem `Llm:ApiKey`/`Llm:BaseUrl`/`Llm:Model`, a aplicação inicia normalmente e os endpoints de IA respondem 400 `Serviço de IA não configurado.`.

**Rationale:** `HttpClient` + formato OpenAI-compatible é o menor acoplamento possível (KISS): troca de fornecedor (Gemini, DeepSeek, Groq, OpenRouter) é só trocar configuração; o determinismo do domínio permanece intacto e testável (testes usam um `ILlmProvider` falso); pseudonimização reduz o dado pessoal exposto; falha da IA não afeta o restante do sistema.

**Consequences:** O sistema passa a ter uma dependência externa opcional (saída HTTPS do backend); o prompt e a validação da saída estruturada fazem parte do contrato de cada spec; não há persistência de dados de IA nem migração de schema.

---

## ADR-007: Serviço Python de previsão de demanda (sidecar interno)

**Date:** 2026-12-14
**Status:** accepted

**Context:** A V12 (Spec 230) exige um modelo de machine learning para prever passageiros por rota e sugerir vans/spins. O backend é C#/.NET 9 e o ecossistema de ML é Python (scikit-learn); o histórico é pequeno (dezenas de jogos × 2 rotas); o deploy é Docker Compose num VPS de 2 vCPU/2 GB; e a previsão é **consultiva** (não altera o `Alocador` nem o determinismo do domínio).

**Decision:**
- A previsão é um **serviço Python interno** (`predictor/`), containerizado (FastAPI + Uvicorn + scikit-learn + numpy, versões fixadas em `requirements.txt`), **sem porta publicada** (só a rede interna do Compose).
- O backend C# mantém o contrato e o domínio: monta o dataset a partir do PostgreSQL, chama `POST {Previsao:BaseUrl}/prever` por uma abstração própria (`IPrevisorDemanda`, na Application) implementada por um `HttpClient` tipado (`PrevisorDemandaPythonClient`, na Infrastructure), aplica `SugestorVeiculos` (regra 12/15/6) e gera o texto determinístico.
- O modelo (OLS com 6 features + fallback média móvel + sem histórico) vive **só** em Python (`predictor/app/modelo.py`), é puro e determinístico, e é coberto por `pytest`; a matemática **não** é duplicada em C#.
- Configuração só por ambiente (`Previsao__BaseUrl`; no Compose `http://predictor:8000`). Sem configuração → `400` `Serviço de previsão não configurado.`; serviço fora/resposta inválida → `400` `Não foi possível obter a previsão de demanda. Tente novamente.` — degradação graciosa, como o LLM no ADR-006; o resto do sistema não é afetado.
- O `CopilotoService` (Biriba) só escolhe a consulta `previsao_demanda`; o número e o texto vêm do backend; o LLM nunca calcula (ADR-006 preservado).
- `dotnet test` não depende de Python: o cliente HTTP é testado com `StubHttpMessageHandler` e o serviço com `FakePrevisorDemanda`.

**Rationale:** Python/scikit-learn atende à expectativa de ML sem contaminar o backend C#; o sidecar HTTP é o menor acoplamento (contrato JSON explícito, testável dos dois lados, evolução do modelo sem tocar no C#); determinismo e testabilidade são preservados (modelo puro em Python com `pytest`; C# testa contrato, cliente e serviço com fakes). Não publicar porta no host mantém a superfície de ataque igual à atual.

**Consequences:** +1 container e ~250–350 MB de memória no VPS (rever o dimensionamento do Spec 100 se necessário); mais uma toolchain (Python) para manter o modelo; dependências Python fixadas para reprodutibilidade; o endpoint `/previsao-demanda` passa a depender de um serviço interno (healthcheck + `depends_on: service_healthy`); `docker-compose.yml` e `deploy.md` ganham o novo serviço; rollback remove o serviço sem afetar o resto do sistema.

---

## ADR-008: Produção em PaaS no Railway, com o VPS como plano B

**Date:** 2026-12-18
**Status:** accepted

**Context:** O deploy do Spec 100 (VPS Linux + Docker Compose) está `implemented` mas nunca foi validado num VPS real. O sistema tem um único usuário (o Jones), uso esporádico, e o dono aceitou custo mensal variável do Railway (plano Hobby, pago por uso) em troca de não operar servidor. Um VPS compatível (2 vCPU / 4 GB, exigido pelo `deploy.md` e pelo predictor do ADR-007) custa ~R$ 35/mês fixos e exige SSH, firewall, Docker e TLS. O código já favorece um PaaS: o frontend lê `VITE_API_URL` (o `frontend/Dockerfile` já declara `ARG VITE_API_URL=/`), o backend aceita CORS de qualquer origem (`Program.cs`, `AddCors` com `AllowAnyOrigin`), as migrations rodam no startup com até 10 tentativas e o predictor é um serviço HTTP isolado.

**Decision:**
- Produção no **Railway (plano Hobby)**, com **quatro** serviços no mesmo projeto:
  - `carona-backend` (Web Service, `backend/Dockerfile`, porta 8080, com domínio público);
  - `carona-predictor` (Web Service, `predictor/Dockerfile`, porta 8000, **somente rede privada**);
  - `carona-frontend` (Web Service, `frontend/Dockerfile` nginx, porta 80, com domínio público);
  - `Postgres` (PostgreSQL do Railway, com volume).
- **Rede privada** do Railway entre os serviços: `Previsao__BaseUrl=http://carona-predictor.railway.internal:8000`. A conexão do backend com o Postgres é montada com **variáveis de referência** (`Host=${{Postgres.PGHOST}};Port=${{Postgres.PGPORT}};Database=${{Postgres.PGDATABASE}};Username=${{Postgres.PGUSER}};Password=${{Postgres.PGPASSWORD}}`), porque o Npgsql não aceita a URI `DATABASE_URL`.
- O SPA continua chamando a API **cross-origin** (`VITE_API_URL=https://<carona-backend>.up.railway.app`), sem mudança no `nginx.conf`. O `VITE_API_URL` é injetado no build: o Railway repassa as variáveis do serviço como build args para builds Docker e o `frontend/Dockerfile` já declara o `ARG VITE_API_URL` correspondente.
- Portas fixas e documentadas: 8080 (backend), 8000 (predictor, com `PORT=8000` explícito), 80 (frontend); o domínio público do Railway é gerado com o *target port* correspondente. O `predictor/Dockerfile` honra `$PORT` com fallback 8000 (mantém Compose/VPS em 8000).
- **Configuração versionada por serviço:** `backend/railway.json`, `predictor/railway.json` e `frontend/railway.json` (builder Dockerfile, caminho do Dockerfile, healthcheck `/health` — e `/` no frontend). Segredos (`Jwt__Key`, `SeedAdmin__Email`, `SeedAdmin__Password`, `Llm__*`) ficam só no painel do Railway.
- **Plano B mantido:** `docker-compose.yml` + `deploy.md` (VPS) e o **ADR-005** permanecem válidos e intocados como caminho auto-hospedado.
- `deploy-railway.md` é o runbook operacional da produção (projeto, Postgres, serviços, variáveis, domínios, verificação, operação, diagnóstico, custos).

**Rationale:** sem operação de servidor; o Railway builda as imagens, emite TLS e domínios automáticos e **não dorme** serviços no Hobby (sem cold start, diferente do free tier do Render); o PostgreSQL no próprio projeto evita cruzar provedores e permite usar variáveis de referência; a stack atual é compatível sem mudança de domínio, API ou schema. O custo é variável (~US$ 10–18/mês estimado para os quatro serviços), aceito pelo dono em troca do custo operacional zero.

**Consequences:** custo mensal variável (depende do uso; conferir o painel de usage e ativar limite de gasto); sem SSH — diagnóstico por logs do painel; os `railway.json` por serviço exigem definir o caminho do arquivo de config no painel (ou configurar Dockerfile Path e Healthcheck manualmente); dependência de um provedor (Railway); o caminho VPS permanece documentado como alternativa; o spec só vai de `implemented` para `audited` após a validação ao vivo no Railway.

---

## ADR-009: QuestPDF no backend para o PDF das vans (nome + CPF)

**Date:** 2026-12-22
**Status:** accepted

**Context:** O Spec 340 (V21) exige um PDF das vans alocadas com nome e CPF, gerado sob demanda. O projeto não tinha biblioteca de PDF (backend sem pacote de renderização; frontend sem libs de PDF). O layout precisa de colunas alinhadas (nome × CPF), acentos do pt-BR e quebra automática de página; a feature foi prevista como *spec futura* no Out of Scope do Spec 330 ("PDF/listagem com CPF").

**Decision:**
- A geração fica no **backend**, num endpoint autenticado (`GET /api/jogos/{jogoId}/vans/pdf`) que devolve `application/pdf`.
- Renderização com **QuestPDF** (versão fixada no csproj — `2026.9.2` — e `QuestPDF.Settings.License = LicenseType.Community`), adicionada **apenas** ao projeto `CaronaAlvinegra.Infrastructure`.
- A camada Application não conhece o QuestPDF: `VansPdfService` monta o modelo `VansPdfModelo` (partida, data, rotas → vans → pessoas com CPF formatado) e chama `IVansPdfRenderer`; `QuestPdfVansRenderer` (Infrastructure) implementa o layout.
- Textos (partida `Botafogo X {Adversário}`, data `dd/MM/yyyy, <dia da semana>` e CPF `000.000.000-00`) são montados no `VansPdfService` com `CultureInfo.InvariantCulture` e array pt-BR fixo — sem depender da cultura do servidor.
- A imagem runtime do backend (`backend/Dockerfile`) instala `libfontconfig1` (exigido pelo Skia nativo do QuestPDF no Linux Debian); a fonte Lato embutida do QuestPDF cobre os acentos.

**Rationale:** o PDF fica determinístico e testável em C# (o `VansPdfService` é testado com um renderer fake; o renderer real é verificado pelo header `%PDF-` e por smoke no Docker); o frontend não ganha dependência (~350 kB no bundle) e qualquer cliente autenticado pode baixar o arquivo; a fonte embutida evita instalar fontes no container.

**Consequences:** +1 pacote NuGet (com nativos do Skia, ~15–20 MB na imagem); `backend/Dockerfile` passa a instalar `libfontconfig1`; a geração consome CPU/memória do backend (listas pequenas: dezenas de pessoas); o PDF passa a ser o **único** lugar fora dos formulários onde o CPF aparece (supersede parcial do Spec 330); rollback = remover a referência ao QuestPDF, o serviço/controller e o pacote do Dockerfile.
