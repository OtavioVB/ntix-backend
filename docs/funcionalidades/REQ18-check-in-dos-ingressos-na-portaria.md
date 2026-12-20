# REQ18: Check-in dos ingressos na portaria

> A equipe da produtora lê o ingresso do cliente na porta do evento, a Ntix confere se ele é daquele evento e se a entrada está aberta, marca o ingresso como usado e mostra o nome de quem é o dono.

Status deste documento: **consonância feita** contra o código do PR (rotas, códigos, textos e limites). Os pontos marcados como **a definir** são decisões de produto ainda em aberto.

## Para quem é e por quê

Quem usa: a equipe da produtora na porta do evento (usuários do painel da produtora) e o cliente que apresenta o ingresso.

Antes, a aba **Portaria** do painel era só demonstração: a leitura acontecia no navegador, sobre dados fictícios. Nada impedia o mesmo ingresso de entrar duas vezes em portarias diferentes, nada impedia um ingresso de outro evento de passar, e não ficava registro de quem liberou a entrada.

Objetivo de negócio: dar à produtora a baixa real do ingresso na porta, com registro de cada entrada, para proteger a receita (um ingresso, uma entrada), ter o número real de presentes e ter prova de entrada em caso de contestação.

## O que muda para a produtora

- A equipe lê o QR Code do ingresso com a câmera do celular, ou digita o código, e recebe a resposta na hora.
- Cada ingresso entra uma única vez. Uma segunda leitura do mesmo código é recusada e mostra quando e por quem a entrada foi liberada.
- A tela mostra o nome do cliente dono do ingresso quando a entrada é liberada, para a equipe conferir.
- Um ingresso de outro evento da mesma produtora é recusado, com o nome do evento de origem.
- O painel mostra quantos ingressos já entraram e quantos foram vendidos no evento, e atualiza esse número depois de cada entrada liberada.
- Cada entrada fica guardada com quem validou, quem entrou, o código, a data e a hora e, quando o aparelho informa, dados do navegador e do aparelho.
- A equipe de uma produtora nunca vê ingresso nem cliente de outra produtora.
- Nada entra sozinho: cada leitura espera o OK do porteiro antes de passar para a próxima.

Riscos que a funcionalidade evita: entrada duplicada ou fraudulenta, entrada antes do início ou depois do fim do evento, e falta de prova de entrada.

## A experiência, passo a passo

1. A equipe entra no painel com o acesso da produtora e abre **Portaria** no menu (caminho `/painel/portaria`). Ao abrir, a tela já coleta os dados do aparelho, sem bloquear nada.
2. No topo, escolhe o **Evento**. A lista traz os eventos publicados da produtora, com o título e a data de início. Ao abrir a tela, aparece o evento que está acontecendo ou o próximo; sem nenhum dos dois, o mais recente.
3. Ao lado, o contador mostra "X de Y entraram", com uma barra de progresso. Enquanto carrega, aparece "Carregando o resumo…". Se falhar, aparece "Não foi possível carregar o resumo agora.".
4. Na área de leitura, há dois caminhos:
   - **Câmera**: a pessoa toca em **Abrir câmera**. Aparece o título **Aponte para o QR Code do ingresso** e o aviso: "O navegador vai pedir para usar a câmera. A imagem não é gravada nem enviada: só o código lido é conferido." Ao ler um QR Code, a leitura é enviada e a câmera fica parada até o OK. **Fechar câmera** encerra a leitura.
   - **Digitar**: no campo **Código do ingresso**, a pessoa digita o código (por exemplo, NT-10001-01) e toca em **Validar**. Digitado, o código vale sempre.
5. Enquanto a API responde, aparece **Conferindo…** com "Aguarde a resposta. A próxima leitura só começa depois do OK.". Nenhuma outra leitura é aceita nesse intervalo.
6. Depois da resposta, a tela mostra o cartão de resultado e espera:
   - **Entrada liberada** (cartão verde): o nome do cliente dono do ingresso em destaque, o lote e "validado por" o nome de quem leu, o código e o botão **Ler próximo**;
   - ou a recusa (cartão vermelho) com o motivo e o botão **Entendi, ler próximo**.
7. Só o toque no botão libera a próxima leitura. A entrada liberada não some sozinha.
8. Abaixo da leitura, **Últimas leituras** lista as últimas leituras feitas naquela tela, com o código e o resultado.
9. Se a câmera estiver bloqueada, a tela mostra "A câmera foi bloqueada", com o passo para liberar nas configurações do navegador e o botão **Tentar de novo**. Se o aparelho não tem câmera ou o site não está em conexão segura, a tela mostra "Câmera indisponível aqui" e a pessoa pode digitar o código.
10. Se a sessão deixou de valer, o painel encerra a sessão e a pessoa volta ao login.

### Mensagens por situação

Os títulos e textos abaixo são os que a tela mostra hoje. Os títulos vêm de uma tabela fixa; os textos de detalhe vêm da API ou são montados com o dado da leitura.

| Situação | Título na tela | Detalhe na tela | Retorno da API |
|---|---|---|---|
| Entrada liberada | Entrada liberada | Nome do cliente em destaque e "{lote} · validado por {nome de quem leu}" | 200 |
| Já utilizado | Ingresso já utilizado | "Entrou às HH:mm, validado por {nome}." | 409 `TICKET_ALREADY_USED`, com horário e quem validou (notificação: "O ingresso já foi utilizado na portaria.") |
| Outro evento da produtora | Ingresso de outro evento | "Este ingresso é de {nome do evento}." | 409 `TICKET_FROM_OTHER_EVENT` (notificação: "O ingresso é de outro evento.") |
| Ingresso não encontrado (ou de outra produtora) | Ingresso não encontrado | "O ingresso informado não foi encontrado." | 404 `TICKET_NOT_FOUND` |
| Evento não encontrado (ou de outra produtora) | Evento não encontrado | "O evento informado não existe." | 404 `EVENT_NOT_FOUND` |
| Evento em rascunho | Evento não publicado | "O evento ainda está em rascunho e não recebe check-in." | 409 `EVENT_NOT_PUBLISHED` |
| Antes do início | Evento ainda não começou | "O evento ainda não começou. O check-in começa no início do evento." | 409 `EVENT_NOT_STARTED` |
| Depois do fim | Evento encerrado | "O evento já terminou e não recebe mais check-in." | 409 `EVENT_ENDED` |
| Código com formato inválido | Código inválido | "O código do ingresso não segue o formato gravado." | 400 `TICKET_CODE_INVALID` |
| Leitura cancelada | Não foi possível conferir | "A validação do ingresso foi cancelada." | 499 `CHECK_IN_TICKET_CANCELED` |
| Muitas leituras em pouco tempo (limite da sessão) | Não foi possível conferir | "Muitas consultas em pouco tempo. Tente novamente em instantes." | 429 `RATE_LIMIT_EXCEEDED` com `Retry-After` |
| Falha de conexão ou erro inesperado | Não foi possível conferir | "Não foi possível conferir o ingresso agora. Tente de novo." | 500 ou sem resposta |

Os cartões de recusa usam o mesmo modelo visual, com o botão **Entendi, ler próximo**.

## Regras de negócio

| Regra | Comportamento | Mensagem que a pessoa recebe |
|---|---|---|
| RN1. Só a produtora dona | Só usuário autenticado da produtora dona do evento faz o check-in. Usuário de outra produtora é tratado como evento inexistente (defesa em profundidade). | "O evento informado não existe." (404) |
| RN2. Evento da produtora | Evento inexistente ou de outra produtora não aceita check-in. | "O evento informado não existe." |
| RN3. Ingresso da produtora | Código que não pertence a ingresso da produtora, inclusive de outra produtora, é recusado sem revelar mais nada. | "O ingresso informado não foi encontrado." |
| RN4. Mesmo evento | Ingresso de outro evento da mesma produtora é recusado e mostra o nome do evento do ingresso. | "Este ingresso é de {nome do evento}." |
| RN5. Uma entrada por ingresso | Ingresso já usado é recusado. A mensagem traz a hora e quem validou, lidos do registro da primeira entrada. Um check-in nunca é refeito. | "Entrou às HH:mm, validado por {nome}." |
| RN6. Evento publicado | Evento em rascunho não recebe check-in. | "O evento ainda está em rascunho e não recebe check-in." |
| RN7. Janela de entrada: início | O check-in só vale a partir do horário de início do evento (`starts_at`), incluindo esse horário. A abertura dos portões não libera a entrada. | "O evento ainda não começou. O check-in começa no início do evento." |
| RN8. Janela de entrada: fim | Em ou depois do horário de término do evento, o check-in é recusado. | "O evento já terminou e não recebe mais check-in." |
| RN9. Ordem das recusas | A ordem de verificação é: evento, ingresso, outro evento, já usado, rascunho, antes do início, encerrado. Um ingresso já usado nunca aparece como "evento encerrado". | Segue as mensagens acima |
| RN10. Entrada liberada | A entrada marca o ingresso como usado e grava o registro na mesma operação. O check-in fica ligado ao usuário da produtora que fez a leitura. | Nome do cliente, lote e quem validou na tela |
| RN11. Registro da entrada | Cada entrada guarda: ingresso (id e código), evento (id, produtora e título), usuário da produtora (id e nome), cliente (id e nome do perfil), lote, data e hora em UTC (com microssegundos), endereço de rede, navegador (nome e versão), sistema (nome e versão), marca e modelo do aparelho. | Sem mensagem visível |
| RN12. Leituras simultâneas | Duas leituras do mesmo ingresso ao mesmo tempo (duas portarias, por exemplo): só uma entra. A outra recebe a recusa de já utilizado. | "Entrou às HH:mm, validado por {nome}." |
| RN13. Uma leitura por vez | Só a equipe confere e segue. Toda leitura (câmera ou código digitado) mostra o resultado e só passa para a próxima depois do OK do porteiro. | Botão **Ler próximo** ou **Entendi, ler próximo** |

Os dados do aparelho (navegador, sistema, marca e modelo) são opcionais, conforme a RN11: se o navegador não informa algum dado, o campo fica vazio e a entrada segue sem recusa. O endereço de rede vem do cabeçalho que o gateway define com o IP real de quem chama.

## Como funciona por dentro

### Sequência

```mermaid
sequenceDiagram
    autonumber
    actor P as Equipe da produtora (porteiro)
    participant W as Tela Portaria (web)
    participant G as Gateway (Nginx)
    participant A as API
    participant DB as Banco (PostgreSQL)
    P->>W: escolhe o evento e lê o QR Code ou digita o código
    W->>G: envia o código lido e os dados do aparelho (sem a imagem da câmera)
    G->>G: confere o limite de chamadas por IP (10 por segundo, rajada de 20)
    G->>A: repassa a leitura com o IP real de quem chama
    A->>A: confere o token, o limite da sessão (5 por segundo) e se o evento é da produtora
    A->>DB: trava o ingresso e confere evento, lote e cliente
    alt Entrada liberada
        A->>DB: marca o ingresso como usado e grava o registro da entrada
        DB-->>A: confirmado
        A-->>G: 200 com nome do cliente, lote, hora e quem validou
    else Recusa de regra
        A-->>G: 409 com o motivo (outro evento, já usado, fora da janela, rascunho)
    else Código não é da produtora
        A-->>G: 404
    end
    G-->>W: resposta
    W-->>P: cartão de resultado, que espera o OK do porteiro
    P->>W: toca em Ler próximo
    W->>G: pede o resumo do evento (só depois de entrada liberada)
    G->>A: repassa
    A->>DB: conta entradas e ingressos vendidos
    A-->>W: X de Y entraram
```

Recusas da leitura: 400 código inválido; 401 sem token; 403 outra produtora; 404 evento ou ingresso não encontrado; 409 regra de entrada; 429 com `Retry-After` quando a sessão passa de 5 leituras por segundo; 499 leitura cancelada; 500 falha inesperada. O resumo tem 200, 404 (evento não encontrado) e 499.

### Visão de arquitetura

```mermaid
flowchart LR
    subgraph Front["web/ (React)"]
        T[Tela Portaria: câmera ou código digitado]
        D[Dados do aparelho, coletados ao abrir a tela]
    end
    subgraph GW["gateway/ (Nginx)"]
        L[Limite de chamadas por IP]
    end
    subgraph API["src/WebApi"]
        C[ProducerCheckInsV1Controller]
        RL[Limite de 5 por segundo por sessão]
    end
    subgraph App["src/Application"]
        U[CheckInTicketUseCase]
        S[GetEventCheckInSummaryUseCase]
    end
    subgraph Dom["src/Domain"]
        E[Ingresso: regras de entrada]
        H[Registro da entrada e dados do aparelho]
    end
    subgraph Inf["src/Infra"]
        R[TicketCheckInRepository]
    end
    T --> L
    D --> L
    L --> C --> RL --> U --> E
    C --> S --> R
    U --> H
    U --> R --> DB[(PostgreSQL: orders.ticket, orders.ticket_check_in)]
```

## Consonância com a implementação

| Peça | Como está |
|---|---|
| Registrar a entrada | `POST /api/v1/producers/{slug}/events/{eventId}/check-ins` (`ProducerCheckInsV1Controller`). Corpo: código do ingresso e dados do aparelho opcionais. Resposta sem cache (`Cache-Control: no-store`). |
| Resumo da portaria | `GET /api/v1/producers/{slug}/events/{eventId}/check-ins/summary`: quantos entraram (`admittedQuantity`) e quantos foram vendidos (`issuedQuantity`). Sem cache. |
| Seletor de evento | `GET /api/v1/producers/{slug}/events?status=PUBLISHED`, sem mudança. |
| Resposta de sucesso | Código do ingresso, nome do cliente, nome do lote, data e hora da entrada e nome de quem validou. |
| Resposta de recusa | Lista de notificações (código e mensagem) e, para já usado e outro evento, um bloco `refusal` com o motivo detalhado. |
| Limite de leituras | Dois níveis: gateway (zona `ntix_checkin_per_ip`, 10 por segundo por IP, rajada de 20, conexões simultâneas 10; POST e resumo dividem a zona) e API (5 por segundo por sessão do usuário, com 429 e `Retry-After`). |
| Histórico | Tabela `orders.ticket_check_in` (scripts `data/orders/011` e `012`), com um registro por ingresso. |
| Tela | `web/src/pages/panel/RealEntryPages.tsx` com `?api=real`. A demonstração segue igual. |
| Dados do aparelho | `web/src/features/entry/checkInDevice.ts`, coletados uma vez ao abrir a página; nunca bloqueiam a leitura. |

Os códigos de recusa são: `EVENT_NOT_FOUND`, `TICKET_NOT_FOUND`, `TICKET_FROM_OTHER_EVENT`, `TICKET_ALREADY_USED`, `EVENT_NOT_PUBLISHED`, `EVENT_NOT_STARTED`, `EVENT_ENDED`, `TICKET_CODE_INVALID`, `CHECK_IN_TICKET_CANCELED` e `GET_EVENT_CHECK_IN_SUMMARY_CANCELED`.

## Fora do escopo

Esta entrega não inclui:

- **Desfazer um check-in.** Um ingresso usado não volta a válido por esta tela.
- **Tela de histórico de check-ins** no painel. O registro existe no banco, mas não há tela para consultá-lo.
- **Check-in offline.** A leitura precisa de internet.
- **Prazo de retenção e anonimização** do registro. Sem prazo nesta entrega.
- **Consulta do check-in por número** (a resposta de sucesso não tem `GET` próprio ainda).

## Finalidade do registro

O snapshot de cada entrada serve a duas finalidades: **prova de entrada** (responder a contestação de cliente) e **auditoria da portaria** (saber quem liberou cada entrada). Ele contém dados pessoais (nome do cliente, endereço de rede e dados do aparelho), por isso o prazo de guarda é decisão em aberto.

## Perguntas em aberto

1. Prazo de retenção do registro (endereço de rede, navegador, aparelho e nome do cliente), com base na finalidade acima.
