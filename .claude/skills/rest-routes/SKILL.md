---
name: rest-routes
description: Convenção de rotas RESTful do ntix-backend. Use ao desenhar ou revisar um endpoint novo ou alterado (architect, gateway-developer e revisão de PR), para nomear o caminho a partir da tela do front: recurso no plural, identificador no caminho, sem verbo nem sufixo de ação.
---

# Convenção de rotas REST

O caminho de um endpoint nomeia um **recurso**; o método HTTP diz a **ação**. Quem desenha o contrato aplica esta regra antes de publicar o OpenAPI.

## As regras

1. **Recurso no plural.** `/events`, `/orders`, `/sales`, `/payment-routes`.
2. **Identificador no caminho.** O recurso específico vai em `{...}`: `/events/{eventId}`, `/orders/{orderCode}`.
3. **Sem verbo nem sufixo de ação.** Nada de `/getOrder`, `/createEvent`, `/cancelar`, `/detalhes`, `/refresh`. A ação vem do método: `GET`, `POST`, `PUT`, `PATCH`, `DELETE`.
4. **Aninhamento só para o que pertence ao pai.** `/events/{eventId}/sales/daily`: venda diária pertence ao evento. Subrecurso que existe sem o pai não é aninhado.
5. **Hífen para composto**, minúsculo: `payment-integrations`, nunca `paymentIntegrations` ou `payment_integrations`.
6. **Tela não dita a rota.** A tela do front pode ter um caminho com nome de ação (`/vendas/{numeroDoPedido}/detalhes`); a rota REST é o recurso que a tela lê, não o caminho da tela.

## Exemplo do projeto

Tela do produtor: `/vendas/{numeroDoPedido}/detalhes`.

- Recurso: o pedido de venda do produtor, dentro do produtor (`{slug}`) e da venda.
- Rota: `GET /api/v1/producers/{slug}/sales/orders/{orderCode}`.
- Não: `GET /api/v1/producers/{slug}/vendas/{numeroDoPedido}/detalhes` (nome da tela e sufixo de ação).

## Como revisar

Para cada rota do contrato, responda em uma linha: o recurso, o plural, o identificador e o método. Qualquer palavra no caminho que não seja recurso, identificador ou aninhamento é desvio.

Exceções aceitas, que não servem de modelo:

- `me` como alias do usuário autenticado (`/me/orders`, `/me/tickets/{code}`).
- Ações que não são CRUD, quando não há recurso que as represente (um pagamento que dispara um processo). Declare no contrato e devolva ao architect para decidir.

Dívida conhecida, para não copiar: as rotas de sessão e de publicação usam sufixo de ação (`sessions/refresh`, `sessions/revoke`, `refresh`, `revoke`, `{eventId}/publication`). Não as use como modelo; renomear é decisão de contrato (architect) com o supervisor.

## Quem usa

- **architect**: aplica as regras ao desenhar o Contrato v1 a partir da tela.
- **gateway-developer**: confere o caminho publicado pelo OpenAPI antes de criar o `location`; caminho com verbo ou sufixo volta ao supervisor como pergunta.
- **Revisão de PR**: a mesma checagem, linha a linha.
