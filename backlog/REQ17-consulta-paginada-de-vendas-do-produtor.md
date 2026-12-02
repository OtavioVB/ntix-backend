# REQ17 - Consulta paginada de vendas do produtor

- **Status**: Aprovado
- **Área**: produtor / vendas
- **Depende de**: REQ8 (efetivação dos pagamentos e `orders.sale_entry`); REQ14 (rota de eventos do produtor); REQ5 (autenticação do usuário do produtor)

## Objetivo de Negócio

**O que entrega**: o produtor consulta, na aba **Vendas e ingressos**, a lista paginada dos pedidos pagos da produtora, com comprador, evento, canal, data, ingressos, valor unitário e total. Filtra por número do pedido, evento e canal.

**Para quem**: o produtor e a equipe com acesso ao painel. Também a operação Ntix, que atende clientes que pedem informação sobre um pedido.

**O que impacta**:
- **Experiência**: a aba deixa de ser demonstração e mostra vendas reais.
- **Operação**: atendimento de "cadê meu pedido" resolvido pelo número do pedido, sem consulta ao banco.
- **Integração**: outras jornadas (ex.: "Ver vendas" no detalhe do evento) levam direto a `/painel/vendas` com o filtro já aplicado. Esta página é o destino padrão de consulta de vendas.

**Por que é positivo**: o produtor passa a conferir a venda na plataforma, e não por planilha ou e-mail.

## Problema de Negócio

Hoje a aba `/painel/vendas` mostra pedidos fictícios (`SalesPage` em `web/src/pages/panel/production/SalesPages.tsx`). Com `?api=real`, a rota cai na mesma página demo. Não existe endpoint que liste as vendas por pedido para o produtor: `orders.sale_entry` e os contadores do REQ14 servem só para agregados (total de ingressos e receita do evento e do lote). Sem este requisito, o produtor não consegue localizar uma venda específica.

## Riscos

### Da ausência
| Risco | Impacto | Mitigação |
|---|---|---|
| Produtor sem visão das vendas reais | Desconfiança e suporte manual | Este requisito |
| Atendimento sem achar um pedido | Reclamação e reembolso desnecessário | Filtro exato por número do pedido |

### De negócio no requisito
| Risco | Impacto | Mitigação |
|---|---|---|
| E-mail do comprador visível a toda a equipe do produtor | Exposição de dado pessoal (LGPD) | Decisão do usuário: nome e e-mail na lista. Acesso restrito à política `PRODUCER_USER_POLICY`; `security-reviewer` antes do PR |
| Venda de uma produtora vista por outra | Vazamento entre produtoras | Filtro por `id_producer` do token e do `{slug}`; teste de isolamento |
| Lista cresce sem limite | Resposta lenta e custo | Paginação com `pageSize` até 50 |

### De tecnologia no requisito
| Risco | Impacto | Mitigação |
|---|---|---|
| Consulta sem limite de taxa no gateway | Abuso e custo | Rota publicada no Nginx com `limit_req` por token; 429 com `Retry-After` (ver seção de gateway) |
| Headers de paginação bloqueados pelo CORS | Front não lê o total | `X-*` em `WithExposedHeaders` |
| Varredura de `sale_entry` sem poda de partição | Consulta lenta | Filtro em `paid_at` para podar partições; índice `(id_producer, paid_at desc)` |
| Contagem completa da tabela de pedidos | Varredura da base inteira a cada consulta, com a tabela crescendo todo dia | Sem contagem total (RN9). Qualquer contagem futura é decidida pelo `architect` e não entra sem essa avaliação |

## Implementação de Tecnologia

### Contrato

Headers auditáveis e access token do usuário do produtor (política `ProducerUser`).

#### `GET /api/v1/producers/{slug}/sales/orders?orderCode=NX7K&eventId=…&channel=HUB&dataInicio=2027-01-01&dataFim=2027-01-31&page=1&pageSize=20`

Filtros e paginação na query. Todos opcionais, exceto a paginação, que tem padrão.

**Headers de resposta** (paginação padronizada para endpoints novos, definidos numa única classe reutilizável):
- `X-Current-Page`: página devolvida.
- `X-Page-Size`: tamanho aplicado.
- `X-Current-Items`: itens nesta página. A tela pede a próxima página enquanto `X-Current-Items` for igual a `X-Page-Size` (rolagem infinita).

Sem total de itens e sem total de páginas: contar o resultado varre a base inteira, e a tabela de pedidos cresce todo dia. Quem precisa de um período específico filtra por `dataInicio` e `dataFim`.

**200 OK**: body é só o array de itens, do mais recente ao mais antigo.
```json
[
  {
    "orderCode": "NX7K2QH9MP",
    "paidAt": "2027-01-10T15:04:12.000Z",
    "channel": "HUB",
    "affiliateName": null,
    "buyer": { "name": "Marina Souza", "email": "marina@exemplo.com" },
    "event": { "id": "5f0c…", "name": "Festival Horizonte" },
    "batchName": "1º lote - Pista",
    "quantity": 3,
    "unitPriceCents": 13000,
    "totalCents": 39000,
    "feeCents": 0,
    "commissionCents": 0
  }
]
```

- **400**: `SALES_ORDER_FILTER_INVALID` (página ou tamanho fora do intervalo, página acima do teto de 10000, `channel` fora de `HUB`/`STORE`/`AFFILIATE`, `eventId` que não é GUID, `orderCode` com caracteres inválidos).
- **404**: `PRODUCER_NOT_FOUND` (produtora inexistente; o 403 de outro slug vem antes).
- **401**, **403** (token que não é de usuário de produtor ou de outra produtora), **499**, **500** sem corpo.

### Regras de negócio
- **RN1**: a lista traz só pedidos com ao menos um item do produtor do `{slug}`. Pedido de outra produtora não aparece.
- **RN2**: `page` a partir de 1; `pageSize` de 1 a 50, padrão 20.
- **RN3**: só pedidos `PAID` (efetivados, REQ8).
- **RN4**: `orderCode` aceita código exato ou prefixo, sem diferença de caixa.
- **RN5**: ordenação por `paidAt` decrescente (data de pagamento do item de venda); desempate por código do pedido decrescente e depois pelo item.
- **RN6**: o valor unitário do ingresso é o do lote na venda (`unit_price` de `sale_entry`), não o preço atual do lote.
- **RN7**: sem funil de métricas de negócio (consulta de leitura). Logs de consulta com filtro e quantidade devolvida.
- **RN8**: `dataInicio` e `dataFim` filtram pela data de pagamento (`paidAt`), em dias inclusivos no fuso de Brasília. `dataInicio` não pode ser depois de `dataFim`. Sem data, a lista vai do pedido mais recente.
- **RN9**: sem contagem total. A resposta traz só a página e a quantidade de itens dela.
- **RN10**: todo valor de entrada e de saída é objeto de valor (`OrderCodeValueObject`, `EventIdValueObject`, `SalesChannelValueObject`, `SalesPeriodValueObject`, `PageValueObject`); tipo primitivo só se for negociado.

### Camadas
- **Domain**: `PageValueObject` genérico em `Domain/ValueObjects`, para listas novas. `SalesOrderFilterValueObject` valida código, evento e canal.
- **Infra**: `ISalesRepository.ListOrdersByProducerAsync` e `CountOrdersByProducerAsync`, SQL nativo em `SalesRepository`. Lê `orders.sale_entry` (particionada por mês) com junção em `orders.order`, `customers`, `events.event` e `events.ticket_batch`. Uma linha por pedido.
- **Application**: `UseCases/GetProducerSalesOrders/` com `Inputs`, `Outputs` (`ProducerSalesOrderItemOutput`, `ProducerSalesOrdersPageOutput`), `GetProducerSalesOrdersUseCase`, `*Log`. Sem `*Diagnostics` de funil.
- **Presentation**: ação `GET` em `ProducerSalesV1Controller`, com `[Authorize(Policy = PRODUCER_USER_POLICY)]`. Monta os cinco headers a partir do `PageOutput`.

### Banco
- `data/orders/010-create-producer-sales-indexes.sql`: índice `(id_producer, paid_at desc)` em `orders.sale_entry`, idempotente. Confirmar índice único de código em `orders.order`.

### Configuração e implantação
- Nenhuma chave nova.
- **CORS** (`src/WebApi/Cors/CorsExtensions.cs`): `WithExposedHeaders` ganha os cinco `X-*`.
- **Gateway Nginx**: rota `/api/v1/producers/*/sales/orders` com `limit_req` por token e 429 com `Retry-After`. Configuração pelo `gateway-developer`; revisão de exposição pelo `security-reviewer`.
- **Front (`web/`)**: `PanelRoutes` usa `SalesRealPage` com `isRealApi()`. Filtros na URL (`pedido`, `evento`, `canal`, `dataInicio`, `dataFim`). Rolagem infinita: pede a página seguinte enquanto `X-Current-Items` for igual a `X-Page-Size`, com "Carregar mais" como alternativa. Sem total de itens nem de páginas (RN9).

### Observabilidade
- Logs: filtro aplicado (com `orderCode` mascarado nos 4 últimos caracteres), página, quantidade devolvida. Sem e-mail nem nome no log.
- Sem métricas de funil (RN7).

### Testes
- **Unitários**: `PageValueObject`, `SalesOrderFilterValueObject`, caso de uso (filtro inválido, produtor sem vendas, paginação), controller (headers e status).
- **Integrados**: PostgreSQL real; isolamento entre produtoras, prefixo de pedido, ordenação, contagem e páginas, canal `AFFILIATE`, só `PAID`.
- **Funcionais**: critérios de aceite abaixo.
- **Front (Vitest)**: filtros na URL e paginação lendo headers.
- **Carga** (k6): `tsts/LoadTests/producer-sales-orders-tests.js`, perfil moderado (30 VUs, p95 < 500 ms), escrito e não executado.

### Dependências
Nenhuma nova.

### Fora do escopo
- Cards de totais no topo da aba (segundo requisito).
- Detalhe da venda no painel do produtor (`GET /api/v1/orders/{code}` é do comprador).
- Busca por nome do comprador.
- Migração de REQ11 e REQ13 para headers (requisito próprio).
- Funil ou painel no Grafana.

## Critérios de Aceite

```gherkin
# language: pt
Funcionalidade: Consulta paginada de vendas do produtor

  Contexto:
    Dado a produtora "Maré Cultural" com o evento "Festival Horizonte"
    E o pedido "NX7K2QH9MP" PAID de Marina com 3 ingressos a R$ 130,00
    E o pedido "NXJQAB7Z3M" PAID de João de outra produtora

  Cenário: Listar vendas da produtora
    Quando o usuário da "Maré Cultural" lista as vendas
    Então vê "NX7K2QH9MP" com valor unitário R$ 130,00 e total R$ 390,00
    E o header "X-Current-Items" é 1
    E não vê "NXJQAB7Z3M"

  Cenário: Filtrar por período
    Quando o usuário lista as vendas com dataInicio "2027-01-01" e dataFim "2027-01-31"
    Então vê só as vendas pagas nesse intervalo

  Cenário: Período invertido
    Quando o usuário lista as vendas com dataInicio "2027-02-01" e dataFim "2027-01-01"
    Então recebe 400 com SALES_ORDER_FILTER_INVALID

  Cenário: Buscar pelo número do pedido
    Quando o usuário lista as vendas com orderCode "NX7K"
    Então vê só "NX7K2QH9MP"

  Cenário: Paginação
    Quando o usuário lista as vendas com pageSize 1
    Então recebe 1 item
    E o header "X-Current-Items" é 1
    E não há header de total de itens nem de total de páginas

  Cenário: Filtro inválido
    Quando o usuário lista as vendas com pageSize 100
    Então recebe 400 com SALES_ORDER_FILTER_INVALID_NOTIFICATION_CODE

  Cenário: Venda de outra produtora
    Quando um usuário da "Outra Produtora" lista as vendas de "maré-cultural"
    Então recebe 403

  Cenário: Pedido de outra produtora não aparece
    Quando o usuário da "Maré Cultural" busca o pedido "NXJQAB7Z3M"
    Então recebe lista vazia com "X-Current-Items" 0

  Cenário: Sem token
    Quando a lista de vendas é pedida sem token
    Então recebe 401
```

## Decisões em aberto

1. **Dado do comprador na lista**: decidido o nome e o e-mail, por escolha do usuário. Passa pelo `security-reviewer`; se a revisão pedir, o e-mail sai da lista e fica só no detalhe.
2. **Detalhe da venda no painel**: fora desta entrega. Provisório: a lista traz o que a demo mostra na linha.
3. **Carga**: perfil moderado (30 VUs) proposto.
