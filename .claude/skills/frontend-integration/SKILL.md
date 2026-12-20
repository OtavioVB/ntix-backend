---
name: frontend-integration
description: Integração do front (web/, React + Vite) com a API do ntix-backend a partir do OpenAPI da WebApi. Use sempre que um endpoint novo ou alterado precisar ser consumido por uma tela, quando o usuário pedir para "ligar", "integrar" ou "conectar" o front ao backend, ou ao fim da skill full-cycle quando o requisito tiver tela em web/.
---

# Integração front ↔ backend

O front (`web/`) nasceu como demonstração, com dados locais. A integração liga cada fluxo à API sem quebrar a demonstração: **por padrão o front continua em demonstração**, e só faz requisições reais com a flag de query param.

## 1. Entender o contrato pelo OpenAPI

A WebApi publica o OpenAPI em `/openapi/v1.json` (`AddOpenApi` + `MapOpenApi`). É ele a fonte do contrato: rota, payload, headers e respostas.

- Com a API no ar (`dotnet run --project src/WebApi`, perfil `https`), rode `bash .claude/skills/frontend-integration/scripts/fetch-openapi.sh [base-url]`: salva o spec em `docs/openapi/v1.json` e lista as operações.
- Sem a API no ar, leia o controller (`src/WebApi/Controllers/*V1Controller.cs`) e o payload (`Controllers/Payloads/*V1Request.cs`), que geram o spec.
- O corpo das respostas 200 e 400 é sempre `Notification[]` (`code`, `message`, `type`); 499 é cancelamento; 500 não tem corpo útil. Os códigos ficam nas constantes `*_NOTIFICATION_CODE` dos value objects e do caso de uso.

## 2. Onde o código fica

```
web/src/api/
  mode.ts       flag demo/real (?api=real | ?api=demo, lembrada no sessionStorage da aba)
  client.ts     base URL, headers auditáveis, postJson e tradução de erro de rede/500
  <recurso>.ts  tipos do request (espelho do *V1Request do OpenAPI) e a função da operação
  api.test.ts   testes do cliente, da flag e das operações
```

- Um módulo por recurso da API (`producers.ts` para `/api/v1/producers`). O tipo do request repete o nome do payload do OpenAPI (`CreateProducerRequest` ↔ `CreateProducerV1Request`), com as propriedades em camelCase como o JSON.
- A tela não chama `fetch`: chama a função do fluxo (ex.: `submitProducerSignup` em `pages/producers/signup.ts`), que decide entre demonstração e API real com `isRealApi()`.
- Não adicione biblioteca (gerador de cliente, axios, react-query) sem explicação prévia e RFC em `docs/rfcs/`, como qualquer dependência nova.

## 3. Regras da integração

- **Flag**: `?api=real` liga, `?api=demo` desliga. O padrão é demonstração, inclusive em produção, até o usuário decidir o contrário. Nunca troque o padrão por conta própria.
- **Demonstração intacta**: o ramo de demonstração mantém o comportamento atual (atraso simulado, sessão local, avisos de "Demonstração").
- **Headers auditáveis** em toda chamada, pelo `auditableHeaders()`: `X-Correlation-Id` (UUID novo por requisição), `X-Origin-Service: ntix-web`, `X-Requested-At` (`toISOString()`, UTC com milissegundos). `X-Execution-User` só com usuário autenticado; cadastro público não envia.
- **Base URL**: `VITE_API_BASE_URL` quando definida; senão `https://localhost:5000` em localhost e `https://api.ntix.com.br` nos domínios. A origem do front precisa estar em `CorsConfiguration:AllowedOrigins` do `src/WebApi/appsettings.json`; ao criar uma origem nova, inclua-a lá.
- **Erros**: mapeie cada `code` da API para o campo do formulário por prefixo (`EMAIL_` → e-mail, `PASSWORD_` → senha...), exibindo a `message` da API. O que não tiver campo vira mensagem geral (`role="alert"`). Falha de rede e 500 viram a notificação `NETWORK_ERROR`.
- **Erro com `refusal`** (endpoint cujo contrato declara o desvio, ex.: check-in REQ18): o módulo de API chama `authorizedRequest`/`requestJson` com `keepRefusal` (em `web/src/api/client.ts`, análoga a `keepHeaders`). `notificationsOf` lê o corpo de erro e aceita array puro ou `{ notifications, refusal }`. O `refusal` é validado na borda por um parser do módulo (ex.: `parseRefusal` em `web/src/api/checkIns.ts`), que descarta formato desconhecido. A tela nunca inventa texto para recusa sem `refusal`: usa a `message` da API.
- **Validação local espelha a da API**: se o value object exige uma regra (ex.: política de senha), o front valida igual antes de enviar, para a pessoa não descobrir o erro só no servidor.
- **Tela com demonstração e API real** (REQ13): a página exportada decide com `isRealApi()` e renderiza uma de duas telas: a demonstração (`DemoXPage`, intacta) ou a real (`RealXPage`, em `pages/<area>/Real<Area>Pages.tsx`). Assim os hooks de cada ramo não mudam de ordem. Carregamento com `useLoad` (cancela ao sair), e recusa da API vira `role="alert"`.
- **Estado do negócio manda na tela**: se a API cria algo que ainda não dá acesso (ex.: usuário `PENDING` até verificar o e-mail), o modo real não abre sessão local nem leva ao painel.
- **Segredos**: senha vai só no corpo da requisição; nunca em sessão, storage, log ou URL. O mesmo vale para credencial de terceiro (ex.: API key de pagamento): a demonstração guarda só o final dela, como a API devolve, e o campo é `type="password"`.
- **Endpoints autenticados do painel** (REQ4 em diante): use `authorizedRequest` de `api/auth.ts`, nunca `requestJson` com token na mão. Ele envia `Authorization: Bearer` com o access token, não envia `X-Execution-User` (a API tira o usuário do token), renova a sessão uma única vez no 401 e repete a chamada; se a renovação for recusada, apaga os tokens e o painel volta para `/entrar`. Exemplo: `api/payments.ts` e `pages/panel/IntegrationsPage.tsx`.
- **Sessão do produtor** (REQ5): `api/sessions.ts` tem login, renovação e logout; `api/auth.ts` guarda o access token só em memória e o refresh token no `localStorage` (`ntix.producer.refresh-token.v1`), fora da sessão da demonstração (`producer/session.tsx`). A tela de login fica em `pages/login/signIn.ts`; "Sair" chama `signOut()`. 401 e 403 sem corpo viram `UNAUTHORIZED` e `FORBIDDEN`; com corpo (ex.: login recusado), valem as notificações da API, e o 429 traz `retryAfterSeconds`.
- **Recurso criado no servidor durante a tela** (ex.: pedido do checkout, REQ6): guarde-o no estado local da tela (`cart.order`) para recarregar reaproveitar o que já existe em vez de criar outro, e use o prazo e o total do servidor. Enquanto a vitrine real carrega (`loading` do `useHub`), mostre o carregamento em vez de redirecionar. Exemplo: `useServerOrder` em `pages/hub/CheckoutPage.tsx` e `customer/serverOrder.ts`.
- **Acompanhar um estado que muda no servidor** (ex.: pagamento do pedido, REQ7): consulta periódica com `setInterval` e `AbortController` limpos ao sair da tela, intervalo recebido por prop para o teste usar um curto, e uma consulta que falhou é ignorada (a próxima tenta de novo). A função de saída do componente fica numa `ref`, para a consulta não reiniciar a cada renderização. Exemplo: `pages/hub/PixPayment.tsx`.
- **Testes de tela autenticada**: chame `storeSessionTokens({ accessToken, refreshToken })` antes de renderizar e `clearSessionTokens()` no `afterEach`.
- **Entidade do painel com páginas próprias** (REQ14): lista, `/novo`, `/{id}` e `/{id}/editar`, cada uma com a sua rota em `PanelRoutes` dentro do ramo `isRealApi()`; a demonstração mantém as rotas dela no outro ramo. A lista reaproveita os componentes da demonstração (`event-cards`, `stat-row`, `batch-table`), filtro em `Segmented` refletido na URL, e 404 da API leva de volta à lista. Exemplo: `pages/panel/RealEventsPages.tsx`.
- **Teste de página que carrega várias coisas em paralelo**: simule o `fetch` por método e rota (`routeFetch` em `pages/panel/realEvents.test.tsx`), não por ordem de chamada, e confira a URL atual com um componente que lê `useLocation`.
- **Texto rico**: Markdown editado no `RichTextEditor` (carregado com `React.lazy`) e exibido com `MarkdownView`, nunca com `dangerouslySetInnerHTML` ([RFC 0010](../../../docs/rfcs/0010-editor-de-descricao-em-markdown.md)).

## 3.1 A experiência manda

- A tela de demonstração é a especificação. Campo, estado ou ação que ela precisa e a API não entrega é **lacuna de contrato**: volta ao supervisor (`## Lacunas de contrato` do `react-developer`), que adapta o backend. Não contorne no front.
- Toda tela usa o Design System (`web/src/design-system/index.ts`, `tokens.css`, `components.css`, `base.css`, `immersion/`): sem cor, espaçamento ou componente cru quando existir equivalente.

## 4. Testes

Vitest + Testing Library, já no projeto. Rode `bash .claude/skills/local-tests/scripts/run-tests.sh web` (tsc + Vitest) antes do PR e corrija as falhas, como no backend.

- `api.test.ts`: flag (padrão demo, liga, desliga, valor desconhecido), base URL, formato dos headers, erro de rede e 500, contrato do request (corpo igual ao `*V1Request`) e mapeamento de códigos para campos. Use `vi.stubGlobal("fetch", ...)`.
- Teste da página: o fluxo em demonstração continua igual; com `sessionStorage["ntix:api-mode"] = "real"` e `fetch` simulado, sucesso e recusa da API aparecem na tela.

## 5. Entrega

Diga ao usuário: o endpoint integrado, como testar (`https://localhost:5173/...?api=real` com a API em `https://localhost:5000`), o que muda entre demonstração e modo real, e o resultado dos testes do front.

Se a integração ensinou um padrão novo (outro verbo HTTP, autenticação, paginação), registre-o nesta skill no mesmo turno.
