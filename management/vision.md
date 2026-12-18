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
