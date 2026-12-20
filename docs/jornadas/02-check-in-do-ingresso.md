# Jornada 2: Check-in do ingresso na entrada

> Na porta do evento, a equipe da produtora lê o ingresso do cliente e libera a entrada, e cada ingresso entra uma única vez.

**Status: Implementada.** A equipe da produtora lê o ingresso pela câmera (ou digita o código), a Ntix confere se é daquele evento e se a entrada está aberta, marca o ingresso como usado e mostra o nome do cliente dono do ingresso. Ficam de fora desfazer a entrada, a tela de histórico e o uso sem internet (ver Pontos faltantes). Os ajustes de auditoria (localização de quem lê, registro das recusas, tratamento do código lido e retenção de 12 meses) estão definidos no [REQ18](../funcionalidades/REQ18-check-in-dos-ingressos-na-portaria.md), mas ainda não foram implementados.

> Status confirmado na passada de consonância contra o código do REQ18 (rotas, códigos, textos e limites). Os ajustes de revisão ainda não estão no código.

## Por que é crítica

É o momento em que a venda vira experiência. Sem controle de entrada, o mesmo ingresso pode ser usado por mais de uma pessoa, e a produtora não sabe quantas pessoas entraram. Esse risco afeta diretamente a receita da produtora e a confiança do comprador.

## Personas que compõem a jornada

- **Cliente**: apresenta o ingresso (o código ou a tela do ingresso na conta) na entrada.
- **Produtora**: a equipe da portaria, que é usuário do painel da produtora, faz a leitura e libera a entrada.
- **Plataforma**: guarda o estado de cada ingresso, impede a segunda entrada e registra cada entrada com quem validou, quem entrou, o código, o horário e, quando disponível, o aparelho e a localização de quem leu. Registra também cada recusa, para auditoria.

## Domínios e subdomínios

| Domínio | Subdomínio e papel na jornada |
|---|---|
| Ingressos | Estado do ingresso (válido ou usado) e consulta do ingresso |
| Ingressos | Check-in de ingressos: a baixa do ingresso na entrada, o registro de cada entrada e de cada recusa |
| Eventos | Janela de entrada: a partir do início do evento e até o término |
| Sessão de autenticação do cliente | Permite ao cliente ver o próprio ingresso na conta |
| Sessão de autenticação do usuário da produtora | Permite à equipe da portaria fazer a leitura no painel |

## Passo a passo da experiência

1. O cliente chega à porta com o ingresso (QR Code ou código).
2. A equipe da produtora abre **Portaria** no painel e escolhe o evento.
3. A equipe lê o QR Code com a câmera do celular ou digita o código.
4. A tela mostra o resultado e espera o OK do porteiro:
   - **Entrada liberada**, com o nome do cliente dono do ingresso e o lote;
   - ou a recusa com o motivo.
5. Quando liberada, o ingresso fica como usado. Uma segunda leitura do mesmo código é recusada e mostra quando e por quem a entrada foi liberada. Cada recusa fica registrada para auditoria.
6. O porteiro toca em **Ler próximo** e segue para a próxima pessoa.

### Mensagens (reais, conforme o REQ18)

| Situação | O que a equipe vê |
|---|---|
| Entrada liberada | "Entrada liberada", com o nome do cliente e o lote |
| Ingresso já utilizado | "Ingresso já utilizado", com a hora da entrada e quem validou |
| Ingresso de outro evento da produtora | "Ingresso de outro evento", com o nome do evento de origem |
| Código que não é da produtora | "Ingresso não encontrado" |
| Evento em rascunho | "Evento não publicado": "O evento ainda está em rascunho e não recebe check-in." |
| Antes do início do evento | "Evento ainda não começou": "O check-in começa no início do evento." |
| Depois do término | "Evento encerrado": "O evento já terminou e não recebe mais check-in." |
| Muitas leituras em pouco tempo | "Muitas consultas em pouco tempo. Tente novamente em instantes." |

Os textos completos e os códigos estão em [REQ18](../funcionalidades/REQ18-check-in-dos-ingressos-na-portaria.md).

## Sequência

```mermaid
sequenceDiagram
    autonumber
    actor Cliente
    actor Equipe as Equipe da produtora (portaria)
    participant Web as Tela Portaria (web)
    participant API as API Ntix
    participant DB as Banco

    Cliente->>Equipe: Apresenta o ingresso (QR Code ou código)
    Equipe->>Web: Lê o código (câmera) ou digita
    Web->>API: POST /api/v1/producers/{slug}/events/{eventId}/check-ins
    API->>DB: Confere evento, ingresso, lote e cliente, com trava
    alt Liberada
        API->>DB: Marca o ingresso como usado e grava o registro da entrada
        API-->>Web: 200 com o nome do cliente, o lote e quem validou
    else Recusada
        API->>DB: Grava o registro da recusa, para auditoria
        API-->>Web: 409, 404 ou 400 com o motivo
    end
    Web-->>Equipe: Resultado na tela, com OK do porteiro antes do próximo
    Web->>API: GET /api/v1/producers/{slug}/events/{eventId}/check-ins/summary
    API->>DB: Conta entradas e ingressos vendidos
    API-->>Web: Quantos entraram e quantos foram vendidos
```

## Visão de arquitetura

```mermaid
flowchart LR
    Cliente([Cliente]) --> Conta[Conta do cliente - web]
    Equipe([Equipe da portaria]) --> Portaria[Painel > Portaria - web]
    Conta --> API[API Ntix]
    Portaria --> API
    API --> Consulta[Consulta do ingresso - existe]
    API --> Checkin[Check-in: validação, baixa, registro da entrada e das recusas - REQ18]
    Consulta --> DB[(Ingressos)]
    Checkin --> DB
```

## Mapa de telas e endpoints

| Tela (`web/`) | Endpoint | Situação |
|---|---|---|
| Conta > Ingresso (`TicketDetailPage`) | `GET /api/v1/customers/me/tickets/{code}` | Real, com [REQ13](../../backlog/REQ13-pedidos-e-ingressos-do-cliente.md) |
| Painel > Vendas > Ingresso | `GET /api/v1/producers/{slug}/tickets/{ticketId}` | Real, com [RQ0002](../planos/RQ0002-refinamento-detalhe-pedido.md) |
| Painel > Portaria (`EntryPage`) | `POST /api/v1/producers/{slug}/events/{eventId}/check-ins` | Real, com [REQ18](../funcionalidades/REQ18-check-in-dos-ingressos-na-portaria.md) (modo real com `?api=real`) |
| Painel > Portaria (`EntryPage`) | `GET /api/v1/producers/{slug}/events/{eventId}/check-ins/summary` | Real, com [REQ18](../funcionalidades/REQ18-check-in-dos-ingressos-na-portaria.md) |
| Painel > Portaria (`EntryPage`) | Seletor de eventos: `GET /api/v1/producers/{slug}/events?status=PUBLISHED` | Real, já existente |

## Regras de negócio

| Regra | Situação |
|---|---|
| Cada ingresso entra uma vez só | Implementada: a segunda leitura é recusada como já utilizada, mesmo com duas portarias lendo ao mesmo tempo. |
| A entrada só vale no período do evento | Implementada: a partir do início (sem usar a abertura dos portões) até o término. Fora dessa janela, a leitura é recusada. |
| Ingresso só para o evento vinculado | Implementada: ingresso de outro evento da produtora é recusado com o nome do evento de origem. |
| Só a produtora dona do evento faz a leitura | Implementada: outra produtora não lê e não vê dados. |
| Toda entrada fica registrada | Implementada: quem validou, quem entrou, o código, a data e a hora e, quando o aparelho informa, dados do navegador e do aparelho. Sem esses dados a entrada não trava. |
| Localização de quem lê, opcional | Não implementada (ajuste do REQ18): registrada quando o navegador permite, para garantir que o check-in aconteceu no local do evento, para antifraude e para investigação de segurança. Sem permissão, a entrada segue. |
| Toda recusa fica registrada para auditoria | Não implementada (ajuste do REQ18): cada recusa de regra guarda quem leu e o ingresso lido. Falhas do sistema não entram. |
| Código lido tratado como não confiável | Parcialmente implementada: o formato do código é conferido na entrada. Não implementado: a gravação só de código no formato do ingresso nas recusas. |
| Dados de localização, IP e aparelho apagados após 12 meses | Não implementada (ajuste do REQ18): o prazo é de 12 meses após o fim do evento, e o registro da entrada e da recusa permanece. |
| Sem avanço automático na portaria | Implementada: cada leitura espera o OK do porteiro. |
| A consulta do ingresso mostra o estado dele | Implementada: o estado existe (válido ou usado). |
| O cliente vê a própria entrada | Não implementada: a conta não mostra se o ingresso já foi usado. |

## Detalhes técnicos

- O estado do ingresso tem dois valores, válido e usado. A leitura da portaria é a única forma de o ingresso passar para usado.
- A atomicidade da entrada é garantida no banco: duas leituras simultâneas do mesmo ingresso não liberam a entrada duas vezes.
- O registro da entrada guarda um retrato do momento (snapshot). Ele não muda se o evento ou o cliente forem alterados depois.
- O endereço de rede, o navegador, o aparelho e a localização são dados pessoais. Entram no registro quando disponíveis, nunca em log.
- O código lido do QR Code ou digitado é tratado como dado não confiável: só um código no formato do ingresso é gravado.

## Pontos faltantes

- **Desfazer a entrada.** Um ingresso usado por engano não volta a válido pela tela da portaria.
- **Histórico de entradas e de recusas no painel.** Os registros existem (ou existirão) no banco, mas a produtora ainda não tem tela para consultá-los.
- **Entrada visível ao cliente.** O comprador ainda não vê na conta que o ingresso já foi usado.
- **Uso offline.** A leitura precisa de internet. O que fazer sem conexão não está definido.
- **Ajustes de auditoria (REQ18).** Localização de quem lê, registro de cada recusa e gravação só de código válido estão definidos, mas ainda não implementados.
- **Retenção do registro.** O prazo está definido em 12 meses após o fim do evento, mas o apagamento automático ainda não existe. Hoje o registro fica sem prazo. A finalidade é prova de entrada, auditoria da portaria, antifraude e investigação de segurança.
- **Print do QR compartilhado.** Duas pessoas com o mesmo ingresso: a primeira leitura entra e a segunda é recusada. A regra está coberta; falta a orientação ao cliente sobre o print, se o produto quiser.

Perguntas em aberto: mecanismo do apagamento aos 12 meses, tamanho máximo do código lido e comportamento da portaria sem internet.
