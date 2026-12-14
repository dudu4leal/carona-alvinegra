---
name: adversarios-competicoes
status: verified
references: V11
---

# Spec 220: Adversários e competições — catálogo próprio

## Value Delivery

> **V11: Catálogo de adversários e competições**
>
> Adversários e competições deixam de ser texto livre no jogo e viram cadastros próprios — `Adversario` com nome e `Competicao` com nome e código —, ambos editáveis. O Jones escolhe o adversário e a competição de uma lista (cadastrando na hora quando for novo) e cada jogo passa a apontar para esses registros por chave estrangeira, de modo que renomear (`Vasco` → `Vasco da Gama`) corrige o passado e o futuro e o histórico deixa de sofrer com variações de grafia. A lista oficial continua imprimindo o código da competição (`BR-26`) e o nome do adversário. É a base de dados estável (ids em vez de strings) para as features da previsão de demanda.

**Esta spec entrega:** os cadastros `Adversario` e `Competicao`, seus endpoints CRUD, a migração de `Jogo` para chaves estrangeiras com backfill dos jogos existentes, a propagação para lista oficial/snapshots de IA e a tela **Cadastros** no frontend (com os formulários de jogo passando a usar `<select>`).

**Decisão de produto registrada (2026-12-14):** `Competicao` tem `Nome` + `Codigo` (o código é o que sai na lista oficial); as duas entidades são editáveis; o cadastro é feito numa **tela de CRUD própria** ("Cadastros") — o quick-create dentro do formulário do jogo fica para depois.

## Supersessions

| Spec | O que é substituído |
|---|---|
| 20 | `Jogo.CompeticaoCodigo` / `Jogo.Adversario` (strings) → `Jogo.CompeticaoId` / `Jogo.AdversarioId` + navegações `Competicao`/`Adversario` |
| 50 | `JogoCreateRequest`/`JogoUpdateRequest` passam a receber ids; `JogoResponse` passa a expor ids + `CompeticaoNome`, `CompeticaoCodigo`, `AdversarioNome` |
| 80 | O cabeçalho da lista oficial passa a ler `Jogo.Competicao.Codigo` e `Jogo.Adversario.Nome` (o texto impresso **não** muda) |
| 170 / 180 | Os snapshots de IA passam a ler `Jogo.Competicao.Codigo` e `Jogo.Adversario.Nome` (o JSON do snapshot **não** muda) |
| 211 / 212 | `DiaDoJogoPage` passa a ler `jogo.competicaoCodigo` e `jogo.adversarioNome` (o campo `jogo.adversario` deixa de existir) |

## Functional Requirements

### FR-001: Entidade `Adversario`

- [ ] `backend/src/CaronaAlvinegra.Domain/Entities/Adversario.cs` declara a classe `Adversario` com `Guid Id` e `string Nome` (ambos `private set`).
- [ ] Construtor `Adversario(string nome)` gera `Id = Guid.NewGuid()` e aplica `Nome = nome.Trim()`; se `nome` for vazio ou só espaços lança `DomainException("Nome do adversário é obrigatório.")`.
- [ ] `Atualizar(string nome)` aplica a mesma validação e o mesmo `Trim()`.
- [ ] `AdversarioConfiguration` (em `Infrastructure/Data/Configurations/`) mapeia para a tabela `Adversarios`, `HasKey(a => a.Id)`, `Nome` com `HasMaxLength(100).IsRequired()` e **índice único** em `Nome`.
- [ ] `ApplicationDbContext` expõe `public DbSet<Adversario> Adversarios => Set<Adversario>();`.

### FR-002: Entidade `Competicao`

- [ ] `backend/src/CaronaAlvinegra.Domain/Entities/Competicao.cs` declara a classe `Competicao` com `Guid Id`, `string Nome` e `string Codigo` (todos `private set`).
- [ ] Construtor `Competicao(string nome, string codigo)` gera `Id = Guid.NewGuid()`, aplica `Trim()` nos dois campos e lança `DomainException("Nome da competição é obrigatório.")` / `DomainException("Código da competição é obrigatório.")` quando vazios ou só espaços.
- [ ] `Atualizar(string nome, string codigo)` aplica as mesmas validações e `Trim()`.
- [ ] `CompeticaoConfiguration` mapeia para a tabela `Competicoes`, `HasKey(c => c.Id)`, `Nome` `HasMaxLength(100).IsRequired()`, `Codigo` `HasMaxLength(20).IsRequired()`, **índice único** em `Nome` e **índice único** em `Codigo`.
- [ ] `ApplicationDbContext` expõe `public DbSet<Competicao> Competicoes => Set<Competicao>();`.

### FR-003: `Jogo` referencia `Competicao` e `Adversario`

- [ ] `backend/src/CaronaAlvinegra.Domain/Entities/Jogo.cs` deixa de ter `CompeticaoCodigo`/`Adversario` (strings) e passa a ter `Guid CompeticaoId`, `Guid AdversarioId`, `Competicao Competicao` e `Adversario Adversario` (todos `private set`; as navegações com `= null!;`).
- [ ] Construtor `Jogo(Competicao competicao, Adversario adversario, DateTime data, TimeOnly horarioSaida, string pontoEmbarque)` define `CompeticaoId = competicao.Id`, `AdversarioId = adversario.Id`, as duas navegações, `Data`, `HorarioSaida` e `PontoEmbarque` (validando `PontoEmbarque` não vazio como hoje); `Atualizar(Competicao competicao, Adversario adversario, DateTime data, TimeOnly horarioSaida, string pontoEmbarque)` tem a mesma forma.
- [ ] `Jogo` ganha um construtor `private Jogo() { }` (materialização pelo EF Core).
- [ ] `JogoConfiguration` remove as configurações de `CompeticaoCodigo`/`Adversario` e declara `HasOne(j => j.Competicao).WithMany().HasForeignKey(j => j.CompeticaoId).OnDelete(DeleteBehavior.Restrict)` e `HasOne(j => j.Adversario).WithMany().HasForeignKey(j => j.AdversarioId).OnDelete(DeleteBehavior.Restrict)`.
- [ ] `JogoRepository.GetByIdAsync` e `JogoRepository.GetAllAsync` fazem `Include(j => j.Competicao).Include(j => j.Adversario)`.
- [ ] `IJogoRepository` ganha `Task<bool> ExistsByAdversarioAsync(Guid adversarioId)` e `Task<bool> ExistsByCompeticaoAsync(Guid competicaoId)`; `JogoRepository` os implementa com `AnyAsync`.

### FR-004: Migração `AddAdversariosECompeticoes` com backfill

- [ ] Existe **uma** migração nova em `backend/src/CaronaAlvinegra.Infrastructure/Migrations/` (sufixo `_AddAdversariosECompeticoes`) cujo `Up` executa, nesta ordem: cria `Adversarios` e `Competicoes` (com os índices únicos), adiciona `Jogos.AdversarioId` e `Jogos.CompeticaoId` **nullable**, faz o backfill dos jogos existentes, torna as duas colunas `NOT NULL`, cria as duas FKs `Restrict` e remove `Jogos.Adversario` e `Jogos.CompeticaoCodigo`.
- [ ] O backfill usa `gen_random_uuid()` e deduplica por `LOWER(TRIM(...))`: cada valor distinto de `Jogos.Adversario` vira uma linha em `Adversarios` (`Nome = MIN(TRIM(Adversario))`); cada valor distinto de `Jogos.CompeticaoCodigo` vira uma linha em `Competicoes` (`Nome = Codigo = MIN(TRIM(CompeticaoCodigo))`); depois `UPDATE "Jogos"` preenche as duas FKs por `LOWER(TRIM(...))`.
- [ ] O `Down` recria `Jogos.Adversario` e `Jogos.CompeticaoCodigo` (nullable), preenche a partir das tabelas (`Adversario = Adversarios.Nome`, `CompeticaoCodigo = Competicoes.Codigo`), torna-as `NOT NULL`, remove as FKs e as duas colunas de id e derruba `Adversarios` e `Competicoes`.
- [ ] A migração aplica sem erro em banco **vazio** e em banco com jogos existentes (inclusive com variações de caixa/ espaços no mesmo adversário, que colapsam em um único registro).

### FR-005: CRUD de adversários

- [ ] `IAdversarioRepository` (`Application/Interfaces`) declara `GetByIdAsync(Guid)`, `GetAllAsync()`, `ExistsByNomeAsync(string nome, Guid? ignorarId = null)`, `AddAsync`, `Update`, `Remove` e `SaveChangesAsync`; `AdversarioRepository` implementa sobre `ApplicationDbContext.Adversarios`, com `GetAllAsync` ordenado por `Nome` e `ExistsByNomeAsync` comparando `a.Nome.ToLower() == nome.ToLower()` (e `a.Id != ignorarId` quando `ignorarId` não é nulo).
- [ ] `AdversarioDtos.cs` declara `AdversarioRequest(string Nome)` e `AdversarioResponse(Guid Id, string Nome)`.
- [ ] `AdversarioService`: `CriarAsync` rejeita nome duplicado (case-insensitive) com `DomainException("Já existe um adversário com este nome.")`; `AtualizarAsync(id, request)` devolve `null` se o id não existe, rejeita duplicado ignorando o próprio id; `ExcluirAsync(id)` devolve `ExclusaoResult.NotFound` se não existe, `ExclusaoResult.Conflito` quando `IJogoRepository.ExistsByAdversarioAsync(id)` é verdadeiro e `ExclusaoResult.Ok` ao remover.
- [ ] `AdversariosController` (`[Authorize]`, rota `api/adversarios`) expõe `POST` (201 + `CreatedAtAction`), `GET` (200 lista), `GET {id:guid}` (200/404), `PUT {id:guid}` (200/404) e `DELETE {id:guid}` (204 / 404 / 409).
- [ ] `Program.cs` registra `IAdversarioRepository → AdversarioRepository` e `AdversarioService` como `Scoped`.

### FR-006: CRUD de competições

- [ ] `ICompeticaoRepository` declara `GetByIdAsync`, `GetAllAsync`, `ExistsByNomeAsync(string nome, Guid? ignorarId = null)`, `ExistsByCodigoAsync(string codigo, Guid? ignorarId = null)`, `AddAsync`, `Update`, `Remove` e `SaveChangesAsync`; `CompeticaoRepository` implementa com `GetAllAsync` ordenado por `Nome` e comparações `ToLower()` como em FR-005.
- [ ] `CompeticaoDtos.cs` declara `CompeticaoRequest(string Nome, string Codigo)` e `CompeticaoResponse(Guid Id, string Nome, string Codigo)`.
- [ ] `CompeticaoService`: `CriarAsync` rejeita nome duplicado (`"Já existe uma competição com este nome."`) e código duplicado (`"Já existe uma competição com este código."`); `AtualizarAsync` devolve `null` se não existe e valida os dois duplicados ignorando o próprio id; `ExcluirAsync` devolve `NotFound` / `Conflito` (via `IJogoRepository.ExistsByCompeticaoAsync`) / `Ok`.
- [ ] `CompeticoesController` (`[Authorize]`, rota `api/competicoes`) expõe `POST` (201), `GET` (200), `GET {id:guid}` (200/404), `PUT {id:guid}` (200/404) e `DELETE {id:guid}` (204 / 404 / 409).
- [ ] `Program.cs` registra `ICompeticaoRepository → CompeticaoRepository` e `CompeticaoService` como `Scoped`.

### FR-007: `JogoService` e DTOs de jogo com ids e nomes

- [ ] `JogoDtos.cs` passa a declarar `JogoCreateRequest(Guid CompeticaoId, Guid AdversarioId, DateTime Data, TimeOnly HorarioSaida, string PontoEmbarque)`, `JogoUpdateRequest` com a mesma forma e `JogoResponse(Guid Id, Guid CompeticaoId, string CompeticaoNome, string CompeticaoCodigo, Guid AdversarioId, string AdversarioNome, DateTime Data, TimeOnly HorarioSaida, string PontoEmbarque)`.
- [ ] `JogoService` recebe `IJogoRepository`, `ICompeticaoRepository` e `IAdversarioRepository` no construtor.
- [ ] `CriarAsync` carrega competição e adversário pelos ids; se a competição não existir lança `DomainException("Competição não encontrada.")`; se o adversário não existir lança `DomainException("Adversário não encontrado.")`; cria o `Jogo` com as entidades e devolve o `JogoResponse` com `CompeticaoNome`, `CompeticaoCodigo` e `AdversarioNome` preenchidos.
- [ ] `AtualizarAsync` aplica as mesmas validações (retornando `null` quando o jogo não existe) e atualiza a partir das entidades carregadas.
- [ ] `ListarAsync` devolve a lista com os nomes de competição e adversário; `ObterAsync` idem.
- [ ] A normalização de `Data` para UTC (`NormalizarData`) permanece inalterada.

### FR-008: Lista oficial e snapshots de IA leem as navegações

- [ ] `ListaOficialService.MontarCabecalho` passa a imprimir `jogo.Competicao.Codigo` (linha do código) e `Botafogo x {jogo.Adversario.Nome}`; o texto gerado é **idêntico** ao de antes para os mesmos dados (testes de `ListaOficialServiceTests` continuam passando sem mudar as asserções de texto).
- [ ] `ExplicacaoAlocacaoService` usa `competicao = jogo.Competicao.Codigo` e `adversario = jogo.Adversario.Nome` no snapshot.
- [ ] `CopilotoService` usa `competicao = jogo.Competicao.Codigo` e `adversario = jogo.Adversario.Nome` no snapshot.
- [ ] Nenhum dos dois serviços ganha dependência nova no construtor.

### FR-009: Frontend — tipos e tela Cadastros

- [ ] `frontend/src/types/index.ts` exporta `Adversario { id: string; nome: string }`, `Competicao { id: string; nome: string; codigo: string }`, `AdversarioRequest { nome: string }` e `CompeticaoRequest { nome: string; codigo: string }`; `Jogo` e `JogoRequest` passam a ser `Jogo { id, competicaoId, competicaoNome, competicaoCodigo, adversarioId, adversarioNome, data, horarioSaida, pontoEmbarque }` e `JogoRequest { competicaoId, adversarioId, data, horarioSaida, pontoEmbarque }`.
- [ ] `frontend/src/pages/CadastrosPage.tsx` (rota `/cadastros`) renderiza `<CabecalhoPagina titulo="Cadastros" subtitulo="Adversários e competições usados nos jogos." />` e duas seções (`<article className="cartao">`): **Adversários** (form com input `Nome` + botão `Criar`; tabela `Nome` + `Editar`/`Excluir`) e **Competições** (form com inputs `Nome` e `Código` + `Criar`; tabela `Nome` | `Código` + `Editar`/`Excluir`).
- [ ] `Excluir` de adversário/competição pede `window.confirm("Excluir \"{nome}\"? Esta ação não pode ser desfeita.")`; resposta `409` exibe `Não é possível excluir um adversário que possui jogos.` (adversário) ou `Não é possível excluir uma competição que possui jogos.` (competição); qualquer outro erro exibe `apiErrorMessage(error)`.
- [ ] `frontend/src/pages/AdversarioFormPage.tsx` (rota `/cadastros/adversarios/:id`) edita `Nome` com `Salvar`/`Cancelar`, espelhando `GrupoFormPage` (`GET /api/adversarios/{id}`, `PUT /api/adversarios/{id}`, estado `Registro não encontrado.` em 404).
- [ ] `frontend/src/pages/CompeticaoFormPage.tsx` (rota `/cadastros/competicoes/:id`) edita `Nome` e `Código`, espelhando `GrupoFormPage` (`GET`/`PUT /api/competicoes/{id}`).
- [ ] `App.tsx` registra as rotas `/cadastros`, `/cadastros/adversarios/:id` e `/cadastros/competicoes/:id` dentro da rota protegida com `Layout`.
- [ ] `Layout.tsx` inclui `{ para: '/cadastros', label: 'Cadastros', icone: 'cadastros' }` como **último** item de `NAVEGACAO`; `Icone.tsx` inclui `'cadastros'` em `NomeIcone` e em `CAMINHOS` com o path `M4 4h16v16H4zM4 9h16M4 14h16M9 4v16`.
- [ ] Sem CSS novo: a tela usa `formulario`, `acoes`, `cartao`, `selo selo-rota`, `erro`, `carregando`, `vazio`, `TabelaRolavel` já existentes.

### FR-010: Frontend — formulários e rótulos de jogo

- [ ] `JogosPage`: o formulário de criação troca os inputs `Código` e `Adversário` por dois `<select>` obrigatórios — `Competição` (`{nome} — {codigo}` como rótulo, `value = id`) e `Adversário` (`{nome}`, `value = id`) —, ambos com a opção vazia `Selecione…`; a página carrega `GET /api/competicoes` e `GET /api/adversarios` em paralelo com `GET /api/jogos`; a tabela mostra o selo com `jogo.competicaoCodigo` e a coluna `Adversário` com `jogo.adversarioNome`.
- [ ] `JogosPage`: o `confirm` de exclusão usa `${jogo.competicaoCodigo} — ${jogo.adversarioNome}`.
- [ ] `JogoFormPage`: `Competição` e `Adversário` viram `<select>` alimentados por `GET /api/competicoes` e `GET /api/adversarios`, com os valores iniciais `jogo.competicaoId` e `jogo.adversarioId`; o `PUT` envia `{ competicaoId, adversarioId, data, horarioSaida, pontoEmbarque }`.
- [ ] Os rótulos de jogo nos `<select>` das telas `AlocacaoPage`, `ListaPage`, `PagamentosPage`, `JogoParticipantesPage` e `JogoVansPage` passam a ser `{jogo.competicaoCodigo} — {jogo.adversarioNome}`.
- [ ] Com `competicoes` ou `adversarios` vazios, o formulário de criação de jogo fica com o `<select>` na opção `Selecione…` e não envia o `POST` (validação `required` do HTML).

## Non-Functional Requirements

### NFR-001: Build e testes

- [ ] `dotnet build backend/CaronaAlvinegra.sln` com 0 erros.
- [ ] `dotnet test backend/tests/CaronaAlvinegra.Domain.Tests` com 0 falhas.
- [ ] `npx tsc --noEmit` em `frontend/` com exit 0.
- [ ] `npm run build` em `frontend/` com exit 0.

### NFR-002: Sem novas dependências

- [ ] Nenhuma entrada nova em `frontend/package.json`.
- [ ] Nenhum `PackageReference` novo nos `.csproj` do backend.

### NFR-003: Unicidade

- [ ] `Adversario.Nome`, `Competicao.Nome` e `Competicao.Codigo` são únicos no banco (índice único) **e** validados case-insensitive no serviço, com `DomainException` → `400`.
- [ ] Atualizar um registro sem mudar o próprio nome/código não é tratado como duplicidade.

### NFR-004: Autenticação

- [ ] Todos os endpoints de `api/adversarios` e `api/competicoes` exigem JWT (`[Authorize]`, além do `RequireAuthorization` global de `Program.cs`).

### NFR-005: Contrato e formato

- [ ] JSON em camelCase e enums como string (configuração existente de `Program.cs`).
- [ ] O texto da lista oficial para um jogo existente é byte a byte igual ao produzido antes desta spec.
- [ ] Nenhum endpoint existente muda de rota ou de verbo; apenas os corpos de `JogoCreateRequest`/`JogoUpdateRequest`/`JogoResponse`.

## Constraints

- DDD tático (ADR-001), JWT (ADR-004), KISS/DRY (arch.md): `Adversario`/`Competicao` seguem o padrão de `Grupo` (entidade + configuração + repositório + serviço + controller + tela); `ExclusaoResult` existente é reutilizado.
- `JogoResponse` expõe ids **e** nomes para que o frontend não precise cruzar listas em cada tela.
- Migração destrutiva só nas duas colunas de texto substituídas; precisa de backfill antes do `NOT NULL` e antes das FKs.
- Tokens de CSS e componentes existentes (Spec 150): nenhum CSS novo.
- Comandos `dotnet` no Windows com o workaround do L1; `dotnet ef migrations add` com `--project backend/src/CaronaAlvinegra.Infrastructure --startup-project backend/src/CaronaAlvinegra.Api`.

## Edge Cases & Error States

- Renomear um adversário/competição atualiza automaticamente `JogoResponse`, a lista oficial e os snapshots (o histórico passa a exibir o novo nome).
- Excluir adversário/competição referenciado por jogo → `409`; a tela mostra a mensagem específica.
- Criar ou renomear com nome/código já existente (inclusive mudando só a caixa: `vasco` × `Vasco`) → `400` com a mensagem do serviço.
- Jogo existente cujo `CompeticaoCodigo`/`Adversario` tem espaços nas pontas ou caixa variada → o backfill colapsa em um único registro.
- `Jogo` criado/atualizado com `CompeticaoId`/`AdversarioId` inexistente ou `Guid.Empty` → `400` (`DomainException` do serviço; `Guid.Empty` não encontra registro).
- Banco vazio na migração → nenhuma linha de backfill; tabelas criadas vazias.
- `DELETE` de id inexistente → `404`; `PUT` de id inexistente → `404`.
- `GET /api/adversarios` e `GET /api/competicoes` sem registros → `200` com `[]`; a tela de cadastros mostra `Nenhum adversário cadastrado.` / `Nenhuma competição cadastrada.`.
- Exclusão de jogo (`DELETE /api/jogos/{id}`) continua funcionando e não afeta adversário/competição.

## Dependencies

- Spec 20 (modelo-dominio) — `Jogo` e padrão de entidades.
- Spec 40 (crud-participantes-grupos) — padrão CRUD (serviço + controller + `ExclusaoResult`) e telas.
- Spec 50 (gestao-jogos) — `JogoService`/DTOs/controller.
- Spec 80 (lista-oficial) — `MontarCabecalho`.
- Spec 90 / 150 — rotas, `Layout`, `Icone`, componentes e tokens de UI.
- Spec 170/180 — snapshots de IA.
- Spec 211/212 — `DiaDoJogoPage` consome o novo formato de `Jogo` (supersessão registrada).
- Sucessora: Spec 230 (previsao-demanda) usa `CompeticaoId`/`AdversarioId` como features.

## Out of Scope

- Quick-create de adversário/competição dentro do formulário do jogo (o cadastro é feito na tela `Cadastros`).
- Previsão de demanda (Spec 230).
- Campos extras em `Adversario`/`Competicao` (escudo, cidade, UF, ano, tabela de classificação).
- Fundir automaticamente adversários/competições duplicados já existentes (o backfill só colapsa variações de caixa/espaço do mesmo texto).
- Exclusão em cascata ou desativação lógica (soft delete) de adversário/competição.
- Alterar o formato da lista oficial.
