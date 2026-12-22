# Carona Alvinegra Vision

## Product Vision

Web app (back-office) para o **Jones** organizar as vans dos jogos do **Botafogo** para a torcida **"Carona Alvinegra" de Petrópolis**. Substitui o caderninho manual e a lógica de alocação feita à mão, automatizando a distribuição dos torcedores nas vans.

## Target Audience

O **Jones** (organizador), único usuário da v1. Usa o sistema pelo celular e pelo computador para cadastrar participantes, grupos e jogos, marcar pagamentos, rodar a alocação automática e gerar a lista oficial para colar no grupo do WhatsApp. Os torcedores continuam interagindo com o Jones pelo WhatsApp (a v1 não tem portal do torcedor nem processamento de Pix).

## Value Proposition

- **Gestão centralizada:** participantes, grupos, jogos e pagamentos em um só lugar (substitui o caderninho).
- **Alocação automática:** distribuição de grupos em vans/spins seguindo as regras (van ≥12, spin 6, promoção, escalar Jones).
- **Lista oficial pronta:** geração da lista copiável para o WhatsApp no formato oficial.
- **Acesso seguro:** login com usuário e senha (único usuário na v1).

---

## Value Blocks

<!-- Value blocks are added incrementally by /spec-plan and /spec-new. Do not edit manually. -->

### V1: Back-office do Jones
Substitui o caderninho manual e a lógica de alocação feita à mão por um sistema web centralizado. O Jones cadastra participantes, grupos, jogos e marca pagamentos em um único lugar, eliminando o vai-e-vem de "tem vaga?" e o risco de erro do caderninho físico. É uma ferramenta de back-office (só o Jones usa); o contato inicial e o Pix continuam no WhatsApp dele.

**Delivered by:** Spec 40 (crud-participantes-grupos), Spec 50 (gestao-jogos), Spec 60 (marcacao-pagamento)

### V2: Alocação automática de vans
O núcleo do produto: distribuir automaticamente os grupos confirmados em vans (15 lugares) e spins (6 lugares), por jogo e por rota. Mantém a fila de confirmados, empacota grupos inteiros (greedy/first-fit), abre van quando a rota tem ≥12 pessoas, usa spin quando sobra <12, promove spin+lista de espera ≥12 para uma van nova e, quando um grupo não encaixa (ex.: família de 8), escala para o Jones decidir — o sistema nunca divide grupo sozinho.

**Delivered by:** Spec 70 (algoritmo-alocacao)

### V3: Lista oficial para WhatsApp
Gera a lista oficial do jogo no formato exato para colar no grupo do WhatsApp: cabeçalho (competição, data, horário de saída, ponto de embarque, confronto), blocos de van (com responsável marcado como "Resp") e bloco spin, além do rodapé fixo (regras de atraso, drogas, horário de volta e o lema da carona).

**Delivered by:** Spec 80 (lista-oficial), Spec 110 (atribuicao-responsavel-van)

### V4: Acesso autenticado
Protege o back-office com login e senha. Apenas o Jones acessa o sistema (único usuário na v1), autenticado via ASP.NET Core Identity e autorizado nas rotas da API por JWT. Evita que terceiros alterem participantes, pagamentos ou alocações.

**Delivered by:** Spec 30 (autenticacao)

### V5: Fundação técnica e modelo de domínio
Estabelece a fundação técnica e o modelo de domínio: backend .NET 9 em DDD tático (camadas Domain / Application / Infrastructure / API) com EF Core e PostgreSQL, além das entidades do domínio — Participante, Grupo, Van, Spin, Jogo, Pagamento e Lista de espera. É a base sobre a qual todos os outros specs constroem.

**Delivered by:** Spec 10 (fundacao-backend), Spec 20 (modelo-dominio)

### V6: Frontend responsivo
Interface web responsiva (React + TypeScript) que o Jones usa no celular e no PC: shell com navegação e telas para participantes, grupos, jogos, pagamentos, alocação e a lista oficial. Consome a API REST do backend.

**Delivered by:** Spec 90 (frontend-react)

### V7: Deploy em produção
Publica o sistema para uso real do Jones em um VPS Linux, empacotado com Docker (Docker Compose orquestrando backend, frontend e PostgreSQL). Torna a v1 acessível em produção.

**Delivered by:** Spec 100 (deploy)

### V8: Alocação visível e ajustável
Mostra a alocação do jeito que o Jones decide: por rota, com os **nomes das pessoas** em cada van e spin, e um diagnóstico explícito de viabilidade (`12 confirmados → van possível`; `7 confirmados → faltam 5, não cabe na spin`). O Jones cria e remove vans/spins, move grupos ou pessoas individuais e força uma van abaixo de 12 quando ele sabe que mais gente vai pagar. O cadastro deixa de exigir grupo: cada participante tem a própria **rota**, e o grupo (quando existe) mantém a sua, com validação de igualdade.

**Delivered by:** Spec 120 (alocacao-manual), Spec 160 (alocacao-manual-outra-rota)

### V9: Assistência por IA (explicação e copiloto)
O Jones ganha duas assistências opcionais com LLM, sempre em volta do motor determinístico:

- **Explicação da alocação em linguagem natural:** resumo em pt-BR do resultado atual (confirmados/pendentes por rota, pessoas em cada van/spin, escalados), somente leitura e **sem recalcular** nada.
- **Copiloto de operação:** interpreta um comando em pt-BR e propõe chamadas à API existente (`alocar`, criar van/spin, mover), mostrando um diff que só é aplicado depois da confirmação explícita do Jones.

O LLM apenas **interpreta e explica**; o `Alocador` determinístico continua decidindo. Nomes de pessoas e grupos são **pseudonimizados** antes de sair do backend, o provider é configurado por variável de ambiente (OpenAI-compatible, com degradação graciosa) e o sistema continua funcionando normalmente sem IA configurada. No frontend, explicação e copiloto ficam no painel lateral de chat **Biriba** (botão "Situação" + conversa por mensagens). O Biriba também responde perguntas sobre o jogo, mantém memória curta da conversa, oferece atalhos (incluindo "Situação" por rota e lista oficial) e propõe ações de convocação, pagamento, responsável de van e remoção de veículos, sempre com validação determinística e confirmação antes de aplicar.

**Delivered by:** Spec 170 (explicacao-alocacao), Spec 180 (copiloto-operacao), Spec 190 (chat-biriba), Spec 200 (biriba-avancado)

### V10: Modo dia do jogo (check-in de embarque e uso offline)
No dia do jogo, o Jones abre uma tela dedicada no celular para marcar quem embarcou em cada van/spin e acompanhar a contagem ao vivo (X/Y embarcados). O check-in é por pessoa, binário e com horário registrado (UTC). O fluxo funciona mesmo sem sinal: o app é instalável (PWA) e os check-ins feitos offline entram numa fila local e sincronizam quando a conexão volta. O motor de alocação (`Alocador`) e as regras de van/spin não mudam: o modo dia do jogo é uma camada de operação sobre a alocação já existente.

**Delivered by:** Spec 211 (checkin-embarque), Spec 212 (pwa-offline)

### V11: Catálogo de adversários e competições
Adversários e competições deixam de ser texto livre no jogo e viram cadastros próprios — `Adversario` com nome e `Competicao` com nome e código —, ambos editáveis. O Jones escolhe o adversário e a competição de uma lista (cadastrando na hora quando for novo) e cada jogo passa a apontar para esses registros por chave estrangeira, de modo que renomear (`Vasco` → `Vasco da Gama`) corrige o passado e o futuro e o histórico deixa de sofrer com variações de grafia. A lista oficial continua imprimindo o código da competição (`BR-26`) e o nome do adversário. É a base de dados estável (ids em vez de strings) para as features da previsão de demanda.

**Delivered by:** Spec 220 (adversarios-competicoes)

### V12: Previsão de demanda de passageiros e vans
Com base no histórico de embarques (check-ins) por jogo e rota, o sistema estima quantas pessoas vão em cada rota e sugere quantas vans/spins abrir, usando dia do jogo, horário de saída, adversário e competição numa **regressão linear determinística e explicável**. Enquanto não há histórico mínimo de check-ins, responde com a média móvel e informa qual método foi usado (`media-movel` × `regressao`). A sugestão de veículos sai das mesmas regras do domínio (van 15 com mínimo 12, spin 6, sobra 7–11 escala para o Jones) e vem com faixa de erro. A previsão é **consultiva**: o `Alocador` e as regras de van/spin continuam decidindo, e o Biriba responde à pergunta em pt-BR com os números calculados pelo backend (o LLM só narra, nunca calcula).

**Delivered by:** Spec 230 (previsao-demanda)

### V13: Publicação sem servidor no Railway (PaaS)
Coloca o sistema no ar para o Jones sem alugar VPS e sem operar servidor: backend, frontend e previsor de demanda como serviços Docker no Railway (plano Hobby, pago por uso) e PostgreSQL gerenciado no próprio Railway (serviço com volume). A rede privada do Railway liga backend, predictor e banco sem expor portas internas; o TLS e os domínios públicos saem prontos do Railway; o deploy é um `git push` com configuração versionada (`railway.json` por serviço) e segredos somente no painel. O caminho VPS + Docker Compose do Spec 100 permanece documentado como plano B. Diferente do plano free do Render, o Hobby não dorme os serviços (sem cold start); o custo é variável (~US$ 10–18/mês estimado conforme uso, conferir no painel).

**Delivered by:** Spec 260 (deploy-railway)

### V14: Início operacional e uso confortável no celular
A tela inicial deixa de ser o cadastro de grupos e passa a ser um **painel de operação**: o Jones abre o sistema e vê, numa chamada só (`GET /api/painel`), o **próximo jogo** (adversário, competição, data, saída, embarque e contagem regressiva, com destaque no dia do jogo), a **ocupação por rota** (confirmados, pendentes, van possível ou faltam N, com barra e o mínimo de 12), **pagamentos** (pagos de convocados), **check-in** (embarcados de convocados), os próximos jogos e as contagens de cadastros — cada painel com atalho para a tela correspondente já com o jogo selecionado (`?jogo=<id>`). No celular, a navegação vira **barra inferior fixa** (Início, Jogos, Alocação, Pagamentos e um "Mais" em folha), os alvos de toque passam a ≥ 44px, as tabelas viram **cartões** (com ordenação por seletor), o arrasto da alocação ganha sensor de toque (segurar 250 ms) sem bloquear a rolagem, o chat Biriba vira tela cheia com fundo clicável e o acabamento visual (painéis, barras, medalhões, esqueletos de carregamento) é refinado sobre a identidade alvinegra clara. O motor (`Alocador`), as regras 12/15/6 e os endpoints existentes não mudam: o painel só lê e agrega.

**Delivered by:** Spec 270 (painel-inicial-e-mobile)

### V15: Busca e ordenação nas listas
Nas listas de cadastro e seleção do back-office, o Jones pode **digitar parte do nome e ver a lista filtrando enquanto digita** — ignorando acento e caixa (`jose` encontra `José`, `sil` encontra `Silva`) e aceitando várias palavras em qualquer ordem (`jos sil` encontra `José Silva`) — e **organizar as tabelas em ordem alfabética** pelo cabeçalho no desktop ou pelo seletor no celular. A tela de **Participantes do jogo** (convocação), que passa de mil nomes, sai da ordem crua do banco e abre em ordem alfabética com busca ao vivo; **Pagamentos** ganha busca por participante e coluna ordenável; **Jogos** passa a ser pesquisável por adversário/competição e ordenável por adversário ou data; **Adversários** e **Competições** ganham busca por nome (e código) sobre as fichas. O filtro é **no cliente** (cada tela já recebe a lista completa do backend): nenhum endpoint, contrato, schema ou regra de negócio muda, e os quadros operacionais (Alocação, Dia do Jogo, Vans do jogo) ficam como estão.

**Delivered by:** Spec 280 (busca-e-ordenacao-nas-listas)

### V16: Ações em lote: marcar e desmarcar todos
Nas telas de **Participantes do jogo** (`/jogos/:id/participantes`) e **Pagamentos** (`/pagamentos`) o Jones ganha botões de **marcar todos** e **desmarcar todos** para operar em lote sobre a **lista visível** (respeitando a busca): convocar/desconvocar os participantes visíveis e marcar/desmarcar como pago os convocados visíveis. Cada botão mostra a contagem de itens elegíveis (`Marcar todos (12)`), pede confirmação e executa a ação inteira em **uma única requisição**, via endpoints em lote novos (`POST .../participantes/remover`, `POST .../pagamentos/marcar-pago`, `POST .../pagamentos/desmarcar-pago`; convocar em lote já existia). As regras de negócio continuam no backend: quem já pagou **não** é desconvocado (fica e é informado no aviso: `N mantidos porque já pagaram`), o reembolso de 48 h segue calculado no servidor e aparece no aviso do desmarcar, e os endpoints individuais existentes permanecem intactos. É uma ferramenta de produtividade para testar com milhares de pessoas sem tocar no `Alocador`, no schema ou nas regras 12/15/6.

**Delivered by:** Spec 290 (marcar-e-desmarcar-todos)

### V17: Pré-lista de pagos para o grupo
Antes da lista oficial, o Jones precisa mandar no grupo do WhatsApp uma **pré-lista** que mostre **quem já pagou** — na **ordem de pagamento** — e quantas **vans** e **vagas** ainda restam. Ela é diferente da lista oficial: não há alocação por rota/van/spin nem responsável; os nomes entram na ordem em que o pagamento foi marcado e são apenas **agrupados de 15 em 15** sob os blocos `Van 1`, `Van 2`, … O texto é gerado pelo backend de forma determinística, tem **cabeçalho próprio** (competição, data, saída, embarque, `Botafogo x Adversário`) e é aberto num **modal** com botão **Copiar**, direto da tela de **Início** (cartão do próximo jogo) e das **ações** da tela de **Jogos**. Para ordenar por pagamento, `Pagamento` ganha a coluna `PagoEm` (UTC), gravada ao marcar pago e limpa ao desmarcar — uma migração **aditiva** (sem perda de dados).

**Delivered by:** Spec 300 (pre-listas)

### V18: Pessoas do grupo na tela de editar
Na tela **Editar grupo** (`/grupos/:id`), além de nome e rota, o Jones passa a ver **as pessoas do grupo** e a **gerenciá-las ali mesmo**: remover alguém do grupo (o cadastro continua, só sai do grupo) e adicionar participantes da mesma rota que ainda não estão nele. Cada uma das duas listas ganha um **campo de busca por nome** igual ao das outras telas (sem acento/caixa). O backend não muda: `GET /api/grupos/{id}` já devolve `participantes` e `PUT /api/participantes/{id}` já aceita `grupoId` (para entrar ou sair do grupo) com as validações de rota e de capacidade (15). A tela reusa `CampoBusca`, `useBusca`, `TabelaRolavel` e `compararPorNome` — **sem CSS novo** e **sem mudança de API, schema ou backend**.

**Delivered by:** Spec 310 (pessoas-do-grupo)

### V19: Check-in de ida e de volta
No **dia do jogo**, o embarque tem dois momentos: a **ida** e a **volta**. A tela `/dia-do-jogo` passa a mostrar, para cada pessoa de cada van/spin, **duas colunas — `Ida` e `Volta`** — cada uma com o seu botão que marca o embarque **com o horário** (e alterna para desmarcar), exatamente como o botão único de hoje. As duas marcações são **independentes** (dá para marcar a volta sem a ida) e o título de cada veículo passa a mostrar os **dois contadores** (`Van 1 · 3/15 ida · 1/15 volta`). Para isso, `CheckinEmbarque` deixa de ter um único par `Embarcou`/`HorarioCheckin` e passa a ter `EmbarcouIda`/`HorarioIda` (renomeados, preservando os dados) e `EmbarcouVolta`/`HorarioVolta` (novos) — migração com `RenameColumn` + `AddColumn`, aditiva e reversível. A API de check-in ganha o sentido na rota (`.../embarcar/ida|volta`), a fila offline do PWA passa a gravar o sentido, a previsão de demanda continua usando a **ida** como rótulo e o **cartão "Check-in" do painel Início é removido** (não faz mais sentido).

**Delivered by:** Spec 320 (checkin-ida-volta)

### V20: CPF do participante
O cadastro de participante ganha o campo **CPF**, **obrigatório** no cadastro e na edição, com **validação dos dígitos verificadores (módulo 11)** no domínio e **unicidade** garantida por índice único no banco + checagem no serviço (`CPF já cadastrado.`). O banco e a API guardam **apenas os 11 dígitos**; o formulário aceita digitação com ou sem máscara e **exibe mascarado** (`000.000.000-00`). O CPF é digitado **no cadastro** (formulário da listagem) e **na edição** (`/participantes/:id`), e **não é exibido em nenhuma outra tela** nem em nenhuma lista/quadro do sistema (alocação, dia do jogo, convocação, pagamentos, lista oficial, Biriba). A validação de dígitos é **só do backend** (o frontend apenas normaliza para dígitos e mostra a mensagem da API). Os participantes que já existem ficam com `Cpf = null` até serem editados (a coluna nasce nullable e a migração é aditiva, sem backfill).

**Delivered by:** Spec 330 (cpf-participante)

### V21: PDF das vans com nome e CPF
O Jones gera, direto do sistema, um **PDF das vans alocadas** de um jogo com o **nome e o CPF formatado** de cada participante. O PDF é gerado 100% no **backend** (`GET /api/jogos/{jogoId}/vans/pdf`, `application/pdf`) e traz **apenas** a partida (`Botafogo X Adversário`) e a data com o dia da semana — sem competição, saída, embarque, motorista, responsável ou grupo. Depois do cabeçalho vêm as **vans** (numeradas por rota, como na tela `Vans do jogo`), cada uma com a listagem numerada de pessoas (`Nome` + `CPF` formatado `000.000.000-00` ao lado); participantes legados sem CPF aparecem com `—`, vans vazias são omitidas e **spins e não alocados ficam de fora**. Quando não há van com pessoas, o PDF mostra `Nenhuma van alocada.`. O download é disparado por um botão **Gerar PDF** na tela `Vans do jogo` (`/jogos/:id/vans`) e por um botão **PDF das vans** nas ações do próximo jogo no **Início**; nenhuma tela do frontend exibe CPF. Esta é a *spec futura* prevista no Out of Scope do Spec 330 e substitui, **apenas para este PDF**, a restrição de exibição do CPF; a renderização usa **QuestPDF** (licença Community, nova dependência só do backend) e o restante do sistema (lista oficial, pré-lista, Biriba, preditor) não muda.

**Delivered by:** Spec 340 (pdf-vans-cpf)

### V22: Estádio do jogo (cadastro de estádios)
Os **estádios** viram um cadastro próprio — `Estadio` com **nome** e **cidade**, editável e único por (nome, cidade) — e o **jogo** passa a escolher o estádio da partida (obrigatório no cadastro e na edição). O estádio aparece na **lista oficial** e na **pré-lista** como a linha `Estádio: {Nome} ({Cidade})` (entre `Embarque` e `Botafogo x …`), no **PDF das vans** como `Estádio: {Nome} ({Cidade})` abaixo da data, e nas telas: coluna **Estádio** e busca na lista de **Jogos**, select no formulário de criar/editar jogo, selo no **Início** (próximo jogo), linha de info do **Dia do jogo** e cabeçalho de **Vans do jogo**; o card **Cadastros** do Início ganha a contagem de estádios. Renomear o estádio (`Maracanã` → `Maracanãzinho`) corrige o passado e o futuro (FK por id). A coluna `Jogos.EstadioId` nasce **nullable** (migração aditiva, sem backfill): jogos antigos ficam sem estádio e a linha/selo simplesmente não aparece até o jogo ser editado (quando o estádio passa a ser obrigatório); excluir um estádio usado por jogo retorna **409**. O restante (alocação, check-in, Biriba, preditor) não muda.

**Delivered by:** Spec 350 (estadios)

### V23: Fim do jogo e premiação do carona
O jogo ganha um estado **finalizado**: o Jones fecha o jogo (**irreversível**) e nada mais nele pode ser alterado — editar/excluir o jogo, convocar/remover, marcar/desmarcar pago, marcar/desmarcar embarque (ida e volta) e toda a alocação (alocar, vans, spins, responsável, mover) passam a responder `Jogo finalizado. Não é possível alterar.`. A leitura continua livre (alocação, convocação, pagamentos, check-in, lista oficial, pré-lista, PDF, painel) e o painel **Início** deixa de tratar jogo finalizado como próximo jogo.

Com o jogo fechado nasce a **Premiação do Carona**: uma página com o ranking do ano em que cada participante soma **uma partida por jogo finalizado em que embarcou na ida** (check-in). A contagem é **derivada por consulta** — não existe coluna de contador nem rotina de virada: o "zerar no fim do ano" é apenas o filtro pelo **ano da data do jogo** (intervalo UTC, Lições L3/L4), e a divisão de anos na tela entrega o histórico de graça. Só jogo finalizado entra na contagem; excluir um participante apaga o histórico dele (check-ins em cascata).

**Delivered by:** Spec 360 (finalizar-jogo-premiacao)

### V24: Acessos: responsável de van e novos administradores
O sistema ganha **perfis de acesso**. Além do **Jones** (perfil **Admin**), existe o perfil **Responsável**: um login criado pelo Admin e vinculado a um participante. Ao entrar, o responsável cai direto na tela **Dia do jogo**, escolhe um jogo em que aquele participante é o responsável de uma van e vê **apenas a van dele** (nomes e contadores de ida e volta), podendo marcar/desmarcar ida e volta somente das pessoas da sua van — sem acesso a nenhuma outra tela ou endpoint (qualquer outra rota da API responde 403 e a navegação mostra só o Dia do jogo e Sair). O isolamento é garantido no backend: a política padrão de autorização exige o papel Admin, e só ficam abertos ao papel Responsavel a lista dos jogos em que ele é responsável, o recorte da van e os check-ins da sua van; cada escrita valida que o participante pertence à van do responsável, e excluir o usuário invalida o token na hora. O Admin ganha a tela **Acessos** (em Cadastros) para criar e excluir logins de Administrador e de Responsável (escolhendo o participante vinculado, com busca), sem poder excluir a si mesmo nem o último admin. A sessão do login passa a carregar o perfil e o usuário; token antigo sem papel é descartado e exige novo login.

**Delivered by:** Spec 370 (login-responsavel-van)

### V25: Finanças por veículo, por jogo e no geral
O Jones passa a ver o **dinheiro** da operação. Cada jogo ganha uma tela de **Financeiro** com receita, custo fixo dos veículos, custos variáveis lançados à mão e **lucro por veículo**; e uma tela **Finanças** separada soma tudo — **um ano específico** ou a **história toda**. As regras são explícitas e determinísticas: a **receita** é **R$ 65 por participante pago** e o **responsável do veículo é isento** (nunca gera receita, mesmo marcado como pago); cada **van custa R$ 800** e cada **spin R$ 460**; e cada jogo aceita **custos variáveis** (**nome + valor**) lançados enquanto o jogo está aberto — jogo finalizado continua congelado. Os três valores (65 / 800 / 460) são **configuráveis** e cada jogo guarda um **snapshot** dos valores da época, de modo que mudar o preço não reescreve o passado. Os custos variáveis **não são rateados**: o lucro do veículo é a receita dos seus pagantes menos o custo do veículo, e o lucro do jogo desconta também os variáveis; margem e **lucro médio por veículo** aparecem nas telas. O financeiro do jogo é aberto pelo **Início** (herói do próximo jogo) e pelas **ações** da tela **Jogos**. O Biriba ganha a consulta **`financas`** (os números vêm sempre do backend; o LLM só escolhe a consulta — ADR-006). O `Alocador`, as regras 12/15/6, o schema existente e o restante do sistema não mudam.

**Delivered by:** Spec 380 (financas)

### V26: Crédito do participante (1 crédito = 1 viagem)
Quando alguém **paga e não vai** ao jogo, o dinheiro não é devolvido: o participante fica com **1 crédito** — que é **uma viagem**, não um valor em reais (se o preço subir, o crédito continua valendo a viagem inteira). O Jones **cancela a participação** da pessoa no jogo (ela sai da convocação, da alocação e do check-in) e o sistema **pergunta o que fazer com o dinheiro**: **devolver** (o pagamento é apagado e volta a não pago) ou **gerar crédito** (o pagamento fica — a receita fica no jogo onde o dinheiro entrou — e o participante ganha 1 crédito). Quem não estava pago cancela direto, sem pergunta. No próximo jogo em que ela for convocada, o sistema **mostra que ela tem crédito e pergunta se quer usar**: usar marca o pagamento como **pago com crédito** e o participante entra **“de graça”** naquele jogo (o crédito não é receita nova). Desmarcar um pagamento feito com crédito **devolve o crédito** automaticamente; crédito não usado pode ser cancelado; crédito **não expira**; gerar crédito só é possível com o **jogo aberto** (o congelamento do jogo finalizado continua valendo). No **financeiro**, a receita passa a contar somente os pagantes **em dinheiro** e aparecem os contadores de **pagantes com crédito**, **créditos gerados**, **créditos usados** e **créditos em aberto** (o passivo de viagens). O **Biriba** responde “quem tem crédito?” e propõe usar o crédito de alguém. O `Alocador`, as regras 12/15/6, o congelamento do jogo finalizado e o restante do sistema não mudam.

**Delivered by:** Spec 390 (credito-participante)
