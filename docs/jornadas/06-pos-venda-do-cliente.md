# Jornada 6: Pós-venda do cliente (meus pedidos e meus ingressos)

> Depois de comprar, o cliente encontra na própria conta todos os pedidos e ingressos, de qualquer produtora, e abre cada um para ver os detalhes.

**Status: Implementada.** A conta do cliente mostra os pedidos e os ingressos com a API real. Ficam de fora a transferência de ingresso, a devolução de dinheiro e a entrada na portaria.

## Por que é crítica

É onde o cliente recebe o que comprou. Sem isso, ele não acha o ingresso na hora do evento e aciona o suporte. Também é onde a compra vira confiança para comprar de novo.

## Personas que compõem a jornada

- **Cliente**: entra na conta, vê os pedidos e os ingressos e abre cada um.

Não há outras personas nesta jornada. A produtora vê as mesmas vendas pela jornada 5, do lado dela.

## Domínios e subdomínios

| Domínio | Subdomínio e papel na jornada |
|---|---|
| Clientes | Conta do comprador e seus dados |
| Sessão de autenticação do cliente | Garante que o cliente vê só os próprios pedidos e ingressos |
| Pedidos | Lista de pedidos do cliente e detalhe de cada um |
| Ingressos | Lista de ingressos do cliente e detalhe de cada um |

## Passo a passo da experiência

1. O cliente entra na conta com o e-mail ou CPF e a senha.
2. Abre **Pedidos** e vê a lista, do mais recente ao mais antigo, com situação, evento e total.
3. Abre um pedido e vê os ingressos dele, com o total pago.
4. Abre **Ingressos** e vê todos os ingressos, de todos os eventos e produtoras, em páginas.
5. Abre um ingresso e vê o código, o evento, a data e o local.

### Mensagens e situações

| Situação | O que o cliente vê |
|---|---|
| Sessão encerrada | Precisa entrar de novo na conta. |

## Sequência

```mermaid
sequenceDiagram
    autonumber
    actor Cliente
    participant Web as Conta (web)
    participant API as API Ntix
    participant DB as Banco

    Cliente->>Web: Entra na conta
    Web->>API: POST /api/v1/customers/sessions
    Cliente->>Web: Abre Pedidos
    Web->>API: GET /api/v1/customers/me/orders
    API->>DB: Lê os pedidos do cliente
    API-->>Web: Lista paginada
    Cliente->>Web: Abre um pedido
    Web->>API: GET /api/v1/orders/{code}
    API-->>Web: Detalhe do pedido e ingressos
    Cliente->>Web: Abre Ingressos
    Web->>API: GET /api/v1/customers/me/tickets
    API-->>Web: Lista paginada de ingressos
    Cliente->>Web: Abre um ingresso
    Web->>API: GET /api/v1/customers/me/tickets/{code}
    API-->>Web: Detalhe do ingresso
```

## Visão de arquitetura

```mermaid
flowchart LR
    Cliente([Cliente]) --> Conta[Conta - web]
    Conta --> API[API Ntix]
    API --> Sessao[Sessão do cliente]
    API --> Pedidos[Pedidos do cliente]
    API --> Ingressos[Ingressos do cliente]
    Pedidos --> DB[(Banco)]
    Ingressos --> DB
```

## Mapa de telas e endpoints

| Tela (`web/`) | Endpoint | Funcionalidade |
|---|---|---|
| Conta > Pedidos | `GET /api/v1/customers/me/orders` | [REQ13](../../backlog/REQ13-pedidos-e-ingressos-do-cliente.md) |
| Conta > Pedido | `GET /api/v1/orders/{code}` | [REQ13](../../backlog/REQ13-pedidos-e-ingressos-do-cliente.md) |
| Conta > Ingressos | `GET /api/v1/customers/me/tickets` | [REQ13](../../backlog/REQ13-pedidos-e-ingressos-do-cliente.md) |
| Conta > Ingresso | `GET /api/v1/customers/me/tickets/{code}` | [REQ13](../../backlog/REQ13-pedidos-e-ingressos-do-cliente.md) |
| Entrar na conta | `POST /api/v1/customers/sessions` | [REQ12](../../backlog/REQ12-autenticacao-do-cliente.md) |

## Regras de negócio

| Regra | Comportamento |
|---|---|
| Pedidos do mais recente ao mais antigo | Lista paginada. |
| Visão só do próprio cliente | Nenhum cliente vê pedido ou ingresso de outro. |
| Pedidos de qualquer produtora | Aparecem todos na mesma conta, do hub ou de qualquer loja. |
| Página | Até 50 itens por página, com 20 por padrão. |

## Pontos faltantes

- **Transferência de ingresso** para outra pessoa, com troca de titular.
- **Cancelamento e devolução de dinheiro** pelo próprio cliente.
- **Envio por e-mail, PDF ou carteira do celular** do ingresso.
- **Entrada na portaria** visível na conta (jornada 2).
- **Recuperação de senha** e verificação de e-mail (jornada do cliente, sobre o REQ12).
- **Edição dos dados** do cliente.

## Histórico

Entregue pelo REQ13 (pedidos e ingressos do cliente), sobre o login do REQ12. Veja [REQ13](../../backlog/REQ13-pedidos-e-ingressos-do-cliente.md) e [REQ12](../../backlog/REQ12-autenticacao-do-cliente.md).
