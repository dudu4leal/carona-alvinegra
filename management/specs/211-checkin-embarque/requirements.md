---
name: checkin-embarque
status: verified
references: V10
---

# Spec 211: Check-in de embarque — modo dia do jogo

## Value Delivery

> **V10: Modo dia do jogo (check-in de embarque e uso offline)**
>
> No dia do jogo, o Jones abre uma tela dedicada no celular para marcar quem embarcou em cada van/spin e acompanhar a contagem ao vivo (X/Y embarcados). O check-in é por pessoa, binário e com horário registrado (UTC). O fluxo funciona mesmo sem sinal: o app é instalável (PWA) e os check-ins feitos offline entram numa fila local e sincronizam quando a conexão volta. O motor de alocação (`Alocador`) e as regras de van/spin não mudam: o modo dia do jogo é uma camada de operação sobre a alocação já existente.

**Esta spec entrega:** a metade **online** da V10 — entidade, persistência e API de check-in por (jogo, participante) com horário, e a tela **Dia do jogo** com contagem ao vivo por van/spin. O PWA offline (instalável, service worker, fila local e sincronização) é a Spec 212, que depende desta.

**Decisão de produto registrada (2026-12-14):** o item "modo dia do jogo" do backlog foi dividido em 211 (check-in) + 212 (PWA offline); o check-in é binário (embarcou/não embarcou) com horário; a interface é uma tela nova (`/dia-do-jogo`) no menu.

**Guarda-chuva:** Spec 210 (dia-do-jogo) — contrato de integração e verificação integrada entre 211 e 212.

## Functional Requirements

### FR-001: Entidade de check-in e persistência

- [ ] `backend/src/CaronaAlvinegra.Domain/Entities/CheckinEmbarque.cs` declara a classe `CheckinEmbarque` com `Id`, `ParticipanteId`, `JogoId` (`Guid`), `Embarcou` (`bool`) e `HorarioCheckin` (`DateTime?`), todos com `private set`.
- [ ] O construtor `CheckinEmbarque(Guid participanteId, Guid jogoId, DateTime horarioCheckin)` gera `Id = Guid.NewGuid()`, define `Embarcou = true` e `HorarioCheckin = horarioCheckin`.
- [ ] `Embarcar(DateTime horarioCheckin)` é idempotente: se `Embarcou` já é `true`, **não** altera `HorarioCheckin`; caso contrário define `Embarcou = true` e `HorarioCheckin = horarioCheckin`.
- [ ] `Desembarcar()` define `Embarcou = false` e `HorarioCheckin = null`.
- [ ] `CheckinEmbarqueConfiguration` (em `backend/src/CaronaAlvinegra.Infrastructure/Data/Configurations/`) mapeia para a tabela `CheckinsEmbarque`, com `HasKey(Id)`, `ParticipanteId`/`JogoId`/`Embarcou` obrigatórios, FKs para `Participante` e `Jogo` com `OnDelete(DeleteBehavior.Cascade)` e índice único `(ParticipanteId, JogoId)`.
- [ ] `ApplicationDbContext` expõe `public DbSet<CheckinEmbarque> CheckinsEmbarque => Set<CheckinEmbarque>();`.
- [ ] Existe **uma** migração nova em `backend/src/CaronaAlvinegra.Infrastructure/Migrations/` (sufixo `_AddCheckinEmbarque`) que cria a tabela `CheckinsEmbarque` com `HorarioCheckin` do tipo `timestamp with time zone` aceitando `NULL`, o índice único `IX_CheckinsEmbarque_ParticipanteId_JogoId` e as duas FKs em cascade.

### FR-002: Repositório e serviço de check-in

- [ ] `ICheckinEmbarqueRepository` em `backend/src/CaronaAlvinegra.Application/Interfaces/ICheckinEmbarqueRepository.cs` declara `Task<CheckinEmbarque?> GetByParticipanteJogoAsync(Guid participanteId, Guid jogoId)`, `Task<List<CheckinEmbarque>> GetByJogoAsync(Guid jogoId)`, `Task AddAsync(CheckinEmbarque checkin)`, `void Update(CheckinEmbarque checkin)`, `void Remove(CheckinEmbarque checkin)` e `Task SaveChangesAsync()`.
- [ ] `CheckinEmbarqueRepository` em `backend/src/CaronaAlvinegra.Infrastructure/Repositories/CheckinEmbarqueRepository.cs` implementa a interface sobre `ApplicationDbContext.CheckinsEmbarque`, com a mesma forma de `PagamentoRepository`.
- [ ] `CheckinService` em `backend/src/CaronaAlvinegra.Application/Services/CheckinService.cs` recebe no construtor, nesta ordem: `ICheckinEmbarqueRepository checkins`, `IJogoRepository jogos`, `IParticipanteRepository participantes`, `IParticipanteJogoRepository convocacoes`.
- [ ] `ListarAsync(Guid jogoId)`: devolve `null` se `jogos.GetByIdAsync(jogoId)` for `null`; caso contrário devolve `checkins.GetByJogoAsync(jogoId)` ordenado por `ParticipanteId` (`OrderBy(c => c.ParticipanteId)`), mapeado para `CheckinResponse`.
- [ ] `MarcarEmbarqueAsync(Guid jogoId, Guid participanteId)`: devolve `null` se o jogo **ou** o participante não existir; lança `DomainException("Participante não está convocado para este jogo.")` se `convocacoes.ExistsAsync(jogoId, participanteId)` for `false`; se não houver registro cria `new CheckinEmbarque(participanteId, jogoId, DateTime.UtcNow)` e chama `AddAsync`; se houver chama `Embarcar(DateTime.UtcNow)` e `Update`; chama `SaveChangesAsync()` e devolve o `CheckinResponse`.
- [ ] `DesmarcarEmbarqueAsync(Guid jogoId, Guid participanteId)`: devolve `null` se o jogo **ou** o participante não existir; se não houver registro devolve `new CheckinResponse(participanteId, jogoId, false, null)` **sem** gravar; se houver chama `Desembarcar()`, `Update`, `SaveChangesAsync()` e devolve o `CheckinResponse`.
- [ ] `Program.cs` registra `ICheckinEmbarqueRepository → CheckinEmbarqueRepository` e `CheckinService` como `Scoped`.

### FR-003: Contrato HTTP de check-in

- [ ] `CheckinDtos.cs` em `backend/src/CaronaAlvinegra.Application/Dtos/` declara `public record CheckinResponse(Guid ParticipanteId, Guid JogoId, bool Embarcou, DateTime? HorarioCheckin);`.
- [ ] `CheckinsController` em `backend/src/CaronaAlvinegra.Api/Controllers/` tem `[ApiController]`, `[Route("api/jogos/{jogoId}/checkins")]` e `[Authorize]`.
- [ ] `GET /api/jogos/{jogoId}/checkins` → `200` com `List<CheckinResponse>`; `404` quando `ListarAsync` devolve `null`.
- [ ] `POST /api/jogos/{jogoId}/checkins/{participanteId}/embarcar` → `200` com `CheckinResponse`; `404` quando o serviço devolve `null`; `400` com corpo `{ "message": "Participante não está convocado para este jogo." }` quando o participante não está convocado (via `DomainExceptionMiddleware`).
- [ ] `POST /api/jogos/{jogoId}/checkins/{participanteId}/desembarcar` → `200` com `CheckinResponse`; `404` quando o serviço devolve `null`.
- [ ] Chamar `embarcar` duas vezes seguidas para o mesmo par (jogo, participante) devolve `200` nas duas chamadas e mantém o `horarioCheckin` da primeira.

### FR-004: Remoção de convocação limpa o check-in

- [ ] `ConvocacaoService` passa a receber `ICheckinEmbarqueRepository` no construtor, como **último** parâmetro (depois de `IParticipanteJogoRepository`).
- [ ] Em `RemoverAsync(jogoId, participanteId)`, depois de remover a convocação e o pagamento (quando existirem) e antes do `SaveChangesAsync`, remove o `CheckinEmbarque` do par (jogo, participante) quando ele existir.
- [ ] Remover um participante convocado que **não** tem check-in continua funcionando como antes (mesmo retorno, mesmo efeito).

### FR-005: Frontend — tipos, client, ícone, menu e rota

- [ ] `frontend/src/types/index.ts` exporta `export interface Checkin { participanteId: string; jogoId: string; embarcou: boolean; horarioCheckin: string | null; }`.
- [ ] `frontend/src/api/client.ts` exporta `obterCheckins(jogoId: string): Promise<Checkin[]>` (`GET /api/jogos/{jogoId}/checkins`), `embarcar(jogoId: string, participanteId: string): Promise<Checkin>` (`POST .../checkins/{participanteId}/embarcar`) e `desembarcar(jogoId: string, participanteId: string): Promise<Checkin>` (`POST .../checkins/{participanteId}/desembarcar`).
- [ ] `frontend/src/components/Icone.tsx` inclui `'embarque'` em `NomeIcone` e em `CAMINHOS` com o path `M9 11l3 3L22 4M21 12v7a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h11`.
- [ ] `frontend/src/components/Layout.tsx` inclui, como **último** item de `NAVEGACAO`, `{ para: '/dia-do-jogo', label: 'Dia do jogo', icone: 'embarque' }`.
- [ ] `frontend/src/App.tsx` registra, dentro da rota protegida com `Layout`, `<Route path="/dia-do-jogo" element={<DiaDoJogoPage />} />`.

### FR-006: Tela Dia do jogo — seleção de jogo e carregamento

- [ ] `frontend/src/pages/DiaDoJogoPage.tsx` exporta `default function DiaDoJogoPage()` e usa `CabecalhoPagina` com `titulo="Dia do jogo"` e `subtitulo="Marque quem embarcou em cada van."`.
- [ ] No mount, carrega `GET /api/jogos` e preenche o `<select>` de Jogo com a opção vazia `Selecione…` e, para cada jogo, `{competicaoCodigo} — {adversario}` (valor = `id`).
- [ ] Ao selecionar um jogo, carrega em paralelo `obterAlocacao(jogoId)`, `GET /api/participantes` e `obterCheckins(jogoId)`; trocar de jogo zera o estado de alocação e de check-ins do jogo anterior e descarta respostas de carregamentos anteriores.
- [ ] Enquanto a lista de jogos carrega (`carregando === true`), a área de veículos mostra `<p className="carregando">Carregando…</p>`.
- [ ] O botão `Atualizar` (desabilitado sem jogo selecionado, durante o carregamento ou durante um salvamento) repete o carregamento do jogo selecionado; o rótulo é `Atualizar` e vira `Atualizando…` enquanto `carregandoJogo === true`.
- [ ] Com jogo selecionado, exibe uma linha com `{competicaoCodigo} — {adversario}`, `Saída {horarioSaida.slice(0, 5)}` (o `TimeOnly` chega do backend como `HH:mm:ss`, então os 5 primeiros caracteres são `HH:mm`) e `Embarque: {pontoEmbarque}`.
- [ ] Erro de qualquer chamada aparece em `<p className="erro">{apiErrorMessage(error)}</p>` e não apaga o que já estava na tela.
- [ ] Sem jogo selecionado, nenhum cartão de veículo é renderizado: a área de veículos mostra `<p className="vazio">Selecione um jogo para começar.</p>`.

### FR-007: Tela Dia do jogo — cards por veículo com contagem ao vivo

- [ ] Para cada rota presente em `alocacoes`, na ordem `['Quitandinha', 'Bingen']`, renderiza `<article className="cartao">` com `<h2>Rota {rota}</h2>`.
- [ ] Para cada van da alocação (índice `i`), renderiza `<div className="bloco">` com `<h3>Van {i + 1} · {X}/{van.ocupacao} embarcados</h3>`, onde `X` é a quantidade de `van.participanteIds` cujo check-in local tem `embarcou === true`.
- [ ] Para a `spin` da alocação (quando existir), renderiza `<div className="bloco">` com `<h3>Spin · {X}/{spin.ocupacao} embarcados</h3>` com a mesma regra de contagem.
- [ ] Jogo sem nenhuma van e sem spin renderiza `<p className="vazio">Nenhuma van ou spin. Rode a alocação.</p>`.
- [ ] O nome exibido de cada pessoa é o `nome` do `GET /api/participantes`; quando o id não está na lista, exibe `(participante removido)`; o responsável da van (`van.responsavelId`) recebe o sufixo ` (Resp)`.
- [ ] A contagem `X` é derivada do estado local de check-ins: marcar/desmarcar uma pessoa atualiza imediatamente o `X` do veículo dela.

### FR-008: Tela Dia do jogo — marcar e desmarcar embarque

- [ ] Cada pessoa é um `<button type="button">` dentro de `<ul className="embarque-lista">` / `<li>`, com `className` `embarque-pessoa` (ou `embarque-pessoa embarcado` quando embarcada) e `aria-pressed={embarcado}`.
- [ ] Clicar em uma pessoa **não** embarcada chama `embarcar(jogoId, participanteId)`; clicar em uma pessoa embarcada chama `desembarcar(jogoId, participanteId)`.
- [ ] A atualização **não** é otimista: o estado local só muda com a resposta da API (`Checkin` devolvido); em erro, exibe `apiErrorMessage(error)` em `<p className="erro">` e mantém o estado anterior.
- [ ] Enquanto uma chamada está em andamento (`salvandoId !== null`), todos os botões de pessoa, o botão `Atualizar` e o `<select>` de Jogo ficam `disabled`.
- [ ] Respostas de um jogo que não é mais o selecionado são descartadas.
- [ ] Pessoa embarcada mostra em `.embarque-marca` o horário do `horarioCheckin` em `HH:MM` via `new Date(horarioCheckin).toLocaleTimeString('pt-BR', { hour: '2-digit', minute: '2-digit' })`; pessoa não embarcada mostra `Embarcar`.

## Non-Functional Requirements

### NFR-001: Sem novas dependências

- [ ] Nenhuma entrada nova em `dependencies`/`devDependencies` de `frontend/package.json`.
- [ ] Nenhum `PackageReference` novo nos `.csproj` do backend.

### NFR-002: Build e testes

- [ ] `dotnet build backend/CaronaAlvinegra.sln` com 0 erros.
- [ ] `dotnet test backend/tests/CaronaAlvinegra.Domain.Tests` com 0 falhas.
- [ ] `npx tsc --noEmit` em `frontend/` com exit 0.
- [ ] `npm run build` em `frontend/` com exit 0.

### NFR-003: Datas em UTC

- [ ] `HorarioCheckin` é sempre gravado com `DateTime.UtcNow` (Kind `Utc`); não existe `DateTime.Now` no código de check-in (L3, L4).

### NFR-004: Autenticação

- [ ] Os três endpoints novos exigem JWT (`[Authorize]` no `CheckinsController`, além do `RequireAuthorization` global de `Program.cs`).

### NFR-005: UI no design system e usável no celular

- [ ] As classes novas ficam em `frontend/src/index.css` na seção `/* ---------- Dia do jogo ---------- */`, inserida antes de `/* ---------- Responsivo ---------- */`, usando apenas tokens já existentes (`--line`, `--line-strong`, `--surface`, `--raio`, `--realce-hover`, `--success-soft`, `--linha-sucesso`, `--sucesso-texto`, `--ink-muted`).
- [ ] Cada botão de pessoa (`.embarque-pessoa`) tem `min-height` ≥ 44px (alvo de toque no celular).

## Constraints

- DDD tático (ADR-001): a regra de negócio fica na entidade/serviço; o controller só traduz HTTP; a Application não referencia EF Core.
- JWT (ADR-004) em todas as rotas novas.
- JSON em camelCase e enums como string (configuração já existente em `Program.cs`).
- Migração única e aditiva (cria tabela nova; não altera tabelas existentes).
- Espelhar os padrões existentes: `Pagamento`/`PagamentoService`/`PagamentosController` (Spec 60), `JogoVansPage` (Spec 140) e tokens do Spec 150.
- Comandos `dotnet` no Windows com o workaround do L1 (variáveis de diretório + `MSBUILDDISABLENODEREUSE=1`).

## Edge Cases & Error States

- Jogo inexistente nos três endpoints → `404`.
- Participante inexistente em `embarcar`/`desembarcar` → `404`.
- Participante não convocado em `embarcar` → `400` `{"message":"Participante não está convocado para este jogo."}`.
- `embarcar` repetido → idempotente, mantém o `horarioCheckin` original (requisito para a fila offline da 212).
- `desembarcar` sem registro → `200` com `{ embarcou: false, horarioCheckin: null }`; nada é gravado.
- Remover convocação de quem tem check-in → o check-in é removido junto.
- Jogo sem van/spin → `<p className="vazio">Nenhuma van ou spin. Rode a alocação.</p>`.
- Participante da alocação ausente do `GET /api/participantes` → `(participante removido)`.
- Resposta atrasada após troca de jogo → descartada (não contamina o novo jogo).
- API fora do ar ao marcar → `<p className="erro">` com `apiErrorMessage` e estado anterior preservado.
- Duplo toque rápido → botões já desabilitados enquanto `salvandoId !== null`.

## Dependencies

- Spec 10 (fundacao-backend) / Spec 20 (modelo-dominio) — EF Core, migrations, padrão de repositório.
- Spec 30 (autenticacao) — JWT/`[Authorize]`.
- Spec 60 (marcacao-pagamento) — padrão de entidade e endpoints por (jogo, participante).
- Spec 120 (alocacao-manual) / Spec 160 (alocacao-manual-outra-rota) — `GET /api/jogos/{id}/alocacao` com vans e spin.
- Spec 140 (convocacao-jogo) — `ParticipanteJogo`/`IParticipanteJogoRepository` e o padrão de renderização de `JogoVansPage`.
- Spec 150 (design-system-ui) — tokens de CSS.
- Spec 190 (chat-biriba) — `Layout.tsx`/nav existentes.
- Sucessora: Spec 212 (pwa-offline) depende desta.

## Out of Scope

- PWA offline (Spec 212): manifest, service worker, cache do app shell, fila local e sincronização.
- Terceiro estado (faltou/não apareceu) — o check-in é binário.
- Check-in de participantes não alocados (escalados/pendentes).
- Auto-atendimento do torcedor (QR, link, app nativo).
- Fechamento do jogo, relatório de embarque, CSV.
- Push, lembretes ou avisos automáticos.
- Alterar a alocação (mover pessoas entre vans) a partir da tela Dia do jogo.
- Auditoria/histórico de quem marcou ou desmarcou.
