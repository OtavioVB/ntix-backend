# Jornada 12: Venda por afiliado

> O afiliado divulga o evento com um link próprio, o comprador compra por esse link, e o afiliado ganha comissão em cada venda feita por ele.

**Status: Não implementada.** A persona Afiliado está desabilitada. Não há cadastro de afiliado, link de divulgação, comissão nem registro de venda por afiliado. A tela de afiliados no painel é só demonstração.

## Por que é crítica

Amplia o alcance das vendas sem custo fixo para a produtora: quem vende, ganha, e a produtora só paga quando vende. Para a Ntix, é uma nova fonte de venda e de receita. Tem criticidade média, porque a venda direta (jornada 1) já funciona sem ela.

## Personas que compõem a jornada

- **Afiliado**: cria o link, divulga e acompanha as próprias vendas e comissões. Persona **desabilitada**: ainda não tem jornada em operação.
- **Produtora**: escolhe quais eventos aceitam afiliados e qual plano de comissão usar.
- **Cliente**: compra pelo link do afiliado, com a mesma experiência da compra direta.
- **Plataforma**: registra a origem da venda, calcula a comissão e a inclui no extrato (jornada 10).

## Domínios e subdomínios

| Domínio | Subdomínio e papel na jornada |
|---|---|
| Afiliados (inexistente) | Cadastro do afiliado, link de divulgação, planos de comissão |
| Pedidos | Canal de venda do pedido, que hoje aceita só a Ntix e a loja da produtora |
| Pagamentos | Mesma cobrança da jornada 1 |
| Financeiro | Comissão por venda (jornada 10) |

## Passo a passo da experiência (como a demonstração mostra)

1. A produtora abre **Afiliados** no painel e escolhe quais eventos aceitam afiliados.
2. Escolhe o plano de comissão: fixa, percentual ou mista.
3. O afiliado (quando existir) recebe um link de divulgação e acompanha as vendas e as comissões.
4. O comprador compra pelo link e vê a mesma compra da jornada 1.

Hoje, a área aparece bloqueada, com um exemplo de como ficaria a lista de afiliados.

## Sequência (prevista)

```mermaid
sequenceDiagram
    autonumber
    actor Afiliado as Afiliado (desabilitado)
    actor Cliente
    participant Web as Link e loja (web)
    participant API as API Ntix
    participant DB as Banco

    Afiliado->>Web: Divulga o link do evento (NÃO IMPLEMENTADO)
    Cliente->>Web: Compra pelo link do afiliado
    Web->>API: POST /api/v1/orders (canal do afiliado, NÃO IMPLEMENTADO)
    API->>DB: Grava o pedido com a origem do afiliado (NÃO IMPLEMENTADO)
    API->>DB: Calcula e registra a comissão (NÃO IMPLEMENTADO)
```

## Visão de arquitetura (prevista)

```mermaid
flowchart LR
    Afiliado([Afiliado]) --> Link[Link de divulgação - não existe]
    Cliente([Cliente]) --> Link
    Link -.-> Pedido[Pedido com canal de afiliado - não existe]
    Pedido -.-> Comissao[Comissão - não existe]
    Comissao -.-> Financeiro[Financeiro - jornada 10]
```

## Mapa de telas e endpoints

| Tela (`web/`) | Endpoint | Situação |
|---|---|---|
| Painel > Afiliados (`AffiliatesPage`) | Nenhum | Demonstração bloqueada |
| Link de divulgação do afiliado | Nenhum | Não existe |

## Regras de negócio

Ainda não há regras implementadas. Hoje, o canal de venda de um pedido só pode ser a Ntix (hub) ou a loja da produtora. O afiliado fica fora do escopo de todos os requisitos aprovados até agora.

As regras de comissão mostradas na demonstração (fixa, percentual ou mista, escolhida por evento) são uma proposta e precisam virar requisito antes de serem implementadas.

## Pontos faltantes

- **Cadastro do afiliado** e a sua persona (hoje desabilitada).
- **Link de divulgação** por afiliado e por evento.
- **Canal de venda de afiliado** no pedido.
- **Planos de comissão** (fixa, percentual ou mista) e a escolha dos eventos que aceitam afiliados.
- **Vendas e comissões por afiliado** na tela da produtora (jornada 5) e no extrato (jornada 10).
- **Afiliado não é cliente da produtora**: decidir se ele entra na lista de compradores (jornada 11).

Perguntas em aberto: como o afiliado recebe o pagamento da comissão, e quem paga a taxa de intermediação sobre a comissão.

## Histórico

Esta jornada ficou para depois do fatiamento da compra. O REQ6 deixou o afiliado fora do escopo, e o REQ14 também. O canal de venda hoje só aceita Ntix (hub) e loja. Veja [REQ6](../../backlog/REQ6-criacao-de-pedidos.md).
