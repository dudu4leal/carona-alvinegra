---
name: alocacao-manual-outra-rota
status: implemented
references: V8
---

# Spec 160: Mover pessoa manualmente para van/spin de outra rota

## Value Delivery

> **V8: Alocação visível e ajustável**
>
> O Jones pode colocar **manualmente** uma pessoa de Bingen numa van de Quitandinha (e vice-versa) — o caso
> real de quem vai no carro que sai do outro ponto de embarque. A **alocação automática continua separando
> por rota**; a exceção existe só no ajuste manual e a tela marca a rota de origem da pessoa.

**Problema:** o `POST /api/jogos/{jogoId}/alocacao/mover` recusava qualquer destino de rota diferente
(`Participante de outra rota.`) e a tela bloqueava o arrasto entre rotas. Quando alguém precisa ir na van da
outra rota, o Jones não tem como registrar isso.

## Supersessions

| Spec | Regra substituída |
|---|---|
| 120 | `MoverAsync` recusava destino de outra rota (`Participante de outra rota.`); o arrasto entre rotas era bloqueado no cliente. Van/spin passam a aceitar pessoa de outra rota **no modo manual** |

## Functional Requirements

### FR-001: Mover manualmente para van/spin de qualquer rota

- [ ] `POST /api/jogos/{jogoId}/alocacao/mover` aceita `destino: "van" | "spin"` cujo veículo pertence a
      **qualquer** rota do jogo; a requisição não retorna mais 400 por divergência de rota.
- [ ] A capacidade continua sendo validada no destino:
      `Van lotada: capacidade 15.` / `Spin lotada: capacidade 6.` (400).
- [ ] Destino inexistente continua 400 `Destino não encontrado neste jogo.`
- [ ] Antes de inserir, a pessoa é removida de **todas** as posições do jogo — van, spin e
      `ParticipantesEscalados` da rota de origem —, então ela não aparece duplicada na tela.
- [ ] A rota do cadastro do participante **não** é alterada: muda apenas onde ele está alocado.
- [ ] `ResponsavelId` da van de origem volta a `Guid.Empty` quando o responsável é movido (regra do Spec 120
      preservada).

### FR-002: "Não alocados" continua sendo da rota da pessoa

- [ ] `destino: "fora"` escala os participantes na `Alocacao` da **própria rota** deles.
- [ ] Lote com participantes de rotas diferentes em `destino: "fora"` retorna 400
      `Participantes de rotas diferentes.` (evita escalar alguém na rota errada).

### FR-003: Alocação automática inalterada

- [ ] `Alocador` e `ConstruirUnidadesAsync` continuam montando unidades **por rota** (grupo inteiro/grupo
      parcial/solo), sem considerar a exceção manual.
- [ ] `POST /alocar` continua recriando a alocação por rota e, como antes, descarta os ajustes manuais
      (com a confirmação da tela).

### FR-004: Tela de alocação

- [ ] Arrastar uma pessoa para van/spin de outra rota é **válido** (borda de destino disponível/verde);
      o drop chama `mover` normalmente.
- [ ] Arrastar para `Não alocados` de outra rota é bloqueado no cliente, sem requisição, com a mensagem
      `Não alocados é apenas da rota do participante.`
- [ ] O seletor `Mover grupo inteiro…` lista vans/spins da própria rota e das outras rotas, com a rota entre
      parênteses quando o destino é de outra rota (ex.: `Van 1 (Quitandinha)`).
- [ ] Pessoa alocada em van/spin de outra rota exibe o selo `selo-rota` com a rota de origem, tanto na tela de
      alocação quanto em `Ver vans` (`/jogos/{id}/vans`).
- [ ] Pendentes de pagamento continuam não arrastáveis.
- [ ] A lista oficial (`GET /api/jogos/{id}/lista`) lista a pessoa no bloco da van em que ela está, cujo
      cabeçalho mostra a rota do veículo.

## Non-Functional Requirements

- [ ] `dotnet test` verde (inclui: outra rota em van, outra rota em spin, rotas mistas para `fora`).
- [ ] `npm run build` em `frontend/` exit 0.
- [ ] Nenhum endpoint novo e nenhuma mudança de contrato: mesmo `POST /mover`, mesmas respostas.
- [ ] Nenhuma migração, mudança de domínio persistido ou de schema.

## Out of Scope

- Mudar a regra automática para considerar a exceção manual (o automático segue por rota).
- Trocar a rota do cadastro do participante ou do grupo ao mover.
- Arrastar grupo inteiro para van de outra rota (o seletor move o grupo; o arrasto continua por pessoa).
- "Não alocados" compartilhado entre rotas.
