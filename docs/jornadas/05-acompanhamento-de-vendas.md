# Jornada 5: Acompanhamento de vendas da produtora

> A produtora acompanha os pedidos pagos dos seus eventos: quem comprou, o que, por qual canal, quanto valeu e como as vendas evoluíram dia a dia.

**Status: Implementada Parcialmente.** A produtora já consulta as vendas reais, com filtros, paginação e o detalhe de cada pedido. Ainda não aparecem a receita líquida, a taxa e a comissão de afiliado, e a tela de clientes é só demonstração.

## Por que é crítica

É como a produtora confere o que está vendendo e tira dúvidas de compradores. Também é a base para decidir preço, lote e divulgação. A operação da Ntix usa a mesma consulta para atender quem pergunta sobre um pedido.

## Personas que compõem a jornada

- **Produtora**: consulta as vendas, filtra, abre o detalhe de um pedido e vê os ingressos emitidos. Quem faz isso é um usuário da produtora, pelo painel.
- **Cliente**: não age nesta jornada. Os dados do comprador (nome, e-mail, CPF com parte oculta) aparecem para a produtora, porque ela é a vendedora do ingresso.

## Domínios e subdomínios

| Domínio | Subdomínio e papel na jornada |
|---|---|
| Pedidos | Lista de pedidos pagos da produtora, detalhe do pedido |
| Ingressos | Ingressos emitidos de cada pedido e consulta de um ingresso |
| Eventos | Filtro por evento e vendas por dia de cada evento |
| Sessão de autenticação do usuário da produtora | Só a equipe da produtora vê as vendas dela |

## Passo a passo da experiência

1. A produtora abre **Vendas e ingressos** no painel.
2. Vê a lista de pedidos pagos, do mais recente ao mais antigo, com número do pedido, comprador, evento, canal, data, quantidade de ingressos, valor unitário e total.
3. Filtra por número do pedido, por evento ou por canal (Hub da Ntix ou loja da própria produtora). Pode trocar de página sem perder os filtros.
4. Clica em um pedido e vê o detalhe, com os dados do comprador (CPF com parte oculta) e a lista de ingressos emitidos.
5. Clica em um ingresso e vê o código dele e se ele está válido ou já usado.
6. Nos eventos, vê o gráfico de vendas por dia.

### Mensagens e situações

| Pedido ainda não pago (reserva em andamento) | Não aparece na lista de vendas, que mostra só pedidos pagos. |

## Sequência

```mermaid
sequenceDiagram
    autonumber
    actor Produtora
    participant Web as Painel Vendas (web)
    participant API as API Ntix
    participant DB as Banco

    Produtora->>Web: Abre Vendas e ingressos
    Web->>API: GET /api/v1/producers/{slug}/sales/orders?página e filtros
    API->>DB: Lê os pedidos pagos da produtora
    API-->>Web: Página de pedidos
    Produtora->>Web: Abre um pedido
    Web->>API: GET /api/v1/producers/{slug}/sales/orders/{orderCode}
    API->>DB: Lê o pedido e os ingressos
    API-->>Web: Detalhe com dados do comprador (CPF oculto)
    Produtora->>Web: Abre um ingresso
    Web->>API: GET /api/v1/producers/{slug}/tickets/{ticketId}
    API-->>Web: Ingresso e situação
```

## Visão de arquitetura

```mermaid
flowchart LR
    Produtora([Produtora]) --> Painel[Painel Vendas - web]
    Painel --> API[API Ntix]
    API --> Lista[Lista paginada de pedidos pagos]
    API --> Detalhe[Detalhe do pedido e do ingresso]
    API --> Dia[Vendas por dia do evento]
    Lista --> DB[(Banco)]
    Detalhe --> DB
    Dia --> DB
```

## Mapa de telas e endpoints

| Tela (`web/`) | Endpoint | Funcionalidade |
|---|---|---|
| Vendas e ingressos (lista) | `GET /api/v1/producers/{slug}/sales/orders` | [REQ17](../funcionalidades/REQ17-consulta-paginada-de-vendas-do-produtor.md) |
| Detalhe do pedido | `GET /api/v1/producers/{slug}/sales/orders/{orderCode}` | [RQ0001](../planos/RQ0001-detalhes-pedido-produtor.md) |
| Ingresso emitido | `GET /api/v1/producers/{slug}/tickets/{ticketId}` | [RQ0002](../planos/RQ0002-refinamento-detalhe-pedido.md) |
| Gráfico de vendas por dia | `GET /api/v1/producers/{slug}/events/{eventId}/sales/daily` | [REQ14](../../backlog/REQ14-organizacao-da-rota-de-eventos-do-produtor.md) |

## Regras de negócio

| Regra | Comportamento |
|---|---|
| Só pedidos pagos | A lista mostra apenas vendas efetivadas. |
| Paginação | Listas em páginas de 20 por padrão, com no máximo 50. |
| Sem contagem total | A lista não mostra o total de páginas, para não pesar com o crescimento da base. |
| Dados do comprador | Mostrados de forma parcial (CPF oculto). |
| Limite de consulta | Consultas do detalhe têm limite por usuário, para evitar abuso. |
| Acesso | Só a equipe da própria produtora consulta as vendas dela. |

## Pontos faltantes

- **Receita líquida, taxa de intermediação e comissão de afiliado**: hoje, a tela mostra o valor bruto do pedido. Os descontos e a parte da Ntix dependem da carteira e do plano de intermediação (jornada 10).
- **Comissão de afiliado por venda**: depende da jornada 12.
- **Totais no topo da aba** (quantidade vendida e valor total): ficaram para um requisito próprio.
- **Busca por nome do comprador**: não existe. A busca é por número do pedido, evento e canal.
- **Gráficos além de vendas por dia** (por lote, por canal, por hora).
- **Gestão de clientes**: a tela de clientes da produtora é só demonstração (jornada 11).

## Histórico

Entregue pelo REQ17 (lista paginada de vendas com a API real), pelo RQ0001 (detalhe do pedido) e pelo RQ0002 (refinamento do detalhe e do ingresso). O gráfico de vendas por dia veio com o REQ14. Veja [REQ17](../funcionalidades/REQ17-consulta-paginada-de-vendas-do-produtor.md).
