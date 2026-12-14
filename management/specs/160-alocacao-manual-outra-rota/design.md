# Spec 160: Mover pessoa manualmente para van/spin de outra rota — Design

## Design Approach

A exceção é **de apresentação + uma validação no serviço**: a regra "por rota" continua valendo na alocação
automática (`Alocador`, `ConstruirUnidadesAsync`) e no "Não alocados"; só o `MoverAsync` (ajuste manual)
deixa de exigir que a rota do participante seja igual à rota do destino.

```
Automático:  unidades por rota -> Alocador -> Alocacao(rota)   (inalterado)
Manual:      POST /mover { destino: van|spin de qualquer rota } (sem checagem de rota)
             POST /mover { destino: fora }  -> Escalar na rota do próprio participante
```

## Backend

### `backend/src/CaronaAlvinegra.Domain/Entities/Alocacao.cs`

`RemoverParticipantes` passa a remover os ids também de `ParticipantesEscalados` (era só vans e spin).
Com isso, mover alguém de uma rota para um veículo de outra limpa a marca de "confirmado sem vaga" na rota
de origem. `RemoverEscalado` deixa de existir (ficou sem uso — o serviço não precisa mais chamar nada no
destino).

```csharp
public void RemoverParticipantes(IEnumerable<Guid> participanteIds)
{
    var ids = participanteIds.ToList();

    foreach (var van in _vans)
        van.RemoverParticipantes(ids);

    Spin?.RemoverParticipantes(ids);

    var remover = ids.ToHashSet();
    _participantesEscalados.RemoveAll(id => remover.Contains(id));
}
```

### `backend/src/CaronaAlvinegra.Application/Services/AlocacaoService.cs` — `MoverAsync`

Ordem final (o resto do método não muda):

1. validações existentes: `destinoId` obrigatório para van/spin, `fora` sem `destinoId`, destino existente;
2. **sem** validação de rota para `van`/`spin` (a remoção da checagem é a regra do spec);
3. `fora` com participantes de rotas diferentes → `DomainException("Participantes de rotas diferentes.")`;
4. `RemoverParticipantes(ids)` em **todas** as alocações do jogo;
5. insere no destino (`VanAlocada.AdicionarParticipantes` valida a capacidade; `SpinAlocado` idem);
6. `fora` → `Escalar(ids)` na `Alocacao` da rota de `participantes[0]`.

Mensagens: mantidas as existentes (`Van lotada: capacidade 15.`, `Spin lotada: capacidade 6.`,
`Destino não encontrado neste jogo.`, `Destino é obrigatório.`, `Informe ao menos um participante.`,
`Participante não encontrado.`) e a nova `Participantes de rotas diferentes.`. A mensagem
`Participante de outra rota.` deixa de existir.

## Frontend

### `frontend/src/pages/AlocacaoPage.tsx`

- `Coluna.valido`: `fora` exige mesma rota; van/spin exigem apenas vaga
  (`dados.ocupacao < dados.capacidade`), independente da rota.
- `aoTerminarArrasto`: remove o bloqueio por rota; mantém o bloqueio de capacidade e adiciona
  `destino.tipo === 'fora' && destino.rota !== ativo.rota` →
  `Não alocados é apenas da rota do participante.`
- `PessoaArrastavel` recebe `rota={rotaDoParticipante(id) ?? rota}` (rota **da pessoa**, não do cartão), para
  o destino `Não alocados` válido ser o da rota dela.
- `destinos(rota)`: além de `Não alocado` + vans + spin da própria rota, inclui vans e spin das outras
  `alocacoes`, rotulados com a rota (`Van 1 (Quitandinha)`, `Spin (Quitandinha)`).
- `rotaDoParticipante(id)`: `participantePorId.get(id)?.rota ?? null`.
- Nas listas de van e spin, quando `rotaDoParticipante(id) !== rota`, renderiza
  `<span className="selo selo-rota">{rota}</span>` ao lado do nome (reaproveita o selo do Spec 150).

### `frontend/src/pages/JogoVansPage.tsx`

- `rotaDeOrigem(participanteId, rota)` → rota do participante quando difere da rota do veículo; o `<li>` da
  van e da spin mostra `<span className="selo selo-rota">{rota}</span>`. Tela continua somente leitura.

## Data Flow

```
Arrastar pessoa (Bingen) para Van 1 (Quitandinha)
  -> moverParticipantes(jogoId, { participanteIds:[id], destino:'Van', destinoId })
  -> MoverAsync: remove de todas as posições -> van.AdicionarParticipantes([id]) (capacidade 15)
  -> resposta AlocacaoResponse[] -> recarregar() -> selo "Bingen" na pessoa
```

## Testing Strategy

| # | Comando / caso | Resultado esperado |
|---|---|---|
| 1 | `dotnet test backend/tests/CaronaAlvinegra.Domain.Tests` | 0 falhas |
| 2 | `MoverAsync_ParticipanteDeOutraRota_EntraNaVanDeDestino` | pessoa na van da outra rota; fora de `ParticipantesEscalados` da origem |
| 3 | `MoverAsync_ParticipanteDeOutraRota_EntraNaSpinDeDestino` | pessoa na spin da outra rota; idem |
| 4 | `MoverAsync_ParticipantesDeRotasDiferentesParaFora_LancaDomainException` | 400 `Participantes de rotas diferentes.` |
| 5 | `MoverAsync_VanLotada_*` (existente) | 400 `Van lotada: capacidade 15.` |
| 6 | `npm run build` em `frontend/` | exit 0 |
| 7 | Manual: arrastar pessoa de Bingen para van de Quitandinha | drop aceito + selo `Bingen`; recalcular volta ao padrão por rota |
