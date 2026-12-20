# Jornada 7: Cadastro e acesso da produtora

> A produtora se cadastra na Ntix, entra no painel com e-mail e senha e espera a aprovação da equipe para liberar as áreas de venda.

**Status: Implementada Parcialmente.** O cadastro e o login do painel funcionam com a API real. A aprovação ainda é feita à mão, direto no banco de dados, sem tela de backoffice.

## Por que é crítica

É a porta de entrada da produtora na plataforma. Sem cadastro e acesso, nenhum evento é criado e nenhuma venda acontece. Também é o ponto em que a Ntix decide quem pode vender, o que afeta a confiança de compradores e de produtoras.

## Personas que compõem a jornada

- **Produtora**: cria a conta da empresa, com o primeiro usuário, e entra no painel.
- **Plataforma**: a equipe Ntix aprova a produtora antes de ela vender. Hoje, a aprovação é feita por um processo manual no banco de dados, pelo PgAdmin.

## Domínios e subdomínios

| Domínio | Subdomínio e papel na jornada |
|---|---|
| Produtores | Cadastro da produtora e situação (em análise ou ativa) |
| Sessão de autenticação do usuário da produtora | Login, renovação e saída do painel |

## Passo a passo da experiência

1. A pessoa acessa o cadastro de produtores e informa os dados da empresa e do primeiro usuário.
2. Recebe a confirmação de que o cadastro foi feito e que está em análise.
3. Entra no painel com o e-mail e a senha. Enquanto a produtora não está aprovada, as áreas de venda, portaria, clientes, afiliados e financeiro aparecem bloqueadas, com a mensagem de que o cadastro está em análise.
4. A equipe Ntix aprova a produtora. Ao ser aprovada, as áreas se abrem.

### Mensagens

| Situação | O que a produtora vê |
|---|---|
| Cadastro em análise | "Seu cadastro está em análise. Esta área abre assim que a Ntix aprovar sua produtora." |
| Área bloqueada | Um resumo do que a área faz e o link "Ver o que falta para liberar". |

## Sequência

```mermaid
sequenceDiagram
    autonumber
    actor Produtora
    actor Equipe as Equipe Ntix
    participant Web as Cadastro e painel (web)
    participant API as API Ntix
    participant DB as Banco

    Produtora->>Web: Preenche o cadastro
    Web->>API: POST /api/v1/producers
    API->>DB: Grava a produtora como pendente
    API-->>Web: Cadastro em análise
    Produtora->>Web: Entra no painel
    Web->>API: POST /api/v1/producers/sessions
    API-->>Web: Sessão do usuário da produtora
    Equipe->>DB: Aprova a produtora (processo manual, PgAdmin)
    Produtora->>Web: Atualiza ou renova a sessão
    Web->>API: POST /api/v1/producers/sessions/refresh
    API-->>Web: Painel liberado
```

## Visão de arquitetura

```mermaid
flowchart LR
    Produtora([Produtora]) --> Cadastro[Cadastro e painel - web]
    Equipe([Equipe Ntix]) --> PgAdmin[PgAdmin - manual]
    Cadastro --> API[API Ntix]
    API --> Sessao[Sessão do usuário da produtora]
    API --> Produtores[Produtores]
    PgAdmin --> Produtores
    Produtores --> DB[(Banco)]
    Sessao --> DB
```

## Mapa de telas e endpoints

| Tela (`web/`) | Endpoint | Funcionalidade |
|---|---|---|
| Cadastro da produtora | `POST /api/v1/producers` | [REQ5](../../backlog/REQ5-autenticacao-do-usuario-do-produtor.md) |
| Login do painel | `POST /api/v1/producers/sessions` | [REQ5](../../backlog/REQ5-autenticacao-do-usuario-do-produtor.md) |
| Renovar sessão | `POST /api/v1/producers/sessions/refresh` | [REQ5](../../backlog/REQ5-autenticacao-do-usuario-do-produtor.md) |
| Sair do painel | `POST /api/v1/producers/sessions/revoke` | [REQ5](../../backlog/REQ5-autenticacao-do-usuario-do-produtor.md) |
| Painel > Aprovação (`ApprovalPage`) | Explica o que falta para liberar. A aprovação em si é um `UPDATE` na tabela de produtores, feito pelo PgAdmin (operação descrita na seção PgAdmin de [docs/README.md](../README.md)). | [REQ5](../../backlog/REQ5-autenticacao-do-usuario-do-produtor.md) |

## Regras de negócio

| Regra | Comportamento |
|---|---|
| Produtora nasce pendente | Não aprovada até a equipe Ntix mudar a situação. |
| Áreas de venda bloqueadas | Enquanto pendente, as áreas de venda, portaria, clientes, afiliados e financeiro ficam bloqueadas. Criar evento e configurar integrações continua liberado. |
| Sessão do painel | Só quem entrou com a senha da produtora usa o painel. A sessão expira e pode ser renovada. |
| Aprovação | Feita só pela equipe Ntix, hoje no banco. |

## Decisões em aberto

- **Aprovação sem backoffice**: a aprovação é manual. Até existir uma tela, depende de quem tem acesso ao PgAdmin.
- **Produtora pendente vende?** Hoje, a publicação de evento não exige aprovação (jornada 4). A regra definitiva fica para o backoffice.

## Pontos faltantes

- **Tela de backoffice** para a equipe Ntix aprovar e acompanhar produtoras.
- **Verificação de e-mail** no cadastro.
- **Recuperação e troca de senha** do usuário da produtora.
- **Login em duplo fator** (MFA) e login social.
- **Limpeza de sessões expiradas** e rotação da chave que assina as sessões.
- **Convite de outros usuários** da produtora (jornada 9).

## Histórico

Entregue pelo REQ5 (login do usuário da produtora), sobre o cadastro existente (REQ1). A aprovação manual é a solução provisória enquanto não existe o backoffice. Veja [REQ5](../../backlog/REQ5-autenticacao-do-usuario-do-produtor.md).
