# RQ#0001 e REQ17: segurança do detalhe do pedido

> Documento de controles para a revisão de segurança. Linguagem técnica, para quem revisa. A visão de negócio está em `docs/funcionalidades/REQ17-consulta-paginada-de-vendas-do-produtor.md`.

- **Origem**: REQ17 (consulta paginada de vendas do produtor) e RQ#0001 (Detalhes do Pedido de Produtores).
- **Escopo**: detalhe de um pedido pago na aba Vendas e ingressos do produtor (branch `feat/rq0001-detalhes-pedido-produtor`).
- **Estado**: contrato definido; código ainda não publicado. Itens marcados **a confirmar** dependem da implementação.
- **Quem revisa**: `security-reviewer`, antes do PR. A revisão aponta o que bloqueia o merge e o que vira ressalva registrada aqui.

## Controles

| # | Controle | O que faz | Estado | Teste |
|---|---|---|---|---|
| 1 | Dado sensível sob demanda | CPF e dados do comprador só saem no detalhe, pedidos por clique. A lista não traz CPF. | Lista atual traz nome e e-mail do comprador (decisão do usuário, REQ17). CPF no detalhe: a confirmar na implementação. | Ver seção "Onde cada teste está" |
| 2 | Pedido só do próprio produtor | Consulta filtrada pela produtora do token e pelo `{slug}`. Pedido de outra produtora recebe **404 `SALES_ORDER_NOT_FOUND`**, com o mesmo corpo do pedido inexistente, para não revelar que o pedido existe. | Lista: ativo, com política `ProducerUser`. Detalhe: a implementar. | Ver seção "Onde cada teste está" |
| 3 | Token saudável | Token de usuário do produtor válido, assinado e do tipo certo. Sem token: 401. Token de outra produtora no `{slug}`: 403. | Ativo na lista. Mesma política no detalhe. | Ver seção "Onde cada teste está" |
| 4 | Requisição segura | Resposta com `Cache-Control: no-store`. Nenhum cache intermediário ou do navegador guarda nome, e-mail ou CPF. | Ativo na lista. Detalhe: a confirmar. | Ver seção "Onde cada teste está" |
| 5 | Sem PII em log | Registros guardam filtro (código mascarado nos 4 últimos caracteres), página e quantidades. Nunca nome, e-mail ou CPF. | Lista: ativo. Detalhe: a confirmar, com teste de ausência de PII no log. | Ver seção "Onde cada teste está" |
| 6 | Sourcemap desligado em produção | O build do front não publica mapa de código-fonte, para não expor a lógica do painel. A verificação é feita nas saídas `dist` e `dist-demo` do build. | Sem teste localizado no código lido. Checagem a implementar. | Ver seção "Onde cada teste está" |
| 7 | Limite de consultas por dispositivo | Até 10 consultas por segundo por **`X-Device-Id` + `jti`**. Dois níveis: limite por IP no gateway (Nginx) e limite por `jti` no backend. Passou do limite: 429 com `Retry-After`. | **Divergência**: o gateway hoje limita só por IP (`ntix_per_ip`, 10 por segundo, burst 5 na rota de vendas, `limit_conn` 10). O limite por `jti` no backend não existe ainda. | Ver seção "Onde cada teste está" |

## Ressalva: controle de dispositivo é de abuso, não de autorização

O `X-Device-Id` é enviado pelo próprio cliente, e quem quiser contornar o limite pode trocar o valor a cada chamada. Por isso o limite por `X-Device-Id` + `jti` é **controle de abuso e de custo**, não de autorização. Nenhuma decisão de acesso (quem vê qual pedido) depende dele. A autorização continua no token e na produtora do `{slug}` (controles 2 e 3).

Consequências para a revisão:

- Não tratar o `X-Device-Id` como identidade.
- O limite por IP no gateway é a primeira barreira. O limite por `jti` no backend é a segunda, e só conta depois de o token ser validado.

## Limite de consultas: como funciona

| Nível | Onde | Chave | Limite | Estado |
|---|---|---|---|---|
| Borda | Gateway (Nginx) | IP de origem | 10 por segundo, burst 5 na rota de vendas | Ativo, em `gateway/ntix.conf` e `gateway/rate-limit.conf` |
| Aplicação | Backend (WebApi) | `X-Device-Id` + `jti` | 10 por segundo | A implementar |

A borda não lê o `jti` (o token não é validado no Nginx), por isso a chave por `jti` fica no backend.

## Borda do check-in da portaria (REQ18)

Duas rotas novas da portaria, ambas de produtora autenticada: `POST /api/v1/producers/{slug}/events/{eventId}/check-ins` e `GET .../check-ins/summary`. Limites de borda (em `gateway/ntix.conf` e `gateway/rate-limit.conf`):

| Item | Valor |
|---|---|
| Zona | `ntix_checkin_per_ip`, chave por IP |
| Taxa | 10 requisições por segundo por IP, com burst 20 em `nodelay` |
| Conexões | `limit_conn` 10 |
| Rotas | POST e summary dividem a mesma zona |
| Excesso | 429 com `Retry-After: 1` |
| Corpo máximo | 4 KB no POST; 1 KB no summary |
| IP de origem | `X-Real-IP` sobrescrito pelo Nginx com o IP real em cada `location`; é o IP gravado no histórico do check-in |

Motivo do burst maior que o da rota de vendas: vários aparelhos da portaria podem estar atrás do mesmo IP (rede do local) na abertura do evento.

Limite na API: `CheckInRateLimiter` (WebApi) aplica 5 leituras por segundo por sessão do usuário da produtora, com 429 e `Retry-After`, além do limite por IP do gateway. Finalidade do snapshot da entrada: prova de entrada e auditoria; prazo de retenção em aberto (LGPD).

## Sourcemap desligado em produção

Checagem: nas saídas de build `dist` (produção) e `dist-demo` (demonstração), não deve existir nenhum arquivo `.map`, nem referência `sourceMappingURL` nos arquivos JavaScript. O teste que faz essa checagem ainda não existe. Local: **a definir** (ver perguntas).

## Onde cada teste está

| Controle | Tipo de teste | Onde está | Estado |
|---|---|---|---|
| 1 (CPF e dados sob demanda) | Unitário e funcional | `tsts/UnitTests/Controllers/ProducerSalesV1ControllerTests.cs` (lista); detalhe: a definir | Lista: existe. Detalhe: a implementar |
| 2 (isolamento entre produtoras, 404 `SALES_ORDER_NOT_FOUND`) | Integrado (PostgreSQL real) | `tsts/IntegratedTests/UseCases/ProducerSalesOrdersUseCasesTests.cs` | Lista: existe. Detalhe: a implementar |
| 2 e 3 (401, 403) | Funcional | `tsts/FunctionalTests/Features/` (feature da REQ17), passos em `tsts/FunctionalTests/StepDefinitions/ProducerSalesOrdersSteps.cs` | Lista: existe |
| 4 (`no-store`) | Unitário do controller | `tsts/UnitTests/Controllers/ProducerSalesV1ControllerTests.cs` | Lista: existe |
| 5 (log sem PII) | Unitário | `tsts/UnitTests/UseCases/GetProducerSalesOrders/` (lista); detalhe: a definir | Lista: a confirmar. Detalhe: a implementar |
| 6 (sourcemap em `dist` e `dist-demo`) | Checagem de build do front | **a definir** | A implementar |
| 7 (limite por IP na borda) | Carga (k6), escrito e não executado | `tsts/LoadTests/producer-sales-orders-tests.js` (só lista) | Escrito |
| 7 (limite por `X-Device-Id` + `jti` no backend) | Unitário e carga | **a definir** | A implementar |

Os testes de carga são escritos e não executados, por regra do projeto.

## Quem revisa

`security-reviewer`, antes do PR. Ele só lê. Pontos de revisão: controles 1 a 7, a ressalva do `X-Device-Id` e a divergência do limite por IP x limite por `jti`.

## Perguntas em aberto

1. Local do teste de sourcemap em `dist` e `dist-demo`: qual projeto ou script o executa?
2. Local dos testes do detalhe (CPF, log sem PII, limite por `jti` no backend).
3. Formato da máscara do CPF e qual parte fica visível.
4. Rota exata do detalhe e a mensagem da resposta 404 `SALES_ORDER_NOT_FOUND`.
