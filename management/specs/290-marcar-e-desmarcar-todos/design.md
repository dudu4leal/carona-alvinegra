# Spec 290: Ações em lote — marcar e desmarcar todos — Design

## Design Approach

Três endpoints em lote novos no backend (convocar em lote já existe) e dois botões por tela no
frontend:

```
┌─ BACKEND ────────────────────────────────────────────────────────────────────────────┐
│ ConvocacaoService                                                                    │
│   ├─ RemoverAsync        (individual — usa RemoverRegistros)                         │
│   ├─ RemoverVariosAsync  (novo) ← POST api/jogos/{jogoId}/participantes/remover      │
│   └─ RemoverRegistros (privado síncrono: convocação + pagamento + checkin recebidos) │
│ PagamentoService                                                                     │
│   ├─ MarcarPagoVariosAsync   (novo) ← POST api/jogos/{jogoId}/pagamentos/marcar-pago │
│   └─ DesmarcarPagoVariosAsync(novo) ← POST api/jogos/{jogoId}/pagamentos/desmarcar-pago│
└──────────────────────────────────────────────────────────────────────────────────────┘
                                    │ JSON (camelCase)
                                    ▼
┌─ FRONTEND ───────────────────────────────────────────────────────────────────────────┐
│ JogoParticipantesPage (/jogos/:id/participantes)   | PagamentosPage (/pagamentos)    │
│   visiveis (useBusca — Spec 280)                   |   visiveis (useBusca — Spec 280)│
│   ├─ aMarcar     = visiveis não convocados         |   ├─ aMarcar     = visíveis não pagos
│   ├─ aDesmarcar  = visiveis convocados             |   ├─ aDesmarcar  = visíveis pagos
│   │  [Marcar todos (N)] [Desmarcar todos (M)]      |   │  [Marcar todos (N)] [Desmarcar todos (M)]
│   ├─ confirm → 1 chamada → reload → aviso          |   ├─ confirm → 1 chamada → reload → aviso
│   └─ convocarParticipantes / removerParticipantes  |   └─ marcarPagamentos / desmarcarPagamentos
│ CampoBusca + SeletorOrdenacao (280) reutilizados   |   CampoBusca + SeletorOrdenacao (280) reutilizados
│ lib/plural.ts (novo, usado nas duas)              |   index.css INALTERADO (.formulario/.acoes/.aviso)
└──────────────────────────────────────────────────────────────────────────────────────┘
```

A regra de negócio permanece no backend: o frontend só calcula elegibilidade local (quem ainda não
está convocado/pago na lista visível), confirma, chama **um** endpoint em lote e mostra a resposta.

## Architecture Decisions

- **Um endpoint síncrono por operação de lote.** `POST .../participantes/remover`,
  `POST .../pagamentos/marcar-pago`, `POST .../pagamentos/desmarcar-pago`. As rotas literais não
  conflitam com as existentes: `DELETE .../participantes/{participanteId}` (outro verbo e segmento)
  e `POST .../pagamentos/{participanteId}/marcar-pago` (2 segmentos após `pagamentos`, contra 1 do
  lote). A autorização é a do controller (`[Authorize]`), sem atributo novo.
- **Transação única por operação.** `RemoverVariosAsync`, `MarcarPagoVariosAsync` e
  `DesmarcarPagoVariosAsync` chamam `SaveChangesAsync` no máximo uma vez:
  `RemoverVariosAsync` via `_convocacoes.SaveChangesAsync()` (como o individual, que também remove
  pagamento/checkin pelo mesmo contexto); `MarcarPagoVariosAsync` via `_pagamentos.SaveChangesAsync()`;
  `DesmarcarPagoVariosAsync` só chama `SaveChangesAsync()` quando `desmarcados > 0`. Falha de
  validação (`DomainException`) acontece **antes** de qualquer mutação; erro de banco reverte o lote
  inteiro (um contexto/uma transação do EF).
- **Desconvocação em lote protege pagos em vez de falhar.** O `DELETE` individual lança
  `DomainException("Não é possível remover um participante que já pagou.")` (400). No lote, o pago é
  **mantido** e contado em `MantidosPorPago`, porque o lote é ferramenta de produtividade e não deve
  abortar por causa de um item; a resposta permite ao frontend informar exatamente quantos ficaram
  por já terem pago (`N mantidos porque já pagaram`). O `DELETE` individual permanece como guarda
  estrita para a UI e para terceiros.
- **Ids não convocados são ignorados na remoção em lote.** Mesmo padrão de idempotência de
  `AdicionarAsync` (que ignora ids já convocados): repetir o lote ou incluir ids que já saíram não
  gera erro. Duplicidade no corpo é removida com `Distinct()` preservando a primeira ocorrência.
- **Marcar pago em lote valida todos antes de escrever.** Exigência de convocação (regra do Spec 140)
  é verificada de uma vez com `GetParticipanteIdsAsync`, antes de qualquer `Pagamento` ser criado.
  Participante inexistente → mensagem do `AdicionarAsync` (`Participante não encontrado.`).
- **Desmarcar pago em lote só conta quem estava pago.** `Desmarcados` = quantos `Pagamento` passaram
  de `Pago = true` para `false`; registros inexistentes e já não pagos são ignorados (diferente do
  individual, que para pagamento inexistente devolve `ReembolsoDevido: false` sem criar). O cálculo
  de `ReembolsoDevido` é o **mesmo** do individual (fórmula de Brasília→UTC, Lição L4, borda inclusiva
  de 48 h) e só é verdadeiro quando `Desmarcados > 0`. Como depende apenas do jogo e do relógio, o
  mesmo booleano vale para todos os itens do lote.
- **Cascata de remoção em um só lugar.** `RemoverAsync` e `RemoverVariosAsync` removem convocação +
  `Pagamento` (se existir, mesmo não pago) + `CheckinEmbarque` (se existir). Essa sequência passa a
  viver em um helper privado síncrono `RemoverRegistros(convocacao, pagamento, checkin)` — o
  chamador busca os registros e o helper só aplica as remoções aos três repositórios — para não
  divergirem.
- **Leituras do lote, não por item.** `RemoverVariosAsync` lê pagamentos e checkins do jogo **uma
  vez** cada (`GetByJogoAsync`) e só lê convocação por item (`GetAsync`) para os convocados que
  serão removidos; `MarcarPagoVariosAsync` e `DesmarcarPagoVariosAsync` leem os pagamentos do jogo
  uma vez. Evita 2N consultas ao remover 1000+ convocados.
- **Lista visível = `visiveis` do Spec 280.** As duas páginas já têm `visiveis = useBusca(...)`;
  o lote usa exatamente esse array. Sem termo digitado, `visiveis` é a lista completa da tela
  (1000+ participantes em convocação; todos os convocados em pagamentos).
- **Contagem no botão = elegíveis.** `Marcar todos (N)`: N = itens de `visiveis` que a ação vai
  mudar (não convocados em convocação; não pagos em pagamentos). `Desmarcar todos (M)` em convocação:
  M = convocados visíveis (inclusive os pagos, que o backend mantém e informa); em pagamentos:
  M = pagos visíveis. Assim o rótulo é sempre "quantos itens serão tratados agora".
- **Uma requisição, reload e aviso.** Sucesso → 1 chamada + reload existente
  (`carregar()`/`carregarJogo(jogoId)`), que preserva `busca` e ordenação do 280; depois `setAviso`
  com a mensagem exata. `setAviso('')` antes da chamada. Erro → `setErro(apiErrorMessage(error))`.
- **Mensagens determinísticas com um helper.** `frontend/src/lib/plural.ts` (`plural(n, singular,
  plural)` → `` `${n} ${n === 1 ? singular : plural}` ``), usado pelas duas páginas. Os textos exatos
  estão nas FRs 005/006.
- **Zero CSS novo.** Os botões entram dentro do `.formulario` já existente (informação do jogo em
  convocação; formulário do jogo em pagamentos), dentro de um `<div className="acoes">` (flex + wrap
  já definidos); o feedback usa `.aviso` (existente). O teto de CSS do Spec 270 (26.624 B min /
  6.144 B gzip; base 26.227 / 5.870) permanece intacto.
- **Sem refatorar o relógio.** `PagamentoService` continua com `DateTime.UtcNow` no cálculo de 48 h,
  igual ao método individual; os testes seguem o padrão existente (`DateTime.Now.AddHours(72)` vs
  `AddHours(24)`).
- **Sem modal de confirmação.** Segue o padrão do projeto (`window.confirm`, como `Excluir` e
  `Remover van`).

## Component / Module Breakdown

### `backend/src/CaronaAlvinegra.Application/Dtos/ConvocacaoDtos.cs` (modificado)

Conteúdo completo após a alteração:

```csharp
using CaronaAlvinegra.Domain.Enums;

namespace CaronaAlvinegra.Application.Dtos;

public record ConvocadoResponse(
    Guid ParticipanteId,
    string Nome,
    Rota Rota,
    Guid? GrupoId,
    bool Pago);

public record ConvocarParticipantesRequest(List<Guid> ParticipanteIds);
public record RemoverParticipantesRequest(List<Guid> ParticipanteIds);
public record RemoverParticipantesResponse(int Removidos, int MantidosPorPago);
```

### `backend/src/CaronaAlvinegra.Application/Dtos/PagamentoDtos.cs` (modificado)

Conteúdo completo após a alteração:

```csharp
namespace CaronaAlvinegra.Application.Dtos;

public record PagamentoResponse(Guid Id, Guid ParticipanteId, Guid JogoId, bool Pago);
public record DesmarcarPagamentoResponse(bool ReembolsoDevido);
public record MarcarPagamentosRequest(List<Guid> ParticipanteIds);
public record MarcarPagamentosResponse(int Marcados);
public record DesmarcarPagamentosRequest(List<Guid> ParticipanteIds);
public record DesmarcarPagamentosResponse(int Desmarcados, bool ReembolsoDevido);
```

### `backend/src/CaronaAlvinegra.Application/Services/ConvocacaoService.cs` (modificado)

Manter `ListarAsync` e `AdicionarAsync` intactos. Substituir o corpo de `RemoverAsync` para usar o
helper e acrescentar o helper + `RemoverVariosAsync`:

```csharp
    public async Task<bool?> RemoverAsync(Guid jogoId, Guid participanteId)
    {
        if (await _jogos.GetByIdAsync(jogoId) is null)
            return null;

        var convocacao = await _convocacoes.GetAsync(jogoId, participanteId);

        if (convocacao is null)
            return false;

        var pagamento = await _pagamentos.GetByParticipanteJogoAsync(participanteId, jogoId);

        if (pagamento is not null && pagamento.Pago)
            throw new DomainException("Não é possível remover um participante que já pagou.");

        var checkin = await _checkins.GetByParticipanteJogoAsync(participanteId, jogoId);

        RemoverRegistros(convocacao, pagamento, checkin);
        await _convocacoes.SaveChangesAsync();

        return true;
    }

    public async Task<RemoverParticipantesResponse?> RemoverVariosAsync(
        Guid jogoId, List<Guid> participanteIds)
    {
        if (await _jogos.GetByIdAsync(jogoId) is null)
            return null;

        var ids = (participanteIds ?? new List<Guid>()).Distinct().ToList();

        if (ids.Count == 0)
            throw new DomainException("Informe ao menos um participante.");

        var existentes = (await _convocacoes.GetParticipanteIdsAsync(jogoId)).ToHashSet();
        var pagamentos = await _pagamentos.GetByJogoAsync(jogoId);
        var checkins = await _checkins.GetByJogoAsync(jogoId);
        var pagos = pagamentos
            .Where(p => p.Pago)
            .Select(p => p.ParticipanteId)
            .ToHashSet();

        var removidos = 0;
        var mantidosPorPago = 0;

        foreach (var id in ids.Where(existentes.Contains))
        {
            if (pagos.Contains(id))
            {
                mantidosPorPago++;
                continue;
            }

            var convocacao = await _convocacoes.GetAsync(jogoId, id);

            if (convocacao is null)
                continue;

            var pagamento = pagamentos.FirstOrDefault(p => p.ParticipanteId == id);
            var checkin = checkins.FirstOrDefault(c => c.ParticipanteId == id);

            RemoverRegistros(convocacao, pagamento, checkin);
            removidos++;
        }

        await _convocacoes.SaveChangesAsync();

        return new RemoverParticipantesResponse(removidos, mantidosPorPago);
    }

    /// <summary>
    /// Cascata única de remoção da convocação: ParticipanteJogo + Pagamento do par (se recebido) +
    /// CheckinEmbarque do par (se recebido). Usada pelo DELETE individual e pelo lote.
    /// </summary>
    private void RemoverRegistros(
        ParticipanteJogo convocacao, Pagamento? pagamento, CheckinEmbarque? checkin)
    {
        _convocacoes.Remove(convocacao);

        if (pagamento is not null)
            _pagamentos.Remove(pagamento);

        if (checkin is not null)
            _checkins.Remove(checkin);
    }
```

> `RemoverVariosAsync` ignora (não chama `RemoverRegistros`) ids que não estão em `existentes`,
> então `GetAsync` só é chamado para convocados existentes. `_checkins.GetByJogoAsync(jogoId)` já
> existe em `ICheckinEmbarqueRepository` e dispensa a busca de checkin por item. `RemoverAsync`
> continua fazendo as mesmas leituras de antes (pagamento e checkin do par) — comportamento
> idêntico ao atual.

### `backend/src/CaronaAlvinegra.Application/Services/PagamentoService.cs` (modificado)

Manter `MarcarPagoAsync`, `DesmarcarPagoAsync`, `ListarPorJogoAsync` e `ParaResponse` intactos.
Acrescentar, após `DesmarcarPagoAsync`:

```csharp
    public async Task<MarcarPagamentosResponse?> MarcarPagoVariosAsync(
        Guid jogoId, List<Guid> participanteIds)
    {
        if (await _jogos.GetByIdAsync(jogoId) is null)
            return null;

        var ids = (participanteIds ?? new List<Guid>()).Distinct().ToList();

        if (ids.Count == 0)
            throw new DomainException("Informe ao menos um participante.");

        var participantes = await _participantes.GetByIdsAsync(ids);

        if (participantes.Count != ids.Count)
            throw new DomainException("Participante não encontrado.");

        var convocados = (await _convocacoes.GetParticipanteIdsAsync(jogoId)).ToHashSet();

        if (ids.Any(id => !convocados.Contains(id)))
            throw new DomainException("Participante não está convocado para este jogo.");

        var pagamentos = await _pagamentos.GetByJogoAsync(jogoId);

        foreach (var id in ids)
        {
            var pagamento = pagamentos.FirstOrDefault(p => p.ParticipanteId == id);

            if (pagamento is null)
            {
                pagamento = new Pagamento(id, jogoId);
                pagamento.MarcarPago();
                await _pagamentos.AddAsync(pagamento);
            }
            else
            {
                pagamento.MarcarPago();
                _pagamentos.Update(pagamento);
            }
        }

        await _pagamentos.SaveChangesAsync();

        return new MarcarPagamentosResponse(ids.Count);
    }

    public async Task<DesmarcarPagamentosResponse?> DesmarcarPagoVariosAsync(
        Guid jogoId, List<Guid> participanteIds)
    {
        var jogo = await _jogos.GetByIdAsync(jogoId);

        if (jogo is null)
            return null;

        var ids = (participanteIds ?? new List<Guid>()).Distinct().ToList();

        if (ids.Count == 0)
            throw new DomainException("Informe ao menos um participante.");

        var pagamentos = await _pagamentos.GetByJogoAsync(jogoId);

        var desmarcados = 0;

        foreach (var id in ids)
        {
            var pagamento = pagamentos.FirstOrDefault(p => p.ParticipanteId == id);

            if (pagamento is null || !pagamento.Pago)
                continue;

            pagamento.DesmarcarPago();
            _pagamentos.Update(pagamento);
            desmarcados++;
        }

        if (desmarcados > 0)
            await _pagamentos.SaveChangesAsync();

        // "Horário de saída" é horário de Brasília; converte o momento do jogo para UTC.
        var momentoJogoUtc = DateTime.SpecifyKind(
            jogo.Data.Date.Add(jogo.HorarioSaida.ToTimeSpan()).Subtract(FusoBrasilia),
            DateTimeKind.Utc);
        var reembolsoDevido = desmarcados > 0 && DateTime.UtcNow <= momentoJogoUtc.AddHours(-48);

        return new DesmarcarPagamentosResponse(desmarcados, reembolsoDevido);
    }
```

> `FusoBrasilia` (`TimeSpan.FromHours(-3)`) já existe como `private static readonly` na classe;
> reusa-se a mesma constante. O `using CaronaAlvinegra.Domain.Exceptions;` já está no arquivo.

### `backend/src/CaronaAlvinegra.Api/Controllers/JogoParticipantesController.cs` (modificado)

Acrescentar a action depois de `Remover` (as três actions existentes não mudam):

```csharp
    [HttpPost("remover")]
    public async Task<ActionResult<RemoverParticipantesResponse>> RemoverVarios(
        Guid jogoId, [FromBody] RemoverParticipantesRequest request)
    {
        var resultado = await _service.RemoverVariosAsync(jogoId, request.ParticipanteIds);
        return resultado is null ? NotFound() : Ok(resultado);
    }
```

### `backend/src/CaronaAlvinegra.Api/Controllers/PagamentosController.cs` (modificado)

Acrescentar duas actions depois de `DesmarcarPago` (as três existentes não mudam):

```csharp
    [HttpPost("marcar-pago")]
    public async Task<ActionResult<MarcarPagamentosResponse>> MarcarPagoVarios(
        Guid jogoId, [FromBody] MarcarPagamentosRequest request)
    {
        var resultado = await _service.MarcarPagoVariosAsync(jogoId, request.ParticipanteIds);
        return resultado is null ? NotFound() : Ok(resultado);
    }

    [HttpPost("desmarcar-pago")]
    public async Task<ActionResult<DesmarcarPagamentosResponse>> DesmarcarPagoVarios(
        Guid jogoId, [FromBody] DesmarcarPagamentosRequest request)
    {
        var resultado = await _service.DesmarcarPagoVariosAsync(jogoId, request.ParticipanteIds);
        return resultado is null ? NotFound() : Ok(resultado);
    }
```

> `DomainException` continua sendo convertida em 400 `{ "message": ... }` pelo
> `DomainExceptionMiddleware`, sem alteração.

### `backend/tests/CaronaAlvinegra.Domain.Tests/ConvocacaoServiceTests.cs` (modificado)

Acrescentar 4 testes no fim da classe, usando os helpers/fakes já existentes
(`CriarServico()`, `CriarJogo`, `CriarParticipante` de `TestFakes.cs`):

| # | Teste | Cenário | Asserções |
|---|---|---|---|
| 1 | `RemoverVariosAsync_JogoInexistente_RetornaNull` | sem criar jogo | `Assert.Null(await service.RemoverVariosAsync(Guid.NewGuid(), new List<Guid> { Guid.NewGuid() }))` |
| 2 | `RemoverVariosAsync_ListaVazia_LancaDomainException` | jogo criado | `Assert.ThrowsAsync<DomainException>` com mensagem contendo `"ao menos um participante"` |
| 3 | `RemoverVariosAsync_RemoveNaoPagos_EPreservaPago` | chama `AdicionarAsync` para Ana (pagamento **pago**), Bruno (pagamento **não pago**) e Carla; adiciona `CheckinEmbarque` para Bruno; pede os 3 ids | `Removidos == 2`; `MantidosPorPago == 1`; `convocacoes.Itens` contém só Ana; `pagamentos.Pagamentos` contém só o de Ana (`Pago == true`); `checkins.Checkins` vazio |
| 4 | `RemoverVariosAsync_IgnoraNaoConvocadoERepetidos` | chama `AdicionarAsync` para Ana; pede `[Ana, Guid.NewGuid(), Ana]` | `Removidos == 1`; `MantidosPorPago == 0`; `convocacoes.Itens` vazio; sem exceção |

### `backend/tests/CaronaAlvinegra.Domain.Tests/PagamentoServiceTests.cs` (modificado)

1. No fake privado `FakeParticipanteJogoRepository` do arquivo: acrescentar
   `public List<Guid> Convocados { get; } = new();` e trocar `GetParticipanteIdsAsync` por
   `Task.FromResult(Convocados.ToList())`. `ExistsAsync`/`Convocado` continuam iguais (testes
   individuais dependem deles).
2. Em `CriarServico(bool convocado = true)`: devolver o fake de convocação como quinto elemento:
   ```csharp
   private static (
       PagamentoService Service,
       FakePagamentoRepository Pagamentos,
       FakeJogoRepository Jogos,
       FakeParticipanteRepository Participantes,
       FakeParticipanteJogoRepository Convocacoes) CriarServico(bool convocado = true)
   {
       var pagamentos = new FakePagamentoRepository();
       var jogos = new FakeJogoRepository();
       var participantes = new FakeParticipanteRepository();
       var convocacoes = new FakeParticipanteJogoRepository { Convocado = convocado };

       return (
           new PagamentoService(pagamentos, jogos, participantes, convocacoes),
           pagamentos,
           jogos,
           participantes,
           convocacoes);
   }
   ```
3. Ajustar as **10 chamadas existentes** de `CriarServico(...)` acrescentando `, _` na quinta posição
   (ex.: `var (service, pagamentos, jogos, participantes) = CriarServico();` →
   `var (service, pagamentos, jogos, participantes, _) = CriarServico();`). Nenhuma asserção muda.
4. Acrescentar 12 testes no fim da classe (helpers já existentes: `CriarJogo`, `CriarParticipante`):

| # | Teste | Cenário | Asserções |
|---|---|---|---|
| 5 | `MarcarPagoVariosAsync_JogoInexistente_RetornaNull` | sem criar jogo (`jogoId = Guid.NewGuid()`; ids `[Guid.NewGuid()]`) | `null` |
| 6 | `MarcarPagoVariosAsync_ListaVazia_LancaDomainException` | jogo criado; `ids` vazia | `DomainException` contendo `"ao menos um participante"` |
| 7 | `MarcarPagoVariosAsync_ParticipanteInexistente_LancaDomainException` | jogo criado; ids `[Guid.NewGuid()]` (participante não cadastrado) | `DomainException` contendo `"não encontrado"`; `pagamentos.Pagamentos` vazio |
| 8 | `MarcarPagoVariosAsync_NaoConvocado_LancaDomainException` | jogo criado; participante criado e **fora** de `Convocacoes.Convocados`; pede `[id]` | `DomainException` contendo `"convocado"`; `pagamentos.Pagamentos` vazio |
| 9 | `MarcarPagoVariosAsync_MarcaTodosECriaPagamentos` | jogo criado; A e B criados e em `Convocacoes.Convocados`; A com `Pagamento` não pago, B sem registro; pede `[A, B]` | `Marcados == 2`; 2 registros em `pagamentos.Pagamentos`, ambos `Pago == true` |
| 10 | `MarcarPagoVariosAsync_Idempotente_ComJaPagoEContaUmaVezPorId` | jogo criado; A e B em `Convocacoes.Convocados`; A com `Pagamento` pago; pede `[A, A, B]` | `Marcados == 2`; 2 registros, ambos `Pago == true` |
| 11 | `DesmarcarPagoVariosAsync_JogoInexistente_RetornaNull` | sem criar jogo (`jogoId = Guid.NewGuid()`; ids `[Guid.NewGuid()]`) | `null` |
| 12 | `DesmarcarPagoVariosAsync_ListaVazia_LancaDomainException` | jogo criado; `ids` vazia | `DomainException` contendo `"ao menos um participante"` |
| 13 | `DesmarcarPagoVariosAsync_MaisDe48Horas_ReembolsoDevido` | jogo em `DateTime.Now.AddHours(72)`; A e B com `Pagamento` pago; pede `[A, B]` | `Desmarcados == 2`; `ReembolsoDevido == true`; ambos `Pago == false` |
| 14 | `DesmarcarPagoVariosAsync_MenosDe48Horas_SemReembolso` | jogo em `DateTime.Now.AddHours(24)`; A e B com `Pagamento` pago; pede `[A, B]` | `Desmarcados == 2`; `ReembolsoDevido == false`; ambos `Pago == false` |
| 15 | `DesmarcarPagoVariosAsync_IgnoraNaoPagoESemPagamento` | jogo em `DateTime.Now.AddHours(72)`; A pago, B com `Pagamento` não pago, C sem `Pagamento`; pede `[A, B, C]` | `Desmarcados == 1`; `ReembolsoDevido == true`; 2 registros (A e B), ambos `Pago == false`; nenhum registro para C |
| 16 | `DesmarcarPagoVariosAsync_NadaAlterado_ReembolsoFalso` | jogo em `DateTime.Now.AddHours(72)`; B com `Pagamento` não pago, C sem `Pagamento`; pede `[B, C]` | `Desmarcados == 0`; `ReembolsoDevido == false`; 1 registro (B) `Pago == false` |

> Notas para os testes: `CriarParticipante(participantes)` sempre cria "Jones" (nomes iguais não
> importam, os `Id` diferem). Para pagar um participante antes do lote, use
> `var p = new Pagamento(id, jogo.Id); p.MarcarPago(); pagamentos.Pagamentos.Add(p);` como nos testes
> existentes. `Pagamento` é mutado por referência, então o `Update` no-op do fake não impede as
> asserções.

### `frontend/src/types/index.ts` (modificado)

Acrescentar (sem alterar tipos existentes):

```ts
export interface ParticipantesLoteRequest {
  participanteIds: string[];
}

export interface RemoverParticipantesResponse {
  removidos: number;
  mantidosPorPago: number;
}

export interface MarcarPagamentosResponse {
  marcados: number;
}

export interface DesmarcarPagamentosResponse {
  desmarcados: number;
  reembolsoDevido: boolean;
}
```

### `frontend/src/api/client.ts` (modificado)

Acrescentar os novos tipos ao `import type` já existente de `../types` e as três funções:

```ts
export function removerParticipantes(
  jogoId: string,
  body: ParticipantesLoteRequest,
): Promise<RemoverParticipantesResponse> {
  return api
    .post<RemoverParticipantesResponse>(`/api/jogos/${jogoId}/participantes/remover`, body)
    .then((response) => response.data);
}

export function marcarPagamentos(
  jogoId: string,
  body: ParticipantesLoteRequest,
): Promise<MarcarPagamentosResponse> {
  return api
    .post<MarcarPagamentosResponse>(`/api/jogos/${jogoId}/pagamentos/marcar-pago`, body)
    .then((response) => response.data);
}

export function desmarcarPagamentos(
  jogoId: string,
  body: ParticipantesLoteRequest,
): Promise<DesmarcarPagamentosResponse> {
  return api
    .post<DesmarcarPagamentosResponse>(`/api/jogos/${jogoId}/pagamentos/desmarcar-pago`, body)
    .then((response) => response.data);
}
```

### `frontend/src/lib/plural.ts` (novo)

```ts
/** "1 participante convocado" / "3 participantes convocados". */
export function plural(n: number, singular: string, plural: string): string {
  return `${n} ${n === 1 ? singular : plural}`;
}
```

### `frontend/src/pages/JogoParticipantesPage.tsx` (modificado)

Pré-requisito: Spec 280 implementado (a página já tem `busca`, `visiveis`, `CampoBusca`,
`SeletorOrdenacao`, `CabecalhoOrdenavel` e `useOrdenacao`).

- Imports novos: `removerParticipantes` (junto aos demais de `../api/client`) e
  `import { plural } from '../lib/plural';`.
- Estado novo: `const [aviso, setAviso] = useState('');` (junto aos demais `useState`).
- Derivados (no bloco de hooks, depois de `visiveis` e **antes** dos early returns
  `if (naoEncontrado)`/`if (carregando)`):

```tsx
const aMarcar = useMemo(
  () => visiveis.filter((p) => !convocadoPorId.has(p.id)).map((p) => p.id),
  [visiveis, convocadoPorId],
);

const aDesmarcar = useMemo(
  () => visiveis.filter((p) => convocadoPorId.has(p.id)).map((p) => p.id),
  [visiveis, convocadoPorId],
);

const pagosVisiveis = useMemo(
  () => visiveis.filter((p) => convocadoPorId.get(p.id)?.pago === true).length,
  [visiveis, convocadoPorId],
);
```

- Handlers (junto de `alternar`):

```tsx
async function marcarTodos() {
  if (!id || processando || aMarcar.length === 0) {
    return;
  }

  if (!window.confirm(`Convocar os ${aMarcar.length} participantes visíveis?`)) {
    return;
  }

  setAviso('');
  setProcessando(true);

  try {
    await convocarParticipantes(id, { participanteIds: aMarcar });
    await carregar();
    setAviso(`${plural(aMarcar.length, 'participante convocado', 'participantes convocados')}.`);
  } catch (error) {
    setErro(apiErrorMessage(error));
  } finally {
    setProcessando(false);
  }
}

async function desmarcarTodos() {
  if (!id || processando || aDesmarcar.length === 0) {
    return;
  }

  const pergunta =
    pagosVisiveis > 0
      ? `Desconvocar os ${aDesmarcar.length} participantes visíveis? ${plural(
          pagosVisiveis,
          'já pagou e será mantido',
          'já pagaram e serão mantidos',
        )}.`
      : `Desconvocar os ${aDesmarcar.length} participantes visíveis?`;

  if (!window.confirm(pergunta)) {
    return;
  }

  setAviso('');
  setProcessando(true);

  try {
    const resultado = await removerParticipantes(id, { participanteIds: aDesmarcar });
    await carregar();

    let texto = `${plural(
      resultado.removidos,
      'participante desconvocado',
      'participantes desconvocados',
    )}.`;

    if (resultado.mantidosPorPago > 0) {
      texto += ` ${plural(resultado.mantidosPorPago, 'mantido', 'mantidos')} porque já ${
        resultado.mantidosPorPago === 1 ? 'pagou' : 'pagaram'
      }.`;
    }

    setAviso(texto);
  } catch (error) {
    setErro(apiErrorMessage(error));
  } finally {
    setProcessando(false);
  }
}
```

- Em `alternar` (checkbox individual), acrescentar `setAviso('');` logo após a guarda `if (!id)`.
- Render: dentro do `<div className="formulario">` existente (jogo + convocados + `Voltar`), depois
  do botão `Voltar`, acrescentar o bloco:

```tsx
        <div className="acoes">
          <button
            type="button"
            onClick={() => void marcarTodos()}
            disabled={processando || aMarcar.length === 0}
          >
            Marcar todos ({aMarcar.length})
          </button>
          <button
            type="button"
            onClick={() => void desmarcarTodos()}
            disabled={processando || aDesmarcar.length === 0}
          >
            Desmarcar todos ({aDesmarcar.length})
          </button>
        </div>
      </div>

      {aviso && <p className="aviso">{aviso}</p>}
```

  (o `</div>` fecha o `.formulario` existente; o `<p className="aviso">` vem antes do `CampoBusca`
  do Spec 280).

- O restante do render (contador, `CampoBusca`, `SeletorOrdenacao`, `TabelaRolavel`, checkbox, selos)
  permanece inalterado.

### `frontend/src/pages/PagamentosPage.tsx` (modificado)

Pré-requisito: Spec 280 implementado (a página já tem `busca`, `visiveis`, `CampoBusca`,
`SeletorOrdenacao`, `CabecalhoOrdenavel`, `useOrdenacao` e o `{aviso && <p className="aviso">}` após
o formulário).

- Imports novos: `useMemo` (react), `desmarcarPagamentos, marcarPagamentos` (junto aos de
  `../api/client`) e `import { plural } from '../lib/plural';`.
- Helper + derivados (depois de `pagamentoDe`; `useMemo` no corpo do componente, sem condicional):

```tsx
function pagoDe(convocado: Convocado): boolean {
  return pagamentoDe(convocado.participanteId)?.pago ?? convocado.pago;
}

const aMarcar = useMemo(
  () => visiveis.filter((c) => !pagoDe(c)).map((c) => c.participanteId),
  [visiveis, pagamentos, convocados],
);

const aDesmarcar = useMemo(
  () => visiveis.filter((c) => pagoDe(c)).map((c) => c.participanteId),
  [visiveis, pagamentos, convocados],
);
```

- Handlers (junto de `marcar`/`desmarcar`):

```tsx
async function marcarTodos() {
  if (!jogoId || processando || aMarcar.length === 0) {
    return;
  }

  if (!window.confirm(`Marcar os ${aMarcar.length} pagamentos visíveis?`)) {
    return;
  }

  setAviso('');
  setProcessando(true);

  try {
    const resultado = await marcarPagamentos(jogoId, { participanteIds: aMarcar });
    await carregarJogo(jogoId);
    setAviso(`${plural(resultado.marcados, 'pagamento marcado', 'pagamentos marcados')}.`);
  } catch (error) {
    setErro(apiErrorMessage(error));
  } finally {
    setProcessando(false);
  }
}

async function desmarcarTodos() {
  if (!jogoId || processando || aDesmarcar.length === 0) {
    return;
  }

  if (!window.confirm(`Desmarcar os ${aDesmarcar.length} pagamentos visíveis?`)) {
    return;
  }

  setAviso('');
  setProcessando(true);

  try {
    const resultado = await desmarcarPagamentos(jogoId, { participanteIds: aDesmarcar });
    await carregarJogo(jogoId);
    setAviso(
      `${plural(resultado.desmarcados, 'pagamento desmarcado', 'pagamentos desmarcados')}: ${
        resultado.reembolsoDevido ? 'reembolso devido' : 'sem reembolso'
      }.`,
    );
  } catch (error) {
    setErro(apiErrorMessage(error));
  } finally {
    setProcessando(false);
  }
}
```

- Render: dentro do `<div className="formulario">` que contém o `<label>Jogo<select>…</select></label>`,
  depois do `</label>`, acrescentar:

```tsx
        {jogoId && !carregando && convocados.length > 0 && (
          <div className="acoes">
            <button
              type="button"
              onClick={() => void marcarTodos()}
              disabled={processando || aMarcar.length === 0}
            >
              Marcar todos ({aMarcar.length})
            </button>
            <button
              type="button"
              onClick={() => void desmarcarTodos()}
              disabled={processando || aDesmarcar.length === 0}
            >
              Desmarcar todos ({aDesmarcar.length})
            </button>
          </div>
        )}
```

- O `{aviso && <p className="aviso">{aviso}</p>}` existente (após o `.formulario`) já exibe o aviso;
  `aviso` continua sendo limpo na troca de jogo (Spec 280). `marcar`/`desmarcar` individuais,
  `CampoBusca`, `SeletorOrdenacao` e a tabela permanecem inalterados.

### `frontend/src/index.css` — NÃO modificado

Nenhuma regra nova: `.formulario`, `.acoes` e `.aviso` já existem. O teto do Spec 270 permanece:
`dist/assets/*.css` ≤ 26.624 bytes minificado e ≤ 6.144 bytes gzip.

## Data Flow

**Convocação — `Marcar todos` (`/jogos/:id/participantes`)**
1. Usuário digita (ou não) na busca → `visiveis` (280); `aMarcar` = ids de `visiveis` fora de `convocadoPorId`.
2. Clique em `Marcar todos (N)` (desabilitado se `N = 0` ou `processando`) → `window.confirm("Convocar os N participantes visíveis?")`.
3. Confirmado → `POST /api/jogos/{id}/participantes` com `{ participanteIds: aMarcar }` (endpoint em lote do Spec 140; 1 requisição).
4. Backend: `ConvocacaoService.AdicionarAsync` (idempotente) → 200 com a lista de convocados.
5. Frontend: `await carregar()` (recarrega `convocados`; `busca` e ordenação preservadas) → `setAviso("N participantes convocados.")`.
6. Rejeitado/erro → `cancel` não chama a API; erro → `setErro(apiErrorMessage(error))`, `processando = false`.

**Convocação — `Desmarcar todos` (`/jogos/:id/participantes`)**
1. `aDesmarcar` = ids de `visiveis` presentes em `convocadoPorId`; `pagosVisiveis` = quantos deles têm `pago === true`.
2. Clique em `Desmarcar todos (M)` → `window.confirm` com a frase base (`Desconvocar os M participantes visíveis?`) + sufixo sobre pagos quando `pagosVisiveis > 0`.
3. Confirmado → `POST /api/jogos/{id}/participantes/remover` com `{ participanteIds: aDesmarcar }` (1 requisição).
4. Backend (`RemoverVariosAsync`): ids não convocados ignorados; pagos mantidos (`mantidosPorPago`); não pagos removidos com pagamento não pago + checkin (`removidos`); um `SaveChangesAsync`; 200 `{ removidos, mantidosPorPago }`; 404 se jogo não existir; 400 para lista vazia.
5. Frontend: `await carregar()` → aviso `R participantes desconvocados.` (+ ` K mantidos porque já pagaram.` quando `K > 0`).
6. Erro → `setErro(...)`; `processando = false`.

**Pagamentos — `Marcar todos` (`/pagamentos`)**
1. `pagoDe(c) = pagamentoDe(c.participanteId)?.pago ?? c.pago`; `aMarcar` = ids de `visiveis` com `!pagoDe(c)`.
2. Clique em `Marcar todos (N)` → `window.confirm("Marcar os N pagamentos visíveis?")`.
3. Confirmado → `POST /api/jogos/{jogoId}/pagamentos/marcar-pago` com `{ participanteIds: aMarcar }` (1 requisição).
4. Backend (`MarcarPagoVariosAsync`): jogo → 404; lista vazia → 400; participante inexistente → 400 `Participante não encontrado.`; não convocado → 400 `Participante não está convocado para este jogo.`; cria/atualiza cada `Pagamento` como pago; um `SaveChangesAsync`; 200 `{ marcados }`.
5. Frontend: `await carregarJogo(jogoId)` → aviso `N pagamentos marcados.`.
6. Erro → `setErro(...)`; `processando = false`.

**Pagamentos — `Desmarcar todos` (`/pagamentos`)**
1. `aDesmarcar` = ids de `visiveis` com `pagoDe(c)`.
2. Clique em `Desmarcar todos (M)` → `window.confirm("Desmarcar os M pagamentos visíveis?")`.
3. Confirmado → `POST /api/jogos/{jogoId}/pagamentos/desmarcar-pago` com `{ participanteIds: aDesmarcar }` (1 requisição).
4. Backend (`DesmarcarPagoVariosAsync`): jogo → 404; lista vazia → 400; só `Pago == true` vira `false` e conta em `desmarcados` (um `SaveChangesAsync` se `desmarcados > 0`); `reembolsoDevido = desmarcados > 0 && agora <= momentoJogoUtc - 48h`; 200 `{ desmarcados, reembolsoDevido }`.
5. Frontend: `await carregarJogo(jogoId)` → aviso `N pagamentos desmarcados: reembolso devido.` ou `...: sem reembolso.`.
6. Erro → `setErro(...)`; `processando = false`.

## Data Structures

### Backend (C# records, JSON camelCase)

| Tipo | Arquivo | Campos | Regras |
|---|---|---|---|
| `RemoverParticipantesRequest` | `Application/Dtos/ConvocacaoDtos.cs` | `List<Guid> ParticipanteIds` | Nulo/vazio → 400; duplicados deduplicados |
| `RemoverParticipantesResponse` | `Application/Dtos/ConvocacaoDtos.cs` | `int Removidos`, `int MantidosPorPago` | `Removidos + MantidosPorPago ≤ ids distintos convocados` |
| `MarcarPagamentosRequest` | `Application/Dtos/PagamentoDtos.cs` | `List<Guid> ParticipanteIds` | Nulo/vazio → 400; todos precisam existir e estar convocados |
| `MarcarPagamentosResponse` | `Application/Dtos/PagamentoDtos.cs` | `int Marcados` | = ids distintos do pedido |
| `DesmarcarPagamentosRequest` | `Application/Dtos/PagamentoDtos.cs` | `List<Guid> ParticipanteIds` | Nulo/vazio → 400 |
| `DesmarcarPagamentosResponse` | `Application/Dtos/PagamentoDtos.cs` | `int Desmarcados`, `bool ReembolsoDevido` | `Desmarcados` = quantos estavam `Pago == true`; `ReembolsoDevido` só true com `Desmarcados > 0` |

### Frontend (`frontend/src/types/index.ts`)

| Tipo | Campos | Uso |
|---|---|---|
| `ParticipantesLoteRequest` | `participanteIds: string[]` | Corpo dos três endpoints em lote |
| `RemoverParticipantesResponse` | `removidos: number`, `mantidosPorPago: number` | Aviso do `Desmarcar todos` em convocação |
| `MarcarPagamentosResponse` | `marcados: number` | Aviso do `Marcar todos` em pagamentos |
| `DesmarcarPagamentosResponse` | `desmarcados: number`, `reembolsoDevido: boolean` | Aviso do `Desmarcar todos` em pagamentos |

Não há estado persistido novo: `aviso` é `useState('')` na `JogoParticipantesPage`; em
`PagamentosPage` o `aviso` existente é reutilizado; `aMarcar`, `aDesmarcar` e `pagosVisiveis` são
derivados de `useMemo`.

## File / Module Layout

**Novos (frontend):** `frontend/src/lib/plural.ts`.

**Modificados (backend):**
`backend/src/CaronaAlvinegra.Application/Dtos/ConvocacaoDtos.cs`,
`backend/src/CaronaAlvinegra.Application/Dtos/PagamentoDtos.cs`,
`backend/src/CaronaAlvinegra.Application/Services/ConvocacaoService.cs`,
`backend/src/CaronaAlvinegra.Application/Services/PagamentoService.cs`,
`backend/src/CaronaAlvinegra.Api/Controllers/JogoParticipantesController.cs`,
`backend/src/CaronaAlvinegra.Api/Controllers/PagamentosController.cs`,
`backend/tests/CaronaAlvinegra.Domain.Tests/ConvocacaoServiceTests.cs`,
`backend/tests/CaronaAlvinegra.Domain.Tests/PagamentoServiceTests.cs`.

**Modificados (frontend):**
`frontend/src/types/index.ts`, `frontend/src/api/client.ts`,
`frontend/src/pages/JogoParticipantesPage.tsx`, `frontend/src/pages/PagamentosPage.tsx`.

**Documentação:** `management/vision.md` (V16), `management/roadmap.md` (linha 290 + grafo),
`management/specs/290-marcar-e-desmarcar-todos/{requirements.md,design.md,task.md}`.

**Não modificados:** `backend/src/CaronaAlvinegra.Domain/**`,
`backend/src/CaronaAlvinegra.Infrastructure/**` (migrations/snapshot), `backend/src/CaronaAlvinegra.Api/Program.cs`,
`backend/tests/CaronaAlvinegra.Domain.Tests/TestFakes.cs`, `frontend/package.json`,
`frontend/src/index.css`, `frontend/src/components/**`, `frontend/src/hooks/**`,
`frontend/src/pages/**` (exceto `JogoParticipantesPage.tsx` e `PagamentosPage.tsx`).

## Testing Strategy

O `frontend/` não tem runner de testes (só `tsc --noEmit` + `vite build`); o backend valida com xUnit.

| # | Comando / Ação | Resultado esperado |
|---|---|---|
| 1 | `env 'PROGRAMFILES(X86)=C:\Program Files (x86)' 'PROGRAMFILES=C:\Program Files' 'PROGRAMDATA=C:\ProgramData' 'APPDATA=C:\Users\<user>\AppData\Roaming' 'LOCALAPPDATA=C:\Users\<user>\AppData\Local' MSBUILDDISABLENODEREUSE=1 dotnet build backend/CaronaAlvinegra.sln` (Lição L1) | 0 erros e 0 avisos |
| 2 | `dotnet test backend/CaronaAlvinegra.sln` (mesmo prefixo L1) | 0 falhas; inclui os 16 testes novos (4 + 12) e os existentes |
| 3 | `grep -n "HttpPost(\"remover\")" backend/src/CaronaAlvinegra.Api/Controllers/JogoParticipantesController.cs` | 1 ocorrência |
| 4 | `grep -n "HttpPost(\"marcar-pago\")\|HttpPost(\"desmarcar-pago\")" backend/src/CaronaAlvinegra.Api/Controllers/PagamentosController.cs` | 2 ocorrências (além das rotas `{participanteId}/...`) |
| 5 | `grep -n "RemoverVariosAsync\|MarcarPagoVariosAsync\|DesmarcarPagoVariosAsync" backend/src/CaronaAlvinegra.Application/Services/*.cs` | os três métodos presentes |
| 6 | `npm run build` em `frontend/` | exit 0 |
| 7 | `wc -c frontend/dist/assets/*.css` e `gzip -c frontend/dist/assets/*.css \| wc -c` | ≤ 26.624 e ≤ 6.144 (CSS sem regras novas) |
| 8 | `git diff --exit-code frontend/src/index.css frontend/package.json backend/src/CaronaAlvinegra.Domain backend/src/CaronaAlvinegra.Infrastructure` | exit 0 (nada mudou) |
| 9 | `grep -n "Marcar todos\|Desmarcar todos" frontend/src/pages/JogoParticipantesPage.tsx frontend/src/pages/PagamentosPage.tsx` | as duas labels em cada página |
| 10 | `grep -n "removerParticipantes\|marcarPagamentos\|desmarcarPagamentos" frontend/src/api/client.ts frontend/src/pages/*.tsx` | funções no client e usos nas duas páginas |
| 11 | Manual — `/jogos/:id/participantes` com base grande: buscar vazio, clicar `Marcar todos (N)` | 1 requisição `POST .../participantes`; lista recarrega; aviso `N participantes convocados.`; botão passa a `(0)` e `Desmarcar todos (N)` |
| 12 | Manual — mesma tela: digitar busca (ex.: `silva`), clicar `Marcar todos` | age só sobre os visíveis; aviso `K participantes convocados.` com K = visíveis não convocados |
| 13 | Manual — mesma tela: com 1 convocado pago entre os visíveis, `Desmarcar todos` | confirmação menciona `1 já pagou e será mantido.`; aviso `R participantes desconvocados. 1 mantido porque já pagou.`; o pago continua convocado |
| 14 | Manual — `/pagamentos` com jogo: `Marcar todos` e `Desmarcar todos` | 1 requisição cada; avisos `N pagamentos marcados.` e `N pagamentos desmarcados: reembolso devido.`/`sem reembolso.`; selos/status atualizam |
| 15 | Manual — cancelar qualquer confirmação | nenhuma requisição e nenhum aviso novo |
| 16 | Manual — viewport ≤ 640px nas duas telas | botões em `.acoes` (wrap), alvos ≥ 44px, sem overflow; `SeletorOrdenacao`/`CampoBusca` do 280 continuam |

## Migration / Rollback

- Sem banco, sem migration, sem dependência e sem regra de negócio nova: os endpoints em lote são
  aditivos e reaproveitam o domínio existente.
- Rollback = reverter o commit: os três endpoints somem (o frontend antigo não os chama), `lib/plural.ts`
  sai, as duas páginas voltam ao estado do Spec 280 e os métodos/endpoints individuais continuam como
  estavam. Nenhum dado persistido é afetado.
