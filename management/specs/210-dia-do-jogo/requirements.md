---
name: dia-do-jogo
status: verified
references: V10
---

# Spec 210: Modo dia do jogo — guarda-chuva (contrato e integração)

## Value Delivery

> **V10: Modo dia do jogo (check-in de embarque e uso offline)**
>
> No dia do jogo, o Jones abre uma tela dedicada no celular para marcar quem embarcou em cada van/spin e acompanhar a contagem ao vivo (X/Y embarcados). O check-in é por pessoa, binário e com horário registrado (UTC). O fluxo funciona mesmo sem sinal: o app é instalável (PWA) e os check-ins feitos offline entram numa fila local e sincronizam quando a conexão volta. O motor de alocação (`Alocador`) e as regras de van/spin não mudam: o modo dia do jogo é uma camada de operação sobre a alocação já existente.

**Esta spec é o guarda-chuva da V10.** Não cria código de produção: fixa o **contrato de integração** entre os dois specs filhos, a **ordem de entrega** e a **verificação integrada**.

| Spec filho | Escopo | Estado de referência |
|---|---|---|
| **211** (`checkin-embarque`) | entidade + migração + endpoints de check-in + tela `/dia-do-jogo` | já especificado e verificado |
| **212** (`pwa-offline`) | manifest, service worker, cache, fila local de check-ins e sincronização | a especificar/implementar |

## Functional Requirements

### FR-001: Decomposição em dois filhos e ordem de entrega

- [ ] A V10 é entregue por exatamente dois specs filhos: **211** (check-in online) e **212** (PWA offline), implementados nessa ordem; nenhum arquivo de código de produção é criado por este spec 210.
- [ ] `management/specs/211-checkin-embarque/` contém `requirements.md`, `design.md` e `task.md`, e a linha `| 211 | checkin-embarque |` de `management/roadmap.md` está em `audited` **antes** de qualquer código da 212 ser escrito.
- [ ] `management/specs/212-pwa-offline/` contém `requirements.md`, `design.md` e `task.md`, e a linha `| 212 | pwa-offline |` existe em `management/roadmap.md`.
- [ ] Nenhum arquivo de `backend/src/CaronaAlvinegra.Domain/Services/` (`Alocador.cs`, `UnidadeAlocacao.cs`) foi modificado pelos commits de 211/212 (`git log --name-only -- backend/src/CaronaAlvinegra.Domain/Services/` não lista commits dessas specs).

### FR-002: Contrato de idempotência dos endpoints de check-in (retry-safe)

- [ ] O contrato HTTP é exatamente o da Spec 211 e não muda na 212: `GET /api/jogos/{jogoId}/checkins`, `POST /api/jogos/{jogoId}/checkins/{participanteId}/embarcar` e `POST /api/jogos/{jogoId}/checkins/{participanteId}/desembarcar`, com `CheckinResponse` = `{ participanteId, jogoId, embarcou, horarioCheckin }` e códigos `200` / `400` (não convocado) / `404` (jogo ou participante inexistente).
- [ ] `embarcar` é idempotente: chamar duas vezes o mesmo par (jogo, participante) devolve `200` nas duas e mantém o `horarioCheckin` da **primeira** chamada.
- [ ] `desembarcar` é idempotente: chamar duas vezes devolve `200` nas duas com `{ "embarcou": false, "horarioCheckin": null }`; chamar sem registro existente também devolve `200` com o mesmo corpo, sem gravar.
- [ ] `dotnet test backend/tests/CaronaAlvinegra.Domain.Tests` passa incluindo `MarcarEmbarqueAsync_Repetido_MantemHorarioOriginal` e `DesmarcarEmbarqueAsync_SemRegistro_RetornaEmbarcouFalseSemGravar`.
- [ ] Nenhum endpoint novo é criado pela 212: a fila offline reusa os três endpoints acima.

### FR-003: Fila offline persistente e FIFO (contrato da 212)

- [ ] Uma ação de check-in/descheck-in feita **sem resposta HTTP** (erro de rede: `axios` sem `error.response`) é gravada numa fila local persistente em `localStorage` sob a chave `carona.checkins.fila`, com o formato de `ItemFilaCheckin` definido no design (`id`, `jogoId`, `participanteId`, `acao`, `criadoEm`).
- [ ] A fila é um array JSON em ordem cronológica (novos itens no fim) e é **global** (não é limpa ao trocar de jogo) e **sobrevive a recarregar a página e a fechar o app**.
- [ ] O envio (flush) processa sempre do início da fila (índice 0) e um item por vez, nunca em paralelo.
- [ ] O flush é disparado: (a) no evento `online` do `window`; (b) na carga do app quando existe token (`getToken()` não nulo); (c) após o login bem-sucedido.
- [ ] Resultado do envio de um item: `2xx` → remove o item da fila e atualiza o estado local com o `Checkin` devolvido, seguindo para o próximo item; `400` → remove o item, exibe `apiErrorMessage(error)` na área de erro da tela e segue para o próximo; `401` → **para** o flush e mantém o item (o interceptor global do `client.ts` já trata o redirecionamento para `/login`); `404` → **para** o flush e mantém o item (rollback do backend não descarta dados); sem resposta HTTP ou `5xx` → **para** o flush e mantém o item na fila.
- [ ] Um único flush pode estar em andamento por vez (guarda booleana); chamadas concorrentes de gatilho não duplicam envios.

### FR-004: Estado efetivo e marcação de pendência na tela (supersede parcial da 211 FR-008)

- [ ] Para cada `participanteId` exibido na tela `/dia-do-jogo`, o estado efetivo é: se existe item na fila para o par (jogo selecionado, participante) → `embarcou = (último item desse par na fila).acao === 'embarcar'` e `pendente = true`; caso contrário → o valor do mapa de check-ins vindo do servidor (`checkins[participanteId]`) e `pendente = false`.
- [ ] A contagem `X/Y embarcados` de cada veículo usa o estado efetivo (inclui os check-ins pendentes da fila).
- [ ] Pessoa com `pendente = true` recebe no botão as classes `embarque-pessoa pendente` (somadas a `embarcado` quando a ação pendente é `embarcar`) e exibe `Pendente` em `.embarque-marca`; ao ser confirmada pelo servidor (`2xx`), a classe `pendente` some e o rótulo volta ao da 211 (`Embarcou HH:MM` ou `Embarcar`).
- [ ] Com a ação enviada **com** resposta HTTP de erro (`400`, `404`, `5xx`), o comportamento continua sendo o da 211 FR-008: nada muda no estado local e `apiErrorMessage(error)` é exibido.
- [ ] Com a ação **sem resposta HTTP**, o estado local muda na hora (otimista) e a ação entra na fila (FR-003) — este é o único ponto em que a 212 diverge da 211 FR-008.

### FR-005: App instalável e tela operável offline

- [ ] O app é instalável: `frontend/public/manifest.webmanifest` com `name: "Carona Alvinegra"`, `short_name: "Carona"`, `start_url: "/"`, `display: "standalone"`, `background_color` e `theme_color` iguais ao token `--ink` (`#0b0b0d`) e um ícone SVG em `frontend/public/icone.svg` (`sizes: "any"`, `type: "image/svg+xml"`).
- [ ] `frontend/index.html` referencia o manifest (`<link rel="manifest" href="/manifest.webmanifest" />`) e o `theme-color`.
- [ ] `frontend/public/sw.js` é um service worker escrito à mão (sem `vite-plugin-pwa` ou qualquer pacote novo), registrado em `frontend/src/main.tsx` apenas quando `import.meta.env.PROD` é verdadeiro.
- [ ] Depois de ao menos um carregamento online bem-sucedido, abrir `/dia-do-jogo` **sem rede** exibe a tela com a lista de jogos, o jogo selecionado, os veículos e os check-ins do último carregamento (o service worker serve o app shell e responde `GET /api/**` com o cache quando a rede falha).
- [ ] O jogo selecionado é persistido em `localStorage` sob a chave `carona.diaDoJogo.jogoId` e restaurado ao abrir a tela (inclusive offline); quando o valor persistido não existe na lista de jogos, o seletor permanece vazio (`Selecione…`).
- [ ] Requisições de escrita (`POST`/`PUT`/`DELETE`) nunca são servidas do cache.
- [ ] Nenhuma requisição a domínio externo é feita pelo service worker (apenas same-origin).
- [ ] Em **origem insegura** (ex.: `http://192.168.0.192`, onde `'serviceWorker' in navigator` é falso ou `register()` rejeita, e `crypto.randomUUID` não existe) o app não lança exceção: nenhum service worker é registrado, o `id` do item de fila usa o fallback do design e o fluxo online da 211 continua idêntico.

### FR-006: Critério de conclusão do guarda-chuva

- [ ] O spec 210 só passa a `audited` quando 211 **e** 212 estiverem `audited` no `management/roadmap.md` e o roteiro de verificação integrada do design (itens 1–8) tiver sido executado com sucesso.
- [ ] O resultado do smoke integrado é registrado em `deploy.md` (data, comandos e saídas), no mesmo formato do registro do Spec 100.
- [ ] `management/vision.md` mantém a V10 com `**Delivered by:** Spec 211 (checkin-embarque), Spec 212 (pwa-offline)` e ambos os filhos constam como `audited`.

### FR-007: Rollback independente dos filhos

- [ ] Reverter apenas o frontend (212) mantém o check-in online da 211 funcionando, pois a 212 é aditiva no frontend e reusa os mesmos endpoints.
- [ ] Reverter apenas a 211 (backend) não quebra o app servido pela 212: a fila offline continua enfileirando e o flush para (item mantido) quando o endpoint não existe (`404`), sem descartar dados silenciosamente.
- [ ] Nenhuma das duas specs altera tabelas existentes: a única alteração de banco é a criação de `CheckinsEmbarque` (Spec 211), revertida com `DROP TABLE "CheckinsEmbarque"`.

## Non-Functional Requirements

### NFR-001: Build e testes globais

- [ ] `dotnet build backend/CaronaAlvinegra.sln` com 0 erros.
- [ ] `dotnet test backend/tests/CaronaAlvinegra.Domain.Tests` com 0 falhas.
- [ ] `npx tsc --noEmit` em `frontend/` com exit 0.
- [ ] `npm run build` em `frontend/` com exit 0.

### NFR-002: Sem novas dependências

- [ ] `frontend/package.json` sem entradas novas em `dependencies`/`devDependencies` (nem `vite-plugin-pwa`).
- [ ] Nenhum `PackageReference` novo nos `.csproj` do backend.

### NFR-003: Rede e privacidade

- [ ] O service worker só intercepta requisições same-origin (mesma origem do app).
- [ ] Nenhuma resposta de escrita HTTP é armazenada em cache.
- [ ] Nenhum dado de participante é enviado para fora do backend (V10 não introduz LLM nem serviço externo).

### NFR-004: Datas em UTC

- [ ] `ItemFilaCheckin.criadoEm` é gravado com `new Date().toISOString()` (sempre UTC, sufixo `Z`).
- [ ] `CheckinResponse.horarioCheckin` vem do backend já em UTC (`DateTime.UtcNow`, Spec 211) e a 212 não o reescreve ao reconciliar o estado local (L3, L4).

### NFR-005: Rastreabilidade documental

- [ ] Os arquivos `requirements.md` de 211 e 212 referenciam `V10` no frontmatter e citam o spec 210 como guarda-chuva.
- [ ] `management/roadmap.md` lista `210`, `211` e `212` com a referência `V10` (e `child of 210` nos filhos).

## Constraints

- DDD tático (ADR-001) e JWT (ADR-004): o contrato da 211 não é alterado pela 212.
- KISS/DRY (arch.md): fila em `localStorage` com JSON simples; service worker escrito à mão, sem biblioteca; nenhuma abstração nova no backend.
- O motor determinístico (`Alocador`) e as regras de van/spin não mudam (V10).
- Documentos escritos para execução autônoma por IA (arch.md, princípio 4).
- Comandos `dotnet` no Windows com o workaround do L1; datas sempre em UTC (L3/L4).
- **Contexto seguro:** service worker, instalação do PWA e `crypto.randomUUID` exigem HTTPS ou `http://localhost`. O deploy atual (Spec 100) serve HTTP na porta 80, então na LAN por IP o app opera no modo online da 211; publicar com HTTPS é pré-requisito para a PWA em produção e está fora do escopo de 211/212.

## Edge Cases & Error States

- Check-in offline de pessoa que, no servidor, já está embarcada → o reenvio é idempotente: o servidor mantém o `horarioCheckin` original e a resposta reconcilia o estado local.
- Check-in offline de pessoa que foi desconvocada no servidor → o flush recebe `400` `{"message":"Participante não está convocado para este jogo."}`, remove o item e exibe a mensagem; nada é reenviado em loop.
- Token expirado (8h) ao sincronizar → `401`; o flush para, os itens permanecem na fila e o app redireciona para `/login`; após novo login o flush é retentado.
- Sem rede ao abrir o app pela primeira vez (nunca carregou online) → o service worker não tem cache; a tela mostra o erro de rede da 211 (`apiErrorMessage`), sem quebrar.
- App aberto offline, jogo trocado, check-ins feitos, app fechado e reaberto ainda offline → fila preservada (`localStorage`), estado efetivo reconstruído a partir da fila + cache.
- Ação pendente seguida da ação contrária para a mesma pessoa → os dois itens ficam na fila na ordem; o estado efetivo usa o **último** item do par; o flush envia ambos em ordem e o resultado final é o do servidor.
- Dois check-ins offline seguidos para pessoas diferentes → enviados em FIFO, um por vez; falha de rede no meio para o flush mantendo o restante.
- Valor em `carona.checkins.fila` corrompido (JSON inválido) → o reader trata como fila vazia e regrava `[]`, sem lançar exceção.
- Jogo selecionado persistido (`carona.diaDoJogo.jogoId`) aponta para jogo inexistente → o seletor fica em `Selecione…`.
- Service worker antigo com cache de versão anterior → a nova versão do `sw.js` assume no próximo carregamento (versionamento do nome do cache no 212).
- Origem insegura (`http://<ip-da-lan>`): sem service worker o app shell não é cacheado, então recarregar a página sem rede falha; com a tela aberta, porém, a fila offline continua funcionando (enfileira e sincroniza normalmente).

## Dependencies

- Spec 211 (checkin-embarque) — contrato HTTP e tela `/dia-do-jogo` (verificado).
- Spec 212 (pwa-offline) — manifest, service worker, fila e sincronização (a criar).
- Spec 100 (deploy) — Docker Compose, nginx e migração no startup.
- Spec 120/160 (alocação por van/spin) — `GET /api/jogos/{id}/alocacao` consumido pela tela.
- Spec 140 (convocacao-jogo) — convocação e `JogoVansPage` como padrão visual.
- Spec 150 (design-system-ui) — tokens de CSS.
- Spec 190 (chat-biriba) — `Layout.tsx`/nav.

## Out of Scope

- Implementação de código neste spec (tudo vive em 211 e 212).
- Push notifications, lembretes ou avisos automáticos.
- Sincronização em background (`Background Sync API`), fila compartilhada entre dispositivos ou resolução de conflitos multiusuário.
- Terceiro estado de check-in (faltou/não apareceu), relatórios de embarque, CSV.
- Portal do torcedor, auto-inscrição, QR code, app nativo.
- Alterar alocação (mover pessoas entre vans) a partir do modo dia do jogo.
