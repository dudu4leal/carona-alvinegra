---
name: pre-listas
status: audited
references: V17
---

# Spec 300: Pré-listas para o grupo do WhatsApp

## Value Delivery

> **V17: Pré-lista de pagos para o grupo**
>
> Antes da lista oficial, o Jones precisa mandar no grupo do WhatsApp uma **pré-lista** que mostre
> **quem já pagou** — na **ordem de pagamento** — e quantas **vans** e **vagas** ainda restam. Ela é
> diferente da lista oficial: não há alocação por rota/van/spin nem responsável; os nomes entram na
> ordem em que o pagamento foi marcado e são apenas **agrupados de 15 em 15** sob os blocos
> `Van 1`, `Van 2`, … O texto é gerado pelo backend de forma determinística, tem **cabeçalho
> próprio** (competição, data, saída, embarque, `Botafogo x Adversário`) e é aberto num **modal**
> com botão **Copiar**, direto da tela de **Início** (cartão do próximo jogo) e das **ações** da
> tela de **Jogos**. Para ordenar por pagamento, `Pagamento` ganha a coluna `PagoEm` (UTC), gravada
> ao marcar pago e limpa ao desmarcar — uma migração **aditiva** (sem perda de dados).

## Supersessions

Nenhuma. A lista oficial (Spec 80) permanece intacta: a pré-lista é um artefato novo, com endpoint,
serviço e componente próprios.

## Dependencies

| Spec | O que a pré-lista usa |
|---|---|
| 20 (modelo-dominio) | `Jogo`, `Participante`, `Pagamento` |
| 60 (marcacao-pagamento) | `Pagamento.Pago` e o fluxo de marcar/desmarcar pago |
| 80 (lista-oficial) | Padrão de serviço de texto + endpoint `GET /api/jogos/{jogoId}/lista` + formato de data/saída/embarque |
| 140 (convocacao-jogo) | Convocações do jogo (quem pode ter pagamento) |
| 220 (adversarios-competicoes) | `Competicao.Codigo`, `Competicao.Nome`, `Adversario.Nome` |
| 270 (painel-inicial-e-mobile) | Heroi do próximo jogo em `/` (onde entra o botão) e `.botao-link` |
| 280 (busca-e-ordenacao-nas-listas) | Tabela de `/jogos` (onde entram as ações) e `.acoes` |
| 290 (marcar-e-desmarcar-todos) | `MarcarPagoVariosAsync`/`DesmarcarPagoVariosAsync` (também passam a gravar/limpar `PagoEm`) |

## Functional Requirements

### FR-001: Domínio e persistência — `Pagamento.PagoEm`

- [ ] `backend/src/CaronaAlvinegra.Domain/Entities/Pagamento.cs` ganha a propriedade
      `public DateTime? PagoEm { get; private set; }`.
- [ ] `MarcarPago(DateTime pagoEmUtc)` substitui `MarcarPago()` (sem parâmetro):
  1. Se `pagoEmUtc.Kind != DateTimeKind.Utc` → `throw new DomainException("A data do pagamento deve ser UTC.")`.
  2. Se `Pago` já é `true` → **não altera** `PagoEm` (idempotente: remarcar não reordena ninguém).
  3. Caso contrário: `Pago = true; PagoEm = pagoEmUtc;`.
- [ ] `DesmarcarPago()`: `Pago = false; PagoEm = null;` (ao remarcar depois, o participante vai para o fim da ordem).
- [ ] `PagamentoConfiguration`: `builder.Property(p => p.PagoEm);` (nullable, `timestamp with time zone` por convenção do Npgsql — **L3**).
- [ ] Migração EF **aditiva** `AddPagamentoPagoEm`: apenas `AddColumn<DateTime>(name: "PagoEm", table: "Pagamentos", type: "timestamp with time zone", nullable: true)`; **nenhum** backfill, `DROP`, `ALTER TYPE` ou `NOT NULL`.
- [ ] `MarcarPago()` **sem parâmetro deixa de existir**: o repositório não pode ter as duas sobrecargas. Call sites existentes que precisam receber o argumento UTC no mesmo release (senão o build quebra):
      `backend/tests/CaronaAlvinegra.Domain.Tests/TestFakes.cs` (`CenarioAlocacao.Pagar`), `AlocacaoServiceTests.cs`,
      `ConvocacaoServiceTests.cs`, `GrupoTests.cs` e `PagamentoServiceTests.cs`. Valor a usar nos testes:
      `new DateTime(2026, 12, 20, 15, 0, 0, DateTimeKind.Utc)` (literal no call site ou constante do arquivo de teste — nesses casos o instante não afeta a asserção).
- [ ] `PagamentoService` recebe `TimeProvider relogio` como **último** parâmetro do construtor
      (`PagamentoService(IPagamentoRepository, IJogoRepository, IParticipanteRepository, IParticipanteJogoRepository, TimeProvider)`;
      mesmo padrão do `PainelService`, registrado como singleton em `Program.cs`; atualizar junto a
      construção em `PagamentoServiceTests`) e passa
      `_relogio.GetUtcNow().UtcDateTime` em **todos** os pontos que marcam pago:
      `MarcarPagoAsync` e `MarcarPagoVariosAsync`. `DesmarcarPagoAsync`/`DesmarcarPagoVariosAsync`
      não mudam (o domínio limpa `PagoEm`).
- [ ] Linhas legadas (`Pago = true`, `PagoEm = null`) continuam válidas: ordenam **antes** de
      qualquer linha com timestamp (FR-002) e não são alteradas pela migração.

### FR-002: Backend — `PreListaService.GerarAsync(jogoId)` (texto determinístico)

Novo `backend/src/CaronaAlvinegra.Application/Services/PreListaService.cs`, com
`Task<PreListaResponse?> GerarAsync(Guid jogoId)` — `null` quando o jogo não existe.
Dependências: `IJogoRepository`, `IPagamentoRepository`, `IParticipanteRepository`.

**Algoritmo (nesta ordem):**

1. `jogo = await _jogos.GetByIdAsync(jogoId)`; `null` → retorna `null`.
2. `pagos = (await _pagamentos.GetByJogoAsync(jogoId)).Where(p => p.Pago)`.
3. `participantes = (await _participantes.GetByIdsAsync(pagos.Select(p => p.ParticipanteId))).ToDictionary(p => p.Id)`.
4. `itens` = pares `(pagamento, participante)` cujo `ParticipanteId` existe no dicionário
   (FK garante existência; defensivo). `P = itens.Count`.
5. **`P == 0` → `throw new DomainException("Nenhum pagamento marcado neste jogo ainda.")`** (HTTP 400).
6. **Ordenação** (`OrderBy` encadeado, total e determinística):
   - `pagamento.PagoEm ?? DateTime.MinValue` **ascendente** (legado sem timestamp primeiro);
   - `participante.Nome` ascendente com `StringComparer.Create(CultureInfo.GetCultureInfo("pt-BR"), ignoreCase: true)` (o mesmo `ComparadorNome` do `ConvocacaoService`/`ListaOficialService`);
   - `participante.Id` ascendente com `Comparer<Guid>.Default` (`Guid.CompareTo` — desempate final).
7. `V = (P + Van.Capacidade - 1) / Van.Capacidade` (divisão inteira; `ceil(P/15)` — `Van.Capacidade` = 15, `CaronaAlvinegra.Domain.Entities.Van`);
   `R = V * Van.Capacidade - P`.
8. Monta o texto conforme o template abaixo e retorna `new PreListaResponse(texto)`.

**Template exato** (blocos unidos por `"\n\n"`; `\n` simples dentro do bloco):

```
PRÉ-LISTA
{Codigo} · {Nome}
Data: {d-M}, {DiaDaSemana}
Saída, {HH:mm}
Embarque: {PontoEmbarque} ✈️
Botafogo x {AdversarioNome}

{P} {pago|pagos} · {V} {van|vans} · {R} {vaga restante|vagas restantes}

Van 1
1- ✅ {Nome}
2- ✅ {Nome}
…

Van 2
1- ✅ {Nome}
…
```

- **Bloco 1 (cabeçalho)** — 6 linhas, replicando **o formato** de `ListaOficialService.MontarCabecalho`
  (é `private static`: **não** chamar — copiar a formatação), trocando o título por `PRÉ-LISTA` e a linha
  da competição por `{Competicao.Codigo} · {Competicao.Nome}` (separador ` · `, U+00B7 com espaço dos dois lados).
  `Data` = `jogo.Data` **como armazenado** (UTC 00:00Z, **L3** — igual à lista oficial), formatado `d-M`
  com `CultureInfo.InvariantCulture`; `HorarioSaida` é `TimeOnly`, formatado `HH:mm` com `InvariantCulture`;
  `DiaDaSemana` = `Domingo, Segunda, Terça, Quarta, Quinta, Sexta, Sábado` indexado por `(int)jogo.Data.DayOfWeek`;
  `✈️` imediatamente após `{PontoEmbarque}` (com um espaço antes).
- **Bloco 2 (resumo)** — uma linha com ` · ` entre os três itens:
  - `P`: `1 pago` se `P == 1`, senão `{P} pagos`;
  - `V`: `1 van` se `V == 1`, senão `{V} vans`;
  - `R`: `1 vaga restante` se `R == 1`, senão `{R} vagas restantes` (com `R == 0` → `0 vagas restantes`).
  - Exemplos: `1 pago · 1 van · 14 vagas restantes`; `15 pagos · 1 van · 0 vagas restantes`;
    `16 pagos · 2 vans · 14 vagas restantes`.
- **Blocos 3..V+2 (vans)** — para `k = 1..V`: linha `Van {k}` seguida de uma linha por nome da
  posição `(k-1)*15` até `min(k*15, P) - 1` da lista ordenada, no formato
  `{i}- ✅ {Nome}` com `i` **recomeçando em 1** em cada bloco (como na lista oficial).
  O último bloco pode ter menos de 15 nomes.
- **Sem rodapé** (não herda o `Rodape` da lista oficial), **sem** rota, **sem** responsável, **sem**
  contagem de lugares por van além do resumo.
- Sem emoji extra: apenas `✈️` no embarque e `✅` em cada nome.

### FR-003: Backend — endpoint e injeção

- [ ] Novo `backend/src/CaronaAlvinegra.Application/Dtos/PreListaDtos.cs`:
      `public record PreListaResponse(string Texto);`
- [ ] Novo `backend/src/CaronaAlvinegra.Api/Controllers/PreListaController.cs`, com os `using`
      `CaronaAlvinegra.Application.Dtos`, `CaronaAlvinegra.Application.Services`,
      `Microsoft.AspNetCore.Authorization` e `Microsoft.AspNetCore.Mvc`; `[ApiController]`, `[Authorize]`,
      `[Route("api/jogos/{jogoId}/pre-lista")]`, `[HttpGet]` em
      `Task<ActionResult<PreListaResponse>> Gerar(Guid jogoId)`:
      `var lista = await _service.GerarAsync(jogoId); return lista is null ? NotFound() : Ok(lista);`
      (espelho exato do `ListaController`).
- [ ] `Program.cs`: `builder.Services.AddScoped<PreListaService>();`
- [ ] Contrato HTTP (JSON camelCase): `200` → `{ "texto": "..." }`; `404` (jogo inexistente, corpo vazio);
      `400` → `{ "message": "..." }` via `DomainExceptionMiddleware`; `401` sem token.

### FR-004: Frontend — tipos e client

- [ ] `frontend/src/types/index.ts`: `export interface PreLista { texto: string; }`
- [ ] `frontend/src/api/client.ts`:
      `export function gerarPreLista(jogoId: string): Promise<PreLista>` →
      `api.get<PreLista>(\`/api/jogos/${jogoId}/pre-lista\`).then((response) => response.data)`.

### FR-005: Frontend — componente `ModalPreLista`

Novo `frontend/src/components/ModalPreLista.tsx`, props
`{ jogoId: string | null; onFechar: () => void }`.

- `jogoId === null` → `return null`.
- Ao abrir (`jogoId` muda): `setCarregando(true)`, `setErro('')`, `setTexto('')`, `setCopiado(false)`
  e `gerarPreLista(jogoId)`; em erro → `setErro(apiErrorMessage(error))`; `finally` → `setCarregando(false)`.
- Marcação (mesmo padrão do `FolhaMais`): fundo clicável `<button type="button" className="modal-fundo" aria-label="Fechar pré-lista">`,
  diálogo `<div className="modal" role="dialog" aria-modal="true" aria-label="Pré-lista">`,
  topo com `<h2>Pré-lista</h2>` + `<button type="button" ref={refFechar}>Fechar</button>`
  (**sem ícone**; recebe o foco ao abrir), tecla `Escape` fecha, listener removido no cleanup;
  **todo** `Fechar` (topo e rodapé) e o fundo chamam `onFechar`.
- Corpo:
  - `carregando` → `<p className="carregando">Gerando…</p>`;
  - fora do carregamento, `erro` (se houver) e `<pre className="lista">{texto}</pre>` (se houver) são
    renderizados **juntos** — na falha de cópia o texto continua visível para cópia manual;
  - botão `Copiar` (disabled sem `texto`): `navigator.clipboard.writeText(texto)` → `setErro('')` +
    `setCopiado(true)` (limpa erro de cópia anterior); falha →
    `setErro('Não foi possível copiar automaticamente. Selecione o texto e copie manualmente.')`
    (texto idêntico ao da `ListaPage`);
  - `copiado` → `<p className="aviso">Pré-lista copiada.</p>`.
- Botões no rodapé do diálogo: `Copiar` e `Fechar`.

### FR-006: Frontend — botão no Início (próximo jogo)

- [ ] Em `frontend/src/pages/InicioPage.tsx`, no componente `Heroi`, dentro do `<div className="acoes">`
      existente, inserir **entre** `Alocação` e `Lista oficial`:
      ```tsx
      <button type="button" className="botao-link" onClick={() => onPreLista(jogo.id)}>
        Pré-lista
      </button>
      ```
- [ ] O estado `const [jogoPreLista, setJogoPreLista] = useState<string | null>(null)` vive no
      componente `InicioPage` (não no `Heroi`); `Heroi` ganha a prop `onPreLista: (jogoId: string) => void`
      e é renderizado como `<Heroi painel={painel} onPreLista={setJogoPreLista} />`; `InicioPage` renderiza
      `<ModalPreLista jogoId={jogoPreLista} onFechar={() => setJogoPreLista(null)} />` no fim do JSX
      (sempre montado; o componente devolve `null` quando `jogoId` é `null`).

### FR-007: Frontend — ação na tabela de Jogos

- [ ] Em `frontend/src/pages/JogosPage.tsx`, no `<div className="acoes">` da linha, inserir o botão
      `Pré-lista` **depois** de `Participantes` e antes de `Ver vans`:
      `<button type="button" onClick={() => setJogoPreLista(jogo.id)}>Pré-lista</button>`.
- [ ] Mesmo estado `jogoPreLista` + `<ModalPreLista ... />` no fim do JSX.

### FR-008: Frontend — CSS do modal

- [ ] Novo bloco `/* ---------- Modal da pré-lista ---------- */` em `frontend/src/index.css`, com
      regras próprias (o `.folha-fundo`/`.folha-mais` existentes só valem em `≤ 820px`):
      `.modal-fundo` (backdrop fixo `inset: 0`, `z-index: 60`, `background: var(--folha-fundo)`, `border: 0`, `padding: 0`),
      `.modal` (centralizado, `z-index: 61`, `width: min(92vw, 34rem)`, `max-height: 86vh`,
      `display: flex; flex-direction: column; gap: .6rem`, `overflow: auto`, `background: var(--surface)`,
      `border-radius: var(--raio-g)`, `box-shadow: var(--sombra-3)`, `padding: 1rem`),
      `.modal-topo` (`display: flex; align-items: center; justify-content: space-between; gap: .5rem`),
      `.modal .lista { max-height: 52vh; overflow: auto; }`, `.modal .acoes { justify-content: flex-end; }`.
- [ ] Nenhuma classe existente é alterada; nenhuma dependência nova no `package.json`.

### FR-009: Testes

- [ ] Novo `backend/tests/CaronaAlvinegra.Domain.Tests/PagamentoTests.cs`:
      1. `MarcarPago(utc)` grava `Pago = true` e `PagoEm = utc`;
      2. remarcar com outro instante **mantém** o `PagoEm` original (idempotente);
      3. `DesmarcarPago()` zera `PagoEm`; remarcar grava o novo instante;
      4. `MarcarPago` com `Kind != Utc` lança `DomainException`.
- [ ] `PreListaServiceTests` (novo, com fakes no padrão de `ListaOficialServiceTests`):
      cabeçalho exato; resumo para `P = 1`, `P = 15`, `P = 16`; blocos `Van 1`/`Van 2` e
      numeração reiniciando em 1; ordem por `PagoEm` ascendente; legado `PagoEm = null` primeiro;
      empate de `PagoEm` desempata por nome com `StringComparer` cultural `pt-BR` e `ignoreCase: true`
      (colação de cultura — acentos **não** são ignorados); não pagos ficam de fora;
      `P = 0` → `DomainException("Nenhum pagamento marcado neste jogo ainda.")`; jogo inexistente → `null`.
- [ ] `PagamentoServiceTests`: com o helper `RelogioFixo` (já existente em `PainelServiceTests.cs`)
      injetado no `PagamentoService`, `MarcarPagoAsync` e `MarcarPagoVariosAsync` gravam
      `PagoEm == relogio.GetUtcNow().UtcDateTime`; `DesmarcarPagoVariosAsync` deixa `PagoEm == null`.

## Non-Functional Requirements

### NFR-001: Backend — build e testes

- [ ] `dotnet build backend/CaronaAlvinegra.sln` com **0 erros e 0 avisos** (L1: prefixar as variáveis
      de diretório + `MSBUILDDISABLENODEREUSE=1`; `dotnet build-server shutdown` se preciso).
- [ ] `dotnet test` com **100%** dos testes passando (incluindo os novos de FR-009).

### NFR-002: Frontend — build

- [ ] `npm run build` (= `tsc --noEmit && vite build`) com exit 0.

### NFR-003: Frontend — teto de CSS (**substitui** o NFR-002 do Spec 270)

- [ ] CSS compilado `≤ 28.672 bytes (28 KiB)` minificado e `≤ 7.168 bytes (7 KiB)` gzip
      (`wc -c dist/assets/*.css` e `gzip -c dist/assets/*.css | wc -c`).
      *Justificativa:* a base medida antes deste spec é 26.227 bytes / 5.870 gzip (limite anterior
      26.624 / 6.144) — não há folga para o bloco `.modal*` (~1 KB minificado). O teto sobe para
      28 KiB mantendo o mesmo perfil de compressão (~22%).

### NFR-004: Determinismo e degradação graciosa

- [ ] O texto da pré-lista é gerado **só** por código determinístico (sem LLM; ADR-006 preservado).
      A mesma entrada (mesmos pagamentos, `PagoEm`, nomes e jogo) produz sempre o mesmo texto.
- [ ] A ordenação tem desempate total (item 6 do FR-002) — nunca depende da ordem do banco.

### NFR-005: Migração aditiva e reversível

- [ ] A migração só adiciona **uma coluna nullable** (`Pagamentos.PagoEm`); não altera nem apaga
      dados existentes. `Down` = `DropColumn` (reverter código e rodar `dotnet ef database update <anterior>`
      devolve o schema sem perda de dados).
- [ ] Teste local obrigatório antes de qualquer push: `docker compose up -d --build backend` aplica a
      migração no Postgres local; conferir `SELECT "PagoEm" FROM "Pagamentos" LIMIT 5;`. **Não** fazer
      push sem antes validar localmente (o `Program.cs` aplica migrações no boot também em produção).

## Constraints

- Backend em C#/.NET 9, DDD tático: o serviço fica em `Application` e só usa interfaces de repositório;
  o texto é montado no serviço, sem acesso a banco fora dos repositórios.
- Nada de `CQRS`/eventos; nenhuma biblioteca nova (backend ou frontend).
- `frontend/src/index.css` só recebe o bloco novo de `.modal*`; resto do CSS intocado.
- Emojis e separadores exatamente como no FR-002 (`✈️`, `✅`, ` · `, `- `, `x` minúsculo em `Botafogo x …`).
- Datas/horas formatadas com `CultureInfo.InvariantCulture` (`d-M`, `HH:mm`).

## Out of Scope

- Alocação por rota/van/spin na pré-lista, responsável de van, rodapé de regras (isso é a lista oficial, Spec 80).
- Alterar o texto da lista oficial ou o `ListaOficialService`.
- Ação "pré-lista" no chat Biriba / copiloto (Specs 180/190/200).
- Envio automático no WhatsApp.
- Backfill de `PagoEm` para pagamentos antigos.
- Filtro por rota na pré-lista.
- Persistir histórico de pré-listas geradas.

## Edge Cases & Error States

- **Nenhum pagamento marcado** → `400` `Nenhum pagamento marcado neste jogo ainda.`;
  o modal mostra a mensagem em `.erro`.
- **Jogo inexistente** → `404`; frontend mostra `Erro 404 ao chamar a API.` (via `apiErrorMessage`).
- **Sem token / token expirado** → `401` (interceptor do client limpa o token e vai para `/login`).
- **`P = 15`** → `15 pagos · 1 van · 0 vagas restantes`; um bloco só (`Van 1` com 15 linhas).
- **`P = 16`** → `16 pagos · 2 vans · 14 vagas restantes`; `Van 1` (15) e `Van 2` (1 linha, `1- ✅ …`).
- **Pagamento legado (`PagoEm = null`)** → entra no início da ordem; se todos forem legados, a ordem é
  alfabética (pt-BR).
- **Desmarcar e remarcar** → `PagoEm` novo, a pessoa vai para o fim; a contagem não muda.
- **Remarcar quem já pagou** (lote ou individual) → `PagoEm` preservado (não reordena).
- **Convocado removido** (Spec 290/140) → o pagamento é apagado em cascata; sai da pré-lista.
- **Pagamento cujo participante não existe** → ignorado; a contagem `P` reflete só os nomes listados.
- **Falha ao copiar** (clipboard bloqueado) → mensagem de FR-005; o texto continua visível para cópia manual.
- **Duplo clique em `Copiar`** → idempotente (`copiado` já `true`).
- **Fechar durante o carregamento** → componente desmonta; a resposta tardia é ignorada (`atual === sequencia.current`,
  padrão das páginas existentes).
