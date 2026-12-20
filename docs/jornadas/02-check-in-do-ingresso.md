# Jornada 2: Check-in do ingresso na entrada

> Na porta do evento, a equipe da produtora lê o ingresso do cliente e libera a entrada, e cada ingresso entra uma única vez.

**Status: Não implementada.** A API já entrega o que a portaria precisa para consultar um ingresso, mas não existe o passo que dá a entrada e marca o ingresso como usado. A tela da portaria é apenas demonstração.

## Por que é crítica

É o momento em que a venda vira experiência. Sem controle de entrada, o mesmo ingresso pode ser usado por mais de uma pessoa, e a produtora não sabe quantas pessoas entraram. Esse risco afeta diretamente a receita da produtora e a confiança do comprador.

## Personas que compõem a jornada

- **Cliente**: apresenta o ingresso (o código ou a tela do ingresso na conta) na entrada.
- **Produtora**: a equipe da portaria, que é usuário do painel da produtora, faz a leitura e libera a entrada.
- **Plataforma**: guarda o estado de cada ingresso e deve impedir a segunda entrada. Hoje, esse papel não tem implementação.

## Domínios e subdomínios

| Domínio | Subdomínio e papel na jornada |
|---|---|
| Ingressos | Estado do ingresso (válido ou usado) e consulta do ingresso |
| Ingressos | Check-in de ingressos: a baixa do ingresso na entrada (não existe ainda) |
| Sessão de autenticação do cliente | Permite ao cliente ver o próprio ingresso na conta |
| Sessão de autenticação do usuário da produtora | Permite à equipe da portaria consultar o ingresso no painel |

## Passo a passo da experiência

Como a jornada não está implementada, o caminho abaixo é o que a demonstração mostra e o que o painel deve fazer.

1. O cliente abre o ingresso na conta e mostra o código na entrada.
2. A equipe da produtora abre a aba **Portaria** no painel e lê o código, pela câmera do celular.
3. O sistema responde se a entrada está liberada ou se o ingresso já foi usado.
4. Quando liberada, o ingresso passa a ser marcado como usado, e a próxima leitura do mesmo código é recusada.

### Mensagens esperadas (demonstração)

| Situação | O que a equipe vê |
|---|---|
| Ingresso válido | Entrada liberada |
| Ingresso já usado | Já utilizado, com a hora da primeira leitura |

Hoje, a API não responde nenhuma dessas situações de forma real: a aba Portaria mostra a tela de demonstração.

## Sequência

```mermaid
sequenceDiagram
    autonumber
    actor Cliente
    actor Equipe as Equipe da produtora (portaria)
    participant Web as Tela (web)
    participant API as API Ntix
    participant DB as Banco

    Cliente->>Web: Abre o ingresso na conta
    Web->>API: GET /api/v1/customers/me/tickets/{code}
    API-->>Web: Dados do ingresso (já existe)
    Equipe->>Web: Lê o código na entrada
    Web->>API: GET /api/v1/producers/{slug}/tickets/{ticketId} (já existe)
    API-->>Web: Dados do ingresso (já existe)
    Note over Web,DB: Falta o passo de validação: liberar a entrada e marcar o ingresso como usado (NÃO IMPLEMENTADO)
```

## Visão de arquitetura

```mermaid
flowchart LR
    Cliente([Cliente]) --> Conta[Conta do cliente - web]
    Equipe([Equipe da portaria]) --> Portaria[Painel > Portaria - web]
    Conta --> API[API Ntix]
    Portaria --> API
    API --> Consulta[Consulta do ingresso - existe]
    API -.validação e baixa.-> Checkin[Check-in - não existe]
    Consulta --> DB[(Ingressos)]
    Checkin -.-> DB
```

## Mapa de telas e endpoints

| Tela (`web/`) | Endpoint | Situação |
|---|---|---|
| Conta > Ingresso (`TicketDetailPage`) | `GET /api/v1/customers/me/tickets/{code}` | Real, com [REQ13](../../backlog/REQ13-pedidos-e-ingressos-do-cliente.md) |
| Painel > Vendas > Ingresso | `GET /api/v1/producers/{slug}/tickets/{ticketId}` | Real, com [RQ0002](../planos/RQ0002-refinamento-detalhe-pedido.md) |
| Painel > Portaria (`EntryPage`) | Sem endpoint de validação | Só demonstração |

## Regras de negócio

| Regra | Situação |
|---|---|
| Cada ingresso entra uma vez só | **Não implementada.** Hoje, o ingresso nasce válido e nenhum caminho o marca como usado. |
| A consulta do ingresso mostra o estado dele | Implementada: o estado existe (válido ou usado). |
| O cliente vê a própria entrada | Não implementada: a conta não mostra se o ingresso já foi usado. |

## Detalhes técnicos

- O estado do ingresso tem dois valores, válido e usado. O valor "usado" existe no modelo, mas nenhum caminho da API o grava.
- Ponto a definir no requisito de check-in: duas leituras simultâneas do mesmo código não podem liberar a entrada duas vezes. A regra de atomicidade ainda não foi estipulada pelo negócio.

## Pontos faltantes

- **Endpoint de validação e baixa** (passa o ingresso de válido para usado, de forma atômica). É o que faz a jornada existir.
- **Perfil de portaria** no painel, com acesso só à leitura de ingressos e à baixa, sem acesso às vendas e aos dados financeiros.
- **Tela da portaria real**: hoje é demonstração. Precisa ler o código pela câmera e falar com a API.
- **Duplicidade e uso offline**: o que acontece com duas portarias e sem internet. Não definido.
- **Entrada visível ao cliente**: o comprador ver que o ingresso já foi usado.
- **Print do QR compartilhado**: duas pessoas tentando entrar com o mesmo ingresso. O REQ13 deixou para um requisito próprio.

Perguntas em aberto: se o ingresso pode ser lido sem internet e como resolver a leitura dupla de duas portarias ao mesmo tempo.
