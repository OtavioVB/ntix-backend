# Jornada 10: Financeiro da produtora (carteira, cobranças e plano de intermediação)

> A produtora acompanha, em um extrato, o que entrou e o que saiu de cada venda, com a taxa da Ntix e a comissão de afiliado explicadas linha a linha, além das cobranças e do plano que a Ntix aplica.

**Status: Não implementada.** Hoje, o dinheiro das vendas cai direto na conta da produtora no AbacatePay, e a Ntix não registra extrato, taxa ou cobrança. As telas do painel são apenas demonstração.

## Por que é crítica

É como a produtora confia no que recebe e como a Ntix cobra pelo serviço. Sem extrato, a produtora não concilia as vendas com o que caiu na conta, e a Ntix não tem como cobrar taxa de intermediação de forma transparente. Esta jornada é o que transforma a venda em receita da Ntix.

## Personas que compõem a jornada

- **Produtora**: consultaria a carteira, o extrato, as cobranças e o plano.
- **Plataforma**: calcularia a taxa e a comissão de cada venda, registraria os lançamentos e cobraria as cobranças recorrentes e pontuais.

## Domínios e subdomínios

| Domínio | Subdomínio e papel na jornada |
|---|---|
| Financeiro (inexistente) | Carteira, extrato, cobranças e plano de intermediação |
| Pedidos | Fonte do valor de cada venda paga |

O domínio Financeiro ainda não existe no sistema. Hoje, a venda paga gera um registro de evento na fila de saída (outbox), que é o ponto de partida para isso.

## Passo a passo da experiência (como a demonstração mostra)

1. A produtora abre **Financeiro** no painel.
2. Em **Carteira**, vê o saldo e o extrato, com cada venda, taxa e comissão em linhas separadas.
3. Em **Cobranças**, vê o que a Ntix cobra, com prazo e situação (paga ou em aberto).
4. Em **Plano de intermediação**, vê as faixas de taxa e a vigência do plano atual.

Hoje, essas três áreas aparecem bloqueadas, com a mensagem de que se liberam depois da aprovação da produtora, e mostram um exemplo do que virá.

## Sequência (prevista)

```mermaid
sequenceDiagram
    autonumber
    participant Pedido as Pedidos (venda paga)
    participant Outbox as Fila de saída (outbox)
    participant Fin as Financeiro (não existe)
    actor Produtora
    participant Web as Painel Financeiro (web)

    Pedido->>Outbox: Registra venda paga
    Outbox-->>Fin: Entrega o evento (NÃO IMPLEMENTADO)
    Fin->>Fin: Calcula taxa e comissão e grava lançamentos (NÃO IMPLEMENTADO)
    Produtora->>Web: Abre Carteira, Cobranças e Plano
    Web-->>Produtora: Tela de demonstração (bloqueada)
```

## Visão de arquitetura (prevista)

```mermaid
flowchart LR
    Venda[Venda paga - jornada 1] --> Outbox[Fila de saída]
    Outbox -.-> Carteira[Carteira e extrato - não existe]
    Carteira -.-> Taxa[Plano de intermediação - não existe]
    Carteira -.-> Cobranca[Cobranças - não existe]
    Carteira -.-> Painel[Painel Financeiro - demonstração]
```

## Mapa de telas e endpoints

| Tela (`web/`) | Endpoint | Situação |
|---|---|---|
| Painel > Carteira | Nenhum | Demonstração bloqueada |
| Painel > Cobranças | Nenhum | Demonstração bloqueada |
| Painel > Plano de intermediação | `GET /api/v1/producers/{slug}/fee-plans/current` (previsto, REQ19) | Demonstração; o endpoint ainda não existe no backend |

## Regras de negócio

Regras já definidas em requisito, ainda sem código no backend:

- **Plano padrão** de 6% sobre todas as compras, com validade de 1 ano, criado junto com toda produtora cadastrada e gerado para as produtoras que já existem ([REQ19](../funcionalidades/REQ19-plano-de-intermediacao-padrao-da-produtora.md)).

Regras que ainda aparecem na demonstração são exemplos, e não devem ser lidas como regra vigente:

- Taxa de intermediação de valor fixo até R$ 100,00 e percentual acima disso (premissa antiga da demonstração, substituída pelo plano de 6%).
- Comissão de afiliado definida por plano do evento.

A alteração de taxa de uma produtora fica para requisito próprio. O cálculo da taxa sobre cada venda é do requisito de carteira.

## Plano de intermediação: status

**Plano de intermediação: Não implementado no backend (REQ19 proposto).** O que já existe:

- Tela de demonstração do plano, com a taxa, as datas de início e de fim e os dias que faltam. Os cards "Taxas pagas até aqui" e "Taxa efetiva" já foram retirados.
- Nada no backend ainda: não há plano gravado, nem consulta do plano vigente, nem geração para produtoras existentes.

O que o REQ19 entrega, quando implementado: o plano nasce com o cadastro, a produtora consulta o plano vigente no painel, e a tela deixa de ser demonstração com `?api=real`.

## Pontos faltantes

- **Carteira e extrato** com saldo atualizado a cada lançamento.
- **Taxa de intermediação** e separação entre venda, taxa e comissão.
- **Cobranças** da Ntix para a produtora (recorrentes e pontuais) e acompanhamento de pagamento.
- **Plano de intermediação** (REQ19): plano padrão no cadastro, geração para produtoras existentes e consulta do plano vigente. Alteração de taxa, renovação e aviso de término ficam para requisitos próprios.
- **Solicitação de saque**.
- **Estorno e reembolso** que afetam o saldo (depende da jornada 1).

## Decisões em aberto

- O dinheiro das vendas continua indo direto para a conta da produtora, sem passar pela Ntix. Quando a carteira existir, o modelo de repasse precisa ser decidido em requisito próprio.

## Histórico

Esta jornada ficou fora do fatiamento da compra. O registro de venda paga na fila de saída, feito pelo REQ8, é o ponto de partida. Veja [REQ8](../../backlog/REQ8-efetivacao-dos-pagamentos.md).
