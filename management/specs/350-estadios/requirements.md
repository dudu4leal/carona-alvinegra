---
name: estadios
status: verified
references: V22
---

# Spec 350: Estádio do jogo (cadastro de estádios)

## Value Delivery

> **V22: Estádio do jogo (cadastro de estádios)**
>
> Os **estádios** viram um cadastro próprio — `Estadio` com **nome** e **cidade**, editável e
> único por (nome, cidade) — e o **jogo** passa a escolher o estádio da partida (obrigatório no
> cadastro e na edição). O estádio aparece na **lista oficial** e na **pré-lista** como a linha
> `Estádio: {Nome} ({Cidade})` (entre `Embarque` e `Botafogo x …`), no **PDF das vans** como
> `Estádio: {Nome} ({Cidade})` abaixo da data, e nas telas: coluna **Estádio** e busca na lista de
> **Jogos**, select no formulário de criar/editar jogo, selo no **Início** (próximo jogo), linha
> de info do **Dia do jogo** e cabeçalho de **Vans do jogo**; o card **Cadastros** do Início ganha
> a contagem de estádios. Renomear o estádio (`Maracanã` → `Maracanãzinho`) corrige o passado e o
> futuro (FK por id). A coluna `Jogos.EstadioId` nasce **nullable** (migração aditiva, sem
> backfill): jogos antigos ficam sem estádio e a linha/selo simplesmente não aparece até o jogo
> ser editado (quando o estádio passa a ser obrigatório); excluir um estádio usado por jogo
> retorna **409**. O restante (alocação, check-in, Biriba, preditor) não muda.

## Supersessions

| Spec | O que muda |
|---|---|
| 220 (adversarios-competicoes) | `Jogo` passa a ter também `EstadioId` (FK para `Estadios`), escolhido no cadastro/edição do jogo (obrigatório). |
| 80 (lista-oficial) / 300 (pre-listas) | O cabeçalho ganha a linha `Estádio: {Nome} ({Cidade})` entre `Embarque:` e `Botafogo x …` (omitida em jogos legados sem estádio). |
| 340 (pdf-vans-cpf) | O cabeçalho do PDF ganha `Estádio: {Nome} ({Cidade})` abaixo da data (omitido em jogos legados sem estádio). |
| 270 (painel-inicial-e-mobile) | O painel devolve `estadioId/estadioNome/estadioCidade` no próximo jogo e a contagem `cadastros.estadios`; o herói mostra o selo do estádio e o card Cadastros ganha "Estádios". |

## Dependencies

| Spec | O que usa |
|---|---|
| 20 (modelo-dominio) | `Jogo`, `Van`, `Alocacao` |
| 50 (gestao-jogos) | `JogoService`, `JogoDtos`, `JogosController` (extensões) |
| 220 / 240 (adversarios-competicoes) | padrão de cadastro (`Adversario`/`Competicao`), telas de fichas, navegação e `ExclusaoResult` (409) |
| 80 (lista-oficial) / 300 (pre-listas) | cabeçalhos em `ListaOficialService` e `PreListaService` |
| 140 (convocacao-jogo) / 150 (design-system-ui) | componentes/estilos reusados (`.fichas`, `.formulario`, `.selo`, `.erro`) |
| 270 (painel-inicial-e-mobile) | `PainelService`/`PainelDtos`/`InicioPage` |
| 280 (busca-e-ordenacao-nas-listas) | `CampoBusca`/`useBusca`/`compararPorNome` na tela de estádios e busca de Jogos |
| 340 (pdf-vans-cpf) | `VansPdfModelo` / `QuestPdfVansRenderer` |

## Functional Requirements

### FR-001: Domínio — `Estadio`

- [ ] Novo `backend/src/CaronaAlvinegra.Domain/Entities/Estadio.cs`:
      `Guid Id`, `string Nome`, `string Cidade` (private set); construtor
      `Estadio(string nome, string cidade)` e `Atualizar(string nome, string cidade)`.
- [ ] `Atualizar` valida **antes** de atribuir (atômico: CPF/nome/cidade inválidos não deixam a
      entidade parcialmente alterada).
- [ ] Validações com mensagens exatas (trim em ambos):
      `string.IsNullOrWhiteSpace` → `DomainException("Nome do estádio é obrigatório.")` /
      `DomainException("Cidade do estádio é obrigatória.")`.

### FR-002: Persistência, `Jogo` e migração

- [ ] Novo `backend/src/CaronaAlvinegra.Infrastructure/Data/Configurations/EstadioConfiguration.cs`:
      tabela `Estadios`; `Nome` e `Cidade` `HasMaxLength(100).IsRequired()`; índice único
      `(Nome, Cidade)`.
- [ ] `ApplicationDbContext`: `public DbSet<Estadio> Estadios => Set<Estadio>();`.
- [ ] `Jogo` ganha `Guid? EstadioId` e `Estadio? Estadio` (nullable: jogos legados anteriores à
      migração); construtor `Jogo(Competicao, Adversario, Estadio, DateTime, TimeOnly, string)` e
      `Atualizar(Competicao, Adversario, Estadio, DateTime, TimeOnly, string)` recebem o `Estadio`
      e preenchem `Estadio`/`EstadioId = estadio.Id`.
- [ ] `JogoConfiguration`: `HasOne(j => j.Estadio).WithMany().HasForeignKey(j => j.EstadioId).OnDelete(DeleteBehavior.Restrict)`.
- [ ] `JogoRepository.GetByIdAsync`/`GetAllAsync` passam a `.Include(j => j.Estadio)`.
- [ ] `IJogoRepository` ganha `Task<bool> ExistsByEstadioAsync(Guid estadioId)`; implementação:
      `_context.Jogos.AnyAsync(j => j.EstadioId == estadioId)`.
- [ ] Migração EF `AddEstadios` (Lição **L1**): `CreateTable("Estadios")` (`Id uuid` PK,
      `Nome varchar(100)` NOT NULL, `Cidade varchar(100)` NOT NULL) + índice único
      `IX_Estadios_Nome_Cidade`; `AddColumn<Guid>("EstadioId", "Jogos", nullable: true)` + FK
      `FK_Jogos_Estadios_EstadioId` (`Restrict`) + índice `IX_Jogos_EstadioId`; `Down` remove
      FK/índice/coluna e a tabela. **Sem `Sql(...)`/backfill** — jogos existentes ficam
      `EstadioId NULL`. `.Designer.cs` e snapshot no commit.

### FR-003: Aplicação — `EstadioService` e `JogoService`

- [ ] Novo `backend/src/CaronaAlvinegra.Application/Interfaces/IEstadioRepository.cs`:
      `GetByIdAsync(Guid id)`, `GetAllAsync()`, `ExistsByNomeCidadeAsync(string nome, string cidade, Guid? ignorarId = null)`,
      `AddAsync(Estadio)`, `Update(Estadio)`, `Remove(Estadio)`, `SaveChangesAsync()`.
- [ ] Novo `backend/src/CaronaAlvinegra.Infrastructure/Repositories/EstadioRepository.cs`:
      `GetAllAsync` ordena por `Nome` e `Cidade`; `ExistsByNomeCidadeAsync` compara
      `Nome.ToLower()`/`Cidade.ToLower()` (case-insensitive, como `AdversarioRepository`) e ignora
      `ignorarId`.
- [ ] Novos DTOs em `backend/src/CaronaAlvinegra.Application/Dtos/EstadioDtos.cs`:
      `EstadioRequest(string Nome, string Cidade)` e `EstadioResponse(Guid Id, string Nome, string Cidade)`.
- [ ] Novo `backend/src/CaronaAlvinegra.Application/Services/EstadioService.cs`:
      - `CriarAsync(EstadioRequest)`: trim de nome/cidade; se `ExistsByNomeCidadeAsync(nome, cidade)`
        → `DomainException("Já existe um estádio com este nome nesta cidade.")`; cria, salva e
        devolve `EstadioResponse`;
      - `ListarAsync()` → lista ordenada (do repositório);
      - `ObterAsync(Guid)` → `null` se não existir;
      - `AtualizarAsync(Guid, EstadioRequest)`: `null` se não existir; trim; se
        `ExistsByNomeCidadeAsync(nome, cidade, id)` → mesma `DomainException`; `estadio.Atualizar(...)`,
        salva e devolve response;
      - `ExcluirAsync(Guid)` → `ExclusaoResult`: `NotFound` se não existir; `Conflito` se
        `_jogos.ExistsByEstadioAsync(id)`; senão remove e `Ok`.
- [ ] `JogoCreateRequest`/`JogoUpdateRequest` ganham `Guid EstadioId` (depois de `AdversarioId`);
      `JogoResponse` ganha `Guid? EstadioId`, `string? EstadioNome`, `string? EstadioCidade`
      (depois de `AdversarioNome`).
- [ ] `JogoService`: injeta `IEstadioRepository`; em `CriarAsync`/`AtualizarAsync`, carrega o
      estádio e, se `null`, `throw new DomainException("Estádio não encontrado.")` (mesmo padrão de
      competição/adversário; `Guid.Empty`/ausente cai aqui); passa o `Estadio` ao `Jogo`; o
      `ParaResponse` devolve `jogo.Estadio?.Id/Nome/Cidade` (null para legado).

### FR-004: API — cadastro de estádios

- [ ] Novo `backend/src/CaronaAlvinegra.Api/Controllers/EstadiosController.cs`:
      `[Route("api/estadios")]`, `[Authorize]`; `POST` (201 `CreatedAtAction`), `GET` (200 lista),
      `GET {id:guid}` (200/404), `PUT {id:guid}` (200/404), `DELETE {id:guid}`
      (`ExclusaoResult` → `204`/`404`/`409`, como `AdversariosController`).
- [ ] `Program.cs`: `AddScoped<IEstadioRepository, EstadioRepository>()` e
      `AddScoped<EstadioService>()` (o `JogoService` resolve o novo parâmetro pelo DI).

### FR-005: Lista oficial e pré-lista

- [ ] `ListaOficialService.MontarCabecalho`: quando `jogo.Estadio` não é `null`, inserir
      `Estádio: {Nome} ({Cidade})\n` entre a linha `Embarque: ...` e `Botafogo x {Adversario}`.
      Quando `jogo.Estadio` é `null` (legado), **não** inserir a linha (cabeçalho atual intacto).
- [ ] `PreListaService.MontarCabecalho`: mesma regra, mesma posição e mesmo formato.

### FR-006: PDF das vans

- [ ] `VansPdfModelo` ganha `string? Estadio` entre `Data` e `Rotas`:
      `VansPdfModelo(string Partida, string Data, string? Estadio, IReadOnlyList<VansPdfRota> Rotas)`.
- [ ] `VansPdfService`: preenche `Estadio = jogo.Estadio is null ? null : $"{jogo.Estadio.Nome} ({jogo.Estadio.Cidade})"`.
- [ ] `QuestPdfVansRenderer`: após a linha da `Data`, se `modelo.Estadio` não for nulo/vazio,
      imprimir `Estádio: {modelo.Estadio}` (11 pt); quando nulo, nada (layout atual preservado).

### FR-007: Painel e telas do jogo

- [ ] `PainelDtos.JogoPainelResponse` ganha `Guid? EstadioId`, `string? EstadioNome`,
      `string? EstadioCidade` (no fim); `PainelService.ParaJogo` mapeia `jogo.Estadio?.Id/Nome/Cidade`.
- [ ] `PainelCadastrosResponse` ganha `int Estadios` (no fim); `PainelService` injeta
      `IEstadioRepository` e conta `(await _estadios.GetAllAsync()).Count`.
- [ ] `frontend/src/types/index.ts`:
      - `Estadio { id, nome, cidade }`, `EstadioRequest { nome, cidade }`;
      - `Jogo` ganha `estadioId: string | null; estadioNome: string | null; estadioCidade: string | null;`;
      - `JogoRequest` ganha `estadioId: string;`;
      - `JogoPainel` ganha os 3 campos (nullable);
      - `PainelResposta.cadastros` ganha `estadios: number;`.
- [ ] `InicioPage`: no `Heroi`, selo `Estádio: {estadioNome}` quando presente; no card
      `Cadastros`, item `{ para: '/estadios', valor: cadastros.estadios, rotulo: 'Estádios' }`.
- [ ] `DiaDoJogoPage`: na linha de info do jogo, acrescentar ` · Estádio: {estadioNome} ({estadioCidade})`
      quando presente.
- [ ] `JogoVansPage`: no cabeçalho, acrescentar ` · Estádio: {estadioNome} ({estadioCidade})`
      quando presente.

### FR-008: Frontend — cadastro de estádios e seleção no jogo

- [ ] Rotas em `App.tsx`: `/estadios` → `EstadiosPage`, `/estadios/:id` → `EstadioFormPage`.
- [ ] `lib/navegacao.ts`: `CADASTROS` ganha `{ para: '/estadios', label: 'Estádios', icone: 'estadios' }`
      (depois de Competições); `ORDEM_MAIS` inclui `'/estadios'`.
- [ ] `components/Icone.tsx`: `NomeIcone` e `CAMINHOS` ganham `estadios` (traço de campo/estádio).
- [ ] Novo `frontend/src/pages/EstadiosPage.tsx` (espelha `AdversariosPage`):
      fichas com **Nome** e **Cidade**, busca por nome/cidade (`useBusca`), contagem
      (`X estádio(s)`), botão `+ Novo`, formulário inline (Nome, Cidade) → `POST /api/estadios`;
      `Editar` → `/estadios/:id`; `Excluir` com `window.confirm` → `DELETE /api/estadios/{id}`
      (`409` → `Não é possível excluir um estádio que possui jogos.`); vazio com
      `Nenhum estádio cadastrado.`/`Cadastrar o primeiro`. **Sem CSS novo** (reusa `.fichas`,
      `.ficha`, `.formulario`, `.acoes`, `.erro`, `.vazio`).
- [ ] Novo `frontend/src/pages/EstadioFormPage.tsx` (espelha `AdversarioFormPage` sem logo):
      carrega `/api/estadios/{id}`, campos Nome e Cidade, salva via `PUT /api/estadios/{id}` e volta
      para `/estadios`; `404` → `Registro não encontrado.`.
- [ ] `JogosPage`:
      - carrega `/api/estadios` junto de jogos/competições/adversários;
      - select `Estádio` (`required`, opções `{nome} — {cidade}`) no formulário de criação;
      - `payload` envia `estadioId`; `limpar()` zera `estadioId`;
      - coluna `Estádio` na tabela (`{estadioNome} ({estadioCidade})` ou `—` quando null) e
        `colSpan` do vazio ajustado;
      - `textosDoJogo` inclui `estadioNome`/`estadioCidade` (busca).
- [ ] `JogoFormPage`: carrega `/api/estadios`, estado `estadioId` (`jogo.estadioId ?? ''`), select
      `Estádio` `required` e `payload.estadioId`.

### FR-009: Testes

- [ ] Novo `EstadioTests.cs`: trim no construtor; nome/cidade vazios → mensagens exatas; `Atualizar`
      com cidade inválida lança e **não** altera nome/cidade.
- [ ] Novo `EstadioServiceTests.cs` (fakes de `IEstadioRepository` e `IJogoRepository`): criar
      persiste; criar duplicado (case-insensitive) → `"Já existe um estádio com este nome nesta cidade."`;
      atualizar mantendo o próprio nome/cidade ok; atualizar para duplicado lança; atualizar
      inexistente → `null`; excluir ok / `Conflito` quando há jogo / `NotFound`.
- [ ] `JogoServiceTests`: `Cenario` ganha `FakeEstadioRepository` + `Estadio`; requests com
      `EstadioId`; novos casos: estádio inexistente → `"Estádio não encontrado."`; criar/editar
      devolve `EstadioNome`/`EstadioCidade` e troca de estádio; fake `IJogoRepository` ganha
      `ExistsByEstadioAsync`.
- [ ] `TestFakes.cs`: `internal static class EstadioDeTeste` com `Criar(string nome = "Maracanã", string cidade = "Rio de Janeiro")`
      e `RemoverDoJogo(Jogo)` (reflexão: `Estadio = null`, `EstadioId = null` — simula legado);
      `FakeJogoRepository` ganha `ExistsByEstadioAsync`; `CenarioAlocacao` ganha `Estadio` e o usa
      em `CriarJogo`.
- [ ] Atualizar os 4 fakes locais de `IJogoRepository` (`AlocacaoResponsavelTests`, `JogoServiceTests`,
      `ListaOficialServiceTests`, `PagamentoServiceTests`) com `ExistsByEstadioAsync`.
- [ ] Atualizar todos os `new Jogo(` (14 call sites em testes) passando `EstadioDeTeste.Criar()`.
- [ ] `ListaOficialServiceTests` e `PreListaServiceTests`: cabeçalho com a linha
      `Estádio: Maracanã (Rio de Janeiro)`; novo caso de jogo legado (`EstadioDeTeste.RemoverDoJogo`)
      mantendo o cabeçalho sem a linha.
- [ ] `VansPdfServiceTests`: `CriarJogo` com estádio; assert `UltimoModelo.Estadio == "Maracanã (Rio de Janeiro)"`;
      caso legado → `Estadio == null`. `QuestPdfVansRendererTests`: construtores de
      `VansPdfModelo` com o novo parâmetro (com estádio e com `null`).
- [ ] `PainelServiceTests`: `CenarioPainel` injeta `FakeEstadioRepository`; `CriarJogoEm` com
      estádio; `SemJogos_PainelVazio` inclui `Estadios` no objeto de cadastros; novo caso
      `ProximoJogo_TrazEstadio` (`EstadioNome`/`EstadioCidade`).

## Non-Functional Requirements

### NFR-001: Backend — build e testes

- [ ] `dotnet build backend/CaronaAlvinegra.sln` (prefixo da **L1**) com **0 erros e 0 avisos**.
- [ ] `dotnet test` com **100%** dos testes passando.

### NFR-002: Frontend — build, tipos e CSS

- [ ] `npm run build` (= `tsc --noEmit && vite build`) com exit 0.
- [ ] `frontend/src/index.css` **não** é alterado; CSS compilado continua `≤ 28.672` bytes
      minificado e `≤ 7.168` bytes gzip.

### NFR-003: Migração aditiva e reversível

- [ ] `AddEstadios` só cria a tabela `Estadios` (+ índice único) e adiciona a coluna nullable
      `Jogos.EstadioId` (+ FK/índice); sem backfill. `Down` remove na ordem inversa.
- [ ] `docker compose up -d --build backend frontend` aplica a migração; `\d "Estadios"` e
      `\d "Jogos"` conferem; jogos existentes continuam com `EstadioId NULL`.

### NFR-004: Smoke

- [ ] Pela API: `POST /api/estadios` (nome + cidade) → `201`; duplicado (mesmo nome/cidade, caixa
      diferente) → `400 "Já existe um estádio com este nome nesta cidade."`; `POST /api/jogos` com
      `estadioId` válido → `201` com `estadioNome`/`estadioCidade`; `estadioId` inexistente → `400
      "Estádio não encontrado."`; `DELETE /api/estadios/{id}` em uso → `409`; `GET
      /api/jogos/{id}/lista`, `/pre-lista` e `/vans/pdf` contêm `Estádio: {Nome} ({Cidade})`;
      jogo legado (sem estádio) não mostra a linha; `GET /api/painel` traz `estadioNome` e
      `cadastros.estadios`; no frontend, `/estadios` lista/cria/edita/exclui e o select aparece no
      formulário de jogo.

## Constraints

- Sem dependência nova (backend ou frontend).
- `Estadio` tem **apenas** `Nome` e `Cidade` (além de `Id`).
- Mensagens exatas: `"Nome do estádio é obrigatório."`, `"Cidade do estádio é obrigatória."`,
  `"Já existe um estádio com este nome nesta cidade."`, `"Estádio não encontrado."`, e no frontend
  `"Não é possível excluir um estádio que possui jogos."`.
- Formato exato da linha do estádio em lista oficial/pré-lista/PDF: `Estádio: {Nome} ({Cidade})`.
- Arquivos intocados: `Alocador`, `AlocacaoService`, `CheckinService`, `PrevisaoDemandaService`,
  `CopilotoService`, `Pseudonimizador`, LLM, `predictor/**`, `frontend/src/index.css`.

## Out of Scope

- Capacidade, endereço, foto/logo, coordenadas ou geolocalização do estádio.
- Estádio em adversário/competição ou em usuário; ordenar/filtrar jogos por estádio.
- Exibir estádio no Biriba/copiloto, na explicação por IA ou no predictor.
- Busca/paginação server-side de estádios; renomear em lote.
- Alterar o formato do cabeçalho de jogos legados (a linha simplesmente não aparece).

## Edge Cases & Error States

- **Jogo legado (EstadioId NULL)** → carrega e é exibido normalmente; `estadioId/estadioNome/estadioCidade`
  vêm `null` no JSON; coluna `Estádio` mostra `—`; sem selo no Início/Dia do jogo/Vans do jogo;
  sem linha `Estádio:` na lista oficial, pré-lista e PDF; ao abrir a edição o select vem vazio e é
  obrigatório salvar com um estádio.
- **Estádio com mesmo nome em cidade diferente** → permitido; **mesmo nome e cidade** (ignorando
  caixa) → `400` com a mensagem de duplicidade.
- **Renomear/alterar cidade do estádio** → reflete imediatamente em todos os jogos e saídas (FK
  por id, sem cópia de texto).
- **Excluir estádio usado por jogo** → `409`; na UI, mensagem `Não é possível excluir um estádio
  que possui jogos.`.
- **`estadioId` ausente/`Guid.Empty`/inexistente no POST/PUT de jogo** → `400 "Estádio não encontrado."`.
- **Nome/cidade vazios ou só espaços** → `400` com as mensagens exatas; `trim` aplicado.
- **Sem token / expirado** → `401` (interceptor do client leva para `/login`).
