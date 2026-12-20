# Padrões de código

Extraídos dos projetos de referência indicados pelo usuário (`C:\Users\otavi\OneDrive\Desktop\Tech.Aquisition.Customers` e `C:\Users\otavi\OneDrive\Desktop\ntix`). Consulte os arquivos deles quando precisar de um exemplo completo, e avalie se a estrutura é necessária antes de trazê-la. No ntix-backend os projetos se chamam `WebApi`, `Application`, `Domain` e `Infra`, e o namespace segue a pasta (`Application.UseCases.CriarPedido.Inputs`).

## Geral

- Código em inglês. Mensagens de notificação ao usuário e logs em português.
- Namespace de arquivo (`namespace X;`), classes `sealed` por padrão, campos `_camelCase`, dependências por construtor.
- Argumentos nomeados em chamadas com vários parâmetros.
- Constantes em `SCREAMING_SNAKE_CASE`. Enums de negócio também, com valores explícitos começando em 1.

## Estrutura de pastas

```
Domain/
  BoundedContexts/<Nome>Context/{Entities,Enums,Events}/
  CrossCutting/{MethodResultContext,NotificationContext}/
  ValueObjects/<Nome>ValueObject.cs
Application/
  UseCases/
    Base/{AuditableInfoLogScopeExtensions.cs,Interfaces/IUseCase.cs}
    <Acao>/{<Acao>UseCase.cs,<Acao>Log.cs,Inputs/<Acao>UseCaseInput.cs}
    ServiceCollectionExtensions.cs
Infra/
  <Tecnologia>/Base/<Componente>/{<Componente>.cs,Interfaces/,ServiceCollectionExtensions.cs}
  <Tecnologia>/Base/Configuration/<Tecnologia>Configuration.cs
  <Tecnologia>/HealthChecks/
WebApi/
  Controllers/<Recurso>V1Controller.cs
  Controllers/Payloads/<Acao>V1Request.cs
Workers/
  Consumers/, Hubs/<Contexto>Context/
```

## Resultado e erros

Regras de fluxo não usam exceção: tudo retorna `MethodResult` ou `MethodResult<TOutput>`, com `Notification[]`.

- `Notification.Success|Information|Error(code, message)`.
- Código e mensagem são constantes privadas da classe que os emite: `<REGRA>_NOTIFICATION_CODE` e `<REGRA>_NOTIFICATION_MESSAGE`.
- `MethodResult.Factory(params MethodResult[])` agrega resultados e suas notificações.

### Erro com dado de recusa (exceção aprovada)

Padrão é o corpo de erro ser o array puro de notificações. Desvie só quando a recusa de regra tem dado que a tela precisa mostrar e a notificação (só `code` e `message`) não carrega, como nome de outro evento ou horário e autor de um check-in já feito.

- Corpo: `{ "notifications": [{ "code", "message" }], "refusal"?: { "code", ... } }`.
- `refusal.code` é igual ao código da notificação. Os demais campos são os dados da recusa, em camelCase.
- Campo nulo ou ausente é omitido (`WhenWritingNull`), como nos demais corpos.
- Só para o endpoint e a regra que declararem o desvio no contrato (ex.: `POST .../check-ins`, `TICKET_FROM_OTHER_EVENT` e `TICKET_ALREADY_USED`). Os demais endpoints continuam com `BadRequest(result.Notifications)`.

## Value objects

`readonly struct <Nome>ValueObject`, construído por `Build`, que devolve o objeto válido ou inválido em vez de lançar exceção:

- `IsValid`, `Value` (lança se inválido) e `MethodResult` (sempre legível, com as notificações quando inválido).
- `Build` aceita `null` e o trata como vazio.
- Construtor privado, `MAX_LENGTH` público quando houver limite.
- Coleta as notificações numa lista, uma por regra violada, e guarda o valor normalizado só quando válido.
- `implicit operator` a partir de `string?`, para o controller passar o payload direto.
- Comportamento fica junto do dado e devolve outra instância, sem alterar a atual: `slug.BuildRandomVersion()`.
- Dado pessoal expõe `GetObfuscatedValue()`, com formato fixo: email `ma***@ntix.com`, CPF `***.982.247-**`. Em log, use sempre esse método, nunca `Value`.

### AuditableInfoValueObject

Agrega `CorrelationId`, `OriginService`, `ExecutionUser` e `RequestedAt`. `Build` recebe os valores brutos dos headers, reporta todos os problemas de uma vez e expõe as chaves dos headers e o formato como constantes. Não gera `CorrelationId` no servidor: a requisição sem ele é recusada. `RequestedAt` é UTC em `yyyy-MM-dd'T'HH:mm:ss.fff'Z'`, com tolerância de 5 minutos para o futuro.

## Entidades

`sealed record` em `BoundedContexts/<Nome>Context/Entities`, cujas propriedades são value objects.

## Casos de uso

- `IUseCase<TInput>`, com `ExecuteAsync(input, auditableInfo, cancellationToken)`.
- O caso de uso orquestra: abre o escopo de log auditável, valida input e `auditableInfo` juntos, abre a transação, chama domínio e repositório, faz commit só quando a regra permite, registra os logs e devolve a notificação.
- Toda recusa de negócio depois de abrir a transação faz rollback. O `catch` faz rollback em qualquer exceção, sem deixar uma falha do rollback esconder a original, registra o log de erro e o desfecho e relança a exceção para o controller; cancelamento não é relançado: depois do rollback, devolve uma notificação de cancelamento.
- Input: `sealed record` com value objects dos dados do negócio, construtor privado, `static Create(...)` e `GetInputValidation()`, que agrega os `MethodResult` deles. Os dados auditáveis não entram no input.
- Consulta (sem escrita) usa `IUseCase<TInput, TOutput>`, que devolve `MethodResult<TOutput>` com a saída só no sucesso. A saída é um `sealed record` em `Outputs/` com tipos primitivos, montado a partir da entidade validada, e o controller devolve `Ok(result.Output)` (ex.: `GetProducerWhitelabelUseCase`).
  - Consulta de arquivo não abre transação.
  - Consulta no banco abre a transação só para ler, porque o repositório só cria comando dentro dela, e a encerra com `RollbackAsync`, sem commit (ex.: `GetProducerIntegrationsUseCase`).
- Escrita que devolve o recurso (ex.: `201` com o corpo) também usa `IUseCase<TInput, TOutput>`, com o mesmo controle de transação da escrita (ex.: `CreateProducerIntegrationUseCase`).
- Conversões entre entidade e modelo compartilhadas por vários casos de uso de um domínio ficam em `UseCases/Base/<Dominio>/` (ex.: `Base/Payments/PaymentConversions`), assim como as saídas comuns (`Base/Payments/Outputs`).

## Logs

- Cada caso de uso tem seu `<Acao>Log`: `internal static partial class` com `[LoggerMessage]`, `EventId` explícito e mensagem que descreve o fato de negócio.
- Sucesso em `Information`, recusa de negócio em `Warning`, falha inesperada em `Error`.
- Os campos auditáveis não se repetem nas mensagens: `logger.BeginAuditableScope(auditableInfo)` abre um escopo com eles, e `Logging:Console:IncludeScopes` fica ligado no `appsettings`.
- Só `GetObfuscatedValue()` para dado pessoal, e nada que o revele indiretamente, como o nome completo ou o slug.
- Identificadores (ID, UUID, código do pedido, código da produtora) vão completos no log, para troubleshooting; só dado pessoal fica fora dele.
- Documento pessoal (CPF) do detalhe do pedido é ofuscado na Infra com `OffuscatedValueObject.Build(OffuscatedDataType, valor)`, com o enum `OffuscatedDataType`. O valor cru não atravessa a Application, nem vai para model, `ToString`, exceção ou log.

## Métricas e traces

- Cada caso de uso tem seu `<Acao>Diagnostics`, com `ActivitySource` e `Meter` chamados `Ntix.<Dominio>`, cobertos pelo curinga `Ntix.*` do `TelemetryExtensions`.
- Funil só quando o usuário pedir, com motivação de negócio; consulta de leitura não tem funil nem painel, só logs e span. Quando houver: `ntix.<dominio>.<fluxo>.requests` na entrada e `ntix.<dominio>.<fluxo>.outcomes` com a tag `outcome` em cada desfecho. Tags sempre de baixa cardinalidade.
- Inicie os contadores com `Add(0)` no construtor. O `increase()` do Prometheus ignora a primeira amostra de uma série, e sem isso o primeiro evento se perderia.
- O funil padrão vem de `UseCases/Base/Diagnostics/FunnelDiagnostics`: o `<Acao>Diagnostics` herda dele, passando o fluxo e os desfechos, e só cria à parte a métrica extra do fluxo (ex.: `ntix.payments.ranking.empty`).
- O span do caso de uso abre com `ACTIVITY_SOURCE.StartAuditableActivity("<Acao>", auditableInfo)`, que já traz os campos auditáveis.
- Em span de erro, registre o tipo da exceção, nunca a mensagem. Span de banco é manual no repositório, sem valores de parâmetros.
- Dashboards ficam em `devops/observability/grafana/dashboards` e são provisionados automaticamente.

## Endpoints

- `sealed` controller com `[ApiController]` e `[Route("api/v1/<recurso>")]`.
- Caso de uso injetado no método: `[FromServices] IUseCase<Input> useCase`.
- Headers auditáveis com `[FromHeader]`, convertidos em `AuditableInfoValueObject.Build(...)` e passados ao caso de uso.
- Payload `sealed record <Acao>V1Request` em `Controllers/Payloads`.
- O controller só converte payload em input, chama o caso de uso e traduz: notificação de cancelamento vira 499; `IsError` vira `BadRequest(result.Notifications)` (exceção de corpo com `refusal` em "Resultado e erros"); sucesso vira `Ok(result.Notifications)`. Exceção não é capturada no controller e vira 500.
- `SuppressImplicitRequiredAttributeForNonNullableReferenceTypes` fica ligado no `Program`: campo ausente chega ao value object e vira notificação, em vez de `ProblemDetails` do framework.
- O JSON da API omite propriedades nulas (`JsonIgnoreCondition.WhenWritingNull`): campo opcional ausente fica fora da resposta.
- Endpoint do painel do produtor: `[Authorize(Policy = AuthenticationExtensions.PRODUCER_USER_POLICY)]` no controller, rota com `{slug}` (o `ProducerSlugRequirement` compara com o `producer_slug` do token), sem `X-Execution-User`: o `ExecutionUser` é `User.GetProducerUserId()` (ex.: `ProducerPaymentsV1Controller`).
- Criação que devolve o recurso responde `Created(location, output)`. Notificação de recurso inexistente vira `NotFound`, e de conflito de unicidade vira `Conflict`. O controller conhece esses códigos pelas constantes públicas do caso de uso.
- Desfecho que não é erro de quem chama (ex.: arquivo de configuração fora da estrutura) vira 500 sem corpo, com `Response.StatusCode = 500` e `EmptyResult` (o `StatusCode(500)` do `[ApiController]` vira `ProblemDetails`); ausência do recurso vira `NotFound(result.Notifications)`.

## Injeção de dependência e configuração

- Cada módulo expõe `ServiceCollectionExtensions` com `Add<Modulo>Configuration(this IServiceCollection services, IConfiguration configuration)`, retornando `services`.
- O `Program` da camada de apresentação compõe esses métodos.
- Configuração tipada: `sealed record <Tecnologia>Configuration`, lida com `configuration.GetRequiredSection("<Tecnologia>Configuration").Get<T>()!`.

## Persistência (SQL nativo + PostgreSQL)

```
data/<schema>/NNN-descricao.sql
Infra/PostgreSql/
  Base/{Configuration,UnitOfWork}/
  Repositories/<Agregado>s/
    <Agregado>Repository.cs, ServiceCollectionExtensions.cs
    {Interfaces,Models,Enums}/
```

- Scripts idempotentes (`IF NOT EXISTS`), aplicados em ordem de caminho por `devops/postgresql/init-database.sh` e pelos testes. Tabela em `<schema>.<entidade>`, nomes em minúsculas e `snake_case`, chave `id_<entidade>`.
- `IUnitOfWork` tem `BeginTransactionAsync`, `CommitAsync` e `RollbackAsync`. O repositório cria comandos com `PostgreSqlUnitOfWork.CreateCommand`, sempre dentro da transação. Descartar o `UnitOfWork` sem commit desfaz a transação.
- Parâmetros sempre tipados, com o tipo e o tamanho da coluna (`NpgsqlDbType.Varchar, 262`), para evitar conversão implícita que impede o uso do índice. Nada de `LIKE` quando uma consulta exata resolve.
- `<Agregado>Model` é um `sealed record` de tipos primitivos. A `Application` faz a conversão a partir da entidade.
- Unicidade é garantida por índice único nomeado (`ux_<tabela>_<coluna>`). A consulta prévia só antecipa a resposta. O repositório traduz o erro `23505` pelo `ConstraintName` para um enum de resultado, em vez de propagar a exceção. No PostgreSQL, um erro invalida a transação inteira: crie um savepoint antes do comando que pode violar a constraint e volte até ele no conflito.
- Connection string nunca fica em `appsettings`: vem de `PostgreSqlConfiguration__ConnectionString` ou de user secrets.
- Chave estrangeira entre schemas só aponta para um schema cuja pasta vem antes em `data/`, porque os scripts rodam em ordem de caminho. Ex.: `data/payments` não referencia `producers.producer`. Quando dá, a integridade vem de uma FK composta dentro do próprio schema.
- Substituição de lista inteira (apagar e regravar) trava a chave da lista com `pg_advisory_xact_lock(hashtextextended(...))`, para duas substituições simultâneas não colidirem no índice único (ex.: `PaymentRouteRepository.ReplaceAsync`). Alteração de uma linha lida antes trava com `FOR UPDATE`.
- Segredo de terceiro gravado no banco (ex.: credencial de pagamento) é cifrado em `Infra/Cryptography` com AES-256-GCM, nonce aleatório e, como dado associado, o registro e a chave a que pertence. A Infra recebe e devolve `byte[]`; a chave vem de configuração e a API não sobe sem ela.

## Infraestrutura

- Arquivo do servidor é integração como outra qualquer: `Infra/FileSystem/<Recurso>s/` com interface, modelo primitivo e `ServiceCollectionExtensions`; a pasta vem de `<Recurso>Configuration` no `appsettings`. O leitor limita tamanho e profundidade e confere que o caminho final fica dentro da pasta; a regra fica na Application.
- Identificador vindo da rota que vira caminho de arquivo passa por `SlugValueObject.Parse`, que só aceita a forma canônica (nunca `Build`, que normaliza).

- Toda integração tem interface em `Interfaces/`, e é ela que o caso de uso consome.
- Health checks implementam `IHealthCheck`, expostos em `/health/ready` e `/health/live` nos workers.
- Mensageria (`EventBase<T>`, `ConsumerHandlerBase<TEvent>`, publisher, DLQ opcional) e `NAMESPACE` como variável de ambiente de origem: veja o projeto de referência quando o requisito precisar. Use `ConsumerHandlerBase` como base de um consumer em `Workers/Consumers`.

## Não copiar da referência

Defeitos encontrados nela, que não devem ser repetidos no ntix:

- **Validação nunca chega ao usuário.** `MethodResult` de um value object inválido lança exceção, então `GetInputValidation()` cai no `catch` genérico do caso de uso. Além disso, `MethodResult.IsValid` é sempre `true`, e o `if (!inputValidationResult.IsValid)` nunca dispara. No ntix: `MethodResult` do value object sempre legível e verificação por `IsError`.
- **`MethodResult<TOutput>.Success/Error` descartam o `output`** ao chamar `Factory` sem repassá-lo. `Output` sai sempre `default`.
- **`Build` não trata `null`** (`email.Length`, `firstName.Length`), e entrada vazia em e-mail gera também erro de formato. Em `FirstNameValueObject`, vazio reutiliza a notificação de tamanho excedido: cada regra precisa da própria notificação.
- **Evento de domínio com namespace errado**: `AquisitionCustomerRequestedEvent` está em `Domain`, com namespace `Workers.Consumers`.
- **Feature flag**: `FeaturedUseCase` e `FeatureManagement` não foram pedidos no ntix-backend. Não traga essa camada sem o usuário pedir.
- **Dados pessoais em log**: o `catch` do caso de uso registra nome e sobrenome. Registre identificadores e dados ofuscados.
- **`scope` não descartado** em `ConsumerHandlerBase`, e header `"X-Event-Id"` escrito à mão em vez de `EventTag.Id`.
- **Teste de carga com URL e token fixos no script**: leia de variáveis de ambiente.
- **Chaves privadas versionadas** em `devops/rabbitmq/ssl`: não versione segredos.
