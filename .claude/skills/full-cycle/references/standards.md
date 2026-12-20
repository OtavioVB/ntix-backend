# Padrões do ntix-backend

Linha de base versionada dos padrões, com o que o usuário estipulou ou o repositório mostra até 2026-11-28. Padrões novos entram como regra aplicável no artefato que os faz valer (esta skill, `code-patterns.md`, agente ou hook), e o porquê vai para o ai-memory (skill `project-memory`). Quando uma regra nova altera ou revoga um trecho daqui, ajuste o trecho no mesmo turno e cite a página do porquê na memória.

## Estipulado pelo usuário

### Papéis
- O usuário define regras de negócio e definições de tecnologia. Claude implementa de ponta a ponta.

### Arquitetura
Clean Architecture, seguida sempre à risca, com esta direção de referências:

```
Presentation (WebApi, Workers, Console etc.) -> Application -> Infra
                                                            -> Domain
```

| Camada | Conteúdo |
|---|---|
| Presentation | Apresentação: `WebApi`, `Workers`, `Console` etc. |
| Application | Casos de uso: as regras de negócio de orquestração e a chamada de serviços de domínio, de infraestrutura e externos |
| Infra | Configurações de dependências externas, repositórios etc. |
| Domain | Informações de domínio, objetos de valor, entidades e as regras de cada conceito do domínio |

Regra que pertence a um conceito do domínio, e que outras regras de negócio podem reutilizar, fica no domínio, não no caso de uso. Exemplo: gerar a versão do slug é do `SlugValueObject`; o caso de uso só verifica na base se ela está livre e tenta gravar.

Toda nova aplicação de apresentação referencia apenas `Application`. `Domain` e `Infra` chegam a ela por transitividade.

`Infra` não referencia `Domain`: o repositório troca dados por um modelo de persistência próprio, com tipos primitivos, e a `Application` converte entre a entidade e esse modelo.

### Persistência
- PostgreSQL ([RFC 0006](../../../../docs/rfcs/0006-postgresql-no-lugar-do-sql-server.md)), acessado com SQL nativo e `Npgsql`, sem EF Core, porque performance é critério de implementação ([RFC 0004](../../../../docs/rfcs/0004-sql-nativo-no-lugar-do-ef-core.md)). O SQL Server foi descartado porque a VPS é ARM64.
- Tabelas e índices ficam em scripts na pasta `data/`.
- Unit of Work: o caso de uso faz rollback em qualquer exceção e só faz commit quando a regra de negócio permite a criação.
- Evite consultas com `LIKE`. Prefira consultas exatas sobre índices.
- Mesmo quando um requisito pedir stored procedure dona da transação, mantém-se o SQL nativo com Unit of Work no caso de uso (decidido no REQ1, criação do produtor).
- Evento de integração é gravado na outbox (`outbox.outbox_event`) na mesma transação da operação que o origina. O consumidor só é implementado quando o requisito do sistema de destino existir.

### Exceções
- Toda exceção tratada no caso de uso é devolvida ao controller, exceto o cancelamento da requisição, que é tratado e devolvido com 4XX.

### Observabilidade
- A definição da senha do cliente gera spans, e o dashboard aponta quando as iterações do hash extrapolam.
- Logs, traces e métricas via OpenTelemetry, visualizados no Grafana ([RFC 0005](../../../../docs/rfcs/0005-observabilidade-com-opentelemetry.md)).
- Funil em métricas do Prometheus e dashboard próprio (um contador de solicitações e um de desfechos) só quando o usuário pedir, com motivação de negócio. Consulta de leitura (listagem, detalhe) não tem funil nem painel; seus logs (filtro e quantidade devolvida) continuam.
- Nenhum sinal pode expor dado pessoal completo, nem em mensagem de exceção copiada para um span.

### Integração contínua
- GitHub Actions: build, testes unitários e integrados em paralelo, análise estática e, depois, testes funcionais.
- O job do Sonar roda também os testes do front (`tsc` e `vitest run --coverage`) e envia `web/coverage/lcov.info`: o Quality Gate de 80% vale para o C# e o TypeScript juntos. Cobertura que falta se resolve com teste, não com exclusão (decidido pelo usuário no REQ14, [RFC 0011](../../../../docs/rfcs/0011-cobertura-do-front-no-sonar.md)).
- Na esteira, pacotes npm entram com `npm ci --ignore-scripts`, e os comandos rodam pelos scripts do `package.json` (`npm run ...`), nunca por `npx`, que pode baixar pacote sob demanda (regras S6505 e S8543 do Sonar).
- Jobs de build, testes e análise estática no environment `Staging` do GitHub; o deploy no environment `Production`.
- Valores sensíveis da esteira vêm de secrets do repositório, nunca do arquivo do workflow.
- Deploy em VPS via SSH, depois dos testes: acesso por secrets, variáveis de ambiente geradas no servidor a cada deploy e API em contêiner construído pelo `Dockerfile`.
- O deploy verifica as dependências do servidor e instala o que faltar antes de usá-las.
- O deploy detecta a arquitetura e os recursos do servidor e ajusta imagens e limites a eles. Antes de adotar uma imagem, confira se ela existe para a arquitetura do servidor: a VPS de produção é ARM64.
- Na VPS, o nginx (`gateway/`) publica a API, o frontend e o PgAdmin. Os contêineres, inclusive banco e observabilidade, escutam em `127.0.0.1`.
- Subdomínio novo entra em `CERT_DOMAINS` de `devops/vps/apply-gateway.sh` (o certbot expande o certificado) e precisa existir no DNS antes do deploy.
- PgAdmin em `database.ntix.com.br`: aceita só os IPs do secret `VPS_PGADMIN_ALLOWED_IPS` e conecta com o usuário `ntix_pgadmin`, que lê tudo (`pg_read_all_data`) e só tem UPDATE em `producers.producer`, para aprovar o produtor enquanto não há backoffice. Criado por `devops/postgresql/init-database.sh`. Acesso ao banco pelo navegador nunca usa o usuário `ntix` da API.
- Análise estática em workflow próprio (`static-analysis.yml`), chamado pelo `github-workflows.yml` a cada commit na `main`, com Sonar e cobertura pelo Coverlet ([RFC 0006](../../../../docs/rfcs/0006-analise-estatica-com-sonar-e-coverlet.md)). Exclusões de cobertura, de issues e de duplicação ficam configuradas na pipeline, e a API Key do Sonar vem do GitHub.

### Nomes
- Use o nome mais simples que descreva o negócio: `Customer`, não `CustomerAccount`.

### Regras de negócio
- Não invente regra que não foi estipulada, mesmo que pareça uma proteção técnica, como um limite de tentativas.
- Slug único: o primeiro usa só o nome; se já existir, gera-se uma versão aleatória de 5 letras ou números, verifica-se na base e usa-se a primeira livre. Vale também para o produtor, mesmo que o requisito fale em sufixo sequencial (`-2`, `-3`).
- Slug do produtor é rótulo de subdomínio: no máximo 63 caracteres, contando o sufixo, e nunca uma palavra reservada (que recebe a versão aleatória).
- Produtor: o e-mail do administrador é o mesmo da produtora; o front não pede um segundo e-mail.
- Verificação de e-mail e carteira do produtor ficam para requisitos próprios: no cadastro, só o evento `ProducerRegistered` vai para a outbox.
- Senha do cliente: obrigatória, com ao menos 8 caracteres, uma letra maiúscula, uma minúscula, um número e um símbolo. É persistida como hash que combina a chave privada do servidor com o hash da senha, e cada cliente tem o próprio salt.
- Celular do cliente: opcional, com DDD e número.
- Autenticação do produtor (REQ5): access token JWT curto (15 min) e refresh token rotativo, gravado só como hash e revogável no banco ([RFC 0007](../../../../docs/rfcs/0007-autenticacao-jwt-bearer.md)).
- Autenticação do cliente (REQ12): o mesmo desenho, com refresh token de 30 dias, login por e-mail ou CPF e o claim `actor = CUSTOMER`. Endpoint do comprador usa `[Authorize(Policy = AuthenticationExtensions.CUSTOMER_POLICY)]`, e o `ExecutionUser` é `User.GetCustomerId()`.
- Usuário do produtor `PENDING` (e-mail não verificado) faz login até existir a verificação de e-mail; `BLOCKED` não.
- Login do produtor: no máximo 10 tentativas por e-mail a cada 15 minutos; a partir daí, 429 com `Retry-After` (REQ5).
- Pagamentos (REQ4): por enquanto, o único fornecedor do catálogo é o AbacatePay. As chaves e os métodos de um fornecedor vêm da documentação dele.

### Modo de trabalho
- A jornada de compra (`docs/jornadas/01-compra-do-ingresso.md`) é entregue na ordem do roteiro, um requisito por PR (REQ9 → REQ10 → REQ11 → REQ12 → REQ6 → REQ7 → REQ8 → REQ13). Pedido de implementar um requisito com pré-requisito ainda não entregue começa pelo pré-requisito, sem atalho (decidido no REQ6).
- O front chama a API com `?api=real` (a flag existente em `web/src/api/mode.ts`); não há `?api=live` (confirmado no REQ6).
- Squad multiagente com base no ECC: agente primário `orchestrator` e todos os subagentes em Claude Haiku 5.5 com esforço baixo (estipulado em 2026-11-28; unificado em Haiku 5.5 em 2026-12-01, pedido do usuário).
- Token é recurso crítico: verificação determinística vira hook ou script com saída enxuta em vez de a IA ler saída longa. Push e PR com código alterado exigem `run-tests.sh all` verde e cobertura do código alterado de pelo menos 80%; o status da esteira e do Sonar vem do `pipeline-status`, nunca do log inteiro (estipulado em 2026-11-28).
- Navegação da IA pelo CodeGraph (RFC 0012): só o agente principal consulta o grafo e entrega aos subagentes a lista de arquivos afetados no briefing; não há hook injetando instruções nos subagentes e Grep continua permitido para o que o grafo não vê. CLI instalado por npm global com versão exata (estipulado em 2026-11-28).
- Toda correção de desvio da IA vira guardrail pela skill `self-improvement`; desvio repetido ou mecânico escala para passo de skill ou script (estipulado em 2026-11-28).
- Memória da IA no ai-memory (RFC 0013): regras, padrões, decisões, conhecimentos e guardrails novos são gravados lá pela skill `project-memory`, não neste arquivo nem em skills; dados em `%USERPROFILE%\.ai-memory` (estipulado em 2026-11-28).
- Quando o usuário pedir a implementação sem perguntas, decida pelas estratégias já registradas aqui e no requisito, e registre cada decisão na seção "Decisões tomadas na implementação" do próprio requisito (ex.: REQ4).

### Padrões de código
- Seguir os padrões dos projetos de referência `Tech.Aquisition.Customers` e `ntix`, resumidos em [code-patterns.md](code-patterns.md).
- **Sem tipo primitivo sem objeto de valor.** Dados de entrada e de saída (inputs, outputs, filtros, campos de domínio) são objetos de valor. Tipo primitivo (string, int, Guid, DateTime) exposto só se o usuário negociar. Cada campo tem o seu objeto de valor; um objeto composto só compõe outros objetos de valor, sem repetir validação. (Regra da memória: `_rules/padroes/tipos-primitivos-em-objetos-de-valor.md`.)
- **Consulta não usa `IUnitOfWork`** (só escrita: concorrência, inserção em mais de uma entidade, update ou delete). **Paginação não tem contagem total** de itens nem de páginas: rolagem por `X-Current-Items` e filtros de período. (Regra da memória: `_rules/padroes/consulta-sem-unitofwork-e-sem-contagem.md`.)
- **Antes de adicionar uma estrutura, avalie se ela é realmente necessária.** Um padrão existir na referência não é motivo para trazê-lo: só entra o que o requisito pede ou o que o usuário estipulou. Na dúvida, pergunte. Foi assim que uma camada de feature flag entrou e teve de sair.

### Auditabilidade
- Toda requisição traz as informações auditáveis (`AuditableInfoValueObject`), e o caso de uso as recebe como parâmetro secundário, além do input: `ExecuteAsync(input, auditableInfo, cancellationToken)`.
- Campos: `CorrelationId`, `OriginService`, `ExecutionUser` e `RequestedAt`.

### Logs
- Todo caso de uso registra logs semânticos, com informações relevantes para o negócio (o que foi criado, o que foi recusado e por quê).
- Dado pessoal em log aparece só parcialmente, para atender à LGPD. A ofuscação é um método do value object do dado (`EmailValueObject.GetObfuscatedValue()`, `CpfValueObject.GetObfuscatedValue()`), para o padrão ficar fixo no domínio.

### Escopo de uma entrega
- Endpoint, presentation, casos de uso, infraestrutura e domínio, conforme os padrões estipulados.
- Casos de uso são orquestradores de serviços de domínio, de infraestrutura e externos.
- Testes unitários, integrados, funcionais e de carga.
- Antes de abrir ou atualizar um PR, os testes unitários, integrados, funcionais e do front rodam na máquina pela skill `local-tests`, e as falhas são corrigidas antes do push. Depois, a esteira do PR é acompanhada até ficar verde, e só então o PR é liberado ao usuário (estipulado no REQ4).
- Estruturação ou refatoração do uso de IA (mudanças só em `.claude/`, `CLAUDE.md`, `.mcp.json` e na documentação deles, sem tocar `src/`, `tsts/`, `web/` nem `data/`) não roda os testes locais: as suítes validam o produto, não o ambiente de desenvolvimento do engenheiro. A esteira do PR continua precisando ficar verde (estipulado em 2026-11-28).
- Os testes de carga (k6) são escritos, não executados: precisam da API no ar e dos números do usuário.

### Testes
- Unitários: xUnit, padrão AAA, nomes `Given_[Cenário]_When_[Comportamento]_Should_[ResultadoEsperado]`.
- Integrados: xUnit, usando as dependências criadas, padrão AAA, mesma nomenclatura.
- Funcionais: Reqnroll e Gherkin em português (`# language: pt`), com definições semânticas ao negócio.
- Carga: k6. O cadastro de conta, o cadastro de produtor e a consulta do whitelabel (REQ3) usam o perfil moderado: até 50 usuários virtuais, p95 abaixo de 500 ms e menos de 1% de erros.
- Carga do login do produtor (REQ5): 50 VUs, p95 abaixo de 1 s e menos de 1% de erros, porque o hash da senha é lento de propósito; a renovação usa o perfil moderado. O script cadastra contas suficientes para nenhuma passar do limite de tentativas.

### Pedidos e reserva de estoque (REQ6)
- Reserva sem rotina em segundo plano: o pedido grava `expires_at` (agora + `OrderConfiguration:ReservationMinutes`, 15), e vendidos e reservados são somados na hora (`TicketBatchRepository.GetSalesAsync`): itens de pedidos `PAID` mais os de `PENDING_PAYMENT` com `expires_at` no futuro. `EXPIRED` é derivado na leitura (`Order.GetEffectiveStatus`) e só seria gravado numa próxima escrita do pedido.
- Quem reserva trava antes de somar: `ListByIdsForUpdateAsync(eventId, ids)` devolve só os lotes do evento, em ordem de id, com `FOR UPDATE`, na mesma transação da soma e da gravação do pedido. Nenhuma chamada externa dentro dessa transação.
- Barreira no banco (`data/orders/003`): uma constraint trigger adiada para o COMMIT (`tr_order_item_batch_stock`) trava o lote (`FOR NO KEY UPDATE`, porque a FK do item já segura `KEY SHARE` e `FOR UPDATE` daria deadlock), soma vendidos e reservados com uma consulta nova e recusa com `check_violation` (`ck_order_item_batch_stock`) se passar da quantidade. Vale para qualquer código que grave item sem a trava da aplicação; chegar a ela pelo caminho normal é defeito (500 e alerta). Mudança de status que passe um pedido a `PAID` depois de a reserva ter sido liberada (REQ8) deve passar pela mesma checagem. **Exceção decidida no REQ8 (RN10):** pagamento tardio é honrado mesmo acima do estoque, então a barreira cobre só o `INSERT` de item, e a mudança de status para `PAID` não passa por ela.
- Preço e nome do lote são congelados no item do pedido; o corpo da requisição nunca leva preço.
- Código público de pedido e de ingresso: prefixo, alfabeto sem caracteres ambíguos (`23456789ABCDEFGHJKMNPQRSTUVWXYZ`) e `RandomNumberGenerator`, com índice único e nova tentativa sob savepoint na colisão.
- Recurso do comprador é consultado por `(code, id_customer)`: o de outro comprador responde 404, como inexistente.
- Front (`?api=real`): o recurso criado no servidor fica guardado junto do estado local da tela (ex.: `cart.order`), para recarregar a página reaproveitar a reserva em vez de criar outra; prazo e total vêm do servidor.

### Efetivação por webhook (REQ8)
- Webhook público (`POST api/v1/payment-webhooks/abacatepay`) não tem headers auditáveis: a API gera o `CorrelationId`, com `OriginService = "abacatepay-webhook"` e `ExecutionUser = "abacatepay"`. Exceção registrada no REQ8.
- Ordem fixa: assinatura (HMAC do corpo bruto, chave pública) antes de ler o JSON e de qualquer consulta ao banco; depois o segredo da integração (`WEBHOOK_SECRET`, tempo constante); só então a consulta na fonte com a `API_KEY` da integração que gerou o Pix. Só a fonte confirma.
- Respostas sem corpo: 200 (confirmou, repetido, ignorado, não pago na fonte, valor divergente), 401, 400, 404 (não é reenviado) e 503 (é reenviado). Corpo acima de 64 KB é lido só até o limite e recusado com 400.
- Deduplicação: `INSERT ... ON CONFLICT DO NOTHING` no registro do envelope, dentro da transação do pedido; quem perde a corrida desfaz e responde 200.
- Consulta do AbacatePay (`GET /v2/transparents/check`) **não devolve valor**. A conferência de valor (RN9) compara o valor da cobrança com o total do pedido, ambos gravados na criação (decisão do usuário no REQ8).
- Pedido pago: `OrderPaid` vai à outbox na mesma transação; o evento não leva nome, e-mail nem CPF.

### Pagamento com fornecedor externo (REQ7)
- Fornecedor de pagamento é um adaptador atrás de uma interface em `Infra/Http/Payments` (`IPixChargeClient`, com `ProviderCode`), escolhido pelo código do fornecedor da integração. Fornecedor novo entra com outro adaptador, sem mudar o caso de uso. `HttpClient` tipado por `IHttpClientFactory` ([RFC 0008](../../../../docs/rfcs/0008-microsoft-extensions-http.md)), com tempo limite por tentativa por `CancellationTokenSource`.
- Falha esperada do fornecedor (timeout, rede, não 2XX, corpo sem o Pix) volta no resultado, sem exceção, com um motivo de baixa cardinalidade (`timeout`, `network`, `http_401`, `http_429`, `http_4xx`, `http_5xx`, `invalid_response`); só o cancelamento de quem chamou propaga. Qualquer falha de uma integração passa para a próxima do ranqueamento, até `PaymentConfiguration:MaxProviderAttempts`.
- Credencial de terceiro é decifrada só no momento da chamada, em memória; a chave não aparece em log, métrica, span nem exceção, e o span do fornecedor leva só o código dele e o status HTTP. Dado pessoal do cliente vai ao fornecedor só nos campos que ele exige; `metadata` leva apenas ids de negócio.
- A cobrança é gravada com a integração que a gerou, e a confirmação volta sempre a ela, mesmo que a rota mude depois. O id do pagamento vai ao fornecedor como `externalId`.
- Operação que chama o fornecedor trava o recurso dela (o pedido, `FOR UPDATE`) durante a chamada, então o segundo clique devolve a mesma cobrança. Um caso de uso que abre transação própria (o ranqueamento) roda antes de a transação do pagamento abrir.
- A esteira nunca chama o fornecedor: os testes integrados e funcionais registram o `FakePixChargeClient`. Validação com o sandbox do fornecedor é um roteiro manual em `docs/`.

### Listas públicas (REQ11)
- Paginação por `page` (a partir de 1) e `pageSize` (padrão 20, máximo 50); a resposta traz `items`, `page`, `pageSize` e `totalItems`. Filtro inválido recusa a consulta inteira com uma notificação por filtro.
- Endpoint público de leitura é `[AllowAnonymous]`, aceita `X-Execution-User` opcional e responde com `Cache-Control: public, max-age=15` quando o dado muda com a venda.
- Filtro de texto que precisa ignorar maiúsculas e acentos usa coluna gerada normalizada no banco (`translate(lower(...))`) e consulta exata, sem `LIKE`.

### Resumos, gráficos e situações (REQ14)
- Resumo, composição de vendas e dado de gráfico são calculados na API, nunca no front, e devolvidos de forma performática: estruturas de leitura alimentadas na mesma transação da operação de origem (contadores, tabelas de fatos), com índices e particionamento nativo do PostgreSQL onde a tabela cresce com o tempo. Nada de varrer pedidos a cada leitura, nem de N+1 no front.
- Card de lista mostra só o resumo da entidade; o detalhe (por lote, por venda) é experiência da página própria.
- Situação exibida vem da API. Se a situação que a tela precisa não existe (ex.: `ENDED` após o término do evento), ela é criada no back, não derivada no front.
- Cada entidade do painel tem página própria (lista, `/novo`, `/{id}`, `/{id}/editar`), para o produtor saber qual registro está alterando.
- Receita líquida e taxas só são criadas sob demanda.
- Situação que depende só do relógio (ex.: `ENDED`) é calculada no domínio com o `TimeProvider` (`Event.StatusAt`), e o filtro vira SQL sobre índice com `now` como parâmetro; sem coluna nova nem processo agendado (confirmado no REQ14).
- Tabela de fatos que cresce com o tempo (ex.: `orders.sale_entry`) é particionada por `RANGE` mensal na coluna de data, com partições criadas por script anual em `data/` e uma partição `DEFAULT` de segurança; o insert devolve o `tableoid`, e linha na `DEFAULT` gera log de aviso e métrica. Sem `pg_partman`. Tabelas existentes (`orders.orders`, `order_item`) só são particionadas quando o volume pedir (REQ14).
- Contador de leitura é somado por upsert atômico (`ON CONFLICT DO UPDATE SET x = x + EXCLUDED.x`) na mesma transação da operação de origem, e um script idempotente em `data/` reconcilia o contador com os fatos, com trava exclusiva durante o recálculo (REQ14).

### Texto rico (REQ14)
- Texto formatado pelo usuário (descrição do evento) é gravado como Markdown, editado num editor visual que não mostra a sintaxe e renderizado sem HTML cru, com links só `https` ([RFC 0010](../../../../docs/rfcs/0010-editor-de-descricao-em-markdown.md)).

### Whitelabel (front)
- Cada implantação é whitelabel: a identidade visual vem de uma configuração em runtime, nunca de build. Hoje `web/public/whitelabel.json` (substituído por implantação, sem rebuild); no futuro, a API, apontada por `VITE_WHITELABEL_URL`, no mesmo formato.
- No back-end (REQ3), a configuração é o arquivo `{slug}.json` da produtora (ex.: `ntix.json`) em uma pasta do servidor. Nunca é devolvido como está: a cada consulta é validado contra a estrutura e a resposta sai do modelo tipado.
- Decisões do REQ3, aprovadas pelo usuário: arquivo fora da estrutura devolve 500 sem detalhe (nunca a parte válida); a consulta não verifica a produtora na base; `Cache-Control: public, max-age=300`; rota `/api/v1/producers/{slug}/whitelabel`; o slug de produtora é nome comercial e pode aparecer no log (a regra de não logar slug vale para cliente).
- O arquivo de cada produtora parte de um default de cor em `devops/whitelabel-defaults/` (amarelo, laranja = Ntix, azul, verde, roxo, branco, rosa). Os defaults não são servidos; só `devops/whitelabel/` é montado na API. Default novo entra no teste `Given_DefaultColorFile_When_UsedAsProducerFile_Should_BeServed`.
- O contrato é o tipo `WhitelabelConfig` (`web/src/whitelabel/config.ts`): `brand` (nome, logo, favicon, cor da barra), `colors` (`primary`, `secondary`, `neutral`, `success`, `danger`, `action`), `typography`, `spacing`, `radius`, `motion`. Tudo opcional; o que faltar fica no padrão Ntix de `tokens.css`.
- A configuração sobrescreve só os primitivos (`--n-primary-*`, `--n-secondary-*`, `--n-neutral-*`, `--n-space-*`...). Cenas e componentes referenciam primitivos e semânticos por `var()`, nunca cor literal nem nome de marca (`gold`, `graphite`).
- Campo novo no contrato: tipo em `config.ts`, tradução em `toCssVariables`, valor padrão em `tokens.css` e em `whitelabel.json`, e teste em `whitelabel.test.ts`.
- A configuração é entrada não confiável: valores passam pelo filtro de `toCssVariables` e URLs por `safeAssetUrl` (só https ou caminho do próprio front). Falha ao carregar mantém o padrão; a plataforma sempre abre.

### Dependências
- Dependência nova é responsabilidade de Claude, com explicação prévia e RFC que a justifique.
- As RFCs ficam em `docs/rfcs/`.

## Observado no repositório

- .NET 10 (`net10.0`), `Nullable` e `ImplicitUsings` habilitados, solução em `ntix.slnx`.
- Projetos: `src/WebApi`, `src/Application`, `src/Domain`, `src/Infra`.
- Testes em `tsts/` (é esse o nome da pasta): `UnitTests`, `IntegratedTests`, `FunctionalTests`.
- `WebApi` usa controllers (`AddControllers`/`MapControllers`) e `AddOpenApi`.
- Versões atuais: xUnit 2.9.3, Reqnroll.xUnit 3.3.4, Microsoft.NET.Test.Sdk 17.14.1, coverlet.collector 6.0.4, coverlet.msbuild 6.0.4.
- `devops/docker-compose.yml` sobe as dependências locais; os segredos ficam em `devops/.env`, ignorado pelo Git, com modelo em `devops/.env.example`.
- Bibliotecas de teste NSubstitute e `Mvc.Testing`, asserções com o `Assert` do xUnit ([RFCs](../../../../docs/rfcs)).
- O Dockerfile de uma aplicação copia o `.csproj` de cada projeto de que ela depende antes do `dotnet restore`.

## Interpretações a confirmar

Assumidas por Claude. Valem até o usuário dizer o contrário; ao confirmar, mova para "Estipulado".

- "As dependências criadas" dos testes integrados são as dependências reais do requisito (banco etc.), não dublês.
- Não executar os testes não impede compilar: `dotnet build` é permitido.
- Testes de carga ficam em `tsts/LoadTests/`, que ainda não existe. Ela não entra na solução porque não é um projeto .NET.
- Referências dos testes: `UnitTests` e `IntegratedTests` referenciam `Application`; `FunctionalTests` referencia `WebApi`. As demais camadas chegam por transitividade. Exceção: `UnitTests` também referencia `WebApi`, para testar a regra de autorização que fica na apresentação (`ProducerSlugAuthorizationHandler`, REQ5).
- Headers auditáveis: `X-Correlation-Id`, `X-Origin-Service` e `X-Requested-At` são obrigatórios; `X-Execution-User` é opcional, como o usuário na referência, porque o cadastro é anônimo.
- `ExecutionUser` é um identificador e aparece sem ofuscação nos logs, então quem chama não deve enviar nele um dado pessoal, como um email.
- Slug de cliente não aparece nos logs, porque revela o nome completo do cliente. Slug de produtora pode aparecer (REQ3).
- O Sonar da esteira é o SonarQube Cloud, e a API Key é o secret `SONAR_TOKEN`, exposto ao job como variável de ambiente.
- A esteira gera a cobertura com o `coverlet.collector`, e o `coverlet.msbuild` fica disponível para `dotnet test /p:CollectCoverage=true`.
- Algoritmo da senha: PBKDF2-SHA256 com 600 mil iterações e salt aleatório de 16 bytes, seguido de HMAC-SHA256 com a chave privada (`PasswordConfiguration__PrivateKey`). Só a biblioteca padrão do .NET, sem RFC.
- Símbolo da senha é qualquer caractere que não seja letra, número ou espaço. A senha não tem tamanho máximo, porque nenhum foi estipulado.
- Celular tem exatamente 11 dígitos (2 de DDD e 9 de número), aceita `(`, `)`, `-` e espaços na entrada e é persistido só com dígitos. Não há validação da lista de DDDs nem do nono dígito, e o celular não aparece nos logs.
- O 4XX do cancelamento é o 499, e a exceção que chega ao controller não é capturada e vira 500.
- O número de iterações é fixo, então "extrapolar" é medido pelo tempo do hash: p95 amarelo a partir de 250 ms e vermelho a partir de 500 ms. As iterações ficam no hash, porque gerar o salt não itera.
- Palavras reservadas de slug de produtor (lista definitiva em aberto no requisito): `www`, `api`, `admin`, `app`, `hub`, `produtores`.
- Telefone do produtor é obrigatório e persistido em E.164: com 10 ou 11 dígitos nacionais recebe `+55`; começando com `+`, aceita de 8 a 15 dígitos.
- O front chama a API por CORS, com as origens permitidas em `CorsConfiguration:AllowedOrigins`.
- O controller lê os headers com `[FromHeader]` e o caso de uso valida o `AuditableInfoValueObject`, sem middleware.
- Endpoints do painel do produtor (REQ4 em diante) usam `[Authorize(Policy = ProducerUser)]`, e o `ExecutionUser` vem do `sub` do token, não do header. A validação do JWT entrou no REQ4, e a emissão no REQ5 (`ProducerAccessTokenIssuer`, na `Application`, com a mesma `JwtConfiguration` da validação).
- Caso de uso que depende do relógio (expiração, janela de tentativas) recebe `TimeProvider` por injeção (`TimeProvider.System` na DI), e o teste usa o `FakeTimeProvider` de `tsts/UnitTests/Support`, sem pacote novo (REQ5).
- Decisões do REQ5 (limite de tentativas sem `System.Threading.RateLimiting`, `Retry-After`, códigos, concorrência da renovação, front): na seção "Decisões tomadas na implementação" do requisito.
- Carga do REQ4: perfil moderado nos endpoints da aba Integrações, como o requisito propôs. O p95 < 50 ms do ranqueamento é medido no REQ7.
- Demais decisões do REQ4 (FK, `valueHint`, `PUT` parcial, trava da rota, métrica de ranqueamento vazio): na seção "Decisões tomadas na implementação" do requisito.

## Decisões em aberto

Pergunte ao usuário quando um requisito depender de uma delas. Não presuma a resposta.

1. **Carga em novos fluxos**: o perfil moderado foi definido só para o cadastro de conta. Pergunte o perfil de cada novo fluxo.
