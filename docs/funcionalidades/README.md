# Funcionalidades da Ntix

Cada requisito entregue ganha aqui um documento em linguagem de negócio: o que muda para quem usa a Ntix, como é a experiência e como a solução funciona por dentro, em diagramas. O requisito técnico fica em `backlog/REQn-*.md`; este documento é a versão para quem quer entender a funcionalidade sem ler o código.

Quem escreve é o subagente `docs-writer`, em paralelo à implementação, com uma segunda passada no fim para ficar fiel ao que foi entregue (rotas, mensagens e estados reais). O hook `bash-guard` não deixa abrir o PR de um caso de uso novo sem documento aqui.

## Índice

| Requisito | Documento |
|---|---|
| REQ17 | [Consulta paginada de vendas do produtor](REQ17-consulta-paginada-de-vendas-do-produtor.md) |
| REQ18 | [Check-in dos ingressos na portaria](REQ18-check-in-dos-ingressos-na-portaria.md) |
| REQ19 | [Plano de intermediação padrão da produtora](REQ19-plano-de-intermediacao-padrao-da-produtora.md) |

## Modelo

Copie o bloco abaixo para `docs/funcionalidades/REQn-titulo-em-kebab-case.md`.

````markdown
# REQn: Título da funcionalidade

> Uma frase: o que a pessoa passa a conseguir fazer.

## Para quem é e por quê

Quem usa (comprador, produtor, equipe Ntix), o problema que existia e o objetivo de negócio, em poucas linhas.

## O que muda para o cliente

- Impacto direto na rotina de quem usa.
- O que deixa de acontecer (erro, espera, trabalho manual).
- Riscos que a funcionalidade evita.

## A experiência, passo a passo

1. Onde a pessoa começa (tela e caminho, ex.: Painel > Eventos > Novo).
2. O que ela preenche ou escolhe.
3. O que ela vê quando dá certo.
4. O que ela vê quando algo é recusado, com as mensagens reais.

## Regras de negócio

| Regra | Comportamento |
|---|---|
| Ex.: e-mail único | Um segundo cadastro com o mesmo e-mail é recusado com "..." |

## Como funciona por dentro

### Sequência

```mermaid
sequenceDiagram
    autonumber
    actor P as Pessoa
    participant W as Tela (web)
    participant A as API
    participant UC as Caso de uso
    participant DB as Banco
    P->>W: ação na tela
    W->>A: POST /api/v1/...
    A->>UC: valida e executa
    UC->>DB: grava
    A-->>W: resposta
    W-->>P: resultado na tela
```

### Visão de arquitetura

```mermaid
flowchart LR
    subgraph Front["web/ (React)"]
        T[Tela]
    end
    subgraph API["src/WebApi"]
        C[Controller]
    end
    subgraph App["src/Application"]
        U[Caso de uso]
    end
    subgraph Dom["src/Domain"]
        V[Value objects e entidades]
    end
    subgraph Inf["src/Infra"]
        R[Repositório]
    end
    T --> C --> U --> V
    U --> R --> DB[(PostgreSQL)]
```

## Na implementação

| Peça | Onde |
|---|---|
| Endpoint | `METHOD /api/v1/...` em `src/WebApi/Controllers/...` |
| Caso de uso | `src/Application/UseCases/...` |
| Tela | `web/src/pages/...` |
| Testes | unitários, integrados, funcionais (`tsts/FunctionalTests/Features/...`) |

## Fora do escopo

O que esta entrega não faz e fica para depois.
````
