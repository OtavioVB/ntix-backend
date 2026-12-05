# REQ17: Consulta paginada de vendas do produtor

> O produtor passa a ver, na aba Vendas e ingressos, a lista real dos pedidos pagos da sua produtora, e a equipe encontra um pedido pelo número.

## Para quem é e por quê

Quem usa: o produtor e a equipe com acesso ao painel. Também a operação Ntix, que atende clientes que perguntam pelo próprio pedido.

Antes, a aba Vendas e ingressos mostrava pedidos fictícios. O produtor não tinha como conferir uma venda real na plataforma e precisava recorrer a planilha ou e-mail. Sem uma forma de localizar um pedido, o atendimento também não tinha como responder "cadê meu pedido?" sem consultar o banco.

Objetivo de negócio: mostrar as vendas reais da produtora, com busca pelo número do pedido e leitura por páginas, para que o produtor confira a venda e a operação resolva o atendimento sem intervenção técnica.

## O que muda para o cliente

- A aba Vendas e ingressos deixa de ser demonstração e mostra os pedidos pagos da produtora.
- O produtor encontra qualquer pedido pelo número, com ou sem o código completo.
- Cada linha traz comprador, evento, lote, canal, data, quantidade de ingressos, valor unitário e total, para conferência sem planilha.
- Outras telas podem abrir a aba já filtrada (por exemplo, um evento), então a consulta de vendas tem um único destino.
- Uma venda de uma produtora nunca aparece para a equipe de outra.

## A experiência, passo a passo

1. A pessoa entra no painel com o acesso da produtora e abre **Vendas e ingressos** no menu (caminho `/painel/vendas`).
2. A página mostra o título **Vendas e ingressos** e a frase "Pedidos pagos da sua produtora, do mais recente ao mais antigo.".
3. Acima da lista há três filtros:
   - **Número do pedido**: campo de busca com o botão **Buscar**. Aceita o código completo ou o começo do código, sem diferença entre maiúsculas e minúsculas.
   - **Evento**: lista com **Todos** e os eventos da produtora (a mesma lista da aba Eventos).
   - **Canal**: **Todos**, **Hub Ntix**, **Ticketeria própria** ou **Links de afiliados**.
4. Enquanto carrega, aparece a mensagem "Carregando as vendas…".
5. Quando há pedidos, a tabela mostra, em cada linha:
   - Pedido (código);
   - Comprador (nome e e-mail);
   - Evento (nome e lote da venda);
   - Canal;
   - Data do pagamento (data e hora, no formato brasileiro);
   - Ingressos (quantidade);
   - Valor unitário;
   - Total.
6. A lista traz 20 pedidos por página. Abaixo da tabela, os botões **Anterior** e **Próxima** e o texto "Página X de Y · N pedidos (20 por página)".
7. Ao trocar um filtro, a lista volta para a página 1. Na página 1, o parâmetro de página não aparece no endereço.
8. Quando nada casa com os filtros, a pessoa vê **Nada encontrado** e "Tente outros filtros.".
9. Quando a produtora ainda não tem vendas, a pessoa vê **Nenhuma venda ainda** e "Quando um evento vender, os pedidos pagos aparecem aqui.".
10. Quando o número do pedido é inválido (mais de 10 caracteres ou caracteres que não existem em código de pedido), aparece: "O número do pedido do filtro deve ter até 10 caracteres válidos de código de pedido.".
11. Se a lista não carrega por outro motivo, aparece: "Não foi possível carregar as vendas.".
12. Se a sessão deixou de valer, o painel encerra a sessão e a pessoa volta ao login.

### Filtros no endereço

Os filtros ficam no endereço da página, então o link pode ser enviado ou guardado:

| Parâmetro | Significado | Exemplo |
|---|---|---|
| `pedido` | Número do pedido (início ou código completo) | `/painel/vendas?pedido=NX7K` |
| `evento` | Evento escolhido | `/painel/vendas?evento=…` |
| `canal` | Canal de venda | `/painel/vendas?canal=HUB` |
| `pagina` | Página (a partir de 2; a página 1 não aparece) | `/painel/vendas?pagina=3` |

Valor desconhecido de canal ou de página é ignorado, e a tela mostra a página 1. O botão Voltar e o Avançar do navegador trocam os filtros da tela e o campo de pedido acompanha a mudança.

## Detalhe do pedido

Ao clicar no número do pedido na lista, o produtor abre o detalhe daquela venda. É onde ele confere o que foi pago, por quem, para qual evento e quais ingressos foram emitidos, sem recorrer a planilha ou e-mail.

> Estado: a tela do detalhe já existe na página real (RQ#0001). Este refinamento (RQ#0002, branch `feat/rq0002-refinamento-detalhe-pedido`) traz a versão que a demonstração e a página real passam a mostrar, com a mesma experiência. Pontos em aberto estão marcados como **a definir**.

### O que o produtor vê

- **Cabeçalho**: o número do pedido, com o selo **Pago** em verde ao lado do título; data e hora do pagamento; canal de venda.
- **Evento**: nome do evento, com link para a página do evento no painel (na aba Eventos).
- **Comprador**: nome, e-mail e CPF ofuscado. Aparecem só os 3 primeiros e os 2 últimos dígitos; o número completo nunca é mostrado (RN10). O detalhe não traz nota explicando a ofuscação.
- **Itens**: lote, quantidade, valor unitário e total.
- **Pagamento**: data, situação (pago) e o método deste pedido, com ícone: **Pix**, **Boleto** ou **Cartão de crédito**. A tela não lista os métodos aceitos.
- **Intermediação**: título curto com o selo **Não disponível**, em vermelho. A taxa de intermediação e a comissão de afiliado aparecem com **R$ 0,00**, porque o cálculo ainda não existe (RN8 e RN9). A explicação aparece num balão ao passar o mouse sobre o ícone **i** ou ao focá-lo com o teclado. Textos do balão: taxa, "Cálculo ainda não existe; por isso aparece R$ 0,00."; afiliado, "Cálculo da comissão ainda não existe; por isso aparece R$ 0,00.".
- **Ingressos emitidos**: lista com um código por ingresso do pedido. A lista existe sempre, mesmo com um só ingresso.

### Passo a passo

1. Na lista de **Vendas e ingressos**, a pessoa encontra o pedido pelo filtro de número, de evento ou de canal.
2. Clica no número do pedido, na linha da lista.
3. O detalhe abre com os blocos acima, e a pessoa volta à lista pelo link **Vendas e ingressos**. Nenhum dado de outra venda aparece junto.
4. Para ver a explicação da intermediação, passa o mouse ou foca o ícone **i**. O balão aparece e some ao sair.
5. Para ir ao evento, clica no nome do evento e abre a página dele na aba Eventos do painel.
6. Se o pedido não é da produtora, ou não existe, a tela não mostra dados. Aparece **Pedido não encontrado**, com "Este pedido não existe na sua produtora." e o botão **Voltar para vendas**.
7. Se a pessoa consulta com frequência demais em pouco tempo, aparece "Muitas consultas em sequência. Aguarde alguns segundos.". Essa é a mensagem que a tela atual já mostra; a confirmação do texto para o produto é **a definir**.
8. Se a sessão deixou de valer, o painel encerra a sessão e a pessoa volta ao login.

## Regras de negócio

| Regra | Comportamento | Mensagem que a pessoa recebe |
|---|---|---|
| RN1. Só vendas da própria produtora | A lista traz apenas pedidos com ao menos um ingresso da produtora. Pedido de outra produtora não aparece. | Busca por pedido de outra produtora: "Nada encontrado." |
| RN2. Paginação | Página a partir de 1. Tamanho de 1 a 50, com 20 por página na tela. | A tela sempre pede 20 por página. Página fora do intervalo na API: "A página deve ser a partir de 1 e o tamanho da página de 1 a 50." |
| RN3. Só pedido pago | Entram somente pedidos efetivados (pagos). Pedidos em aberto ou cancelados não aparecem. | Sem mensagem; o pedido simplesmente não está na lista. |
| RN4. Busca por número | Código exato ou começo do código, sem diferença entre maiúsculas e minúsculas. | Número com formato inválido: "O número do pedido do filtro deve ter até 10 caracteres válidos de código de pedido." |
| RN5. Ordem | Do pagamento mais recente ao mais antigo. Em caso de empate de horário, pelo código do pedido. | A lista aparece nessa ordem. |
| RN6. Valor unitário | É o valor que o comprador pagou no lote da venda, não o preço atual do lote. Total = valor unitário × quantidade. | Valores da venda, em reais. |
| RN7. Sem métrica de funil | A consulta é só leitura. Não gera métrica de negócio nem painel. Os registros técnicos guardam o filtro e a quantidade devolvida, sem nome nem e-mail. | Sem mensagem visível. |
| RN8. Intermediação ainda não disponível | No detalhe, o título Intermediação traz o selo "Não disponível" em vermelho, e a taxa de intermediação aparece com R$ 0,00. Nenhum valor de taxa é calculado. | Selo "Não disponível", "R$ 0,00" e, no balão do ícone "i": "Cálculo ainda não existe; por isso aparece R$ 0,00." |
| RN9. Comissão de afiliado ainda não disponível | No detalhe, a comissão de afiliado aparece com R$ 0,00, mesmo em venda de canal de afiliados. Não há cálculo ainda. | "R$ 0,00" e, no balão do ícone "i": "Cálculo da comissão ainda não existe; por isso aparece R$ 0,00." |
| RN10. CPF nunca completo | O CPF do comprador só aparece ofuscado (3 primeiros e 2 últimos dígitos), em qualquer tela, resposta ou registro. O número completo não sai do servidor. Não há nota explicativa na tela. | Só a parte ofuscada do CPF |
| RN11. Limite de consultas por dispositivo | O detalhe é limitado a 10 consultas por segundo por dispositivo (identificado pelo `X-Device-Id`) somado à sessão do produtor (`jti` do token). O gateway aplica o limite por dispositivo e por IP, com 100 requisições por segundo. Passou do limite, a consulta é recusada e pode ser repetida em instantes. | "Muitas consultas em sequência. Aguarde alguns segundos." (texto atual da tela; confirmação **a definir**) |

## Como funciona por dentro

### Sequência

```mermaid
sequenceDiagram
    autonumber
    actor P as Produtor
    participant W as Tela Vendas e ingressos (web)
    participant G as Gateway (Nginx)
    participant A as API
    participant DB as Banco (PostgreSQL)
    P->>W: abre a aba ou muda filtro e página
    W->>G: GET /api/v1/producers/{slug}/sales/orders com filtros e página
    G->>A: repassa a consulta (limite de chamadas por IP)
    A->>A: confere o token e se o slug é o da produtora
    A->>DB: conta os pedidos pagos que casam com o filtro
    A->>DB: lista a página, do mais recente ao mais antigo
    DB-->>A: itens e total
    A-->>G: 200 com os itens e os cabeçalhos de paginação
    G-->>W: resposta
    W-->>P: tabela, filtros e paginação
    Note over A,W: Recusas: 400 filtro inválido, 401 sem token, 403 outra produtora, 404 produtora inexistente, 499 consulta cancelada
```

### Visão de arquitetura

```mermaid
flowchart LR
    subgraph Front["web/ (React)"]
        T[Tela Vendas e ingressos]
    end
    subgraph GW["gateway/ (Nginx)"]
        N[Rota de vendas: só GET, limite por IP]
    end
    subgraph API["src/WebApi"]
        C[ProducerSalesV1Controller]
    end
    subgraph App["src/Application"]
        U[GetProducerSalesOrdersUseCase]
    end
    subgraph Dom["src/Domain"]
        V[SalesOrderFilterValueObject e PageValueObject]
    end
    subgraph Inf["src/Infra"]
        R[SalesRepository: SQL nativo]
    end
    T --> N --> C --> U --> V
    U --> R --> DB[(PostgreSQL: orders.sale_entry, orders.order, customers, events)]
```

### Detalhe do pedido: sequência

```mermaid
sequenceDiagram
    autonumber
    actor P as Produtor
    participant W as Tela Vendas e ingressos (web)
    participant G as Gateway (Nginx)
    participant A as API
    participant DB as Banco (PostgreSQL)
    P->>W: clica no número do pedido
    W->>G: pede o detalhe do pedido com o token do produtor
    G->>G: confere o limite de consultas
    G->>A: repassa a consulta
    A->>A: confere o token e se o pedido é da produtora
    A->>DB: lê o pedido, o comprador, os itens, o pagamento e os ingressos emitidos
    DB-->>A: dados
    A->>A: ofusca o CPF e monta a resposta sem cache
    A-->>G: 200 com o detalhe, ou recusa
    G-->>W: resposta
    W-->>P: cabeçalho com selo Pago, blocos e intermediação com R$ 0,00
    Note over A,W: Recusas: 400 número inválido, 404 pedido não encontrado na produtora, 429 excesso de consultas, 499 consulta cancelada; 401 e 403 pela política de acesso
```

### Detalhe do pedido: visão de arquitetura

```mermaid
flowchart LR
    subgraph Front["web/ (React)"]
        D[Detalhe do pedido: selo, evento, pagamento, intermediação, ingressos]
    end
    subgraph GW["gateway/ (Nginx)"]
        L[Limite de consultas]
    end
    subgraph API["src/WebApi"]
        C[ProducerSalesV1Controller]
    end
    subgraph App["src/Application"]
        U[GetProducerSalesOrderUseCase]
    end
    subgraph Dom["src/Domain"]
        V[OffuscatedValueObject: CPF]
    end
    subgraph Inf["src/Infra"]
        R[SalesRepository: consulta do pedido]
    end
    D --> L --> C --> U --> V
    U --> R --> DB[(PostgreSQL: orders, customers, events, ingressos)]
```

## Na implementação

| Peça | Onde |
|---|---|
| Endpoint | `GET /api/v1/producers/{slug}/sales/orders` em `src/WebApi/Controllers/ProducerSalesV1Controller.cs`. Política `ProducerUser`: token válido e slug igual ao da produtora do token. |
| Filtros e paginação | `orderCode`, `eventId`, `channel` (`HUB`, `STORE` ou `AFFILIATE`), `page` (padrão 1) e `pageSize` (de 1 a 50, padrão 20). |
| Cabeçalhos de resposta | `X-Current-Page`, `X-Page-Size`, `X-Current-Items`, `X-Total-Items` e `X-Total-Pages`. Expostos no CORS, e também presentes com página vazia. |
| Corpo da resposta | Só a lista de itens (sem envelope). Campos: `orderCode`, `paidAt`, `channel`, `affiliateName`, `buyer` (name, email), `event` (id, name), `batchName`, `quantity`, `unitPriceCents`, `totalCents`, `feeCents`, `commissionCents`. |
| Caso de uso | `src/Application/UseCases/GetProducerSalesOrders/` |
| Consulta | `src/Infra/PostgreSql/Repositories/Orders/SalesRepository.cs`: contagem e listagem em `orders.sale_entry`, só pedidos com `status = 'PAID'`. |
| Índice | `data/orders/010-create-producer-sales-indexes.sql` (`id_producer`, `paid_at` decrescente). |
| Gateway | `gateway/ntix.conf`: a rota aceita só GET (os demais métodos recebem 403), com limite de chamadas por IP e 429 com `Retry-After: 1`. |
| Tela | `web/src/pages/panel/production/SalesRealPage.tsx`, cliente em `web/src/api/sales.ts`, rota em `PanelRoutes.tsx` (com `?api=real`; a demonstração continua com a página fictícia). |
| Códigos de recusa | 400 `SALES_ORDER_FILTER_INVALID` (filtro ou paginação inválidos); 404 `PRODUCER_NOT_FOUND` (produtora inexistente); 499 `GET_PRODUCER_SALES_ORDERS_CANCELED` (consulta cancelada pelo cliente); 401 e 403 pela política de acesso. |
| Logs | Filtro com o código do pedido mascarado nos 4 últimos caracteres, página e quantidades. Sem nome nem e-mail. Eventos 9151 a 9155. |
| Detalhe do pedido | `GET /api/v1/producers/{slug}/sales/orders/{orderCode}` em `ProducerSalesV1Controller.cs`, caso de uso `GetProducerSalesOrderUseCase`. Tela em `web/src/pages/panel/production/SalesOrderDetailPage.tsx`, rota `vendas/:orderCode/detalhes`; cliente `getProducerSalesOrder` em `web/src/api/sales.ts`. O clique na linha da lista leva a essa rota. O contrato ganha o campo `tickets` (lista de códigos, um por ingresso). |
| Limite de consultas | Contrato do detalhe: 10 por segundo por dispositivo (`X-Device-Id`) somado ao `jti` da sessão. O gateway aplica por dispositivo e por IP, com 100 requisições por segundo. O `X-Device-Id` vem do cliente: serve para conter abuso, não para autorizar. Ver `docs/seguranca/RQ0001-seguranca.md`. |
| Testes | Unitários (valores de filtro e paginação, caso de uso, controller), integrados (PostgreSQL real: isolamento entre produtoras, prefixo, ordenação, contagem, canal, só pagos), funcionais (critérios de aceite), front (filtros na URL e cabeçalhos), carga k6 em `tsts/LoadTests/producer-sales-orders-tests.js` (escrito, não executado). |

### Critérios de aceite resumidos

- Produtora com um pedido pago: a lista mostra o pedido com valor unitário e total, e `X-Total-Items` é 1.
- Busca por prefixo do código: só o pedido correspondente aparece.
- Paginação com 1 item por página: recebe 1 item e `X-Total-Pages` é o número de pedidos.
- Tamanho de página acima de 50: recebe 400.
- Token de outra produtora: recebe 403.
- Pedido de outra produtora: lista vazia, com `X-Total-Items` 0.
- Sem token: recebe 401.

## Fora do escopo

Esta entrega não inclui:

- **Cards de totais** no topo da aba. Fica para um requisito próprio.
- **Detalhe do pedido do produtor**: está nesta entrega (RQ#0001 e RQ#0002), com os ingressos emitidos. O detalhe de pedido em `GET /api/v1/orders/{code}` é do comprador.
- **Afiliado**: a coluna existe, mas o nome do afiliado ainda não tem origem no modelo e sai vazio.
- **Taxa e comissão**: os campos existem na resposta, mas saem zerados, porque ainda não têm origem no modelo.
- **Busca por nome do comprador**.
- **Link "Ver vendas"** no detalhe do evento: a página de destino está pronta, mas o link ainda não existe na tela.
- Migração das listas dos REQ11 e REQ13 para os cabeçalhos de paginação, e painel no Grafana.
