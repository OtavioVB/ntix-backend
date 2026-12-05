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

Ao clicar no número do pedido na lista, o produtor abre o detalhe daquela venda. É onde ele confere o que foi pago, por quem, para qual evento, como o valor foi formado e quais ingressos foram emitidos, sem recorrer a planilha ou e-mail.

> Estado: a tela do detalhe já existe na página real (RQ#0001). O refinamento RQ#0002 (branch `feat/rq0002-refinamento-detalhe-pedido`) segue o Contrato v4: cartão do evento reutilizável, comanda financeira, logo do provedor e ingressos com link para a tela do ingresso. A demonstração e a página real mostram a mesma experiência. Pontos em aberto estão marcados como **a definir**.

### O que o produtor vê

- **Cabeçalho**: o número do pedido, com o selo **Pago** em verde ao lado do título; data e hora do pagamento; canal de venda.
- **Evento**: um cartão com a imagem do evento, a data, o local (nome do local, cidade e estado), um resumo do evento e o link para a página dele no painel (aba Eventos). O cartão é carregado à parte: a tela do pedido aparece primeiro e o cartão completa em seguida. O resumo mostra poucas linhas; o restante fica cortado visualmente, com o texto completo disponível na página do evento. É a mesma peça usada na tela do ingresso.
- **Comprador**: nome, e-mail e CPF ofuscado. Aparecem só os 3 primeiros e os 2 últimos dígitos; o número completo nunca é mostrado (RN10). O detalhe não traz nota explicando a ofuscação.
- **Comanda**: bloco financeiro montado como a conta de um restaurante, em um único cartão:
  - **Itens**: uma linha por lote vendido, no formato "{lote} x{quantidade}" e o valor (por exemplo, "Pista x1  R$ 120,00").
  - **Subtotal**: a soma dos itens.
  - **Saídas** (rótulo pequeno e discreto, em tom mais apagado):
    - **Taxa da plataforma**, em vermelho;
    - **Taxa da afiliação**, em vermelho.
  - **Totais** (rótulo pequeno e discreto):
    - **Total líquido**, em verde. Hoje ele é igual ao subtotal, porque a intermediação ainda não existe.
  - Selo **Não disponível**, em vermelho, junto ao bloco de saídas. Onde fica o selo: **a definir**.
  - As taxas aparecem com **R$ 0,00**, porque o cálculo ainda não existe (RN8 e RN9). A explicação aparece num balão ao passar o mouse sobre o ícone **i** ou ao focá-lo com o teclado. Textos do balão: taxa, "Cálculo ainda não existe; por isso aparece R$ 0,00."; afiliado, "Cálculo da comissão ainda não existe; por isso aparece R$ 0,00.". Se o balão continua no bloco de saídas: **a definir**.
- **Pagamento**: em colunas, com data, situação (pago) e o método deste pedido, com ícone: **Pix**, **Boleto** ou **Cartão de crédito**. A tela não lista os métodos aceitos. Quando o pedido não tem dados de pagamento, o que aparece: **a definir**.
- **Integração**: o logo do provedor de pagamento (por exemplo, AbacatePay) e o nome do provedor. Enquanto não houver o logo oficial de um provedor, aparece um monograma com as iniciais do nome dele. O nome da integração (o nome que a produtora deu à conexão) aparece como observação pequena. Quando o pedido não tem integração, o que aparece: **a definir**.
- **Ingressos emitidos**: lista com um código por ingresso do pedido. Cada código abre a tela do ingresso (ver seção abaixo). A lista existe sempre, mesmo com um só ingresso.

### Passo a passo

1. Na lista de **Vendas e ingressos**, a pessoa encontra o pedido pelo filtro de número, de evento ou de canal.
2. Clica no número do pedido, na linha da lista.
3. O detalhe abre com cabeçalho, comprador, comanda, pagamento, integração e ingressos. Nenhum dado de outra venda aparece junto.
4. O cartão do evento aparece logo depois. Enquanto carrega, mostra um esqueleto de carregamento. Se o evento não existe mais, o cartão mostra **indisponível**, sem link. Se houver erro, só o cartão mostra o erro, e o restante da página continua na tela. Textos desses estados: **a definir**.
5. Para ver a explicação das taxas, passa o mouse ou foca o ícone **i**. O balão aparece e some ao sair.
6. Para ir ao evento, clica no cartão ou no nome do evento e abre a página dele na aba Eventos do painel.
7. Para ver um ingresso, clica num dos códigos em **Ingressos emitidos** e abre a tela do ingresso.
8. Se o pedido não é da produtora, ou não existe, a tela não mostra dados. Aparece **Pedido não encontrado**, com "Este pedido não existe na sua produtora." e o botão **Voltar para vendas**.
9. Se a pessoa consulta com frequência demais em pouco tempo, aparece "Muitas consultas em sequência. Aguarde alguns segundos.". Essa é a mensagem que a tela atual já mostra; a confirmação do texto para o produto é **a definir**.
10. Se a sessão deixou de valer, o painel encerra a sessão e a pessoa volta ao login.

## Tela do ingresso

Ao clicar num código de ingresso no detalhe do pedido, o produtor abre a tela daquele ingresso. Ela serve para conferir quem é o portador, de qual venda ele vem e para qual evento.

### O que o produtor vê

- **Cabeçalho**: o código do ingresso, com o selo **Válido** em verde ao lado do título, e o número do pedido de origem.
- **Evento**: o mesmo cartão do evento usado no detalhe do pedido (imagem, data, local, resumo e link para a aba Eventos). O cartão é carregado à parte, com os mesmos estados.
- **Lote**: o nome do lote em que o ingresso foi vendido.
- **Comprador**: nome, e-mail e CPF ofuscado, com a mesma regra do detalhe (RN10).
- **Emissão**: data e hora em que o ingresso foi emitido.

### Passo a passo do ingresso

1. No detalhe do pedido, a pessoa clica num código de **Ingressos emitidos**.
2. A tela do ingresso abre com o cabeçalho, o cartão do evento, o lote, o comprador e a data de emissão.
3. Se o ingresso não existe ou não é da produtora, aparece **Ingresso não encontrado**, com "O ingresso informado não foi encontrado.". O botão de volta ao pedido e a mensagem própria dessa tela: **a definir**.
4. Se a consulta for cancelada, aparece "A consulta do ingresso foi cancelada.".
5. Se a sessão deixou de valer, o painel encerra a sessão e a pessoa volta ao login.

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
| RN8. Intermediação ainda não disponível | Na comanda, o bloco de saídas traz as taxas da plataforma e da afiliação com R$ 0,00, em vermelho, e o Total líquido é igual ao subtotal. Nenhum valor de taxa é calculado. | Selo "Não disponível", "R$ 0,00" e, no balão do ícone "i" (se mantido): "Cálculo ainda não existe; por isso aparece R$ 0,00." |
| RN9. Comissão de afiliado ainda não disponível | Na comanda, a taxa da afiliação aparece com R$ 0,00, mesmo em venda de canal de afiliados. Não há cálculo ainda. | "R$ 0,00" e, no balão do ícone "i" (se mantido): "Cálculo da comissão ainda não existe; por isso aparece R$ 0,00." |
| RN10. CPF nunca completo | O CPF do comprador só aparece ofuscado (3 primeiros e 2 últimos dígitos), em qualquer tela, resposta ou registro, inclusive na tela do ingresso. O número completo não sai do servidor. Não há nota explicativa na tela. | Só a parte ofuscada do CPF |
| RN11. Limite de consultas por dispositivo | O detalhe do pedido é limitado a 10 consultas por segundo por dispositivo (identificado pelo `X-Device-Id`) somado à sessão do produtor (`jti` do token). O gateway aplica o limite por dispositivo e por IP, com 100 requisições por segundo. Passou do limite, a consulta é recusada e pode ser repetida em instantes. | "Muitas consultas em sequência. Aguarde alguns segundos." (texto atual da tela; confirmação **a definir**) |
| RN12. Cartão do evento | O cartão mostra o evento como está hoje. A comanda e os itens mostram o que foi pago na venda. Se o evento não existe mais, o cartão aparece como indisponível, sem link, e o restante do pedido continua visível. | Cartão "indisponível" e erro do cartão: textos **a definir** |
| RN13. Ingresso só da produtora | A tela do ingresso só mostra ingressos da própria produtora. | "Ingresso não encontrado." (texto a confirmar para o caso de outra produtora) |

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

### Detalhe do pedido: sequência

O detalhe é montado em duas chamadas. Primeiro o pedido, que traz só o identificador do evento. Depois, com esse identificador, o cartão do evento.

```mermaid
sequenceDiagram
    autonumber
    actor P as Produtor
    participant W as Tela do pedido (web)
    participant G as Gateway (Nginx)
    participant A as API
    participant DB as Banco (PostgreSQL)
    P->>W: clica no número do pedido
    W->>G: pede o detalhe do pedido com o token do produtor
    G->>G: confere o limite de consultas
    G->>A: repassa a consulta
    A->>A: confere o token e se o pedido é da produtora
    A->>DB: lê o pedido, o comprador, os itens, o pagamento, a integração e os ingressos emitidos
    DB-->>A: dados (o evento aparece só pelo identificador)
    A->>A: ofusca o CPF e monta a resposta sem cache
    A-->>G: 200 com o pedido, ou recusa
    G-->>W: resposta
    W-->>P: cabeçalho, comprador, comanda, pagamento, integração e ingressos
    W->>G: pede o evento pelo identificador que veio no pedido
    G->>A: repassa a consulta
    A->>A: confere o token e se o evento é da produtora
    A->>DB: lê o evento (imagem, data, local, resumo)
    DB-->>A: dados do evento
    A-->>G: 200 com o evento, ou recusa
    G-->>W: resposta
    W-->>P: cartão do evento, ou indisponível, ou erro só do cartão
    Note over A,W: Pedido: 400 número inválido, 404 pedido não encontrado na produtora, 429 excesso de consultas, 499 consulta cancelada; 401 e 403 pela política de acesso. Evento: 404 EVENT_NOT_FOUND ou PRODUCER_NOT_FOUND (cartão indisponível). Se o limite de consultas vale também para o cartão: a definir.
```

### Detalhe do pedido: visão de arquitetura

```mermaid
flowchart LR
    subgraph Front["web/ (React)"]
        D[Tela do pedido: cabeçalho, comprador, comanda, pagamento, integração, ingressos]
        E[Cartão do evento: EventCard, reutilizado na tela do ingresso]
        F[Logo ou monograma do provedor: ProviderLogo]
        I[Tela do ingresso]
    end
    subgraph GW["gateway/ (Nginx)"]
        L[Limite de consultas]
    end
    subgraph API["src/WebApi"]
        C[ProducerSalesV1Controller]
        EV[Controller de eventos do produtor]
    end
    subgraph App["src/Application"]
        U[GetProducerSalesOrderUseCase]
        T[GetProducerTicketUseCase]
        EU[Caso de uso do evento do produtor]
    end
    subgraph Dom["src/Domain"]
        V[OffuscatedValueObject: CPF]
        P[ProviderCodeValueObject]
    end
    subgraph Inf["src/Infra"]
        R[SalesRepository: pedido e ingresso]
        ER[Consulta do evento do produtor]
    end
    D --> L --> C --> U --> V
    D --> F
    D --> E
    E --> EV --> EU --> ER
    I --> C --> T --> R
    I --> E
    U --> P
    U --> R --> DB[(PostgreSQL: orders, customers, events, ingressos)]
    ER --> DB
```

### Tela do ingresso: sequência

```mermaid
sequenceDiagram
    autonumber
    actor P as Produtor
    participant W as Tela do ingresso (web)
    participant G as Gateway (Nginx)
    participant A as API
    participant DB as Banco (PostgreSQL)
    P->>W: clica num código de ingresso do pedido
    W->>G: pede o detalhe do ingresso com o token do produtor
    G->>A: repassa a consulta
    A->>A: confere o token e se o ingresso é da produtora
    A->>DB: lê o ingresso, o lote, o comprador e a data de emissão
    DB-->>A: dados (o evento aparece só pelo identificador)
    A-->>G: 200 com o ingresso, ou 404
    G-->>W: resposta
    W->>G: pede o evento pelo identificador que veio no ingresso
    G->>A: repassa a consulta
    A->>DB: lê o evento
    DB-->>A: dados do evento
    A-->>G: 200 com o evento, ou recusa
    G-->>W: resposta
    W-->>P: ingresso e cartão do evento
    Note over A,W: Ingresso: 404 TICKET_NOT_FOUND, 499 GET_PRODUCER_TICKET_CANCELED; 401 e 403 pela política de acesso.
```

## Na implementação

| Peça | Onde |
|---|---|
| Endpoint da lista | `GET /api/v1/producers/{slug}/sales/orders` em `src/WebApi/Controllers/ProducerSalesV1Controller.cs`. Política `ProducerUser`: token válido e slug igual ao da produtora do token. |
| Filtros e paginação | `orderCode`, `eventId`, `channel` (`HUB`, `STORE` ou `AFFILIATE`), `page` (padrão 1) e `pageSize` (de 1 a 50, padrão 20). |
| Cabeçalhos de resposta | `X-Current-Page`, `X-Page-Size`, `X-Current-Items`, `X-Total-Items` e `X-Total-Pages`. Expostos no CORS, e também presentes com página vazia. |
| Corpo da resposta da lista | Só a lista de itens (sem envelope). Campos: `orderCode`, `paidAt`, `channel`, `affiliateName`, `buyer` (name, email), `event` (id, name), `batchName`, `quantity`, `unitPriceCents`, `totalCents`, `feeCents`, `commissionCents`. |
| Caso de uso da lista | `src/Application/UseCases/GetProducerSalesOrders/` |
| Consulta da lista | `src/Infra/PostgreSql/Repositories/Orders/SalesRepository.cs`: contagem e listagem em `orders.sale_entry`, só pedidos com `status = 'PAID'`. |
| Índice | `data/orders/010-create-producer-sales-indexes.sql` (`id_producer`, `paid_at` decrescente). |
| Gateway | `gateway/ntix.conf`: a rota aceita só GET (os demais métodos recebem 403), com limite de chamadas por IP e 429 com `Retry-After: 1`. |
| Tela da lista | `web/src/pages/panel/production/SalesRealPage.tsx`, cliente em `web/src/api/sales.ts`, rota em `PanelRoutes.tsx` (com `?api=real`; a demonstração continua com a página fictícia). |
| Códigos de recusa da lista | 400 `SALES_ORDER_FILTER_INVALID` (filtro ou paginação inválidos); 404 `PRODUCER_NOT_FOUND` (produtora inexistente); 499 `GET_PRODUCER_SALES_ORDERS_CANCELED` (consulta cancelada pelo cliente); 401 e 403 pela política de acesso. |
| Logs da lista | Filtro com o código do pedido mascarado nos 4 últimos caracteres, página e quantidades. Sem nome nem e-mail. Eventos 9151 a 9155. |
| Detalhe do pedido | `GET /api/v1/producers/{slug}/sales/orders/{orderCode}` em `ProducerSalesV1Controller.cs`, caso de uso `GetProducerSalesOrderUseCase`. Resposta do Contrato v4: `orderCode`, `paidAt`, `status`, `channel`, `event` (só `id`), `financial` (subtotal, taxas da plataforma e da afiliação, líquido e status), `quantity`, `buyer`, `items`, `tickets` (código e id por ingresso), `payment` (método e status; pode vir nulo) e `integration` (`providerCode`, `providerName`, `integrationName`; pode vir nulo). A observação de integração (`note`) e o nome do evento saem da resposta. |
| Tela do detalhe | `web/src/pages/panel/production/SalesOrderDetailPage.tsx`, rota `vendas/:orderCode/detalhes`; cliente `getProducerSalesOrder` em `web/src/api/sales.ts`. O clique na linha da lista leva a essa rota. |
| Cartão do evento | `web/src/pages/panel/production/EventCard.tsx` (novo). Busca o evento em `GET /api/v1/producers/{slug}/events/{eventId}` (já existente; devolve id, título, descrição, data de início, nome do local, cidade, estado e imagem). Na demonstração, usa `EventCardView`, sem consulta. |
| Logo do provedor | `web/src/pages/panel/production/ProviderLogo.tsx` (novo), mapeado pelo `providerCode`. Assets em `web/src/assets/providers/`. Por ora só o mapa e o monograma; o logo oficial será fornecido pelo usuário. |
| Ingresso | `GET /api/v1/producers/{slug}/tickets/{ticketId}`, caso de uso `GetProducerTicketUseCase`. Resposta: `ticketId`, `code`, `status`, `orderCode`, `event` (só `id`), `batchName`, `buyer` e `issuedAt`. Tela em `web/src/pages/panel/production/SalesTicketPage.tsx`, rota `vendas/:orderCode/ingressos/:ticketId`. |
| Códigos de recusa do detalhe | 400 `SALES_ORDER_CODE_INVALID` (número com formato inválido); 404 `SALES_ORDER_NOT_FOUND` (pedido não encontrado na produtora); 499 `GET_PRODUCER_SALES_ORDER_CANCELED` (consulta cancelada); 429 pelo limite de consultas; 401 e 403 pela política de acesso. |
| Códigos de recusa do evento | 404 `EVENT_NOT_FOUND` (evento não existe) e `PRODUCER_NOT_FOUND` (produtora inexistente). Ambos mostram o cartão como indisponível. |
| Códigos de recusa do ingresso | 404 `TICKET_NOT_FOUND` (ingresso não encontrado: "O ingresso informado não foi encontrado."); 499 `GET_PRODUCER_TICKET_CANCELED` ("A consulta do ingresso foi cancelada."); 401 e 403 pela política de acesso. |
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
- Detalhe do pedido: a resposta traz só o identificador do evento; o nome do evento não aparece na resposta.
- Detalhe do pedido sem integração ou sem pagamento: a resposta traz esses campos nulos, sem erro.

## Fora do escopo

Esta entrega não inclui:

- **Cards de totais** no topo da aba. Fica para um requisito próprio.
- **Detalhe do pedido do produtor**: está nesta entrega (RQ#0001 e RQ#0002), com os ingressos emitidos e a tela do ingresso. O detalhe de pedido em `GET /api/v1/orders/{code}` é do comprador.
- **Afiliado**: a coluna existe, mas o nome do afiliado ainda não tem origem no modelo e sai vazio.
- **Taxa e comissão**: os campos existem na resposta, mas saem zerados, porque ainda não têm origem no modelo. O Total líquido também fica igual ao subtotal até a intermediação existir.
- **Busca por nome do comprador**.
- **Link "Ver vendas"** no detalhe do evento: a página de destino está pronta, mas o link ainda não existe na tela.
- **Cache do cartão do evento**: cada abertura do pedido ou do ingresso consulta o evento de novo.
- Migração das listas dos REQ11 e REQ13 para os cabeçalhos de paginação, e painel no Grafana.

## Perguntas em aberto

Estes pontos não estão no requisito nem no contrato. Ficam como **a definir** até o produto responder:

1. Textos dos estados do cartão do evento: carregando, indisponível e erro.
2. Onde fica o selo **Não disponível** na comanda, e se o balão do ícone **i** continua nas taxas.
3. O que a tela mostra quando o pedido vem sem pagamento ou sem integração.
4. Texto da mensagem de ingresso que não é da produtora, e o botão de volta na tela do ingresso.
5. Se a tela do ingresso tem link de volta ao pedido de origem.
6. Se o limite de consultas do detalhe também vale para a consulta do cartão do evento.
7. Outros estados de ingresso além de **Válido**.
8. Texto da mensagem de limite de consultas (já listado na RN11).
