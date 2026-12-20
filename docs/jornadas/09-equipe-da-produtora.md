# Jornada 9: Equipe da produtora

> O administrador da produtora convida outras pessoas para o painel, cada uma com o papel que precisa (por exemplo, quem só faz a portaria ou quem só vê as vendas).

**Status: Não implementada.** Hoje, só existe o primeiro usuário da produtora, com acesso total. A tela de equipe no painel é só demonstração.

## Por que é crítica

Uma produtora raramente opera sozinha. Sem equipe, todo mundo compartilha a mesma senha de administrador, o que impede controlar quem faz o quê e atrapalha a portaria no dia do evento. A jornada 2 (check-in) depende de perfis de equipe, por isso esta jornada é pré-requisito dela.

## Personas que compõem a jornada

- **Produtora**: o administrador convida e gerencia a equipe. Os usuários convidados são sub-personas da produtora e usam o painel com o acesso que receberem.
- **Plataforma**: não age nesta jornada hoje. Um convite depende de envio de e-mail, que ainda não existe.

## Domínios e subdomínios

| Domínio | Subdomínio e papel na jornada |
|---|---|
| Produtores | Usuários da produtora e seus perfis |
| Sessão de autenticação do usuário da produtora | Login de cada usuário convidado |

## Passo a passo da experiência (como a demonstração mostra)

1. O administrador abre **Equipe** no painel.
2. Vê a lista de pessoas com acesso à produtora.
3. Convida outra pessoa pelo e-mail. (Na demonstração, o convite é simulado; na plataforma real, ainda não existe.)
4. Escolhe o perfil da pessoa. (Hoje, só existe o perfil de administrador.)

## Sequência (prevista)

```mermaid
sequenceDiagram
    autonumber
    actor Admin as Administrador da produtora
    actor Convidado as Usuário convidado
    participant Web as Painel Equipe (web)
    participant API as API Ntix
    participant DB as Banco

    Admin->>Web: Abre Equipe
    Web-->>Admin: Lista de usuários (só demonstração)
    Admin->>Web: Convida pelo e-mail com um perfil
    Note over Web,DB: Convite, gravação do usuário e perfil e aceite do convidado (NÃO IMPLEMENTADO)
    Convidado->>Web: Aceita o convite e entra no painel (NÃO IMPLEMENTADO)
```

## Visão de arquitetura (prevista)

```mermaid
flowchart LR
    Admin([Administrador]) --> Equipe[Painel > Equipe - web]
    Equipe -.-> API[API Ntix]
    API -.-> Convites[Convites e perfis - não existe]
    Convites -.-> DB[(Banco)]
```

## Mapa de telas e endpoints

| Tela (`web/`) | Endpoint | Situação |
|---|---|---|
| Painel > Equipe (`TeamPage`) | Nenhum | Só demonstração |

## Regras de negócio

Ainda não há regras implementadas. O requisito que trouxer esta jornada deve definir, no mínimo, quem convida, quais perfis existem e o que cada perfil pode fazer.

## Pontos faltantes

- **Convite** de outros usuários da produtora, com envio por e-mail.
- **Perfis e permissões** além do administrador (por exemplo, portaria, vendas e financeiro).
- **Tela real** da equipe, substituindo a demonstração.
- **Remoção e troca de perfil** de um usuário.
- **Verificação de e-mail** e recuperação de senha de cada usuário (depende da jornada 7).

Perguntas em aberto para o negócio: quais perfis a produtora precisa e o que cada um pode ver e fazer.

## Histórico

O primeiro usuário da produtora, com perfil de administrador, é entregue pelo REQ5 (jornada 7). Convites e perfis ainda não têm requisito aprovado. Veja [REQ5](../../backlog/REQ5-autenticacao-do-usuario-do-produtor.md).
