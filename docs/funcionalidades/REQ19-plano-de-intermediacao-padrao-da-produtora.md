# REQ19: Plano de intermediação padrão da produtora

> Toda produtora nasce na Ntix com um plano de intermediação de 6% sobre todas as compras, válido por 1 ano, e pode ver esse plano no painel.

**Status:** proposto. Este documento descreve o que o requisito entrega. Ainda não há código do plano de intermediação no backend; a tela de demonstração já mostra o plano. Os itens marcados como "a confirmar" são perguntas em aberto.

## Para quem é e por quê

Quem usa: a **produtora** (quem cria e vende os eventos) e a **equipe Ntix**, que cobra a taxa de cada venda.

Hoje, a produtora é cadastrada sem nenhum plano de intermediação. Sem um plano, a taxa depende de uma definição manual antes da primeira venda, e a Ntix não consegue cobrar de forma igual para todas. Este requisito cria um plano padrão no momento do cadastro, para que a regra de taxa exista desde o primeiro pedido.

## O que muda para o cliente

- **Produtora nova**: já sai do cadastro com um plano vigente de 6% sobre todas as compras, com data de início e data de fim.
- **Produtora já cadastrada**: também passa a ter o plano padrão, com validade de 1 ano a partir do dia em que a regra entrar em vigor.
- **Painel "Plano de intermediação"**: mostra o plano vigente, as datas e quantos dias faltam para o fim. A produtora deixa de ver os cards "Taxas pagas até aqui" e "Taxa efetiva".
- **Operação**: nenhuma produtora fica sem plano, então nenhuma venda sai sem regra de taxa.
- **Riscos evitados**: taxa definida à mão e vendas sem taxa.

O que **não** muda: a produtora não altera a taxa sozinha, e a Ntix não altera a taxa de uma produtora por este requisito. Alterar a taxa é outro requisito.

## A experiência, passo a passo

### 1. Cadastro de uma produtora nova

1. A pessoa preenche o cadastro da produtora e do administrador, como já acontece hoje.
2. Se o cadastro der certo, a produtora é criada junto com o plano padrão de 6%, válido por 1 ano a partir do cadastro. Tudo é gravado de uma vez: se algo falhar, nada fica gravado.
3. A resposta do cadastro é a mesma de antes. A pessoa não vê uma tela nova para o plano.
4. Se o e-mail já estiver cadastrado, o cadastro é recusado como hoje, e nenhum plano é criado.

### 2. Painel "Plano de intermediação"

1. A produtora abre o painel e, no menu, escolhe **Plano de intermediação**.
2. A página mostra:
   - o título e uma frase explicando que a taxa é registrada com início e fim;
   - **Termina em**: quantidade de dias que faltam para o fim do plano;
   - o cartão **Plano atual**, com o selo **Vigente**, as datas de início e de fim e o total de dias;
   - a tabela de faixas. Hoje o plano tem uma faixa só: percentual de 6%, sem limite de valor.
3. Os cards "Taxas pagas até aqui" e "Taxa efetiva" não aparecem mais.
4. **Sem plano vigente** (plano nunca criado ou já vencido): a página mostra um estado vazio, sem valores, dizendo que não há plano de intermediação vigente, com orientação para falar com a equipe Ntix. *(Texto exato a confirmar, ver perguntas.)*

### 3. Produtoras já cadastradas

1. Na virada da regra, a Ntix gera o plano padrão para todas as produtoras que ainda não têm plano. Produtora que já tem plano não é alterada.
2. Para essas produtoras, o início é o dia da geração e o fim é 1 ano depois.
3. Depois disso, elas veem a página do plano da mesma forma que as novas.

## Regras de negócio

| Regra | Comportamento |
|---|---|
| RN1. Taxa padrão | Taxa única de **6% sobre todas as compras**, sem faixas por valor. Quem vê: a página mostra "Percentual, 6%" na única faixa, sem limite. |
| RN2. Quando nasce | Toda produtora cadastrada com sucesso ganha o plano padrão. Editar a produtora ou uma ação do produtor não cria plano. Quem vê: nada, o plano aparece na página. |
| RN3. Validade | 1 ano (365 dias) a partir do início. O início é o momento do cadastro. Quem vê: "De [data] a [data] · [dias] dias" na página. |
| RN4. Tudo ou nada | O plano é gravado junto com a produtora e o administrador. Se qualquer parte falhar, nada é gravado. Quem vê: o cadastro falha com a mesma mensagem de erro de hoje, e a produtora não aparece. |
| RN5. Status do cadastro | O plano não muda o status do cadastro. A aprovação da produtora segue como hoje. Quem vê: nada muda na tela de cadastro. |
| RN6. Produtoras existentes | Toda produtora sem plano recebe o plano padrão numa única vez (a geração pode ser repetida sem duplicar). O início é o dia da geração e o fim é 1 ano depois. Quem vê: o plano aparece na página na próxima vez que a produtora a abrir. |
| RN7. Consulta do plano | A produtora vê apenas o próprio plano vigente. Plano é vigente quando a data de hoje está entre o início e o fim. Quem vê: a página mostra o plano; se a produtora tentar consultar outra produtora, recebe recusa de acesso. Sem plano vigente, recebe a mensagem de plano não encontrado. *(Texto a confirmar.)* |
| RN8. Dias restantes | Os dias restantes e o total de dias são calculados pelo sistema, e não pela tela. Quem vê: "Termina em N dias", com o número que o sistema calculou. |

## Como funciona por dentro

### Sequência

```mermaid
sequenceDiagram
    autonumber
    actor P as Produtora
    actor ADM as Equipe Ntix
    participant W as Painel (web)
    participant A as API
    participant DB as Banco
    participant R as Relógio do sistema

    Note over P,DB: Cadastro de produtora nova
    P->>W: Preenche o cadastro
    W->>A: Envia o cadastro
    A->>DB: Grava produtora, administrador e plano (uma transação)
    alt Tudo gravado
        DB-->>A: Confirmado
        A-->>W: Cadastro feito (mesma resposta de hoje)
    else Falha em qualquer parte
        DB-->>A: Desfeito, nada gravado
        A-->>W: Erro de cadastro
    end

    Note over P,R: Consulta do plano
    P->>W: Abre "Plano de intermediação"
    W->>A: Pede o plano vigente da produtora
    A->>R: Obtém a data de hoje
    A->>DB: Busca o plano vigente
    alt Há plano vigente
        DB-->>A: Plano (taxa, início, fim)
        A-->>W: Plano com dias restantes
        W-->>P: Página com plano, datas e dias
    else Não há plano vigente
        DB-->>A: Nenhum plano
        A-->>W: Plano não encontrado
        W-->>P: Estado vazio
    end

    Note over ADM,DB: Produtoras já cadastradas (uma vez)
    ADM->>DB: Geração do plano padrão para quem não tem plano
    DB-->>ADM: Quantas produtoras receberam o plano
```

### Visão de arquitetura

```mermaid
flowchart LR
    subgraph Painel["Painel da produtora (web)"]
        Tela[Plano de intermediação]
    end
    subgraph API["API"]
        Consulta[Consulta do plano vigente]
        Cadastro[Cadastro da produtora]
    end
    subgraph Regra["Regras"]
        Plano[Plano padrão: 6%, 1 ano]
        Relogio[Data de hoje]
    end
    subgraph Dados["Banco"]
        BancoPlano[(Planos de intermediação)]
        BancoProdutora[(Produtoras)]
    end

    Tela --> Consulta
    Consulta --> Relogio
    Consulta --> BancoPlano
    Cadastro --> Plano
    Plano -->|mesma transação| BancoPlano
    Cadastro -->|mesma transação| BancoProdutora
    Migracao[Geração para produtoras existentes] --> Plano
```

## Na implementação

| Peça | Onde |
|---|---|
| Plano no cadastro | Cadastro de produtora já existente (`POST /api/v1/producers`), sem mudança de resposta |
| Consulta do plano vigente | `GET /api/v1/producers/{slug}/fee-plans/current`, com login do produtor; devolve 200, 403 (outra produtora), 404 (sem plano vigente) ou 499 (cancelado) |
| Caso de uso | `GetProducerFeePlanUseCase` e a criação do plano no cadastro |
| Tela | `web/src/pages/panel/production/FinancePages.tsx` (página `PlanPage`), com a demonstração por padrão e o dado real com `?api=real` |
| Valores | `IntermediationConfiguration` (percentual e dias de validade), que podem mudar sem novo deploy |
| Testes | unitários do plano, integrados do cadastro e da migração, funcionais em português |

## Perguntas em aberto

1. **Texto do estado vazio** e da mensagem de plano não encontrado (`FEE_PLAN_NOT_FOUND`): qual é o texto para a produtora?
2. **Produtora ainda não aprovada**: ela já vê o plano no painel enquanto o cadastro está pendente, ou só depois da aprovação? A regra atual (RN5) não diz.
3. **Texto de renovação na página**: a demonstração diz "Quando o plano termina, um novo é gerado como renovação". Renovação está fora deste requisito. Retirar o texto ou manter?
4. **Validade na configuração**: o texto técnico do requisito ainda traz 180 dias em alguns pontos, enquanto a decisão é 1 ano. Confirmar 1 ano como valor final e ajustar o texto técnico.

## Fora do escopo

- Cálculo e cobrança da taxa em cada venda (requisito de carteira).
- Alterar a taxa de uma produtora, ou criar faixas por valor (requisito próprio).
- Renovação automática do plano e aviso de término.
- Comissão de afiliado.
