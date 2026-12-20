# Jornada 8: Loja whitelabel da produtora

> A produtora tem uma loja de ingressos com a sua própria identidade visual (cores, logo e nome), e o comprador compra nela os eventos da produtora.

**Status: Implementada Parcialmente.** A loja já é servida com a identidade da produtora e lista os eventos dela, com a API real. Ainda não há painel para a produtora configurar a própria loja: a configuração é publicada pela equipe Ntix no servidor.

## Por que é crítica

Dá à produtora uma vitrine de venda com a cara dela, sem que ela precise de um site próprio. Quando a loja é consistente, o comprador confia na compra e a produtora vende mais pelo próprio canal, sem depender do hub da Ntix.

## Personas que compõem a jornada

- **Produtora**: tem a loja com a identidade visual dela. Hoje, a configuração depende da equipe Ntix.
- **Cliente**: acessa a loja, vê os eventos da produtora e compra.

## Domínios e subdomínios

| Domínio | Subdomínio e papel na jornada |
|---|---|
| Produtores (whitelabel) | Configuração visual e de nome da loja de cada produtora |
| Eventos | Lista de eventos publicados da produtora na loja |

## Passo a passo da experiência

1. O comprador acessa a loja da produtora.
2. A loja carrega com as cores, o logo, o nome e a tipografia da produtora.
3. Mostra só os eventos publicados daquela produtora.
4. Ao escolher um evento, segue a mesma compra da jornada 1.

### Mensagens

| Situação | O que o comprador vê |
|---|---|
| Loja sem configuração publicada | A loja não abre com a identidade da produtora (a equipe Ntix precisa publicar a configuração). |
| Evento de outra produtora | Não aparece na loja. |

## Sequência

```mermaid
sequenceDiagram
    autonumber
    actor Cliente
    participant Web as Loja (web)
    participant API as API Ntix
    participant Arq as Configurações no servidor
    participant DB as Banco

    Cliente->>Web: Acessa a loja da produtora
    Web->>API: GET /api/v1/producers/{slug}/whitelabel
    API->>Arq: Lê a configuração {slug}.json
    API-->>Web: Identidade visual validada
    Web->>API: GET /api/v1/events?producer={slug}
    API->>DB: Lê os eventos publicados da produtora
    API-->>Web: Lista de eventos
    Cliente->>Web: Escolhe um evento e segue para a compra (jornada 1)
```

## Visão de arquitetura

```mermaid
flowchart LR
    Cliente([Cliente]) --> Loja[Loja da produtora - web]
    Equipe([Equipe Ntix]) --> Arq[Arquivo de configuração no servidor]
    Loja --> API[API Ntix]
    API --> Config[Leitura e validação da configuração]
    API --> Vitrine[Eventos publicados da produtora]
    Config --> Arq
    Vitrine --> DB[(Banco)]
```

## Mapa de telas e endpoints

| Tela (`web/`) | Endpoint | Funcionalidade |
|---|---|---|
| Loja (carregamento) | `GET /api/v1/producers/{slug}/whitelabel` | [REQ3](../../backlog/REQ3-exposicao-de-ponto-de-extremidade-para-consulta-das-configuracoes-do-whitelabel.md) |
| Loja (lista de eventos) | `GET /api/v1/events?producer={slug}` | [REQ11](../../backlog/REQ11-vitrine-publica-de-eventos.md) |
| Página do evento na loja | `GET /api/v1/events/{eventSlug}` | [REQ11](../../backlog/REQ11-vitrine-publica-de-eventos.md) |
| Painel > Ticketeria (`TicketeriaPage`) | Sem endpoint de edição; só demonstração | Ainda não tem requisito |

## Regras de negócio

| Regra | Comportamento |
|---|---|
| Configuração validada | Toda configuração é conferida contra a estrutura oficial antes de sair para o site. |
| Configuração inexistente | Se a produtora não tem arquivo de configuração, a API responde que não encontrou (`WHITELABEL_NOT_FOUND`). A loja não abre com identidade de outra produtora. |
| Lista da loja | Só eventos publicados da produtora. |
| Sem cache | A configuração é lida a cada consulta, sem cache. |

## Pontos faltantes

- **Configuração pelo painel**: a produtora ainda não altera cores, logo e nome na própria tela. Hoje, a Ntix publica o arquivo no servidor.
- **Upload de logo e de fontes**: só endereços de imagem e fonte são aceitos.
- **Validação de contraste** entre cores, para garantir a leitura.
- **Domínio próprio** da loja (a loja hoje vive no endereço da Ntix).
- **Busca textual** nos eventos da loja.
- **Cache** da configuração, se o volume de acessos crescer.

## Decisões em aberto

- Quem configura a loja hoje: a equipe Ntix, por arquivo no servidor. A tela de configuração pela própria produtora depende de definição de negócio.

## Histórico

A consulta da identidade visual vem do REQ3. A lista de eventos da loja vem do REQ11, que também serve o hub. Veja [REQ3](../../backlog/REQ3-exposicao-de-ponto-de-extremidade-para-consulta-das-configuracoes-do-whitelabel.md) e [REQ11](../../backlog/REQ11-vitrine-publica-de-eventos.md).
