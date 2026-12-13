# Spec 120: Alocação manual e participante com rota — Design

## Design Approach

Duas mudanças estruturais, uma tela:

1. **Participante deixa de ser filho obrigatório de grupo.** Ganha `Rota` própria; `GrupoId` vira opcional.
   O grupo mantém sua `Rota` e a igualdade é validada. Isso elimina os grupos-balcão.
2. **A alocação passa a ser persistida por participante** (`ParticipanteIds`) em vez de grupo. Grupo deixa de
   ser a unidade de armazenamento e vira apenas **restrição de empacotamento** no algoritmo (indivisibilidade).
   Sem isso não existe "mover uma pessoa" nem "mostrar nomes".
3. **Tela de alocação orientada a pessoas**, com viabilidade por rota e mutações manuais atômicas.

Todas as decisões abaixo estão fechadas: nada fica para o momento da implementação.

## Architecture Decisions

- **`ParticipanteIds` como fonte da verdade** na alocação; `Ocupacao` é derivada (`Count`), nunca persistida.
  Elimina a possibilidade de divergência entre contagem e conteúdo.
- **`UnidadeAlocacao`** no domínio: grupo inteiro ou participante solo (tamanho 1). O `Alocador` continua
  determinístico e recebe unidades, não grupos.
- **Um único endpoint de movimentação** (`/alocacao/mover`) cobre mover grupo inteiro e pessoa individual:
  o frontend envia a lista de IDs. Menos superfície de API que um endpoint por origem/destino.
- **Mutação atômica:** mover remove os IDs de todas as vans/spin do jogo e insere no destino, numa única
  `SaveChangesAsync`. Não existe estado intermediário visível.
- **Regra 7–11 preservada** (escalar tudo). O ajuste fino é manual, conforme decisão de produto.
- **Alocações apagadas na migração.** São derivadas do algoritmo; a mudança de granularidade torna o
  backfill arriscado e sem valor. O Jones roda `Alocar` novamente. Registrado em NFR-001.
- **`Alocar` é a única operação destrutiva** e o frontend confirma antes.

## Component / Module Breakdown

### Domínio: `Participante`

**File:** `backend/src/CaronaAlvinegra.Domain/Entities/Participante.cs`

```csharp
public class Participante
{
    public Guid Id { get; private set; }
    public string Nome { get; private set; }
    public string WhatsApp { get; private set; }
    public Rota Rota { get; private set; }
    public Guid? GrupoId { get; private set; }

    public Participante(string nome, string whatsApp, Rota rota, Guid? grupoId = null);
    public void Atualizar(string nome, string whatsApp, Rota rota, Guid? grupoId);
    // ValidarNome / ValidarWhatsApp permanecem privados e inalterados
}
```

**Internal Logic:** `Rota` é atribuída direto (enum; valor inválido já falha na desserialização do JSON
com `JsonStringEnumConverter`). `GrupoId` aceita `null`. A coerência com o grupo é validada na camada
Application (precisa carregar o grupo) e reforçada em `Grupo.AdicionarParticipante`.

### Domínio: `Grupo`

**File:** `backend/src/CaronaAlvinegra.Domain/Entities/Grupo.cs`

```csharp
public void AdicionarParticipante(Participante participante)
{
    if (_participantes.Count >= CapacidadeMaxima)
        throw new DomainException($"Grupo já atingiu a capacidade máxima de {CapacidadeMaxima} participantes.");

    if (participante.Rota != Rota)
        throw new DomainException("Rota do participante deve ser a mesma do grupo.");

    _participantes.Add(participante);
}
```

`Atualizar(nome, rota)` passa a rejeitar mudança de rota quando existe participante de rota diferente da nova:

```csharp
if (_participantes.Any(p => p.Rota != rota))
    throw new DomainException("Não é possível mudar a rota: há participantes com rota diferente.");
```

### Domínio: `UnidadeAlocacao`

**File:** `backend/src/CaronaAlvinegra.Domain/Services/UnidadeAlocacao.cs` (novo)

```csharp
public sealed record UnidadeAlocacao(Guid? GrupoId, IReadOnlyList<Guid> ParticipanteIds, Rota Rota)
{
    public int Tamanho => ParticipanteIds.Count;
    public Guid ChaveOrdenacao => GrupoId ?? ParticipanteIds[0];
}
```

### Domínio: `Alocador`

**File:** `backend/src/CaronaAlvinegra.Domain/Services/Alocador.cs`

```csharp
public Alocacao Alocar(
    Guid jogoId,
    Rota rota,
    IReadOnlyList<UnidadeAlocacao> unidades,
    IReadOnlyList<Guid> participantesListaEspera);
```

**Algorithm (determinístico):**

```
1. ordenadas = unidades.Where(u => u.Tamanho > 0)
                       .OrderByDescending(u => u.Tamanho)
                       .ThenBy(u => u.ChaveOrdenacao)
2. first-fit: para cada unidade, procura a primeira van com (Ocupacao + Tamanho) <= 15;
   se não houver, abre uma van nova (lista vazia) e usa ela.
3. para cada van montada:
     se soma dos tamanhos >= 12  -> alocacao.AdicionarVan(participantes concatenados)
     senão                        -> sobra.AddRange(unidade.ParticipanteIds)
4. se sobra.Count > 0 e sobra.Count <= 6  -> spin = new SpinAlocado(sobra)
   se sobra.Count >= 7                   -> alocacao.Escalar(sobra)
5. se spin != null e (spin.Ocupacao + participantesListaEspera.Count) >= 12:
        van = new VanAlocada("", Guid.Empty, spin.ParticipanteIds + participantesListaEspera)
        alocacao.AdicionarVan(van)
   senão se spin != null:
        alocacao.DefinirSpin(spin)
6. retorna alocacao
```

`Thread`-free, sem I/O, sem aleatoriedade.

### Domínio: `VanAlocada`

**File:** `backend/src/CaronaAlvinegra.Domain/Entities/VanAlocada.cs`

```csharp
public class VanAlocada
{
    public Guid Id { get; private set; }
    public string Motorista { get; private set; }
    public Guid ResponsavelId { get; private set; }
    public IReadOnlyList<Guid> ParticipanteIds { get; private set; }
    public int Ocupacao => ParticipanteIds.Count;

    public VanAlocada(string motorista, Guid responsavelId, IReadOnlyList<Guid> participanteIds);
    public void DefinirParticipantes(IReadOnlyList<Guid> participanteIds);
    public void AdicionarParticipantes(IEnumerable<Guid> participanteIds);
    public void RemoverParticipantes(IEnumerable<Guid> participanteIds);
    public void DefinirResponsavel(string motorista, Guid responsavelId); // comportamento existente
}
```

**Regras:** toda mutação valida `ParticipanteIds.Count <= Van.Capacidade` (15) e lança
`Van lotada: capacidade 15.`; A nova lista é reatribuída **preservando a ordem recebida** e removendo duplicatas
(`Distinct()`). `RemoverParticipantes` zera `ResponsavelId` se o responsável estiver entre os removidos.

### Domínio: `SpinAlocado`

**File:** `backend/src/CaronaAlvinegra.Domain/Entities/SpinAlocado.cs`

```csharp
public class SpinAlocado
{
    public Guid Id { get; private set; }
    public IReadOnlyList<Guid> ParticipanteIds { get; private set; }
    public int Ocupacao => ParticipanteIds.Count;

    public SpinAlocado(IReadOnlyList<Guid> participanteIds);
    public void AdicionarParticipantes(IEnumerable<Guid> participanteIds);
    public void RemoverParticipantes(IEnumerable<Guid> participanteIds);
}
```

**Regras:** capacidade `Spin.Capacidade` (6); excedente lança `Spin lotada: capacidade 6.`

### Domínio: `Alocacao`

**File:** `backend/src/CaronaAlvinegra.Domain/Entities/Alocacao.cs`

```csharp
public IReadOnlyList<Guid> ParticipantesEscalados { get; }   // substitui GruposEscalados

public void AdicionarVan(VanAlocada van);
public void RemoverVan(Guid vanId);
public void DefinirSpin(SpinAlocado spin);
public void RemoverSpin();
public void Escalar(IEnumerable<Guid> participanteIds);            // Distinct
public void RemoverEscalado(IEnumerable<Guid> participanteIds);
public VanAlocada? ObterVan(Guid vanId);
public void RemoverParticipantes(IEnumerable<Guid> participanteIds); // de todas as vans e da spin
```

### Application: DTOs

**File:** `backend/src/CaronaAlvinegra.Application/Dtos/AlocacaoDtos.cs`

```csharp
public record VanAlocadaResponse(Guid Id, string Motorista, Guid ResponsavelId, List<Guid> ParticipanteIds, int Ocupacao);
public record SpinAlocadoResponse(Guid Id, List<Guid> ParticipanteIds, int Ocupacao);
public record AlocacaoResponse(Guid Id, Guid JogoId, Rota Rota, List<VanAlocadaResponse> Vans,
    SpinAlocadoResponse? Spin, List<Guid> ParticipantesEscalados, List<Guid> ParticipantesPendentes);

public record RotaResumoResponse(Rota Rota, int Confirmados, int Pendentes, int CapacidadeVan,
    int OcupacaoMinimaVan, int CapacidadeSpin, bool VanPossivel, int FaltamParaVan, string Mensagem);

public enum DestinoAlocacao { Van, Spin, Fora }

public record MoverParticipantesRequest(List<Guid> ParticipanteIds, DestinoAlocacao Destino, Guid? DestinoId);
public record CriarVanRequest(Rota Rota);
public record CriarSpinRequest(Rota Rota);
```

**File:** `backend/src/CaronaAlvinegra.Application/Dtos/ParticipanteDtos.cs`

```csharp
public record ParticipanteCreateRequest(string Nome, string WhatsApp, Rota Rota, Guid? GrupoId);
public record ParticipanteUpdateRequest(string Nome, string WhatsApp, Rota Rota, Guid? GrupoId);
public record ParticipanteResponse(Guid Id, string Nome, string WhatsApp, Rota Rota, Guid? GrupoId);
```

### Application: `ParticipanteService`

**Regra de validação (método privado, usado em Criar e Atualizar):**

```
ValidarGrupoAsync(Rota rota, Guid? grupoId):
    se grupoId == null -> retorna
    grupo = _grupos.GetByIdAsync(grupoId)
    se grupo == null -> DomainException("Grupo não encontrado.")
    se grupo.Rota != rota -> DomainException("Rota do participante deve ser a mesma do grupo.")
    se contagemAtual >= 15 -> DomainException("Grupo já atingiu a capacidade máxima de 15 participantes.")
```

`AtualizarAsync` recalcula a contagem **excluindo o próprio participante** quando ele já está no mesmo grupo
(evita falso "capacidade máxima" ao salvar sem trocar de grupo).

### Application: `AlocacaoService`

**Dependências:** `IGrupoRepository`, `IParticipanteRepository`, `IPagamentoRepository`, `IJogoRepository`,
`IAlocacaoRepository`, `IListaEsperaRepository`, `Alocador`.

```csharp
Task<List<AlocacaoResponse>?> AlocarJogoAsync(Guid jogoId);
Task<List<AlocacaoResponse>?> ObterAsync(Guid jogoId);
Task<List<RotaResumoResponse>?> ObterResumoAsync(Guid jogoId);
Task<VanAlocadaResponse?> CriarVanAsync(Guid jogoId, Rota rota);
Task<bool?> RemoverVanAsync(Guid jogoId, Guid vanId);
Task<SpinAlocadoResponse?> CriarSpinAsync(Guid jogoId, Rota rota);
Task<bool?> RemoverSpinAsync(Guid jogoId, Guid spinId);
Task<List<AlocacaoResponse>?> MoverAsync(Guid jogoId, MoverParticipantesRequest request);
Task<VanAlocadaResponse?> DefinirResponsavelVanAsync(Guid jogoId, Guid vanId, string motorista, Guid responsavelId);
```

**`ConstruirUnidades(grupos, participantes)`:**

```
unidades = grupos.Where(g => g.Participantes.Count > 0)
                 .Select(g => new UnidadeAlocacao(g.Id, g.Participantes.Select(p => p.Id).ToList(), g.Rota))
unidades += participantes.Where(p => p.GrupoId == null)
                         .Select(p => new UnidadeAlocacao(null, new[] { p.Id }, p.Rota))
```

**`Classificar`:** unidade é confirmada se **todos** os `ParticipanteIds` estão em `pagantes`; senão pendente.
Pendentes expostos como **IDs de participantes** (`ParticipanteIds` das unidades pendentes).

**`ObterResumoAsync`:**

```
jogo = _jogos.GetByIdAsync(jogoId); se null -> null
pagantes = pagamentos pagos do jogo
unidades = ConstruirUnidades(grupos, participantes)
agrupar por Rota, apenas rotas com unidades
para cada rota:
    confirmados = soma de unidade.Tamanho onde todos pagos
    pendentes   = soma de unidade.Tamanho onde ao menos um não pago
    vanPossivel = confirmados >= 12
    faltam      = Math.Max(0, 12 - confirmados)
    mensagem    = conforme tabela abaixo
ordenar por Rota
```

| Confirmados | Mensagem |
|---|---|
| 0 | `Sem confirmados nesta rota.` |
| 1–6 | `{n} confirmados: cabe na spin (6 lugares).` |
| 7–11 | `{n} confirmados: faltam {12-n} para abrir van e não cabe na spin (6).` |
| ≥12 | `{n} confirmados: van possível.` |

**`CriarVanAsync`:** carrega alocações do jogo; se não existir `Alocacao` da rota, cria e `AddAsync`;
cria `new VanAlocada("", Guid.Empty, Array.Empty<Guid>())`, adiciona, `SaveChangesAsync`, retorna response.
Não valida mínimo de 12.

**`CriarSpinAsync`:** exige `Alocacao` da rota (cria se não existir); se já existe spin → 400
`Já existe uma spin nesta rota.`; senão cria spin vazio.

**`RemoverVanAsync` / `RemoverSpinAsync`:** `null` quando o jogo não existe (404); `false` quando o ID não
pertence ao jogo (404); `true` após remover e salvar.

**`MoverAsync` (ordem exata):**

```
1. jogo inexistente -> null (404)
2. ids = request.ParticipanteIds.Distinct().ToList(); se vazio -> DomainException("Informe ao menos um participante.")
3. participantes = _participantes.GetByIdsAsync(ids); se count != ids.Count -> DomainException("Participante não encontrado.")
4. alocacoes = _alocacoes.GetByJogoAsync(jogoId)
5. se Destino != Fora:
     destino = localizar van/spin por DestinoId nas alocacoes; se não achar -> DomainException("Destino não encontrado neste jogo.")
     para cada participante: se participante.Rota != alocacaoDoDestino.Rota -> DomainException("Participante de outra rota.")
6. remover ids de todas as vans e da spin do jogo (via Alocacao.RemoverParticipantes)
7. se Destino == Van: van.AdicionarParticipantes(ids)
   se Destino == Spin: spin.AdicionarParticipantes(ids)
   se Destino == Fora: alocacaoDaRotaDoParticipante.Escalar(ids)   // primeiro participante define a rota
8. se Destino != Fora: alocacoesDaRotaQueContem(ids).ForEach(a => a.RemoverEscalado(ids))
9. SaveChangesAsync; retorna ObterAsync(jogoId)
```

**`DefinirResponsavelVanAsync`:** valida que `responsavelId` pertence à van por
`van.ParticipanteIds.Contains(responsavelId)` (não mais por grupos).

### Application: `ListaOficialService`

**Dependências:** `IJogoRepository`, `IAlocacaoRepository`, `IParticipanteRepository` (remove `IGrupoRepository`).

```
participantes = (await _participantes.GetAllAsync()).ToDictionary(p => p.Id)
MontarBlocoVan(van): nomes = van.ParticipanteIds.Select(id => participantes[id].Nome)
MontarBlocoSpin(spin): idem
```

Regra do responsável primeiro e limites de capacidade permanecem.

### Infrastructure: repositórios

- `IParticipanteRepository` ganha `Task<List<Participante>> GetByIdsAsync(IEnumerable<Guid> ids);`
  Implementação: `_context.Participantes.Where(p => ids.Contains(p.Id)).ToListAsync()`.
- `IAlocacaoRepository` ganha `void AddVan(VanAlocada van)` e `void AddSpin(SpinAlocado spin)`
  (implementação `_context.Set<T>().Add(...)`). Motivo: ao inserir uma van/spin **nova** numa `Alocacao`
  já rastreada, o EF Core marca a entidade — que já tem `Id` preenchido no construtor — como `Modified` e
  emite `UPDATE` (0 linhas afetadas → `DbUpdateConcurrencyException`). O estado `Added` precisa ser explícito.
  As demais mutações (mover participantes, remover van/spin, alterar responsável) continuam implícitas no
  `SaveChangesAsync`, porque operam em entidades já rastreadas.
- `IListaEsperaRepository.GetByJogoRotaAsync` continua; `ParticipanteIds` agora é repassado ao `Alocador`.

### Infrastructure: configurações EF

**`ParticipanteConfiguration`:**

```csharp
builder.Property(p => p.Rota).HasConversion<string>().HasMaxLength(20).IsRequired();
builder.Property(p => p.GrupoId).IsRequired(false);
```

**`GrupoConfiguration`:** `HasForeignKey(p => p.GrupoId)` continua, com `GrupoId` anulável (EF infere a
opcionalidade pelo tipo `Guid?`). `OnDelete(DeleteBehavior.Restrict)` mantido.

**`VanAlocadaConfiguration` / `SpinAlocadoConfiguration`:** trocar `GrupoIds` por `ParticipanteIds`
(mesmo padrão `text` + `HasConversion` JSON + `ValueComparer`), remover `Ocupacao` (derivada) e
`builder.Ignore(v => v.Ocupacao)`.

**`AlocacaoConfiguration`:** `_participantesEscalados` mapeado para a coluna `ParticipantesEscalados`.

### Infrastructure: migração

Nome: `AddParticipanteRotaEAlocacaoPorParticipante`.

**Up (ordem exata — o corpo gerado pelo EF deve ser substituído por este SQL + as operações de schema):**

```sql
-- 1. preserva Participantes, Grupos, Jogos, Pagamentos, Identity
ALTER TABLE "Participantes" ADD "Rota" text NULL;
UPDATE "Participantes" p SET "Rota" = g."Rota" FROM "Grupos" g WHERE p."GrupoId" = g."Id";
UPDATE "Participantes" SET "Rota" = 'Quitandinha' WHERE "Rota" IS NULL;
ALTER TABLE "Participantes" ALTER COLUMN "Rota" SET NOT NULL;
ALTER TABLE "Participantes" ALTER COLUMN "GrupoId" DROP NOT NULL;

-- 2. alocações são derivadas: apaga antes de mudar a granularidade
DELETE FROM "Alocacoes";

-- 3. nova granularidade por participante
ALTER TABLE "VansAlocadas" DROP COLUMN "GrupoIds";
ALTER TABLE "VansAlocadas" DROP COLUMN "Ocupacao";
ALTER TABLE "VansAlocadas" ADD "ParticipanteIds" text NOT NULL DEFAULT '[]';
ALTER TABLE "SpinsAlocados" DROP COLUMN "GrupoIds";
ALTER TABLE "SpinsAlocados" DROP COLUMN "Ocupacao";
ALTER TABLE "SpinsAlocados" ADD "ParticipanteIds" text NOT NULL DEFAULT '[]';
ALTER TABLE "Alocacoes" RENAME COLUMN "GruposEscalados" TO "ParticipantesEscalados";
```

**Down (best-effort e explícito):**

```sql
ALTER TABLE "Alocacoes" RENAME COLUMN "ParticipantesEscalados" TO "GruposEscalados";
DELETE FROM "Alocacoes";
ALTER TABLE "VansAlocadas" ADD "GrupoIds" text NOT NULL DEFAULT '[]';
ALTER TABLE "VansAlocadas" ADD "Ocupacao" integer NOT NULL DEFAULT 0;
ALTER TABLE "VansAlocadas" DROP COLUMN "ParticipanteIds";
ALTER TABLE "SpinsAlocados" ADD "GrupoIds" text NOT NULL DEFAULT '[]';
ALTER TABLE "SpinsAlocados" ADD "Ocupacao" integer NOT NULL DEFAULT 0;
ALTER TABLE "SpinsAlocados" DROP COLUMN "ParticipanteIds";
-- Participantes sem grupo recebem o grupo de menor Id da própria rota
UPDATE "Participantes" p
   SET "GrupoId" = (SELECT g."Id" FROM "Grupos" g
                     WHERE g."Rota" = p."Rota" ORDER BY g."Id" LIMIT 1)
 WHERE p."GrupoId" IS NULL;
UPDATE "Participantes" SET "GrupoId" = (SELECT "Id" FROM "Grupos" ORDER BY "Id" LIMIT 1)
 WHERE "GrupoId" IS NULL;
ALTER TABLE "Participantes" ALTER COLUMN "GrupoId" SET NOT NULL;
ALTER TABLE "Participantes" DROP COLUMN "Rota";
```

Se não existir nenhum grupo, as duas últimas `UPDATE` deixam `GrupoId` nulo e o `SET NOT NULL` falha —
falha explícita preferível a perda silenciosa.

### API: endpoints

`AlocacoesController` (`[Route("api/jogos/{jogoId}")]`, `[Authorize]`):

| Método | Rota | Corpo | Resposta |
|---|---|---|---|
| POST | `/alocar` | — | 200 `AlocacaoResponse[]` / 404 |
| GET | `/alocacao` | — | 200 `AlocacaoResponse[]` / 404 |
| GET | `/alocacao/resumo` | — | 200 `RotaResumoResponse[]` / 404 |
| POST | `/alocacao/vans` | `{ rota }` | 201 `VanAlocadaResponse` / 404 |
| DELETE | `/alocacao/vans/{vanId}` | — | 204 / 404 |
| PUT | `/alocacao/vans/{vanId}` | `{ motorista, responsavelId }` | 200 `VanAlocadaResponse` / 404 |
| POST | `/alocacao/spins` | `{ rota }` | 201 `SpinAlocadoResponse` / 404 |
| DELETE | `/alocacao/spins/{spinId}` | — | 204 / 404 |
| POST | `/alocacao/mover` | `{ participanteIds, destino, destinoId }` | 200 `AlocacaoResponse[]` / 404 |

`ParticipantesController` mantém rotas; contrato muda conforme FR-001/FR-002.

### Frontend: `types/index.ts`

```ts
export interface Participante { id: string; nome: string; whatsApp: string; rota: Rota; grupoId: string | null; }
export interface ParticipanteRequest { nome: string; whatsApp: string; rota: Rota; grupoId: string | null; }
export interface VanAlocada { id: string; motorista: string; responsavelId: string; participanteIds: string[]; ocupacao: number; }
export interface SpinAlocado { id: string; participanteIds: string[]; ocupacao: number; }
export interface Alocacao { id: string; jogoId: string; rota: Rota; vans: VanAlocada[]; spin?: SpinAlocado | null;
  participantesEscalados: string[]; participantesPendentes: string[]; }
export interface RotaResumo { rota: Rota; confirmados: number; pendentes: number; capacidadeVan: number;
  ocupacaoMinimaVan: number; capacidadeSpin: number; vanPossivel: boolean; faltamParaVan: number; mensagem: string; }
export type DestinoAlocacao = 'Van' | 'Spin' | 'Fora';
```

### Frontend: `AlocacaoPage`

**Dependência:** `@dnd-kit/core` (arrastar com toque e mouse). Não há estado de drag no backend.

**Estrutura de renderização:**

```
<select jogo> <button Alocar> <select rota> <button Nova van> <button Nova spin>
<DndContext sensors={Pointer(6px) + Keyboard} collision=pointerWithin
            onDragStart onDragEnd onDragCancel>
para cada rota (= união das rotas de resumo e de alocacoes, ordenada):
  <article>
    <h2>Rota {rota}</h2>
    <p>{resumo.mensagem}</p>
    <p>Confirmados {n} · Pendentes {n} · Faltam {n} para van</p>
    <div class="quadro">                       // grid auto-fit minmax(230px, 1fr)
      para cada van: <Coluna droppable id="van:{id}" data={rota, 'van', ocupacao, 15}>
        <h4>Van {i} · {ocupacao}/15</h4>
        <ul> cada ocupante é <PessoaArrastavel id={participanteId} data={rota, "van:{id}"}> </ul>
        <label motorista> <label responsável> <button Salvar> <button Remover van>
      se spin: <Coluna droppable id="spin:{id}" data={rota, 'spin', ocupacao, 6}>
        <h4>Spin · {ocupacao}/6</h4> <ul> pessoas arrastáveis </ul> <button Remover spin>
      <Coluna droppable id="fora:{rota}" data={rota, 'fora', 0, 0}>
        <h4>Não alocados</h4>
        escalados (arrastáveis, marca "escalado") + seletor "Mover grupo inteiro…"
        pendentes (não arrastáveis, marca "sem pagamento")
    </div>
```

**Componentes de drag:**

- `PessoaArrastavel({ id, rota, containerId })` — `useDraggable`; `data = { rota, containerId }`.
  Transform aplicado via `translate3d`, `touch-action: none` no CSS, `opacity: .45` durante o arrasto.
- `Coluna({ id, dados })` — `useDroppable`; calcula validade comparando com o arrasto ativo:
  válido se `arrasto.rota === dados.rota && !ehOrigem && (tipo === 'fora' || ocupacao < capacidade)`.
  Classes: `alvo-disponivel` (válido), `alvo-bloqueado` (inválido), `alvo-valido`/`alvo-invalido` quando
  `isOver`. A coluna de origem fica neutra.

**`onDragEnd` (ordem exata):**

1. sem `over` ou `over.id === origem` → não faz nada;
2. `destino.rota !== origem.rota` → `setErro('Participante de outra rota.')` e retorna;
3. `tipo !== 'fora' && ocupacao >= capacidade` → `setErro('Van lotada: capacidade 15.')` ou
   `Spin lotada: capacidade 6.` e retorna (sem requisição);
4. caso contrário, `POST /alocacao/mover` com `participanteIds: [id]`.

**Mutações:** todas chamam a API e, em sucesso, refazem `Promise.all([alocacao, resumo])`.
`window.confirm` em: `Alocar` (quando já existe van/spin), `Remover van`, `Remover spin`.

**Resolução de nomes:** `Map<Guid, Participante>` a partir de `/api/participantes`; nome exibido é
`participante.nome`, com etiqueta opcional do grupo quando `grupoId` existe.

### Frontend: `ParticipantesPage`

- Estado novo `rota` (`Rota | ''`) e `grupoId` opcional.
- Grupos filtrados por rota: `grupos.filter(g => g.rota === rota)`.
- Ao trocar rota: se o grupo selecionado não pertence à nova rota, `setGrupoId('')`.
- Select de grupo com `<option value="">Sem grupo</option>` e **sem** `required`.
- Tabela ganha coluna Rota; coluna Grupo usa `—` para `null`.
- `editar()` preenche `rota` e `grupoId ?? ''`; `salvar()` envia `grupoId: grupoId || null`.

## Data Flow

```
AlocacaoPage mount
  └─ Promise.all(GET /api/jogos, /api/participantes, /api/grupos)
  └─ jogo selecionado: Promise.all(GET /alocacao, GET /alocacao/resumo)

Alocar
  └─ confirm (se há van/spin)
  └─ POST /alocar -> AlocacaoService: unidades -> Alocador -> RemoveByJogoAsync -> AddAsync -> Save
  └─ recarrega /alocacao + /resumo

Mover
  └─ POST /alocacao/mover
      └─ valida jogo/participantes/destino/rota
      └─ RemoveParticipantes(ids) em todas as vans + spin
      └─ AdicionarParticipantes(ids) no destino (valida capacidade)
      └─ atualiza ParticipantesEscalados
      └─ SaveChanges (atômico)
  └─ recarrega /alocacao + /resumo
```

## Data Structures

### Tabelas afetadas

| Tabela | Antes | Depois |
|---|---|---|
| `Participantes` | `GrupoId` NOT NULL | `Rota` text NOT NULL, `GrupoId` NULL |
| `VansAlocadas` | `GrupoIds` text, `Ocupacao` int | `ParticipanteIds` text |
| `SpinsAlocados` | `GrupoIds` text, `Ocupacao` int | `ParticipanteIds` text |
| `Alocacoes` | `GruposEscalados` text | `ParticipantesEscalados` text |

## Testing Strategy

| # | Comando | Resultado esperado |
|---|---|---|
| 1 | `dotnet build backend/CaronaAlvinegra.sln` | exit 0, 0 erros |
| 2 | `dotnet test backend/CaronaAlvinegra.sln` | todas passam (existentes atualizados + novos) |
| 3 | `dotnet ef database update` (via startup Docker ou local) | migration aplicada sem erro |
| 4 | `docker compose up -d --build` | 3 serviços running, `db` healthy |
| 5 | login + `GET /api/participantes` | cada item com `rota`; `grupoId` pode ser `null` |
| 6 | `GET /api/jogos/{id}/alocacao/resumo` | mensagens coerentes com os pagamentos |
| 7 | `POST /api/jogos/{id}/alocar` | alocações com `participanteIds` |
| 8 | `POST /api/jogos/{id}/alocacao/vans` + `/mover` | van criada e participantes movidos; recarregar mantém |
| 9 | `GET /api/jogos/{id}/lista` | nomes das pessoas alocadas |
| 10 | `npm run build` em `frontend/` | exit 0 (tsc + vite) |

## File / Module Layout

```
backend/src/CaronaAlvinegra.Domain/
├── Entities/Participante.cs                 (editar: Rota + GrupoId?)
├── Entities/Grupo.cs                        (editar: validação de rota)
├── Entities/Alocacao.cs                     (editar: ParticipantesEscalados + mutações)
├── Entities/VanAlocada.cs                   (editar: ParticipanteIds)
├── Entities/SpinAlocado.cs                  (editar: ParticipanteIds)
└── Services/
    ├── Alocador.cs                          (editar: unidades)
    └── UnidadeAlocacao.cs                   (novo)

backend/src/CaronaAlvinegra.Application/
├── Dtos/ParticipanteDtos.cs                 (editar)
├── Dtos/AlocacaoDtos.cs                     (editar)
├── Interfaces/IParticipanteRepository.cs    (editar: GetByIdsAsync)
└── Services/
    ├── ParticipanteService.cs               (editar)
    ├── AlocacaoService.cs                   (editar: unidades, resumo, mutações)
    └── ListaOficialService.cs               (editar: por participante)

backend/src/CaronaAlvinegra.Infrastructure/
├── Data/Configurations/ParticipanteConfiguration.cs   (editar)
├── Data/Configurations/VanAlocadaConfiguration.cs     (editar)
├── Data/Configurations/SpinAlocadoConfiguration.cs    (editar)
├── Data/Configurations/AlocacaoConfiguration.cs       (editar)
├── Migrations/*_AddParticipanteRotaEAlocacaoPorParticipante.cs (novo)
└── Repositories/ParticipanteRepository.cs             (editar: GetByIdsAsync)

backend/src/CaronaAlvinegra.Api/Controllers/AlocacoesController.cs (editar: 5 endpoints)

frontend/src/
├── types/index.ts                            (editar)
├── pages/ParticipantesPage.tsx               (editar)
└── pages/AlocacaoPage.tsx                    (reescrever)

backend/tests/CaronaAlvinegra.Domain.Tests/   (atualizar + novos)
management/specs/120-alocacao-manual/         (spec)
```
