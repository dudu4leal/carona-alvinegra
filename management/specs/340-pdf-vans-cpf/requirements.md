---
name: pdf-vans-cpf
status: verified
references: V21
---

# Spec 340: PDF das vans com nome e CPF

## Value Delivery

> **V21: PDF das vans com nome e CPF**
>
> O Jones gera, direto do sistema, um **PDF das vans alocadas** de um jogo com o **nome e o CPF
> formatado** de cada participante. O PDF é gerado 100% no **backend**
> (`GET /api/jogos/{jogoId}/vans/pdf`, `application/pdf`) e traz **apenas** a partida
> (`Botafogo X Adversário`) e a data com o dia da semana — sem competição, saída, embarque,
> motorista, responsável ou grupo. Depois do cabeçalho vêm as **vans** (numeradas por rota, como na
> tela `Vans do jogo`), cada uma com a listagem numerada de pessoas (`Nome` + `CPF` formatado
> `000.000.000-00` ao lado); participantes legados sem CPF aparecem com `—`, vans vazias são
> omitidas e **spins e não alocados ficam de fora**. Quando não há van com pessoas, o PDF mostra
> `Nenhuma van alocada.`. O download é disparado por um botão **Gerar PDF** na tela `Vans do jogo`
> (`/jogos/:id/vans`) e por um botão **PDF das vans** nas ações do próximo jogo no **Início**;
> nenhuma tela do frontend exibe CPF. Esta é a *spec futura* prevista no Out of Scope do Spec 330 e
> substitui, **apenas para este PDF**, a restrição de exibição do CPF; a renderização usa
> **QuestPDF** (licença Community, nova dependência só do backend) e o restante do sistema (lista
> oficial, pré-lista, Biriba, preditor) não muda.

## Supersessions

| Spec | O que muda |
|---|---|
| 330 (cpf-participante) | O CPF passa a ser exibido também no **PDF das vans** gerado pelo backend. Fora desse PDF, a regra do 330 continua: CPF só nos formulários de cadastro/edição e nos contratos de participante (nenhuma tela/lista do frontend exibe CPF). |

## Dependencies

| Spec | O que usa |
|---|---|
| 20 (modelo-dominio) | `Jogo`, `Alocacao`, `VanAlocada`, `Participante` |
| 70 (algoritmo-alocacao) / 120 (alocacao-manual) | alocação por rota com vans numeradas (ordem de `Alocacao.Vans` e `VanAlocada.ParticipanteIds`) |
| 150 (design-system-ui) | botões das ações (`.acoes`, `botao-link`) e `.erro` |
| 270 (painel-inicial-e-mobile) | `InicioPage` — ações do próximo jogo no cartão herói |
| 330 (cpf-participante) | `Participante.Cpf` (11 dígitos, nullable no legado) e a regra de exibição que este spec estende |

## Functional Requirements

### FR-001: Aplicação — `VansPdfService`

- [ ] Novo `backend/src/CaronaAlvinegra.Application/Services/VansPdfService.cs` com
      `Task<VansPdfResultado?> GerarAsync(Guid jogoId)` e dependências `IJogoRepository`,
      `IAlocacaoRepository`, `IParticipanteRepository` e `IVansPdfRenderer`.
- [ ] Jogo inexistente → `null` (nenhuma renderização é chamada).
- [ ] Monta o modelo `VansPdfModelo(Partida, Data, Rotas)`:
      1. `Partida` = `$"Botafogo X {jogo.Adversario.Nome}"`;
      2. `Data` = `$"{jogo.Data:dd/MM/yyyy}, {diaDaSemana}"` com `CultureInfo.InvariantCulture` e
         dias da semana fixos em pt-BR minúsculo: `domingo`, `segunda-feira`, `terça-feira`,
         `quarta-feira`, `quinta-feira`, `sexta-feira`, `sábado` (usa `jogo.Data` direto — data de
         calendário em UTC, sem conversão de fuso — Lições L3/L4);
      3. `Rotas` na ordem fixa **Quitandinha → Bingen**; só entra rota com pelo menos uma van com
         pessoas;
      4. vans na ordem de `Alocacao.Vans`, com `Numero = índice + 1` da lista **original** (mesma
         numeração da tela `Vans do jogo`), **omitindo** vans sem participantes sem renumerar as
         demais;
      5. pessoas na ordem de `VanAlocada.ParticipanteIds`: `Nome` = `Participante.Nome` (ou
         `(participante removido)` quando o id não existe) e `Cpf` formatado `###.###.###-##`;
         participante legado com `Cpf == null` (ou removido) → `—`.
- [ ] **Somente vans:** `Spin`, `ParticipantesEscalados` e `ParticipantesPendentes` não entram no
      modelo.
- [ ] Sem alocação, ou nenhuma van com pessoas → `Rotas` vazia (o renderer imprime
      `Nenhuma van alocada.`).
- [ ] Chama `IVansPdfRenderer.Gerar(modelo)` e devolve
      `VansPdfResultado(Conteudo, NomeArquivo)` com `NomeArquivo = "vans-{yyyy-MM-dd}.pdf"`
      (ex.: `vans-2026-10-07.pdf`, `InvariantCulture`).

### FR-002: Infraestrutura — renderização com QuestPDF

- [ ] `backend/src/CaronaAlvinegra.Application/Interfaces/IVansPdfRenderer.cs`:
      `byte[] Gerar(VansPdfModelo modelo);`.
- [ ] `backend/src/CaronaAlvinegra.Infrastructure/Pdf/QuestPdfVansRenderer.cs` implementa
      `IVansPdfRenderer` com **QuestPDF** (`PackageReference` `QuestPDF` versão `2026.9.2` no
      projeto `CaronaAlvinegra.Infrastructure`; `QuestPDF.Settings.License = LicenseType.Community`
      definido em construtor estático do renderer) — ver ADR-009.
- [ ] Layout da página A4 (margem 2 cm, fonte padrão Lato embutida do QuestPDF, rodapé
      `página / total`), nesta ordem e **sem nenhum outro cabeçalho**:
      1. `Partida` (18 pt, negrito);
      2. `Data` (12 pt);
      3. para cada rota: título `Rota {Rota}` (14 pt, negrito); para cada van: título
         `Van {Numero}` (12 pt, negrito) e uma tabela de 3 colunas — nº (`i + 1`), Nome e CPF
         (alinhado à direita) — com uma linha por pessoa;
      4. se `Rotas` estiver vazia: `Nenhuma van alocada.`.
- [ ] Quebra de página automática (lista longa não corta nem estoura a margem).
- [ ] Não imprimir: competição, horário de saída, ponto de embarque, motorista, responsável,
      grupo, spin, não alocados nem o rodapé da lista oficial.

### FR-003: API — endpoint do PDF

- [ ] Novo `backend/src/CaronaAlvinegra.Api/Controllers/VansPdfController.cs`:
      `[Route("api/jogos/{jogoId}/vans/pdf")]`, `[Authorize]`, `[HttpGet]` → `Gerar(Guid jogoId)`:
      - `200` `application/pdf` com `Content-Disposition` `vans-{yyyy-MM-dd}.pdf`
        (`File(resultado.Conteudo, "application/pdf", resultado.NomeArquivo)`);
      - `404` jogo inexistente (`resultado is null`);
      - `401` sem token (comportamento padrão do `[Authorize]`).
- [ ] `backend/src/CaronaAlvinegra.Api/Program.cs`: registrar
      `AddScoped<IVansPdfRenderer, QuestPdfVansRenderer>()` e `AddScoped<VansPdfService>()`.
- [ ] `backend/Dockerfile` (estágio runtime): instalar `libfontconfig1` (exigido pelo Skia nativo
      do QuestPDF no Linux Debian).

### FR-004: Frontend — download do PDF

- [ ] `frontend/src/api/client.ts`:
      ```ts
      export function gerarPdfVans(jogoId: string): Promise<{ arquivo: Blob; nome: string }> {
        return api
          .get<Blob>(`/api/jogos/${jogoId}/vans/pdf`, { responseType: 'blob' })
          .then((response) => ({
            arquivo: response.data,
            nome: nomeDoArquivo(response.headers['content-disposition']) ?? 'vans-do-jogo.pdf',
          }));
      }
      ```
      com `nomeDoArquivo` extraindo o `filename` do header `Content-Disposition`
      (regex `/filename=([^;]+)/i`, que não casa `filename*=`; remove aspas e espaços).
- [ ] Novo `frontend/src/lib/pdfVans.ts`:
      `export async function baixarPdfVans(jogoId: string): Promise<void>` — chama
      `gerarPdfVans(jogoId)`, cria `URL.createObjectURL(arquivo)`, dispara o download com
      `<a download={nome}>` (append/click/remove) e revoga a object URL com
      `setTimeout(..., 0)` após o clique.
- [ ] `frontend/src/pages/JogoVansPage.tsx`: botão **`Gerar PDF`** no bloco `.formulario` das
      ações (junto de `Voltar`/`Editar alocação`); `disabled` enquanto gera (texto `Gerando…`);
      erro no `.erro` existente via `apiErrorMessage(error)`.
- [ ] `frontend/src/pages/InicioPage.tsx`: botão **`PDF das vans`** nas ações do cartão herói do
      próximo jogo (`Heroi`), com `disabled` enquanto gera; erro no `.erro` da página via
      `apiErrorMessage(error)`.
- [ ] Nenhuma tela exibe CPF (o CPF só existe dentro do PDF baixado); `index.css` **não** é
      alterado (CSS compilado dentro do teto de 28.672 / 7.168 bytes).

### FR-005: Testes

- [ ] Novo `backend/tests/CaronaAlvinegra.Domain.Tests/VansPdfServiceTests.cs` (renderer fake que
      captura o modelo):
      1. jogo inexistente → `null` e renderer não chamado;
      2. `Partida` = `Botafogo X Vasco` e `Data` = `07/10/2026, quarta-feira`;
      3. rotas na ordem Quitandinha → Bingen; van vazia omitida **sem renumerar** (ex.: van 1
         vazia, van 2 com gente → `Van 2`);
      4. pessoas na ordem de `ParticipanteIds`; CPF `52998224725` → `529.982.247-25`; legado sem
         CPF → `—`; id inexistente → `(participante removido)` + `—`;
      5. spin e não alocados ignorados;
      6. sem alocação → `Rotas` vazia; `NomeArquivo` = `vans-2026-10-07.pdf`; `Conteudo` = bytes
         devolvidos pelo renderer.
- [ ] Novo `backend/tests/CaronaAlvinegra.Domain.Tests/QuestPdfVansRendererTests.cs`: gera PDF
      para um modelo com duas rotas e 40 pessoas (mais de uma página) e garante bytes não vazios
      começando com `%PDF-`.

## Non-Functional Requirements

### NFR-001: Backend — build e testes

- [ ] `dotnet build backend/CaronaAlvinegra.sln` (prefixo da **L1**) com **0 erros e 0 avisos**.
- [ ] `dotnet test` com **100%** dos testes passando.

### NFR-002: Frontend — build e tipos

- [ ] `npm run build` (= `tsc --noEmit && vite build`) com exit 0.
- [ ] CSS compilado continua `≤ 28.672 bytes` minificado e `≤ 7.168 bytes` gzip (`index.css`
      inalterado por este spec).

### NFR-003: PDF válido no Docker local

- [ ] `docker compose up -d --build backend frontend` e `GET /api/jogos/{id}/vans/pdf` responde
      `200 application/pdf` com corpo começando em `%PDF-` e tamanho `> 1 KB`;
      `GET` de jogo inexistente → `404`; sem token → `401`.

### NFR-004: Privacidade e determinismo

- [ ] O CPF só sai no PDF; não é logado, não vai para o LLM (Biriba) nem para o predictor.
- [ ] A formatação não depende da cultura do servidor (`CultureInfo.InvariantCulture` + dias da
      semana fixos).

## Constraints

- PDF gerado 100% no backend; nenhuma dependência nova no frontend; única dependência nova no
  backend é `QuestPDF 2026.9.2` (licença Community — ADR-009).
- Sem mudança de schema/migração (nenhuma coluna nova; `Participante.Cpf` já existe).
- `ListaOficialService`, `PreListaService`, `Pseudonimizador`/LLM, `Alocador`, `predictor/**` e as
  telas de alocação/dia do jogo **não** mudam.
- Mensagens/formatos exatos: `Botafogo X {Adversário}`; `dd/MM/yyyy, <dia da semana>`; CPF
  `###.###.###-##`; ausência de CPF `—`; participante inexistente `(participante removido)`;
  arquivo `vans-{yyyy-MM-dd}.pdf`; texto de lista vazia `Nenhuma van alocada.`.

## Out of Scope

- Spins, não alocados (em espera/sem pagamento), grupos, responsável `(Resp)`, motorista,
  competição, saída, embarque e rodapé da lista oficial no PDF.
- Editar o layout/preview do PDF na UI; logo do adversário; geração em lote de vários jogos.
- Exibir CPF em qualquer tela/lista do frontend (continua restrito aos formulários — Spec 330).
- Mudanças no endpoint/contratos de alocação, lista oficial ou pré-lista.

## Edge Cases & Error States

- **Jogo sem alocação** → `200` PDF com o cabeçalho e `Nenhuma van alocada.`.
- **Só spin (nenhuma van com pessoas)** → `200` PDF com `Nenhuma van alocada.` (spin ignorado).
- **Van vazia no meio da lista** → omitida; as demais mantêm a numeração original (van 2
  continua `Van 2`).
- **Participante legado (`Cpf = null`)** → nome + `—` na coluna CPF.
- **Participante removido da base** → `(participante removido)` + `—`.
- **Nome muito longo** → quebra de linha na coluna Nome, sem invadir a coluna CPF.
- **Muitas vans/pessoas** → múltiplas páginas automáticas com rodapé `página / total`.
- **Jogo inexistente** → `404`.
- **Sem token / token expirado** → `401` (interceptor do client limpa o token e vai para
  `/login`, como hoje).
- **Rede/Falha ao gerar** → mensagem no `.erro` da tela (`apiErrorMessage`), sem baixar arquivo.
