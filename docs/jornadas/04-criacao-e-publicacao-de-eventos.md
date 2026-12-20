# Jornada 4: Criação e publicação de eventos e lotes

> A produtora cadastra o evento, define os lotes de ingressos com preço e quantidade, e publica o evento para que o comprador possa ver e comprar.

**Status: Implementada.** O painel real cria, lista, edita e publica eventos, e cria e pausa lotes. Ficam de fora o cancelamento, o encerramento e o cadastro de local como entidade própria.

## Por que é crítica

Sem evento publicado com lotes à venda, não existe o que comprar. É a porta de entrada do catálogo que alimenta a jornada 1.

## Personas que compõem a jornada

- **Produtora**: cria o evento e seus lotes e decide a hora de publicar. Quem faz isso é um usuário da produtora, pelo painel.

A Plataforma não age nesta jornada, exceto por não bloquear a publicação (veja as decisões abaixo).

## Domínios e subdomínios

| Domínio | Subdomínio e papel na jornada |
|---|---|
| Eventos | Cadastro do evento (nome, descrição, categoria, data, local, classificação etária), rascunho e publicação |
| Ingressos | Lotes (nome, preço, quantidade, janela de venda, pausa e reativação) |
| Sessão de autenticação do usuário da produtora | Garante que só a equipe da produtora altera os eventos dela |

## Passo a passo da experiência

1. A produtora abre **Eventos e lotes** no painel e vê a lista dos eventos, em cards, com filtros por situação: todos, rascunho, publicados e encerrados.
2. Clica em **Novo evento** e preenche nome, descrição, categoria, data e hora, local e classificação etária. O evento nasce como **rascunho**, e o comprador ainda não o vê.
3. Abre o evento e cria os lotes, informando nome (por exemplo, "1º lote - Pista"), preço em reais, quantidade e a janela de venda.
4. Pode pausar e reativar um lote, e editar os dados dele.
5. Com os lotes prontos, clica em **Publicar evento**. O evento passa a aparecer na vitrine.

### Mensagens e situações

| Situação | O que a produtora vê |
|---|---|
| Evento salvo | Rascunho, sem aparecer para o comprador. |
| Lote pausado | O lote deixa de ser vendido, mas continua na lista. |
| Publicação | Evento publicado e visível na vitrine. |
| Publicação recusada | A mensagem diz o motivo: evento que já não é rascunho, data de início que já passou, sem lote ativo com venda aberta, ou sem forma de pagamento configurada (jornada 3). |

## Sequência

```mermaid
sequenceDiagram
    autonumber
    actor Produtora
    participant Web as Painel Eventos (web)
    participant API as API Ntix
    participant DB as Banco

    Produtora->>Web: Preenche o novo evento
    Web->>API: POST /api/v1/producers/{slug}/events
    API->>DB: Grava o evento como rascunho
    API-->>Web: Evento criado
    Produtora->>Web: Cria um lote
    Web->>API: POST /api/v1/producers/{slug}/events/{eventId}/batches
    API->>DB: Grava o lote
    Produtora->>Web: Clica em Publicar evento
    Web->>API: POST /api/v1/producers/{slug}/events/{eventId}/publication
    API->>DB: Muda a situação para publicado
    API-->>Web: Evento publicado
```

## Visão de arquitetura

```mermaid
flowchart LR
    Produtora([Produtora]) --> Painel[Painel Eventos e lotes - web]
    Painel --> API[API Ntix]
    API --> Eventos[Eventos]
    API --> Lotes[Lotes]
    API --> Publicacao[Publicação]
    Eventos --> DB[(Banco)]
    Lotes --> DB
    Publicacao --> DB
    DB -.lido pela vitrine.-> Vitrine[Vitrine pública - jornada 1]
```

## Mapa de telas e endpoints

| Tela (`web/`) | Endpoint | Funcionalidade |
|---|---|---|
| Eventos (lista em cards) | `GET /api/v1/producers/{slug}/events` | [REQ9](../../backlog/REQ9-eventos-do-produtor.md), [REQ14](../../backlog/REQ14-organizacao-da-rota-de-eventos-do-produtor.md) |
| Novo evento | `POST /api/v1/producers/{slug}/events` | [REQ9](../../backlog/REQ9-eventos-do-produtor.md) |
| Detalhe do evento | `GET /api/v1/producers/{slug}/events/{eventId}` | [REQ9](../../backlog/REQ9-eventos-do-produtor.md), [REQ14](../../backlog/REQ14-organizacao-da-rota-de-eventos-do-produtor.md) |
| Editar evento | `PUT /api/v1/producers/{slug}/events/{eventId}` | [REQ9](../../backlog/REQ9-eventos-do-produtor.md) |
| Publicar evento | `POST /api/v1/producers/{slug}/events/{eventId}/publication` | [REQ10](../../backlog/REQ10-lotes-de-ingressos-e-publicacao-do-evento.md) |
| Lotes do evento | `GET` e `POST /api/v1/producers/{slug}/events/{eventId}/batches` | [REQ10](../../backlog/REQ10-lotes-de-ingressos-e-publicacao-do-evento.md) |
| Editar ou pausar lote | `PUT /api/v1/producers/{slug}/events/{eventId}/batches/{batchId}` | [REQ10](../../backlog/REQ10-lotes-de-ingressos-e-publicacao-do-evento.md) |
| Detalhe com números de venda | `GET /api/v1/producers/{slug}/events/{eventId}/sales/daily` | [REQ14](../../backlog/REQ14-organizacao-da-rota-de-eventos-do-produtor.md) |

## Regras de negócio

| Regra | Comportamento |
|---|---|
| Evento nasce em rascunho | O comprador não vê o rascunho. |
| Publicação | Só publica evento em rascunho, com data de início no futuro, pelo menos um lote ativo com venda aberta e uma forma de pagamento configurada (Pix). Não é exigido que a produtora esteja aprovada (veja as decisões abaixo). |
| Preço mínimo do lote | R$ 1,00. Ingresso gratuito fica fora desta versão. |
| Lote por janela | Cada lote tem a própria data de início e fim de venda; o produtor programa as datas. |
| Alteração de lote | Pausar é o caminho para tirar um lote do ar. |

## Decisões em aberto

- **Produtora não aprovada publica?** Provisoriamente, sim. Como ainda não existe aprovação no sistema, exigi-la travaria a jornada. O dinheiro vai para a conta da própria produtora, não para a Ntix.

## Pontos faltantes

- **Cancelar, encerrar ou despublicar** evento. Hoje, não há como tirar um evento publicado do ar pelo painel.
- **Excluir, arquivar ou duplicar** evento.
- **Local como cadastro próprio** (um espaço com nome e endereço reaproveitável entre eventos). Hoje, o local é um texto do evento.
- **Ingressos por setor ou tipo** e meia-entrada com regra.
- **Limite de ingressos por comprador** (o limite por pedido já existe na jornada 1).
- **Upload de imagem** do evento. Hoje, só URL.

## Histórico

Entregue pelos REQ9 (eventos), REQ10 (lotes e publicação) e REQ14 (organização da aba de eventos com a API real). Veja [REQ9](../../backlog/REQ9-eventos-do-produtor.md), [REQ10](../../backlog/REQ10-lotes-de-ingressos-e-publicacao-do-evento.md) e [REQ14](../../backlog/REQ14-organizacao-da-rota-de-eventos-do-produtor.md).
