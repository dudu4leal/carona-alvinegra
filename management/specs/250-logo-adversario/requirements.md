---
name: logo-adversario
status: audited
references: V11
---

# Spec 250: Logo do adversário e remoção da contagem visível de uso

## Value Delivery

> **V11: Catálogo de adversários e competições** (logo do time + ajuste das fichas)

Cada **adversário** (time) ganha uma **logo** enviada pelo Jones na tela de edição do time. A logo aparece no **medalhão** da ficha (substituindo as iniciais) e as iniciais continuam como reserva para quem não tem logo. A contagem **"usado em N jogos"** sai da interface das fichas de advérsarios e competições — a verificação de uso continua **por baixo dos panos**, no servidor (a exclusão de um registro usado por jogo continua respondendo `409`).

**Escopo:** backend (dois campos + dois endpoints + migração aditiva) e frontend (ficha com logo, upload/remoção no formulário de edição, remoção do texto de uso). Sem dependências novas.

## Supersessions

| Spec | O que é substituído |
|---|---|
| 220 | `Adversario` ganha `Logo`/`LogoContentType`; `AdversarioResponse` ganha `Logo` (data URL ou `null`); dois endpoints novos (`PUT`/`DELETE /api/adversarios/{id}/logo`) |
| 240 | Remove `.ficha-uso` / texto "usado em N jogos" e o `GET /api/jogos` das listas; o medalhão da ficha mostra a logo quando existir; `.ficha-rodape` fica só com as ações |

## Functional Requirements

### FR-001: Domínio e persistência da logo

- [ ] `backend/src/CaronaAlvinegra.Domain/Entities/Adversario.cs` ganha `byte[]? Logo` e `string? LogoContentType` (ambos `private set`), `DefinirLogo(byte[] logo, string contentType)` e `RemoverLogo()` (zera os dois campos).
- [ ] `AdversarioConfiguration` declara `builder.Property(a => a.LogoContentType).HasMaxLength(100);` (`Logo` é `bytea` nullable por convenção).
- [ ] Existe **uma** migração nova (sufixo `_AddAdversarioLogo`) que adiciona em `Adversarios` as colunas `Logo` (`bytea`, nullable) e `LogoContentType` (`character varying(100)`, nullable); `Down` remove as duas.

### FR-002: API da logo

- [ ] `AdversarioResponse` passa a ser `AdversarioResponse(Guid Id, string Nome, string? Logo)`; `Logo` é `data:{LogoContentType};base64,{bytes}` ou `null` quando o adversário não tem logo. `GET /api/adversarios` e `GET /api/adversarios/{id}` refletem o campo.
- [ ] `AdversarioLogoRequest(string Logo)` é declarado em `AdversarioDtos.cs`.
- [ ] `PUT /api/adversarios/{id}/logo` (corpo `AdversarioLogoRequest`, `[Authorize]`) → `200` com `AdversarioResponse`; `404` se o adversário não existe; `400` (`DomainException`) para logo inválida.
- [ ] `DELETE /api/adversarios/{id}/logo` (`[Authorize]`) → `200` com `AdversarioResponse` (`Logo: null`), idempotente (sem logo também devolve `200`); `404` se o adversário não existe.
- [ ] Validação de `Logo` (nesta ordem, com estas mensagens exatas):
  - não começa com `data:` ou não contém `;base64,`, ou o trecho base64 não decodifica/é vazio → `Logo inválida. Envie a imagem em data URL base64.`
  - tipo diferente de `image/png`, `image/jpeg` ou `image/webp` → `Tipo de logo não permitido. Use PNG, JPEG ou WebP.`
  - mais de `524288` bytes decodificados (512 KB) → `A logo deve ter no máximo 512 KB.`

### FR-003: Frontend — tipos, medalhão e remoção do uso

- [ ] `frontend/src/types/index.ts`: `Adversario` passa a ser `{ id: string; nome: string; logo: string | null }`.
- [ ] `frontend/src/lib/iniciais.ts` (novo) exporta `iniciais(nome: string): string` (a função que estava em `AdversariosPage.tsx`); `AdversariosPage` e `AdversarioFormPage` importam de lá.
- [ ] `AdversariosPage`: o `.medalhao` renderiza `<img src={adversario.logo} alt="" />` quando `adversario.logo` não é `null` e `{iniciais(adversario.nome)}` caso contrário.
- [ ] `AdversariosPage` deixa de buscar `GET /api/jogos` (a lista carrega só `GET /api/adversarios`), e `textoUso`/`.ficha-uso`/`"usado em N jogos"` deixam de existir.
- [ ] `CompeticoesPage` deixa de buscar `GET /api/jogos` e de renderizar `.ficha-uso`/`"usado em N jogos"` (a `.ficha` mantém chip, nome e ações).
- [ ] A `.ficha-rodape` contém apenas `<div className="acoes compactas">` alinhado à direita.

### FR-004: Frontend — upload e remoção no formulário de edição

- [ ] `AdversarioFormPage`, enquanto não carrega, exibe `<div className="logo-preview">` com `<span className="medalhao grande" aria-hidden="true">` mostrando a logo (selecionada ou atual) via `<img src={...} alt="" />` ou `{iniciais(nome || '?')}` quando não há logo; e o botão `Remover logo` somente quando há logo no preview.
- [ ] O formulário ganha um campo `Logo` com `<input type="file" accept="image/png,image/jpeg,image/webp">`; ao escolher um arquivo: tipo fora de PNG/JPEG/WebP → `Tipo de logo não permitido. Use PNG, JPEG ou WebP.` (em `<p className="erro">`, preview inalterado); arquivo maior que `512 * 1024` bytes → `A logo deve ter no máximo 512 KB.`; caso contrário lê como data URL (`FileReader.readAsDataURL`), atualiza o preview, limpa o erro e limpa o valor do input de arquivo.
- [ ] `Remover logo` limpa a seleção, marca a remoção e faz o preview voltar às iniciais.
- [ ] `Salvar`: faz `PUT /api/adversarios/{id}` com `{ nome }`; em seguida, se houver logo selecionada faz `PUT /api/adversarios/{id}/logo` com `{ logo }`; senão, se o usuário marcou remoção faz `DELETE /api/adversarios/{id}/logo`; só então navega para `/adversarios`. Erro de qualquer chamada aparece em `<p className="erro">` e não navega.
- [ ] `Cancelar` não envia nada e navega para `/adversarios`.

### FR-005: CSS

- [ ] Em `frontend/src/index.css`, na seção `/* ---------- Fichas de cadastro ---------- */`:
  - `.medalhao` ganha `overflow: hidden;` e nova regra `.medalhao img { width: 100%; height: 100%; object-fit: cover; display: block; }`;
  - nova regra `.medalhao.grande { width: 64px; height: 64px; font-size: 1rem; }`;
  - nova regra `.logo-preview { display: flex; align-items: center; gap: 0.75rem; margin-bottom: 1rem; }`;
  - `.ficha-rodape` passa a `justify-content: flex-end;` (sem `space-between`);
  - a regra `.ficha-uso` é removida (classe sem uso).
- [ ] Apenas tokens existentes; nenhum token novo.

## Non-Functional Requirements

### NFR-001: Build e testes

- [ ] `dotnet build backend/CaronaAlvinegra.sln` com 0 erros e 0 avisos.
- [ ] `dotnet test backend/tests/CaronaAlvinegra.Domain.Tests` com 0 falhas.
- [ ] `npx tsc --noEmit` em `frontend/` exit 0; `npm run build` em `frontend/` exit 0.

### NFR-002: Sem dependências novas

- [ ] `frontend/package.json` e `.csproj` sem entradas novas.

### NFR-003: Autenticação e limites

- [ ] Os dois endpoints novos exigem JWT (`[Authorize]`).
- [ ] O payload da logo é limitado a 512 KB decodificados (base64 ≈ 700 KB) no servidor; a validação no frontend é só antecipação.

## Constraints

- Migração aditiva (só adiciona colunas nullable em `Adversarios`; nenhum dado alterado).
- KISS: a logo é armazenada no PostgreSQL (`bytea` + content type) e devolvida como data URL em `AdversarioResponse` — sem serviço de arquivos, volume novo no Docker ou endpoint binário (o `<img>` não envia JWT).
- A contagem de uso deixa de existir no cliente; a proteção de exclusão continua no servidor (`ExistsByAdversarioAsync` / `ExistsByCompeticaoAsync` → `409`).

## Edge Cases & Error States

- Time sem logo → medalhão com iniciais; `logo: null` no JSON.
- REMOVER logo de time sem logo → `200` com `logo: null`.
- Upload de GIF/SVG ou arquivo > 512 KB → mensagem exata, preview e logo atual preservados.
- Logo salva com nome renomeado no mesmo `Salvar` → nome e logo atualizados na mesma ação.
- Navegador sem `FileReader` não é cenário suportado (todos os navegadores modernos têm).
- Erro de rede ao salvar nome/logo → mensagem em `<p className="erro">`, sem navegar.
