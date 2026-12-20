# REQ18 - Check-in dos ingressos na portaria

- **Status:** Em implementação
- **Área:** produtor (portaria do painel)
- **Depende de:** REQ5 (autenticação do usuário do produtor), REQ8 (emissão dos ingressos), REQ9 (eventos do produtor), REQ13 (ingressos do cliente)

## Objetivo de Negócio

Dar à equipe da produtora, na porta do evento, a baixa real do ingresso: a câmera do celular lê o QR Code (ou o código é digitado), a API confere se o ingresso é daquele evento e se o evento está acontecendo, marca o ingresso como usado e devolve o nome do cliente dono do ingresso para a equipe conferir. Cada entrada fica registrada com quem validou, quem entrou, quando e de qual aparelho.

Impacto: fecha a jornada 2 (`docs/jornadas/02-check-in-do-ingresso.md`), a segunda mais crítica da plataforma. Protege a receita da produtora (um ingresso, uma entrada), dá número real de presentes e prova de entrada em caso de contestação.

## Problema de Negócio

Hoje a aba **Portaria** (`/painel/portaria`) é só demonstração: a validação acontece no navegador, sobre dados fictícios. Nada impede o mesmo ingresso de entrar duas vezes em portarias diferentes, nada impede ingresso de outro evento de passar, e não fica registro de quem liberou a entrada.

## Riscos

### Da ausência
- **Entrada duplicada ou fraudulenta.** Impacto: perda de receita e superlotação. Mitigação: este requisito.
- **Sem prova de entrada.** Impacto: a produtora não responde a contestação de cliente. Mitigação: snapshot do check-in.

### De negócio no requisito
- **Recusa indevida na porta** (relógio, evento cadastrado com horário errado). Impacto: fila e cliente barrado. Mitigação: a mensagem da recusa diz o motivo (não começou, encerrado, outro evento) e a equipe pode corrigir o evento.
- **Exposição de dado do cliente.** Impacto: LGPD. Mitigação: só o nome do perfil volta, só para usuário autenticado da produtora dona do evento; ingresso de outra produtora responde "não encontrado".
- **Avanço automático** deixar passar alguém sem a equipe ver. Mitigação: toda leitura mostra a tela de resultado e só segue com o OK do porteiro.

### De tecnologia no requisito
- **Concorrência:** duas portarias leem o mesmo QR ao mesmo tempo. Mitigação: `SELECT ... FOR UPDATE` no ingresso, `UPDATE ... WHERE status = 'VALID'` e índice único por ingresso no histórico.
- **Dados de aparelho (IP, user-agent)** são dados pessoais do operador. Mitigação: opcionais, truncados, nunca em log; retenção em Decisões em aberto.
- **IP forjado.** Mitigação: o IP vem de `X-Real-IP`, sobrescrito pelo Nginx em cada `location`; a API escuta só em `127.0.0.1`.
- **Teste de códigos por força bruta.** Mitigação: rota exige token da produtora; código de 12 caracteres; rate limit por IP no gateway.

## Implementação de Tecnologia

### Contrato v1

- **POST `/api/v1/producers/{slug}/events/{eventId}/check-ins`** — `PRODUCER_USER_POLICY`. 200 sucesso; 400 entrada inválida; 401 sem token; 403 outra produtora; 404 `EVENT_NOT_FOUND` ou `TICKET_NOT_FOUND`; 409 recusa de regra; 499 cancelado; 500 falha inesperada.
- **GET `/api/v1/producers/{slug}/events/{eventId}/check-ins/summary`** — `PRODUCER_USER_POLICY`. 200; 404 `EVENT_NOT_FOUND`; 499 cancelado.
- **Seletor de eventos** (sem mudança): `GET /api/v1/producers/{slug}/events?status=PUBLISHED`.
- **Headers:** `X-Correlation-Id`, `X-Origin-Service`, `X-Requested-At` obrigatórios. Usuário executor vem do token (`User.GetProducerUserId()`). IP: `X-Real-IP` (gateway). User-Agent: header da requisição.

Request do POST:

```json
{
  "ticketCode": "A1B2C3D4E5F6",
  "device": {
    "browserName": "Chrome", "browserVersion": "131.0",
    "operatingSystem": "Android", "operatingSystemVersion": "14",
    "deviceBrand": "Samsung", "deviceModel": "SM-S918B"
  }
}
```

- `ticketCode` obrigatório, normalizado (trim e maiúsculas) pelo `TicketCodeValueObject`.
- `device` e cada campo dele são opcionais. Valor inválido ou longo demais é descartado (nulo); nunca gera notificação nem recusa.

Response 200:

```json
{ "ticketCode": "A1B2C3D4E5F6", "customerName": "Maria Souza", "batchName": "Pista - 1º lote", "checkedInAt": "2026-12-20T22:15:03.123456Z", "validatedBy": "João da Portaria" }
```

- `customerName` é o nome do perfil do cliente (`customers.customer`), não `orders.ticket.holder_name`.

Response de erro: `{ "notifications": [{ "code", "message" }], "refusal"?: {...} }`. `refusal` só existe em:
- `TICKET_FROM_OTHER_EVENT`: `{ "code": "TICKET_FROM_OTHER_EVENT", "eventName": "..." }`
- `TICKET_ALREADY_USED`: `{ "code": "TICKET_ALREADY_USED", "checkedInAt": "...", "validatedBy": "..." }`

Response do summary: `{ "issuedQuantity": 1200, "admittedQuantity": 318 }` (`issuedQuantity` = `orders.event_sales.sold_quantity`; `admittedQuantity` = check-ins do evento).

Códigos de notificação (constantes públicas nos casos de uso):

| Código | HTTP | Quando |
|---|---|---|
| `EVENT_NOT_FOUND` | 404 | Evento inexistente ou de outra produtora |
| `TICKET_NOT_FOUND` | 404 | Código não pertence a ingresso da produtora |
| `TICKET_FROM_OTHER_EVENT` | 409 | Ingresso de outro evento da produtora (`refusal.eventName`) |
| `TICKET_ALREADY_USED` | 409 | Já utilizado (`refusal.checkedInAt`, `refusal.validatedBy`) |
| `EVENT_NOT_PUBLISHED` | 409 | Evento em rascunho |
| `EVENT_NOT_STARTED` | 409 | Antes de `starts_at` |
| `EVENT_ENDED` | 409 | Em ou depois de `ends_at` |
| `CHECK_IN_TICKET_CANCELED` | 499 | Requisição cancelada |
| `GET_EVENT_CHECK_IN_SUMMARY_CANCELED` | 499 | Requisição cancelada |
| código do `TicketCodeValueObject` | 400 | Código de ingresso inválido |

Tipos do front (`web/src/api/checkIns.ts`):

```ts
type CheckInDevice = { browserName?: string; browserVersion?: string; operatingSystem?: string; operatingSystemVersion?: string; deviceBrand?: string; deviceModel?: string };
type CheckInTicketRequest = { ticketCode: string; device?: CheckInDevice };
type CheckInTicketResponse = { ticketCode: string; customerName: string; batchName: string; checkedInAt: string; validatedBy: string };
type CheckInRefusal =
  | { code: "TICKET_FROM_OTHER_EVENT"; eventName: string }
  | { code: "TICKET_ALREADY_USED"; checkedInAt: string; validatedBy: string };
type CheckInErrorResponse = { notifications: { code: string; message: string }[]; refusal?: CheckInRefusal };
type EventCheckInSummaryResponse = { issuedQuantity: number; admittedQuantity: number };
```

### Regras de negócio

- **RN1.** Só usuário autenticado da produtora dona do evento (`{slug}`) faz check-in; outra produtora recebe 403.
- **RN2.** Evento inexistente ou de outra produtora: `EVENT_NOT_FOUND`.
- **RN3.** Código que não pertence a ingresso da produtora (inclusive de outra produtora): `TICKET_NOT_FOUND`, sem revelar mais nada.
- **RN4.** Ingresso de outro evento da mesma produtora: `TICKET_FROM_OTHER_EVENT`, com o nome do evento do ingresso.
- **RN5.** Ingresso já usado: `TICKET_ALREADY_USED`, com horário e quem validou, lidos do histórico. Um check-in nunca é refeito.
- **RN6.** Evento em rascunho: `EVENT_NOT_PUBLISHED`.
- **RN7.** Check-in só a partir do início do evento (`starts_at`, inclusivo). `doors_open_at` não libera. Antes: `EVENT_NOT_STARTED`.
- **RN8.** Em ou depois de `ends_at`: `EVENT_ENDED`.
- **RN9.** A ordem das recusas é RN2 → RN3 → RN4 → RN5 → RN6 → RN7 → RN8: ingresso já usado nunca vira "evento encerrado".
- **RN10.** Sucesso marca `orders.ticket.status` como `USED` e grava o snapshot na mesma transação; o check-in fica ligado ao usuário da produtora (id e nome).
- **RN11.** Snapshot: ingresso (id e código), evento (id, produtora e título), usuário da produtora (id e nome), cliente (id e nome do perfil), lote, data/hora (UTC, `TimeProvider`, microssegundos), IP, user-agent, navegador (nome e versão), sistema (nome e versão), marca e modelo do aparelho. Os dados de aparelho são opcionais e nunca travam o check-in.
- **RN12.** Duas leituras simultâneas do mesmo ingresso: só uma entra; a outra recebe `TICKET_ALREADY_USED`.
- **RN13.** Front: toda leitura (câmera ou código digitado) mostra a tela de resultado e só segue para a próxima depois do OK do porteiro. Sem avanço automático.

### Camadas

- **Domain:** `Ticket.CheckIn(...)` devolve `MethodResult<TicketCheckIn>` com as recusas RN4 a RN8; entidade `TicketCheckIn`; value objects dos dados de aparelho com construção best-effort (inválido vira nulo).
- **Infra:** `TicketCheckInRepository` (SQL nativo): leitura do ingresso com `FOR UPDATE OF t` juntando evento, lote e cliente; `UPDATE` condicional; `INSERT` do snapshot; `COUNT` do resumo. Scripts `data/orders/011-create-ticket-check-in-table.sql` e `012-create-ticket-check-in-indexes.sql` (`orders.ticket_check_in`, único por `id_ticket`, índice por `id_event`; `id_producer_user` sem FK porque `orders` roda antes de `producers`).
- **Application:** `CheckInTicketUseCase` (transação com `IUnitOfWork`) e `GetEventCheckInSummaryUseCase` (consulta), com Input/Output/Log/Diagnostics.
- **Presentation:** `ProducerCheckInsV1Controller` e `Payloads/CheckInTicketV1Request`. Erros com `refusal` só neste endpoint (registrado em `code-patterns.md`).
- **Gateway:** duas `location` novas em `gateway/ntix.conf`, com `X-Real-IP` sobrescrito e rate limit por IP.
- **Web:** `web/src/api/checkIns.ts`; `EntryPage.tsx` em modo real com `?api=real`, sem o fechamento automático da entrada liberada; `features/entry/checkInDevice.ts` coleta os dados do aparelho por `navigator.userAgentData`, com queda para o user-agent.

### Observabilidade

- Logs semânticos com ids (check-in, ingresso, evento, usuário da produtora) e o motivo da recusa. Sem IP, user-agent nem nome de cliente.
- Span em `Ntix.Orders` com o resultado; sem mensagem de exceção no span.

### Testes

- **Unitários:** `Ticket.CheckIn` (cada recusa e a ordem), value objects best-effort, casos de uso e controller (status HTTP e `refusal`).
- **Integrados:** repositório contra PostgreSQL real: snapshot completo, `FOR UPDATE` com duas transações, unicidade por ingresso, `COUNT` do resumo.
- **Funcionais (Reqnroll):** entrada liberada com e sem aparelho; outro evento; já utilizado com quem validou; antes do início; depois do fim; rascunho; código de outra produtora; resumo.
- **Carga (k6, escrito):** check-in de ingressos distintos num evento em andamento, pico de abertura.
- **Front (Vitest):** cliente `checkIns.ts`, `EntryPage` em modo real (sucesso, cada recusa, OK obrigatório), coleta de aparelho com e sem `userAgentData`.

### Dependências

Nenhuma nova (`jsqr` e `qrcode.react` já estão no `web/package.json`).

### Fora do escopo

- Desfazer um check-in.
- Tela de histórico de check-ins no painel.
- Check-in offline.
- Prazo de retenção e anonimização do snapshot (ver Decisões em aberto).

## Critérios de Aceite

```gherkin
Funcionalidade: Check-in de ingressos na portaria

  Cenário: Entrada liberada mostra o dono do ingresso
    Dado um evento publicado em andamento da produtora
    E um ingresso válido desse evento de um cliente chamado "Maria Souza"
    Quando o usuário da produtora faz o check-in do código do ingresso
    Então a resposta é 200 com customerName "Maria Souza" e validatedBy com o nome do usuário
    E o ingresso fica como utilizado
    E o histórico guarda o snapshot do check-in

  Cenário: Dados do aparelho ausentes não travam
    Quando o check-in é feito sem device e sem User-Agent
    Então a resposta é 200

  Cenário: Ingresso já utilizado
    Dado um ingresso que já fez check-in
    Quando o check-in é feito de novo
    Então a resposta é 409 com TICKET_ALREADY_USED, o horário e quem validou

  Cenário: Ingresso de outro evento
    Quando o código é de outro evento da mesma produtora
    Então a resposta é 409 com TICKET_FROM_OTHER_EVENT e o nome do evento do ingresso

  Cenário: Evento ainda não começou
    Dado um evento publicado que começa amanhã
    Então a resposta é 409 com EVENT_NOT_STARTED

  Cenário: Evento encerrado
    Dado um evento publicado que já terminou
    Então a resposta é 409 com EVENT_ENDED

  Cenário: Evento em rascunho
    Então a resposta é 409 com EVENT_NOT_PUBLISHED

  Cenário: Ingresso de outra produtora
    Então a resposta é 404 com TICKET_NOT_FOUND

  Cenário: Resumo da portaria
    Quando o usuário consulta o resumo do evento
    Então recebe issuedQuantity e admittedQuantity
```

## Decisões em aberto

1. **Retenção do snapshot** (IP, user-agent, nome do cliente): sem prazo nesta entrega. Provisório: guardar indefinidamente até a regra de retenção.
2. **Limite de tentativas na API:** provisório, só o rate limit por IP do gateway.
3. **Status do sucesso:** 200 (sem GET do check-in ainda). Passa a 201 com `Location` quando houver consulta do check-in.
4. **Recusas que a demonstração não mostrava** (rascunho, não começou, encerrado): usam o mesmo cartão de recusa com a mensagem da API.
