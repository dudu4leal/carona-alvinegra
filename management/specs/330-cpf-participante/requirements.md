---
name: cpf-participante
status: implemented
references: V20
---

# Spec 330: CPF do participante (obrigatório, validado e único)

## Value Delivery

> **V20: CPF do participante**
>
> O cadastro de participante ganha o campo **CPF**, **obrigatório** no cadastro e na edição, com
> **validação dos dígitos verificadores (módulo 11)** no domínio e **unicidade** garantida por
> índice único no banco + checagem no serviço (`CPF já cadastrado.`). O banco e a API guardam
> **apenas os 11 dígitos**; o formulário aceita digitação com ou sem máscara e **exibe mascarado**
> (`000.000.000-00`). O CPF é digitado **no cadastro** (formulário da listagem) e **na edição**
> (`/participantes/:id`), e **não é exibido em nenhuma outra tela** nem em nenhuma lista/quadro do
> sistema (alocação, dia do jogo, convocação, pagamentos, lista oficial, Biriba). A validação de
> dígitos é **só do backend** (o frontend apenas normaliza para dígitos e mostra a mensagem da API).
> Os participantes que já existem ficam com `Cpf = null` até serem editados (a coluna nasce nullable
> e a migração é aditiva, sem backfill).

## Supersessions

| Spec | O que muda |
|---|---|
| 40 (crud-participantes-grupos) | O cadastro/edição de participante passa a exigir `Cpf` (novo campo obrigatório no `POST` e no `PUT`, com validação e unicidade) e `ParticipanteResponse` ganha `Cpf`. |

## Dependencies

| Spec | O que usa |
|---|---|
| 10 (fundacao-backend) | EF Core + PostgreSQL + migrations |
| 20 (modelo-dominio) | Entidade `Participante` (ganha `Cpf` + validação) |
| 40 (crud-participantes-grupos) | `ParticipanteService`, `ParticipanteDtos`, `ParticipantesController`, `IParticipanteRepository` |
| 150 (design-system-ui) | `.formulario`, `<label>`/`<input>`, `.erro` nas telas de participante |
| 280 (busca-e-ordenacao-nas-listas) | `ParticipantesPage` (a busca continua só por nome) |

## Functional Requirements

### FR-001: Domínio — `Participante.Cpf` com validação do dígito verificador

- [ ] `backend/src/CaronaAlvinegra.Domain/Entities/Participante.cs` ganha
      `public string? Cpf { get; private set; }` (nullable: linhas legadas anteriores à migração).
- [ ] Construtor passa a ser `Participante(string nome, string whatsApp, string? cpf, Rota rota, Guid? grupoId = null)`
      e `Atualizar` passa a ser `Atualizar(string nome, string whatsApp, string? cpf, Rota rota, Guid? grupoId)` —
      ambos atribuem `Cpf = ValidarCpf(cpf)` (`string?` para que `null`/ausente no JSON chegue ao domínio
      como `"CPF é obrigatório."`, e não à validação implícita do MVC).
- [ ] `ValidarCpf(string? cpf)` (privado, estático):
      1. Normaliza para **somente dígitos** (`char.IsDigit`), aceitando entrada com ou sem máscara
         (`"529.982.247-25"` → `"52998224725"`);
      2. Se não sobrar nenhum dígito → `throw new DomainException("CPF é obrigatório.")`;
      3. Se o CPF não for válido → `throw new DomainException("CPF inválido.")`;
      4. Devolve a string de 11 dígitos.
- [ ] `CpfValido(string digitos)` — regra dos **dígitos verificadores (módulo 11)**, exatamente:
      1. `digitos.Length == 11` (senão inválido);
      2. rejeita sequências com todos os dígitos iguais (`00000000000` … `99999999999`);
      3. **1º dígito (posição 9):** soma `Σ digitos[i] × (10 − i)` para `i = 0..8`; `resto = soma % 11`;
         `dv = resto < 2 ? 0 : 11 − resto`; precisa ser igual a `digitos[9]`;
      4. **2º dígito (posição 10):** soma `Σ digitos[i] × (11 − i)` para `i = 0..9`; `resto = soma % 11`;
         `dv = resto < 2 ? 0 : 11 − resto`; precisa ser igual a `digitos[10]`.
- [ ] Vetores de teste obrigatórios (FR-008): válidos `52998224725`, `12345678909`, `11144477735`,
      `39053344705`; inválidos `52998224724` (2º dígito errado), `52998224715` (1º dígito errado),
      `11111111111` (repetidos), `5299822472` (10 dígitos), `529982247250` (12 dígitos).

### FR-002: Persistência — coluna, índice único e migração

- [ ] `backend/src/CaronaAlvinegra.Infrastructure/Data/Configurations/ParticipanteConfiguration.cs`:
      `builder.Property(p => p.Cpf).HasMaxLength(11);` e `builder.HasIndex(p => p.Cpf).IsUnique();`.
- [ ] Migração EF `AddCpfParticipante` (gerada com `dotnet ef migrations add`, prefixo da **L1**):
      - `Up`: `AddColumn<string>("Cpf", "Participantes", type: "character varying(11)", maxLength: 11, nullable: true)`
        e `CreateIndex("IX_Participantes_Cpf", "Participantes", "Cpf", unique: true)`;
      - `Down`: `DropIndex("IX_Participantes_Cpf", "Participantes")` +
        `DropColumn("Cpf", "Participantes")`;
      - **nenhum** `Sql(...)`/backfill/`UPDATE`. As linhas existentes ficam com `Cpf = NULL` (no
        PostgreSQL o índice único aceita vários `NULL`).
- [ ] O `.Designer.cs` e o `ApplicationDbContextModelSnapshot.cs` gerados entram no commit.

### FR-003: Aplicação — unicidade e payload

- [ ] `backend/src/CaronaAlvinegra.Application/Interfaces/IParticipanteRepository.cs` ganha
      `Task<bool> ExistsByCpfAsync(string cpf, Guid? ignorarId);` (verdadeiro se existir outro
      participante com aquele `Cpf`; `ignorarId` exclui o próprio participante da contagem).
- [ ] `backend/src/CaronaAlvinegra.Infrastructure/Repositories/ParticipanteRepository.cs` implementa
      `ExistsByCpfAsync` com `_context.Participantes.AnyAsync(p => p.Cpf == cpf && (ignorarId == null || p.Id != ignorarId))`.
- [ ] `ParticipanteService.CriarAsync`: depois de validar nome/WhatsApp/CPF (o CPF é validado ao
      construir a entidade), chama `ExistsByCpfAsync(participante.Cpf!, ignorarId: null)`; se `true`,
      `throw new DomainException("CPF já cadastrado.")`; só então `AddAsync` + `SaveChangesAsync`.
- [ ] `ParticipanteService.AtualizarAsync`: carrega o participante (`null` → `null`), chama
      `participante.Atualizar(nome, whatsApp, cpf, rota, grupoId)` (valida o CPF), depois
      `ExistsByCpfAsync(participante.Cpf!, ignorarId: participante.Id)`; se `true`,
      `throw new DomainException("CPF já cadastrado.")`; só então `Update` + `SaveChangesAsync`.
- [ ] Ordem das validações (determinística): **CPF inválido/ausente** (domínio) antes de **CPF já
      cadastrado** (serviço) — e a checagem de grupo (rota/capacidade) continua como hoje.
- [ ] `ParticipanteService.ParaResponse` inclui `participante.Cpf`.
- [ ] `GrupoService.ParaResponse` (que monta `ParticipanteResponse` para `GrupoResponse.Participantes`)
      inclui `p.Cpf`.

### FR-004: Contratos HTTP

- [ ] `backend/src/CaronaAlvinegra.Application/Dtos/ParticipanteDtos.cs`:
      ```csharp
      public record ParticipanteCreateRequest(
          string Nome,
          string WhatsApp,
          [property: JsonRequired] Rota Rota,
          Guid? GrupoId,
          string? Cpf);

      public record ParticipanteUpdateRequest(
          string Nome,
          string WhatsApp,
          [property: JsonRequired] Rota Rota,
          Guid? GrupoId,
          string? Cpf);

      public record ParticipanteResponse(Guid Id, string Nome, string WhatsApp, Rota Rota, Guid? GrupoId, string? Cpf);
      ```
- [ ] Contrato: `POST /api/participantes` e `PUT /api/participantes/{id}` recebem `cpf` (string, aceita
      com ou sem máscara); `200/201` devolvem `cpf` com os 11 dígitos; `400` com
      `{ "message": "CPF é obrigatório." }`, `{ "message": "CPF inválido." }` ou
      `{ "message": "CPF já cadastrado." }`; `404` (participante inexistente) e `401` sem token como hoje.
- [ ] `GET /api/participantes`, `GET /api/participantes/{id}` e `GET /api/grupos*` (que embutem
      `ParticipanteResponse`) passam a incluir `cpf` (11 dígitos ou `null` no legado).
- [ ] **Nenhum outro DTO ou serviço lê o CPF**: `ConvocadoResponse`, `ListaOficialService`,
      `PrevisaoDemandaService`, `Pseudonimizador`/copiloto (LLM) e `Alocador` ficam sem o campo — o
      CPF nunca vai para o LLM nem para a lista oficial.

### FR-005: Frontend — tipos e helper de máscara

- [ ] `frontend/src/types/index.ts`:
      - `Participante` ganha `cpf: string | null;`;
      - `ParticipanteRequest` ganha `cpf: string;`.
- [ ] Novo `frontend/src/lib/cpf.ts` com exatamente estas duas funções:
      ```ts
      /** Remove tudo que não é dígito e limita a 11 caracteres. */
      export function somenteDigitos(valor: string): string {
        return valor.replace(/\D/g, '').slice(0, 11);
      }

      /** 52998224725 → 529.982.247-25; máscara parcial enquanto o usuário digita. */
      export function formatarCpf(digitos: string): string {
        const d = digitos.replace(/\D/g, '').slice(0, 11);

        if (d.length <= 3) return d;
        if (d.length <= 6) return `${d.slice(0, 3)}.${d.slice(3)}`;
        if (d.length <= 9) return `${d.slice(0, 3)}.${d.slice(3, 6)}.${d.slice(6)}`;

        return `${d.slice(0, 3)}.${d.slice(3, 6)}.${d.slice(6, 9)}-${d.slice(9)}`;
      }
      ```

### FR-006: Frontend — campo CPF no cadastro (`ParticipantesPage`) e na edição (`ParticipanteFormPage`)

- [ ] Nas **duas** telas, o campo entra **logo depois de `WhatsApp` e antes de `Rota`**:
      ```tsx
      <label>
        CPF
        <input
          inputMode="numeric"
          autoComplete="off"
          value={formatarCpf(cpf)}
          onChange={(event) => setCpf(somenteDigitos(event.target.value))}
          required
        />
      </label>
      ```
      onde `cpf` é um `useState('')` que guarda **só dígitos**; o payload envia `cpf` (dígitos).
- [ ] `ParticipanteFormPage` (edição): ao carregar, `setCpf(participanteRes.data.cpf ?? '')`; o input
      aparece preenchido e mascarado.
- [ ] `ParticipantesPage` (cadastro): a função `limpar()` passa a zerar também `cpf` (`setCpf('')`).
- [ ] **Sem validação de dígito no frontend:** o `required` do HTML só impede vazio; CPF com tamanho
      errado/dígito errado/duplicado é enviado à API e o erro aparece no `.erro` (mensagem de
      `apiErrorMessage`, sem alterar o formulário).
- [ ] **O CPF não é exibido em nenhuma outra tela:** `ParticipantesPage` **não** ganha coluna nem
      filtro por CPF (a busca continua sendo só por nome); alocação, dia do jogo, convocação,
      pagamentos e lista oficial não mudam.

### FR-007: Nada muda em predição/IA/lista oficial

- [ ] `predictor/**`, `ListaOficialService`, `CopilotoService`, `Pseudonimizador`,
      `PrevisaoDemandaService` e `Alocador` **não** são alterados e não recebem o CPF.

### FR-008: Testes

- [ ] Novo `backend/tests/CaronaAlvinegra.Domain.Tests/ParticipanteCpfTests.cs`:
      1. cada vetor válido de FR-001 → `Cpf` guardado com os 11 dígitos;
      2. entrada mascarada (`"529.982.247-25"`) → guarda `"52998224725"`;
      3. `""`, `"   "` e só símbolos (`"..-"`) → `DomainException("CPF é obrigatório.")`;
      4. cada vetor inválido de FR-001 → `DomainException("CPF inválido.")`;
      5. `Atualizar` com CPF inválido lança e **não** altera `Cpf`.
- [ ] `ParticipanteServiceTests` (atualizado): os `ParticipanteCreateRequest`/`ParticipanteUpdateRequest`
      passam a informar `cpf` (usar `CpfDeTeste.Gerar(n)` com sequencial distinto); novos casos:
      criar com CPF já existente → `DomainException("CPF já cadastrado.")`; atualizar mantendo o
      **próprio** CPF → sucesso; atualizar com o CPF de outro participante → `"CPF já cadastrado."`;
      `CriarAsync`/`AtualizarAsync` devolvem `Cpf` preenchido.
- [ ] `TestFakes.cs` ganha `internal static class CpfDeTeste` com `public const string Valido = "52998224725"`
      e `public static string Gerar(int base9)` (monta `base9.ToString("D9")` + os dois dígitos
      verificadores pelo mesmo módulo 11) — usado nos testes que criam vários participantes.
- [ ] `ParticipanteContratoTests`: novo caso garantindo que `"cpf"` no JSON é lido em
      `ParticipanteCreateRequest` (os casos existentes de `rota` continuam passando).
- [ ] Atualizar as chamadas de `new Participante(...)` (novo parâmetro `cpf`) nos testes existentes:
      `TestFakes.cs` (`CenarioAlocacao.CriarSolo` e afins), `AlocacaoResponsavelTests.cs`,
      `CheckinServiceTests.cs`, `ConvocacaoServiceTests.cs`, `GrupoTests.cs`,
      `ListaOficialServiceTests.cs`, `PagamentoServiceTests.cs`, `ParticipanteServiceTests.cs`,
      `PreListaServiceTests.cs`, `PrevisaoDemandaServiceTests.cs`.
- [ ] Atualizar os 5 fakes de `IParticipanteRepository` (novo método `ExistsByCpfAsync`):
      `TestFakes.cs`, `AlocacaoResponsavelTests.cs`, `ListaOficialServiceTests.cs`,
      `PagamentoServiceTests.cs`, `ParticipanteServiceTests.cs`.

## Non-Functional Requirements

### NFR-001: Backend — build e testes

- [ ] `dotnet build backend/CaronaAlvinegra.sln` (prefixo da **L1**) com **0 erros e 0 avisos**.
- [ ] `dotnet test` com **100%** dos testes passando (incluindo os novos de FR-008).

### NFR-002: Frontend — build e tipos

- [ ] `npm run build` (= `tsc --noEmit && vite build`) com exit 0.

### NFR-003: CSS dentro do teto

- [ ] Nenhuma regra nova de CSS: esta spec **não altera** `frontend/src/index.css` (reusa `.formulario`
      e o `<input>` existentes). O CSS compilado continua dentro do teto global: `≤ 28.672 bytes`
      minificado e `≤ 7.168 bytes` gzip. *Nota:* a base medida antes desta spec é `26.800 / 5.969`,
      mas se a Spec 320 (`checkin-ida-volta`) já estiver implementada a base será outra — o critério é
      “`index.css` sem alteração desta spec + medida dentro do teto”.

### NFR-004: Migração aditiva e reversível

- [ ] A migração só adiciona **uma coluna nullable** + **um índice único**; sem backfill, sem
      alteração de dados existentes. `Down` remove índice e coluna.
- [ ] Teste local obrigatório antes de qualquer push: `docker compose up -d --build backend` aplica a
      migração no Postgres local; conferir `\d "Participantes"` (coluna `Cpf` `character varying(11)`
      e índice único `IX_Participantes_Cpf`) e que os participantes existentes continuam com
      `Cpf = NULL`.

### NFR-005: Privacidade

- [ ] O CPF aparece **apenas** em: campo dos dois formulários (cadastro e edição), `ParticipanteResponse`
      e nos corpos `POST/PUT` de participante. Não é renderizado em listas/quadros, não vai para o
      LLM (Biriba) nem para o predictor.

## Constraints

- DDD tático: a regra do dígito verificador vive no domínio (`Participante`), sem dependências externas.
- Nenhuma dependência nova (backend ou frontend); nenhum pacote de validação de CPF.
- `Cpf` é armazenado/trafegado **sempre com 11 dígitos**, sem máscara; a máscara é só de exibição no input.
- Mensagens exatas: `"CPF é obrigatório."`, `"CPF inválido."`, `"CPF já cadastrado."`.
- O `Cpf` no `ParticipanteResponse` é `string?` (nullable) por causa do legado.

## Out of Scope

- PDF/listagem com CPF (spec futura).
- Busca ou coluna de CPF em qualquer lista; exibir CPF em alocação, dia do jogo, convocação, pagamentos ou lista oficial.
- Validação de dígito no frontend (o front só normaliza e exibe o erro da API).
- Backfill dos participantes existentes (ficam `NULL` até serem editados).
- CPF de motorista, responsável de van ou qualquer outra entidade.
- Alterar a unicidade/validação de `WhatsApp`.

## Edge Cases & Error States

- **Participante legado (Cpf = NULL)** → carrega e é exibido normalmente; ao abrir a edição o campo
  CPF vem vazio e é **obrigatório** para salvar (`"CPF é obrigatório."` se ficar vazio).
- **Dois legados com `Cpf = NULL`** → convivem sem conflito (o índice único do Postgres aceita vários `NULL`).
- **CPF digitado com máscara** (`529.982.247-25`) → normalizado para `52998224725` no domínio e no front.
- **CPF com letras/símbolos** (`"abc"`) → sobra vazio → `"CPF é obrigatório."`; `"529.982.247-2x"` →
  10 dígitos → `"CPF inválido."`.
- **Dígitos repetidos** (`11111111111`) → `"CPF inválido."`.
- **CPF de outro participante** → `400 "CPF já cadastrado."`; o formulário mantém os valores digitados.
- **Editar mantendo o próprio CPF** → permitido (não conflita consigo mesmo).
- **Editar trocando o CPF para um livre** → salva o novo.
- **Criar com CPF inválido e duplicado ao mesmo tempo** → prevalece `"CPF inválido."` (domínio antes do serviço).
- **`cpf` ausente no JSON** → `Cpf` chega `null` → `"CPF é obrigatório."` (400).
- **Sem token / token expirado** → `401` (interceptor do client leva para `/login`).
- **Grupo cheio/rota divergente** → continuam com as mensagens atuais (a validação de grupo não muda).
