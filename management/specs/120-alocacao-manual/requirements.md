---
name: alocacao-manual
status: created
references: V8
---

# Spec 120: Alocação manual e participante com rota — Requirements

## Value Delivery

> **V8: Alocação visível e ajustável**
>
> Tela de alocação mostra **pessoas** (não só grupos), por rota, com diagnóstico de viabilidade
> (`12 confirmados → van possível`; `7 confirmados → faltam 5 para van e não cabe na spin`), e permite
> ao Jones criar/remover vans e spins, mover grupos ou pessoas e forçar van abaixo de 12.
> O cadastro deixa de exigir grupo: o participante tem **rota própria**, e o grupo (quando existe)
> mantém a sua, com validação de igualdade.

**Problema que resolve:** com 15 pagantes, a lista oficial saía com 3 nomes. O Jones não tinha como
saber que 12 pessoas ficaram fora, nem como corrigir sem editar o banco. E para cadastrar uma pessoa
sozinha era obrigatório inventar um grupo-balcão, que bloqueia pagantes quando um membro não paga.

**Resultado verificável:** abrir `/alocacao`, escolher o jogo e ver, por rota, as vans e a spin com os
nomes das pessoas, o total de confirmados, quantos faltam para abrir van, quem está pendente de
pagamento e quem não foi alocado; mover uma pessoa para uma van; criar uma van com 7 pessoas; recarregar
a página e o estado persistir.

## Supersessions (specs concluídos são imutáveis; esta é a fonte vigente)

| Spec | Regra substituída |
|---|---|
| 20 | `Participante.GrupoId` obrigatório e ausência de `Participante.Rota` |
| 40 | Cadastro de participante exige grupo |
| 70 | Persistência da alocação por `GrupoIds`; `GruposEscalados`/`GruposPendentes` passam a ser de participantes |
| 80 | Lista oficial resolve nomes por grupo; passa a resolver por participante |
| 90 | `AlocacaoPage` mostra nomes de grupo; passa a mostrar pessoas e permitir edição |

## Functional Requirements

### FR-001: Participante com rota própria e grupo opcional

**What:** `Participante` passa a ter `Rota` (obrigatória) e `GrupoId` **opcional**.

**Acceptance Criteria:**

- [ ] `Participante` expõe `Rota Rota { get; }` e `Guid? GrupoId { get; }`.
- [ ] `ParticipanteCreateRequest` e `ParticipanteUpdateRequest` são `(string Nome, string WhatsApp, Rota Rota, Guid? GrupoId)`.
- [ ] `ParticipanteResponse` é `(Guid Id, string Nome, string WhatsApp, Rota Rota, Guid? GrupoId)`.
- [ ] Requisição com `grupoId` ausente ou `null` cria participante sem grupo, sem erro.
- [ ] Requisição sem `rota` (ou com valor fora de `Quitandinha`/`Bingen`) retorna HTTP 400.
- [ ] `GET /api/participantes` retorna `rota` em todos os itens.
- [ ] Teste de domínio cobre: nome/WhatsApp obrigatórios (comportamento existente) e rota obrigatória.

### FR-002: Rota do participante coerente com a rota do grupo

**What:** Quando o participante pertence a um grupo, `Participante.Rota` deve ser igual a `Grupo.Rota`.

**Acceptance Criteria:**

- [ ] Criar/atualizar participante com `grupoId` cujo grupo não existe retorna 400 `Grupo não encontrado.`
- [ ] Criar/atualizar participante com `rota` diferente da rota do grupo retorna 400
      `Rota do participante deve ser a mesma do grupo.`
- [ ] A validação ocorre em `ParticipanteService` **antes** de persistir (nada é gravado em caso de erro).
- [ ] Trocar o participante de grupo para um grupo de rota diferente, mantendo a rota antiga, retorna 400.
- [ ] Grupo com 15 participantes rejeita o 16º (regra existente preservada); participante sem grupo não sofre esse limite.
- [ ] `Grupo.AdicionarParticipante` também lança `DomainException` quando a rota diverge (defesa em profundidade).
- [ ] Teste de domínio cobre `Grupo.AdicionarParticipante` com rota divergente.

### FR-003: Alocação persistida por participante

**What:** `VanAlocada` e `SpinAlocado` passam a persistir `ParticipanteIds` (lista de `Guid`) em vez de `GrupoIds`.

**Acceptance Criteria:**

- [ ] `VanAlocada` expõe `IReadOnlyList<Guid> ParticipanteIds` e `int Ocupacao`, sendo
      `Ocupacao == ParticipanteIds.Count` (derivada, sem coluna própria).
- [ ] `SpinAlocado` expõe `IReadOnlyList<Guid> ParticipanteIds` e `int Ocupacao` (derivada).
- [ ] `VanAlocadaResponse` é `(Guid Id, string Motorista, Guid ResponsavelId, List<Guid> ParticipanteIds, int Ocupacao)`.
- [ ] `SpinAlocadoResponse` é `(Guid Id, List<Guid> ParticipanteIds, int Ocupacao)`.
- [ ] Nenhuma resposta de alocação expõe `grupoIds`.
- [ ] As configurações EF mapeiam `ParticipanteIds` como `text` JSON, mesmo padrão do `GrupoIds` anterior
      (`ValueComparer` incluso), e colunas `GrupoIds`/`Ocupacao` deixam de existir em `VansAlocadas` e `SpinsAlocados`.
- [ ] Teste de domínio cobre `Ocupacao` derivada e rejeição de lista com mais de `Van.Capacidade`/`Spin.Capacidade`.

### FR-004: Unidade de alocação (grupo indivisível ou participante solo)

**What:** O algoritmo passa a receber **unidades**: um grupo (todos os seus participantes, indivisível) ou
um participante sem grupo (unidade de 1).

**Acceptance Criteria:**

- [ ] Existe `UnidadeAlocacao(Guid? GrupoId, IReadOnlyList<Guid> ParticipanteIds, Rota Rota)` no domínio.
- [ ] `Alocador.Alocar(Guid jogoId, Rota rota, IReadOnlyList<UnidadeAlocacao> unidades, IReadOnlyList<Guid> participantesListaEspera)`.
- [ ] Participante sem grupo entra como unidade de 1 na rota dele e é alocado normalmente (van, spin ou escalado).
- [ ] Unidade confirmada = todos os `ParticipanteIds` pagos; unidade pendente = ao menos um não pago.
- [ ] Grupos com zero participantes não geram unidade e são ignorados.
- [ ] As regras de van (capacidade 15, mínimo 12), spin (6) e promoção (`spin + lista de espera ≥ 12`) mantêm o comportamento do Spec 70; a única mudança é a granularidade por participante.
- [ ] Promoção passa a incluir na van os participantes da lista de espera (antes só contava o tamanho).
- [ ] `Alocacao` expõe `ParticipantesEscalados` (substitui `GruposEscalados`) e a resposta expõe `participantesEscalados` e `participantesPendentes` (IDs).
- [ ] Testes de domínio cobrem: grupo de 8 não é dividido; 6 solos viram spin; 7 solos escalam todos; grupo de 3 + 9 solos = 12 confirmados em uma van.

### FR-005: Resumo de viabilidade por rota

**What:** Endpoint `GET /api/jogos/{jogoId}/alocacao/resumo` informa, por rota, se a van é possível e quanto falta.

**Acceptance Criteria:**

- [ ] Resposta é uma lista de `RotaResumoResponse(Rota Rota, int Confirmados, int Pendentes, int CapacidadeVan, int OcupacaoMinimaVan, int CapacidadeSpin, bool VanPossivel, int FaltamParaVan, string Mensagem)`.
- [ ] `Confirmados` = soma dos participantes das unidades confirmadas da rota; `Pendentes` = soma dos participantes das unidades pendentes.
- [ ] `VanPossivel` = `Confirmados >= OcupacaoMinimaVan` (12).
- [ ] `FaltamParaVan` = `max(0, 12 - Confirmados)`.
- [ ] `Mensagem` é determinística e uma das quatro formas:
      `Sem confirmados nesta rota.` (0) ·
      `{n} confirmados: cabe na spin (6 lugares).` (1–6) ·
      `{n} confirmados: faltam {12-n} para abrir van e não cabe na spin (6).` (7–11) ·
      `{n} confirmados: van possível.` (≥12)
- [ ] Rota sem nenhum participante (confirmado ou pendente) **não** aparece na lista.
- [ ] Jogo inexistente retorna 404.
- [ ] Teste de unidade cobre as 4 faixas de mensagem.

### FR-006: Tela de alocação com nomes e viabilidade

**What:** `AlocacaoPage` mostra pessoas, não grupos.

**Acceptance Criteria:**

- [ ] Para cada rota com alocação ou resumo, exibe um cartão com a `Mensagem` do resumo e
      `Confirmados`/`Pendentes`/`Faltam para van`.
- [ ] Vans, spin e o bloco `Não alocados` são renderizados **lado a lado** em um grid responsivo
      (`repeat(auto-fit, minmax(230px, 1fr))`), empilhando no celular.
- [ ] Cada van exibe `Van N · {ocupacao}/15` e a lista de ocupantes (sem numeração; a ordem reflete
      `ParticipanteIds`), com sufixo `Resp` no responsável.
- [ ] A spin exibe `Spin · {ocupacao}/6` e a lista de nomes.
- [ ] Existe um bloco `Não alocados` por rota com: pendentes de pagamento (nome + `sem pagamento`) e
      confirmados fora de van/spin (nome + `escalado`).
- [ ] Se a rota não tem van e não tem spin, a tela diz explicitamente
      `Nenhuma van ou spin nesta rota` em vez de omitir a rota.
- [ ] Nenhum nome de grupo aparece como identificador de ocupante; grupo pode aparecer como etiqueta
      secundária do nome (ex.: `Ana (Família Silva)`).
- [ ] Chamadas usam `GET /api/jogos/{id}/alocacao`, `GET /api/jogos/{id}/alocacao/resumo`,
      `GET /api/participantes` e `GET /api/grupos` em paralelo (`Promise.all`).

### FR-007: Criar e remover van manualmente

**What:** `POST /api/jogos/{jogoId}/alocacao/vans` cria van vazia; `DELETE /api/jogos/{jogoId}/alocacao/vans/{vanId}` remove.

**Acceptance Criteria:**

- [ ] `POST` recebe `{ "rota": "Quitandinha" | "Bingen" }` e retorna 201 com `VanAlocadaResponse` (ocupação 0).
- [ ] Criar van **força** qualquer ocupação: não valida o mínimo de 12 (decisão de produto).
- [ ] Se não existir `Alocacao` para a rota no jogo, o `POST` cria a `Alocacao` e a van.
- [ ] `DELETE` retorna 204 e os participantes da van voltam a "não alocados" (nenhum participante é excluído).
- [ ] `DELETE` de van inexistente retorna 404.
- [ ] Após remover a última van e a spin de uma rota, a `Alocacao` da rota continua existindo (não é removida).
- [ ] Frontend: botão `Nova van` (com seletor de rota) e botão `Remover` por van, com confirmação.

### FR-008: Criar e remover spin manualmente

**What:** `POST /api/jogos/{jogoId}/alocacao/spins` cria spin; `DELETE /api/jogos/{jogoId}/alocacao/spins/{spinId}` remove.

**Acceptance Criteria:**

- [ ] `POST` recebe `{ "rota": ... }` e retorna 201 com `SpinAlocadoResponse` (ocupação 0).
- [ ] Só existe **uma** spin por rota/jogo: segundo `POST` retorna 400 `Já existe uma spin nesta rota.`
- [ ] `DELETE` retorna 204 e libera os participantes para "não alocados".
- [ ] `DELETE` de spin inexistente retorna 404.
- [ ] Frontend: botão `Nova spin` e `Remover spin`, com confirmação.

### FR-009: Mover participantes (van, spin ou fora)

**What:** `POST /api/jogos/{jogoId}/alocacao/mover` move participantes entre vans, spin ou "fora".

**Acceptance Criteria:**

- [ ] Corpo: `{ "participanteIds": [...], "destino": "van" | "spin" | "fora", "destinoId": "<guid|null>" }`.
- [ ] `destino` `van`/`spin` exige `destinoId` válido; `fora` exige `destinoId` ausente ou `null`.
- [ ] Antes de inserir, os participantes são removidos de qualquer van/spin do **mesmo jogo** (movimentação atômica).
- [ ] Mover para van respeita `Van.Capacidade` (15); excedente retorna 400 `Van lotada: capacidade 15.`
- [ ] Mover para spin respeita `Spin.Capacidade` (6); excedente retorna 400 `Spin lotada: capacidade 6.`
- [ ] ~~Mover participante cuja `Rota` difere do destino retorna 400 `Participante de outra rota.`~~
      *(Substituído pelo Spec 160: van/spin aceitam pessoa de outra rota no ajuste manual.)*
- [ ] Mover para `fora` adiciona os IDs a `ParticipantesEscalados`; mover para van/spin remove os IDs de `ParticipantesEscalados`.
- [ ] Se `ResponsavelId` da van de origem for um participante movido, ela passa a `Guid.Empty` (sem responsável).
- [ ] A resposta é a lista completa `AlocacaoResponse[]` do jogo (mesmo contrato do `GET`).
- [ ] Mover grupo inteiro é feito pelo frontend enviando todos os `participanteIds` do grupo num único POST.
- [ ] Testes de unidade cobrem: mover para van lotada, rota divergente, mover para fora e limpar responsável.
- [ ] **Arrastar e soltar:** cada ocupante (van, spin ou `escalado`) é arrastável para qualquer van, spin
      ou para `Não alocados` da **mesma rota**, usando `@dnd-kit/core` com `PointerSensor`
      (`activationConstraint.distance = 6`, funciona em toque e mouse) e `KeyboardSensor`.
- [ ] O drop é **bloqueado no cliente, sem requisição**, quando o destino está lotado
      (`Van lotada: capacidade 15.` / `Spin lotada: capacidade 6.`) ou é de outra rota
      (`Participante de outra rota.`); a mensagem aparece no aviso de erro da página.
- [ ] Feedback visual durante o arrasto: destino válido com borda verde, inválido com borda vermelha,
      origem neutra; pessoa arrastada fica semitransparente.
- [ ] Pendentes de pagamento **não** são arrastáveis.
- [ ] O backend continua validando capacidade e rota (defesa em profundidade); o bloqueio no cliente é UX,
      não a única barreira.
- [ ] Mover grupo inteiro permanece no seletor `Mover grupo inteiro…` (grupo não é arrastável).

### FR-010: Recalcular descarta ajustes manuais (com confirmação)

**What:** `POST /api/jogos/{jogoId}/alocar` continua sendo a única operação que recalcula tudo.

**Acceptance Criteria:**

- [ ] `AlocarJogoAsync` apaga as alocações do jogo (`RemoveByJogoAsync`) e recria do zero — comportamento existente preservado.
- [ ] O frontend pede confirmação (`window.confirm`) antes de chamar `alocar` quando existe van ou spin manual:
      texto `Isso recalcula a alocação e descarta os ajustes manuais. Continuar?`.
- [ ] Cancelar a confirmação não faz requisição.
- [ ] Após alocar, o resumo é recarregado junto com a alocação.

### FR-011: Lista oficial por participante

**What:** `ListaOficialService` resolve nomes diretamente dos `ParticipanteIds` das vans/spin.

**Acceptance Criteria:**

- [ ] Nenhuma dependência de `IGrupoRepository` permanece em `ListaOficialService`.
- [ ] Vans e spin imprimem os nomes na ordem de `ParticipanteIds`.
- [ ] Participante com `ResponsavelId` aparece primeiro com sufixo `( Resp)`.
- [ ] Limite de impressão continua `Van.Capacidade` / `Spin.Capacidade`.
- [ ] `if (blocos.Count == 1) throw DomainException("Nenhum participante alocado para gerar a lista.")` mantido.
- [ ] Testes existentes de lista são atualizados para o novo contrato e continuam passando.

### FR-012: Tela de participantes com rota e grupo opcional

**What:** `ParticipantesPage` permite escolher a rota e deixar o grupo em branco.

**Acceptance Criteria:**

- [ ] O formulário tem `Rota` (select obrigatório, `Quitandinha`/`Bingen`) e `Grupo` (select opcional com opção `Sem grupo`).
- [ ] O select de grupo é preenchido apenas com grupos da rota escolhida.
- [ ] Ao trocar a rota com um grupo selecionado, se o grupo não for da nova rota, o campo de grupo é limpo.
- [ ] A tabela exibe as colunas `Nome`, `WhatsApp`, `Rota`, `Grupo` (`—` quando não houver) e `Ações`.
- [ ] Editar um participante carrega a rota e o grupo corretamente.
- [ ] Payload enviado é `{ nome, whatsApp, rota, grupoId: string | null }`.

## Non-Functional Requirements

### NFR-001: Migração preserva dados de negócio

**Acceptance Criteria:**

- [ ] A migração preserva `Participantes` (todos os registros), `Grupos`, `Jogos`, `Pagamentos` e usuários do Identity.
- [ ] `Participantes.Rota` é preenchida a partir da rota do grupo de cada participante antes de virar `NOT NULL`.
- [ ] `Participantes.GrupoId` passa a aceitar `NULL`; a FK `Restrict` com `Grupos` é mantida.
- [ ] Alocações são apagadas na migração (`DELETE FROM "Alocacoes"`), pois são derivadas e o Spec 120 muda a granularidade; o Jones roda `Alocar` novamente. Decisão registrada no `design.md`.
- [ ] `dotnet ef migrations add` gera uma única migration e `dotnet ef database update` aplica sem erro em banco com dados.

### NFR-002: Determinismo e consistência

**Acceptance Criteria:**

- [ ] A alocação automática é determinística para o mesmo conjunto de dados (ordenação por tamanho decrescente e depois por `GrupoId`/`ParticipanteId`).
- [ ] Invariante: cada `ParticipanteId` aparece no máximo uma vez por jogo, somando `VansAlocadas.ParticipanteIds` e `SpinsAlocados.ParticipanteIds`.
- [ ] `Ocupacao` nunca diverge de `ParticipanteIds.Count` (é derivada).

### NFR-003: Cobertura de testes

**Acceptance Criteria:**

- [ ] `dotnet test backend/CaronaAlvinegra.sln` passa com zero falhas.
- [ ] Existem testes novos para: rota obrigatória, grupo opcional, validação de rota participante/grupo, unidade de 1, escalação, spin parcial de solos, resumo de viabilidade (4 faixas), mover (lotada, outra rota, fora, limpar responsável).
- [ ] `frontend` compila com `npm run build` (inclui `tsc --noEmit`).

## Edge Cases & Error States

- **Participante sem grupo e sem pagamento:** aparece em "Não alocados" como pendente, com o nome.
- **Grupo cujo dono da van (responsável) é movido:** van fica sem responsável; UI mostra `— sem responsável —`.
- **Van manual com 0 pessoas:** permitida; aparece como `Van N · 0/15` e não entra na lista oficial (`MontarBlocoVan` retorna `null` quando não há participantes).
- **Spin manual com 0 pessoas:** permitida; não entra na lista oficial.
- **Mover todos os participantes de uma van para fora:** van permanece existindo com 0/15.
- **Rota só com pendentes:** aparece no resumo com `Confirmados = 0` e mensagem `Sem confirmados nesta rota.`
- **Participante em grupo de rota X tentando ser movido para van da rota Y:** 400
  *(substituído pelo Spec 160: passa a ser permitido na van/spin; só "Não alocados" continua preso à rota da pessoa)*.
- **Alocar com jogo inexistente:** 404 (comportamento existente).
- **Duas abas abertas:** a última escrita vence; a tela recarrega a alocação após cada mutação.

## Dependencies

- **Spec 20 (modelo-dominio)** — entidades `Participante`, `Grupo`, `Alocacao`, `VanAlocada`, `SpinAlocado`.
- **Spec 40 (crud-participantes-grupos)** — `ParticipanteService`, `ParticipantesController`, `ParticipantesPage`.
- **Spec 70 (algoritmo-alocacao)** — `Alocador`, `AlocacaoService`, `AlocacoesController`.
- **Spec 80 (lista-oficial)** — `ListaOficialService`.
- **Spec 90 (frontend-react)** — `AlocacaoPage`, `types/index.ts`, `client.ts`.
- **Spec 110 (atribuicao-responsavel-van)** — `DefinirResponsavelVanAsync` deve continuar funcionando com `ParticipanteIds`.
- **Spec 100 (deploy)** — a nova migration roda no startup do backend (bloco de `Migrate()`); nenhuma alteração de deploy.

## Out of Scope

- Mudar a regra 7–11 (spin parcial). Mantida a regra do Spec 70: sobra de 7 a 11 escala tudo. O ajuste fino é feito manualmente na tela.
- Arrastar **grupos inteiros**: o arrasto é por pessoa (FR-009); grupo inteiro usa o seletor `Mover grupo inteiro…`.
- Histórico/auditoria de alterações manuais (quem moveu o quê).
- Cancelamento de participante, reembolso e Pix.
- Alterar a ordem de impressão da lista oficial além do responsável primeiro.
