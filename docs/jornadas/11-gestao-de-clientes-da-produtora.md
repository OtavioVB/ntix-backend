# Jornada 11: Gestão de clientes da produtora

> A produtora conhece quem compra com ela: a lista de compradores, o histórico de compras de cada um e quem voltou a comprar.

**Status: Não implementada.** A tela de clientes no painel é só demonstração. A base já guarda a relação entre cada comprador e cada produtora, mas não há endpoint nem tela reais para consultá-la.

## Por que é crítica

Conhecer o comprador permite que a produtora fidelize, avise sobre novos eventos e entenda quem é o público dela. Para a Ntix, é uma forma de a produtora ver valor na plataforma além da venda do dia. Não move dinheiro diretamente, por isso tem criticidade menor que as jornadas de venda.

## Personas que compõem a jornada

- **Produtora**: consulta a lista de compradores e o histórico de cada um. Quem faz isso é um usuário da produtora, pelo painel.
- **Cliente**: não age na jornada. Os dados dele aparecem para a produtora porque ele comprou com ela.

## Domínios e subdomínios

| Domínio | Subdomínio e papel na jornada |
|---|---|
| Clientes | Relação entre cada comprador e cada produtora, criada na primeira compra |
| Pedidos | Histórico de compras de cada comprador com a produtora |

## Passo a passo da experiência (como a demonstração mostra)

1. A produtora abre **Clientes** no painel.
2. Vê a lista de compradores, com quantas compras cada um fez e a data da última.
3. Vê quem comprou mais de uma vez.
4. Abre um comprador e vê o histórico de compras com ela.

Hoje, a tela mostra dados fictícios, e a área aparece bloqueada até a aprovação da produtora.

## Sequência (prevista)

```mermaid
sequenceDiagram
    autonumber
    actor Produtora
    participant Web as Painel Clientes (web)
    participant API as API Ntix
    participant DB as Banco

    Produtora->>Web: Abre Clientes
    Web-->>Produtora: Tela de demonstração (sem endpoint real)
    Note over Web,DB: Lista de compradores da produtora, lida da relação produtora e cliente (NÃO IMPLEMENTADO)
```

## Visão de arquitetura (prevista)

```mermaid
flowchart LR
    Produtora([Produtora]) --> Painel[Painel Clientes - web]
    Painel -.-> API[API Ntix]
    API -.-> Lista[Lista de compradores - não existe]
    Lista -.-> DB[(Relação produtora e cliente)]
```

## Mapa de telas e endpoints

| Tela (`web/`) | Endpoint | Situação |
|---|---|---|
| Painel > Clientes (`CustomersPage`) | Nenhum | Demonstração bloqueada |

## Regras de negócio

Ainda não há regras implementadas. A relação produtora e cliente nasce na primeira compra (REQ6), e isso já está no banco. As regras de visibilidade e de uso dos dados do comprador precisam ser definidas antes da tela, por causa da proteção de dados pessoais.

## Pontos faltantes

- **Endpoint e tela reais** da lista de compradores, com paginação.
- **Histórico de compras** de cada comprador com a produtora.
- **Filtro de quem comprou mais de uma vez**.
- **Regras de privacidade** do que a produtora pode ver de cada comprador.

Perguntas em aberto: quais dados do comprador a produtora pode ver, e se ela pode entrar em contato com ele pela Ntix.

## Histórico

A relação entre comprador e produtora é criada pela jornada 1 (REQ6). A tela de clientes ainda não tem requisito aprovado. Veja [REQ6](../../backlog/REQ6-criacao-de-pedidos.md).
