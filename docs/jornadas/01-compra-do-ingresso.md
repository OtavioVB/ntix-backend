# Jornada 1: Compra do ingresso pelo cliente

> O comprador escolhe o ingresso, reserva a vaga, paga com Pix e recebe os ingressos, enquanto o dinheiro cai direto na conta da produtora.

**Status: Implementada Parcialmente.** O caminho principal funciona de ponta a ponta com Pix. Ainda faltam outras formas de pagamento, devolução de dinheiro e alguns avisos.

## Por que é crítica

É a jornada que gera receita. Se ela falha, a Ntix não vende e a produtora não recebe. Por isso é a mais crítica da plataforma.

## Personas que compõem a jornada

- **Cliente**: escolhe o evento, cria a conta, entra, escolhe os lotes, paga e acompanha o pedido.
- **Produtora**: é dona do evento e da conta de recebimento. Sem o evento publicado e a conta configurada, nada é vendido. Ela não age durante a compra, mas a compra depende do que ela preparou.
- **Plataforma**: cria a cobrança Pix na conta da produtora, recebe o aviso de pagamento do AbacatePay, confirma o pagamento na fonte e emite os ingressos.

## Domínios e subdomínios

| Domínio | Subdomínios e papel na jornada |
|---|---|
| Eventos | Vitrine pública (lista e página do evento), evento publicado |
| Ingressos | Lotes (preço, quantidade e janela de venda), disponibilidade, emissão dos ingressos |
| Pedidos | Criação do pedido com reserva, consulta do pedido |
| Pagamentos | Métodos disponíveis, cobrança Pix, aviso de pagamento (webhook) |
| Sessão de autenticação do cliente | Login, renovação e saída do comprador |
| Clientes | Cadastro do comprador e dados da conta |

## Passo a passo da experiência

1. O comprador abre o hub da Ntix ou a loja da produtora e vê os eventos publicados.
2. Abre a página de um evento e vê os lotes à venda, com preço e quantidade disponível.
3. Se ainda não tem conta, cria uma. Para comprar, entra com o e-mail ou CPF e a senha.
4. Escolhe os lotes e as quantidades e segue para o pagamento. Os ingressos ficam **reservados por 15 minutos**.
5. Vê os métodos de pagamento disponíveis. Hoje, só Pix.
6. Recebe o QR Code e o código "copia e cola" do Pix.
7. Paga no banco. A tela acompanha e mostra a confirmação quando o pagamento é reconhecido.
8. Vê o pedido como pago, com os ingressos emitidos. Os ingressos também aparecem na conta, na jornada 6.

### Mensagens e situações

| Situação | O que a pessoa vê |
|---|---|
| Lote esgotado | O lote aparece indisponível e não pode ser escolhido. |
| Pedido criado | Pedido aguardando pagamento, com a reserva ativa até o horário indicado. |
| Reserva vencida antes do pagamento | Os ingressos voltam a ficar à venda para outras pessoas. O comprador precisa montar um novo pedido. |
| Pagamento confirmado | Pedido pago e ingressos emitidos. |
| Pix pago depois que a reserva venceu | O pagamento é aceito: o pedido vira pago e os ingressos são emitidos, mesmo que o lote tenha passado da quantidade. A produtora é avisada para tratar o caso. |

## Sequência

```mermaid
sequenceDiagram
    autonumber
    actor Produtora
    actor Cliente
    participant Web as Tela (web)
    participant API as API Ntix
    participant DB as Banco
    participant AP as AbacatePay (conta da produtora)

    Produtora->>API: Cria evento, lotes e publica (jornada 4)
    Cliente->>Web: Abre o hub ou a loja
    Web->>API: GET /api/v1/events
    Web->>API: GET /api/v1/events/{eventSlug}
    Cliente->>Web: Entra na conta
    Web->>API: POST /api/v1/customers/sessions
    Cliente->>Web: Escolhe lotes e quantidades
    Web->>API: POST /api/v1/orders
    API->>DB: Reserva os ingressos por 15 minutos
    API-->>Web: Pedido aguardando pagamento
    Web->>API: GET /api/v1/orders/{code}/payment-methods
    Web->>API: POST /api/v1/orders/{code}/payments (Pix)
    API->>AP: Cria a cobrança Pix com a chave da produtora
    AP-->>API: Código copia e cola e QR Code
    API-->>Web: Pix para pagar
    Cliente->>AP: Paga o Pix no banco
    AP->>API: Aviso de pagamento (webhook)
    API->>AP: Confirma o pagamento na fonte
    API->>DB: Pedido pago, ingressos emitidos, fato registrado
    Web->>API: GET /api/v1/orders/{code} (consulta até pago)
    API-->>Web: Pedido pago com os ingressos
```

## Visão de arquitetura

```mermaid
flowchart LR
    Cliente([Cliente]) --> Hub[Hub e loja - web]
    Hub --> API[API Ntix]
    API --> Eventos[Eventos e lotes]
    API --> Pedidos[Pedidos e reserva]
    API --> Pagamentos[Pagamentos Pix]
    API --> Clientes[Sessão do cliente]
    Pagamentos --> AP[AbacatePay]
    AP -->|aviso de pagamento| Pagamentos
    Pagamentos --> Ingressos[Emissão de ingressos]
    Pagamentos -.registro de pedido pago na outbox.-> Futuro[Extrato e e-mails, próximos requisitos]
```

## Mapa de telas e endpoints

| Tela (`web/`) | Endpoint | Funcionalidade |
|---|---|---|
| Painel > Eventos | `POST` e `GET /api/v1/producers/{slug}/events`, `GET` e `PUT .../events/{eventId}` | [REQ9](../../backlog/REQ9-eventos-do-produtor.md) |
| Painel > Evento > Lotes | `POST` e `GET .../events/{eventId}/batches`, `PUT .../batches/{batchId}` | [REQ10](../../backlog/REQ10-lotes-de-ingressos-e-publicacao-do-evento.md) |
| Painel > Evento > Publicar | `POST .../events/{eventId}/publication` | [REQ10](../../backlog/REQ10-lotes-de-ingressos-e-publicacao-do-evento.md) |
| Hub e loja | `GET /api/v1/events` (com filtro por produtora na loja) | [REQ11](../../backlog/REQ11-vitrine-publica-de-eventos.md) |
| Página do evento | `GET /api/v1/events/{eventSlug}` | [REQ11](../../backlog/REQ11-vitrine-publica-de-eventos.md) |
| Cadastro do comprador | `POST /api/v1/customers` (já existia) | Cadastro anterior ao backlog |
| Login do comprador | `POST /api/v1/customers/sessions`, `.../sessions/refresh`, `.../sessions/revoke` | [REQ12](../../backlog/REQ12-autenticacao-do-cliente.md) |
| Conta > Meus dados | `GET /api/v1/customers/me` | [REQ12](../../backlog/REQ12-autenticacao-do-cliente.md) |
| Checkout | `POST /api/v1/orders`, `GET /api/v1/orders/{code}/payment-methods`, `POST /api/v1/orders/{code}/payments` | [REQ6](../../backlog/REQ6-criacao-de-pedidos.md), [REQ7](../../backlog/REQ7-pagamento-de-pedidos-com-pix.md) |
| Pedido confirmado | `GET /api/v1/orders/{code}` (consulta até pago) | [REQ6](../../backlog/REQ6-criacao-de-pedidos.md), [REQ8](../../backlog/REQ8-efetivacao-dos-pagamentos.md) |
| Aviso do AbacatePay | `POST /api/v1/payment-webhooks/abacatepay` (não é tela; quem chama é o AbacatePay) | [REQ8](../../backlog/REQ8-efetivacao-dos-pagamentos.md) |
| Painel > Integrações | Mostra a URL do aviso a cadastrar no AbacatePay | [REQ8](../../backlog/REQ8-efetivacao-dos-pagamentos.md) |

Endpoints desta jornada na API:

| Método e caminho | Para que serve | Funcionalidade |
|---|---|---|
| `GET /api/v1/events` | Lista os eventos publicados | [REQ11](../../backlog/REQ11-vitrine-publica-de-eventos.md) |
| `GET /api/v1/events/{eventSlug}` | Mostra um evento com seus lotes | [REQ11](../../backlog/REQ11-vitrine-publica-de-eventos.md) |
| `POST /api/v1/customers` | Cria a conta do comprador | Anterior ao backlog |
| `POST /api/v1/customers/sessions` | Entra na conta | [REQ12](../../backlog/REQ12-autenticacao-do-cliente.md) |
| `POST /api/v1/customers/sessions/refresh` | Renova a sessão | [REQ12](../../backlog/REQ12-autenticacao-do-cliente.md) |
| `POST /api/v1/customers/sessions/revoke` | Encerra a sessão | [REQ12](../../backlog/REQ12-autenticacao-do-cliente.md) |
| `GET /api/v1/customers/me` | Dados do comprador logado | [REQ12](../../backlog/REQ12-autenticacao-do-cliente.md) |
| `POST /api/v1/orders` | Cria o pedido e reserva os ingressos | [REQ6](../../backlog/REQ6-criacao-de-pedidos.md) |
| `GET /api/v1/orders/{code}` | Consulta o pedido e seu estado | [REQ6](../../backlog/REQ6-criacao-de-pedidos.md), [REQ8](../../backlog/REQ8-efetivacao-dos-pagamentos.md) |
| `GET /api/v1/orders/{code}/payment-methods` | Lista os métodos que podem ser usados no pedido | [REQ7](../../backlog/REQ7-pagamento-de-pedidos-com-pix.md) |
| `POST /api/v1/orders/{code}/payments` | Gera a cobrança Pix | [REQ7](../../backlog/REQ7-pagamento-de-pedidos-com-pix.md) |
| `POST /api/v1/payment-webhooks/abacatepay` | Recebe o aviso de pagamento | [REQ8](../../backlog/REQ8-efetivacao-dos-pagamentos.md) |

Para a produtora, a jornada depende dos endpoints de eventos, lotes e de integrações de pagamento (`GET /api/v1/payment-providers`, `.../payment-integrations`, `.../payment-routes`), descritos nas jornadas 3 e 4.

## Regras de negócio

| Regra | O que acontece |
|---|---|
| Reserva de 15 minutos | O pedido segura os ingressos por 15 minutos. Passado esse prazo sem pagamento, a reserva vence sozinha. |
| Estoque | O que sobra de um lote é o total menos o que já foi vendido e o que está reservado por pedidos ainda válidos. |
| Só Pix | O checkout só oferece o método que já tem integração pronta. Cartão e boleto ainda não. |
| Dinheiro direto para a produtora | O pagamento cai na conta AbacatePay da própria produtora. A Ntix não retém nada nesta jornada. |
| Total do pedido | É a soma dos itens. Não há taxa de serviço cobrada do comprador. |
| Valores | Trabalhados em centavos, sem arredondamento. |
| Códigos curtos | O comprador vê o código do pedido (começa com `NX`) e o código de cada ingresso, nunca o identificador interno. |
| Pagamento confirmado na fonte | O aviso do AbacatePay não basta: a Ntix confirma o pagamento com o próprio AbacatePay antes de emitir os ingressos. |
| Pagamento repetido | Um mesmo aviso chegando mais de uma vez não emite ingressos duplicados. |
| Listas paginadas | Listas grandes vêm em páginas de até 50 itens, com 20 por padrão. |

## Detalhes técnicos

- O estoque não depende de uma rotina em segundo plano: a reserva vence por si só, pela data de expiração gravada no pedido.
- As regras de disponibilidade ficam em uma única regra de domínio, usada pela vitrine, pelo lote e pela criação do pedido.
- O evento de pedido pago é gravado na outbox, que é o ponto de partida para o extrato da carteira e para e-mails futuros.
- Os dados ficam em schemas separados: `customers`, `events`, `orders` e `payments`. Cada um é criado por scripts em `data/`, na ordem do caminho dos arquivos.
- A tabela de pedidos se chama `orders.orders`, porque `order` é palavra reservada no PostgreSQL.

## Pontos faltantes

- **Outras formas de pagamento**: cartão de crédito e boleto têm catálogo, mas não têm integração na Ntix.
- **Devolução de dinheiro**: estorno e reembolso (`transparent.refunded`) ainda não existem. Aviso de estorno é registrado e ignorado.
- **Cancelamento pelo comprador**: hoje, o pedido só some quando a reserva vence.
- **E-mail de confirmação** com os ingressos.
- **Cupons, meia-entrada e ingresso gratuito** (o menor valor de lote é R$ 1,00, por causa do mínimo do AbacatePay).
- **Venda por afiliado**: link de compartilhamento e comissão (jornada 12).
- **Taxa de intermediação e carteira**: o dinheiro vai direto para a produtora; o extrato e a taxa ainda não existem (jornada 10).
- **Produtora não aprovada pode vender**: não existe aprovação implementada. Provisoriamente, qualquer produtora cadastrada publica e vende (jornada 7).
- **Recuperação de senha** do comprador (jornada 6, sobre o REQ12).

## Histórico do fatiamento

Esta jornada foi entregue em partes, nesta ordem, cada uma com o seu requisito: REQ9 (eventos), REQ10 (lotes e publicação), REQ11 (vitrine pública) e REQ12 (login do comprador), REQ6 (pedido), REQ7 (Pix) e REQ8 (confirmação e emissão). O REQ13 (pedidos e ingressos na conta) fechou o caminho do pós-venda, na jornada 6. O REQ4, que liga a produtora às contas de pagamento, veio antes e é pré-requisito da cobrança.

O plano original está em [backlog/REQ4](../../backlog/REQ4-integracoes-de-pagamento-do-produtor.md), que reservou os números REQ6 a REQ8.
