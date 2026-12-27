# REQ19 - Plano de intermediação padrão da produtora

- **Status**: Proposto
- **Área**: produtor / plataforma (financeiro)
- **Depende de**: REQ4 (cadastro da produtora, `CreateProducerUseCase`)
- **Habilita**: cálculo da taxa de intermediação por venda (requisito futuro de carteira e extrato, que consome `OrderPaid`, REQ8)

## Objetivo de Negócio

**O que entrega**: toda produtora recém-cadastrada nasce com um plano de intermediação vigente, de **6% sobre todas as compras**. O plano tem início e fim, e fica registrado para a Ntix cobrar a taxa de cada venda de forma transparente.

- Plano padrão criado junto com a produtora, na mesma transação do cadastro.
- Taxa única de 6% sobre o valor de todas as compras, sem faixas.
- Página **Plano de intermediação** do painel mostra a faixa e a vigência do plano. Os cards "Taxas pagas até aqui" e "Taxa efetiva" saem da página (já ajustado no `web/`).

**O que impacta**:
- **Receita**: a Ntix passa a ter, desde o cadastro, a base para cobrar a taxa de cada venda.
- **Produtor**: sabe desde o início qual taxa incide sobre as vendas e até quando ela vale.
- **Operação**: nenhuma produtora fica sem plano, o que evita venda sem regra de taxa.

**Por que é positivo**: sem plano desde o cadastro, a taxa depende de negociação manual posterior e algumas vendas podem sair sem taxa. Um padrão único deixa a cobrança previsível desde o primeiro pedido.

## Problema de Negócio

Hoje a produtora é cadastrada sem nenhum plano de intermediação. A RQ#0001 devolve a taxa como "não disponível", com valor zero, porque o domínio do plano não existe. Sem um plano padrão, cada produtora precisaria de uma configuração manual antes de vender, e a Ntix não tem como cobrar a taxa de forma uniforme.

## Riscos

### Da ausência
| Risco | Impacto | Mitigação |
|---|---|---|
| Produtora sem plano | Vendas sem taxa ou com taxa definida à mão | Este requisito cria o plano padrão no cadastro |

### De negócio no requisito
| Risco | Impacto | Mitigação |
|---|---|---|
| Taxa padrão errada para toda produtora nova | Receita menor ou produtor insatisfeito logo no início | 6% registrado como regra única (RN1); alterar a taxa de uma produtora fica para requisito próprio de negociação |
| Plano com vigência vencida sem aviso | Produtora vende sem plano vigente | Vigência gravada com início e fim (RN3); o aviso de término fica para requisito próprio |
| Taxa exibida ao produtor diferente da cobrada | Quebra de confiança | Este requisito só grava o plano; o cálculo sobre cada venda é do requisito de carteira, que usa o mesmo plano |

### De tecnologia no requisito
| Risco | Impacto | Mitigação |
|---|---|---|
| Produtora criada sem plano por falha parcial | Cadastro incompleto | Plano gravado na mesma transação da produtora e do administrador (RN4) |
| Plano criado duas vezes em nova tentativa de cadastro | Dois planos vigentes | Uma produtora tem um plano padrão, criado só na transação de cadastro que confirma (RN4) |

## Implementação de Tecnologia

### Contrato

O plano é criado pelo `CreateProducerUseCase` (`POST /api/v1/producers`, REQ4), sem alterar a resposta: a notificação `CREATE_PRODUCER_SUCCESS` continua igual.

**Consulta do plano vigente**: `GET /api/v1/producers/{slug}/fee-plans/current`, autenticado com JWT do produtor (`PRODUCER_USER_POLICY`), sem corpo.
- 200: `{ "id", "status": "CURRENT", "startsAt", "endsAt" (ISO-8601 UTC), "totalDays", "daysLeft", "tiers": [{ "upToCents": null, "type": "PERCENTAGE", "value": 6 }] }`.
- 400, 401, 403 (slug de outra produtora), 404 (`FEE_PLAN_NOT_FOUND`), 499 (`GET_PRODUCER_FEE_PLAN_CANCELED`).
- Caso de uso `GetProducerFeePlanUseCase`, em `src/Application/UseCases/GetProducerFeePlan/`.
- Consumido pela página "Plano de intermediação" com `?api=real`.

### Regras de negócio e validações

- **RN1**: o plano padrão tem uma única faixa, sem limite superior, do tipo percentual, com valor **6**. Vale para todas as compras da produtora.
- **RN2**: o plano padrão é criado para toda produtora cadastrada com sucesso. Não é criado por edição de produtora nem por ação do produtor.
- **RN3**: o plano tem início e fim. O início é o instante do cadastro. O fim é **1 ano** (365 dias) depois do início.
- **RN6**: toda produtora existente sem plano recebe o plano padrão numa migração única, idempotente. O início é o instante da migração e o fim é 1 ano depois. Produtora que já tem plano não é alterada.
- **RN7**: `GET /api/v1/producers/{slug}/fee-plans/current` devolve o plano vigente da produtora. A produtora vem do token (policy `PRODUCER_USER_POLICY` com `ProducerSlugRequirement`): outra produtora recebe 403. Vigente é o plano com `startsAt <= agora <= endsAt`. Sem plano vigente: 404 com notificação `FEE_PLAN_NOT_FOUND`.
- **RN8**: a resposta traz `totalDays` e `daysLeft` calculados na API com o `TimeProvider`, para a tela não calcular regra de resumo.
- **RN4**: o plano é gravado na mesma transação do cadastro da produtora e do administrador. Se qualquer parte falhar, nada é gravado.
- **RN5**: a produtora e o administrador continuam como em REQ4; o plano não muda o status do cadastro.

### Camadas

- **Domain**:
  - `FeePlan` (entidade) com `Id`, `ProducerId`, `StartsAt`, `EndsAt`, `CreatedAt`, `CreatedCorrelationId`.
  - `IntermediationFeeValueObject` (percentual de 6, RN1) e `FeePlanPeriodValueObject` (início e fim, RN3). Sem tipo primitivo exposto.
  - Método de fábrica `FeePlan.CreateDefault(producerId, createdAt, correlationId)` aplica RN1 e RN3.
- **Infra**:
  - `PostgreSql/Repositories/Producers/` ganha `CreateFeePlanAsync` no repositório de produtora, gravado na mesma transação (padrão `UnitOfWork`, só escrita).
- **Application**:
  - `CreateProducerUseCase` cria o `FeePlan` com `FeePlan.CreateDefault` e grava antes do `CommitAsync` (RN4), com log semântico `FeePlanCreated`, sem dado pessoal.
- **Presentation**: sem mudança.

### Banco
- Nova tabela `data/producers/0NN-create-fee-plan-table.sql` (número a definir pelo `dotnet-developer`), com `producer_id` FK para a produtora, `starts_at`, `ends_at`, `percentage` (numeric), `created_at`, `created_correlation_id`.
- Índice por `producer_id`.

### Configuração e implantação
- Os valores ficam em `appsettings.json` como `IntermediationConfiguration:DefaultPercentage` (6) e `IntermediationConfiguration:DefaultValidityDays` (365), para mudar sem novo deploy de código. Não é segredo.
- Sem impacto em `devops/`.
- `web/`: a página "Plano de intermediação" já mostra o plano padrão na demonstração; com `?api=real` ela passa a ler o plano real quando o endpoint de consulta existir.

### Observabilidade
- Log `FeePlanCreated` (produtora, plano, percentual, início e fim) no nível Information.
- Métrica `ntix.producers.fee_plan_created`, com contador por cadastro.
- Nenhum dado pessoal no log.

### Testes
- **Unitários**: `FeePlan.CreateDefault` (6%, vigência de 365 dias, sem faixa), `IntermediationFeeValueObject` (valor 6 aceito, valor fora da faixa recusado), `CreateProducerUseCase` com repositórios substituídos (plano criado no sucesso, não criado no e-mail repetido, não criado no cancelamento).
- **Integrados**: cadastro completo grava produtora, administrador, plano e outbox numa transação; falha no plano desfaz a produtora.
- **Funcionais** (Reqnroll, em português): os critérios de aceite abaixo.
- **Carga**: não se aplica neste requisito, porque o endpoint de cadastro não muda. O cadastro já é coberto pelo perfil moderado do REQ4.

### Dependências
Nenhuma nova. Usa o `CreateProducerUseCase` e o `UnitOfWork` existentes.

### Fora do escopo
- Cálculo e cobrança da taxa sobre cada venda (requisito de carteira, consumidor de `OrderPaid`).
- Alterar a taxa de uma produtora já cadastrada, ou faixas por valor.
- Renovação automática do plano e aviso de término.
- Comissão de afiliado.
- Alteração da taxa de uma produtora (requisito próprio).

## Critérios de Aceite

```gherkin
# language: pt
Funcionalidade: Plano de intermediação padrão da produtora

  Cenário: Produtora recém-cadastrada nasce com o plano padrão
    Dado que não existe produtora com o e-mail "contato@acao.com"
    Quando a produtora "Ação Eventos & Shows" é cadastrada
    Então existe um plano de intermediação para a produtora
    E a taxa do plano é de 6% sobre todas as compras
    E o plano vale por 1 ano a partir do cadastro

  Cenário: O plano não tem faixas
    Quando a produtora "Ação Eventos & Shows" é cadastrada
    Então o plano tem uma única taxa, sem limite de valor

  Cenário: E-mail já cadastrado não cria plano
    Dado que existe uma produtora com o e-mail "contato@acao.com"
    Quando uma nova produtora é cadastrada com o e-mail "contato@acao.com"
    Então a resposta é de e-mail já cadastrado
    E nenhum plano é criado

  Cenário: Falha ao criar o plano desfaz o cadastro
    Dado que a gravação do plano falha
    Quando a produtora "Ação Eventos & Shows" é cadastrada
    Então a produtora não fica gravada
    E o administrador não fica gravado
```

## Decisões em aberto

Decisões fechadas pelo usuário em 2026-12-27:

1. **Vigência de 1 ano** (RN3), para o plano criado no cadastro.
2. **Endpoint de consulta do plano vigente** criado agora (RN7), e a página "Plano de intermediação" passa a consumi-lo com `?api=real`.
3. **Todas as produtoras** ganham plano, inclusive as já cadastradas (RN6).
4. **Alteração de taxa** vai para requisito próprio, fora deste.
