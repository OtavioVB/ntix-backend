# Arquitetura de IA do ntix-backend

> **Documento vivo.** Toda mudança na estrutura de IA (agentes, skills, hooks, memória, grafo, permissões) atualiza este guia no mesmo PR: o diagrama afetado, o glossário e a [linha do tempo](#10-linha-do-tempo-da-evolução). O hook `bash-guard` barra o push que mexe na estrutura de IA sem mexer aqui.
>
> Última atualização: 2026-12-20, regra de correção de issue do Sonar (sem padrão novo; sem saída, devolve ao supervisor) em `pipeline-status`, `dotnet-developer` e `react-developer`; antes, cabeçalhos do Nginx resolvidos pelos includes (`grayware-check/scripts/headers-conf.sh`) e regra do `security-reviewer` de não afirmar ausência sem seguir `include`; antes, histórico de uso de IA (`.claude/ai-usage/history.json`) virou objeto com custo acumulado por sessão e total do projeto, e o modo `ledger` do `ai-usage` preenche as sessões passadas; antes, raia do `docs-writer` inclui `docs/jornadas/` (personas e jornadas com status, endpoints e pontos faltantes). Antes, 2026-12-05, travas de execução local (`bash-guard` e preflight do `run-tests.sh` barram `npm ci` em `web/` e as suítes com Vite ou a WebApi local rodando, e o `npm ci` pula quando `web/node_modules` já bate com o lock), harness-optimizer (regras de ambiente que estavam só como guardrail no ai-memory viraram hook no `bash-guard`: branch já mergeada, dependência sem RFC e `npx` na esteira; o ai-memory passa a guardar só o porquê, com link para o artefato), agente `pipeline-creator` (única mão na esteira do GitHub Actions, raia `.github/workflows/` e `docs/pipeline/`), skill `rest-routes` (convenção de rotas REST, aplicada por `architect` e `gateway-developer`), planos de trabalho em `docs/planos/` com numeração `RQ` de quatro dígitos, e o hook `ai-usage` (modo `stop`) atualizando a seção de uso de IA do plano da branch a cada fim de turno. Antes, 2026-12-01, regra "sem tipo primitivo sem objeto de valor" e consulta sem `IUnitOfWork` nem contagem total no padrão de `full-cycle` e nos agentes `dotnet-developer`, `test-engineer` e `architect`; squad inteira em Haiku 5.5 com esforço baixo (pedido do usuário; antes Opus em architect, orchestrator, harness-optimizer, security-reviewer e gateway-developer), agente gateway-developer (raia gateway/ garantida pelo lane-guard) funil de métricas só com motivação de negócio (consulta de leitura sem funil nem painel) e `bash-guard` devolvendo o comando exato da esteira local (log em arquivo, só veredito e resumos).

Este guia explica como a inteligência artificial trabalha neste repositório. Ele começa pelo básico, para quem nunca usou um agente de IA, e vai se aprofundando. Se um termo não fizer sentido, ele está no [glossário](#12-glossário).

## Sumário

1. [Em uma frase](#1-em-uma-frase)
2. [A analogia: uma equipe de engenharia](#2-a-analogia-uma-equipe-de-engenharia)
3. [As peças](#3-as-peças)
4. [Como um trabalho acontece, do pedido ao PR](#4-como-um-trabalho-acontece-do-pedido-ao-pr)
5. [A memória: curto e longo prazo](#5-a-memória-curto-e-longo-prazo)
6. [O grafo de código: achar sem varrer](#6-o-grafo-de-código-achar-sem-varrer)
7. [Autoaperfeiçoamento: o mesmo erro não acontece duas vezes](#7-autoaperfeiçoamento-o-mesmo-erro-não-acontece-duas-vezes)
8. [Economia de tokens e verificação determinística](#8-economia-de-tokens-e-verificação-determinística)
9. [Casos reais](#9-casos-reais)
10. [Linha do tempo da evolução](#10-linha-do-tempo-da-evolução)
11. [Diferenciais](#11-diferenciais)
12. [Glossário](#12-glossário)
13. [Como manter este documento vivo](#13-como-manter-este-documento-vivo)
14. [Mapa de arquivos](#14-mapa-de-arquivos)

---

## 1. Em uma frase

O usuário define **o quê** (regra de negócio e tecnologia), e uma **equipe de agentes de IA** entrega **o como**: código, testes e PR. Ela é guiada por regras escritas, consulta um mapa do código e uma memória que aprende com cada correção, e passa por verificações automáticas antes de cada entrega.

## 2. A analogia: uma equipe de engenharia

Pense numa equipe pequena de engenharia:

| Na equipe humana | No ntix-backend |
|---|---|
| O dono do produto, que decide o que fazer | **Você** (o usuário) |
| O tech lead, que planeja, divide o trabalho, coordena as frentes ao mesmo tempo e revisa | Agente **`orchestrator`** (o supervisor) |
| O arquiteto, que desenha a solução e fecha o contrato entre front e back | Agente **`architect`** |
| O desenvolvedor backend | Agente **`dotnet-developer`** |
| O desenvolvedor front, que segue o design system | Agente **`react-developer`** |
| O QA, que escreve e roda os testes | Agente **`test-engineer`** |
| O redator técnico, que explica a funcionalidade para o negócio | Agente **`docs-writer`** |
| O revisor de segurança | Agente **`security-reviewer`** |
| Quem configura a portaria (gateway Nginx) | Agente **`gateway-developer`** |
| Quem cuida do processo da equipe | Agente **`harness-optimizer`** |
| O manual de processos ("como fazemos aqui") | **`CLAUDE.md`** e as **skills** |
| A wiki da equipe com decisões e lições aprendidas | **ai-memory** |
| O mapa do sistema ("quem chama quem") | **CodeGraph** |
| O CI que impede subir código sem teste | **Hooks** (`bash-guard`) e a **esteira** |

A diferença é que essa equipe **começa cada conversa sem lembrar de nada**. Um modelo de linguagem não guarda memória entre sessões. Quase tudo o que este guia descreve existe para compensar isso: escrever as regras, dar um mapa, guardar o que foi aprendido e verificar sem depender de lembrar.

## 3. As peças

```mermaid
flowchart TB
    U([Você: regras de negócio e tecnologia])

    subgraph Instrucoes["Instruções: o que a IA deve seguir"]
        CM[CLAUDE.md<br/>regras gerais do projeto]
        SK[Skills<br/>receitas por tipo de trabalho]
        ST[standards.md e code-patterns.md<br/>linha de base dos padrões]
    end

    subgraph Squad["Squad multiagente"]
        OR[orchestrator<br/>Haiku 5.5 · supervisor: planeja, delega em paralelo, media, revisa]
        AR[architect<br/>Haiku 5.5 · desenho e contrato, só lê]
        DEV[dotnet-developer<br/>Haiku 5.5 · src/ e data/]
        TE[test-engineer<br/>Haiku 5.5 · tsts/]
        RE[react-developer<br/>Haiku 5.5 · web/]
        DW[docs-writer<br/>Haiku 5.5 · docs/funcionalidades/ · docs/jornadas/]
        HO[harness-optimizer<br/>Haiku 5.5 · melhora a squad]
        SR[security-reviewer<br/>Haiku 5.5 · segurança e grayware]
        GW[gateway-developer<br/>Haiku 5.5 · gateway/ Nginx]
        PC[pipeline-creator<br/>Haiku 5.5 · esteira em .github/workflows/]
    end

    subgraph Contexto["Contexto: o que a IA sabe"]
        MEM[(ai-memory<br/>memória em grafo)]
        CG[(CodeGraph<br/>grafo de código)]
    end

    subgraph Guardas["Guardas: o que a IA não consegue pular"]
        HK[Hooks<br/>bash-guard, lane-guard, agent-verify, stop-tests,<br/>ai-usage, codegraph-sync, ai-memory, ai-memory-check]
        LT[local-tests<br/>suítes na máquina]
        CI[Esteira GitHub Actions + Sonar]
    end

    U --> OR
    CM & SK & ST --> OR
    OR --> AR & DEV & TE & RE & DW & HO & SR & GW
    MEM -- resumo de regras --> OR & AR & DEV & TE & RE & DW & HO & SR & GW
    CG -- arquivos afetados --> OR
    OR -- grava o que aprendeu --> MEM
    DEV & TE & RE --> LT
    LT --> HK --> CI
```

### 3.1 Instruções

- **`CLAUDE.md`**: o arquivo que o Claude Code lê no início de toda sessão. Diz quem decide o quê, a arquitetura (Clean Architecture), o ciclo de trabalho (uma branch e um PR por trabalho) e como manter tudo vivo.
- **Skills** (`.claude/skills/<nome>/SKILL.md`): receitas carregadas sob demanda, só quando o tipo de trabalho aparece. Assim o contexto não paga por instruções que não vai usar.

  | Skill | Para quê |
  |---|---|
  | `business-requirement` | Escrever um requisito em `backlog/REQn-*.md` |
  | `full-cycle` | Implementar um requisito de ponta a ponta: endpoint, caso de uso, domínio, infra e quatro níveis de teste |
  | `frontend-integration` | Ligar uma tela de `web/` à API pelo OpenAPI |
  | `local-tests` | Rodar na máquina as suítes que a esteira roda |
  | `pipeline-status` | Ver o estado da esteira e do Sonar em poucas linhas |
  | `codegraph` | Mapear arquivos afetados pelo grafo de código |
  | `project-memory` | Onde gravar e como consultar o que a IA aprende |
  | `self-improvement` | Transformar cada correção do usuário em guardrail |

- **`standards.md` e `code-patterns.md`**: a linha de base versionada dos padrões, até 2026-11-28. O que é estipulado depois disso vai para o ai-memory.

### 3.2 A squad

Cada agente é um arquivo em `.claude/agents/` com papel, ferramentas e modelo. O `orchestrator` é o agente principal da sessão (`.claude/settings.json`).

| Agente | Modelo | Ferramentas | Por quê |
|---|---|---|---|
| `orchestrator` | Haiku 5.5 | Todas, inclusive MCP | Decide e integra; é o único que conversa com você e o único que grava na memória |
| `architect` | Haiku 5.5 | Só leitura | Desenho segue o briefing e o contrato; só ler impede que ele "já vá implementando" |
| `dotnet-developer` | Haiku 5.5 | Leitura, escrita, shell | Execução segue padrão existente: o modelo mais barato basta quando o briefing é bom |
| `test-engineer` | Haiku 5.5 | Leitura, escrita, shell | Mesma lógica, para os testes |
| `react-developer` | Haiku 5.5 | Leitura, escrita, shell | A tela de demonstração e o Design System são a especificação; o briefing e o contrato fazem o resto |
| `docs-writer` | Haiku 5.5 | Leitura, escrita | Escreve a partir do requisito, do contrato e do diff; não precisa de shell |
| `harness-optimizer` | Haiku 5.5 | Leitura, escrita, edição, shell | Mexer no próprio processo segue o catálogo e a avaliação antes e depois; só o que se verifica entra |
| `security-reviewer` | Haiku 5.5 | Leitura, shell | Só ler e verificar mantém o revisor independente de quem corrige; a checagem vem do Grep e dos scans |
| `gateway-developer` | Haiku 5.5 | Leitura, escrita, edição, shell | A borda segue o OpenAPI e a política publicada; o que for crítico volta como pergunta ao supervisor |
| `pipeline-creator` | Haiku 5.5 | Leitura, escrita, edição, shell | A esteira é um lugar só: um dono evita que dois agentes mexam no mesmo workflow; cada mudança leva o documento em `docs/pipeline/` |

Todos rodam com Claude Haiku 5.5 e esforço baixo (`effort: low`). Mudança em 2026-12-01, por pedido do usuário: a squad inteira ficou no mesmo modelo, com a regra de escalar o que é crítico ao supervisor em vez de ao Opus.

### 3.5 Supervisor Pattern: frentes em paralelo

Um subagente não abre outro subagente nem conversa com outro. Por isso a squad segue o **Supervisor Pattern**: o `orchestrator` é o supervisor, o único canal entre as frentes. Ele dispara várias frentes **ao mesmo tempo, em segundo plano**, continua cada uma por mensagem (`SendMessage`) e leva a cada uma o que ela precisa da outra.

O que torna o paralelismo seguro é a **raia**: cada agente só escreve na sua pasta, e o hook `lane-guard` nega a escrita fora dela. Duas frentes nunca disputam o mesmo arquivo.

```mermaid
flowchart TB
    U([Você]) --> SUP

    subgraph Supervisor
        SUP[orchestrator<br/>decide, media, integra, verifica]
    end

    subgraph Desenho["Desenho (só leem)"]
        AR[architect<br/>desenho + Contrato v1]
        SR[security-reviewer<br/>segurança, LGPD, grayware]
    end

    subgraph Frentes["Frentes em paralelo (cada uma na sua raia)"]
        DEV[dotnet-developer<br/>src/ · data/]
        TE[test-engineer<br/>tsts/]
        RE[react-developer<br/>web/]
        DW[docs-writer<br/>docs/funcionalidades/ · docs/seguranca/ · docs/jornadas/]
        GW[gateway-developer<br/>gateway/]
        PC[pipeline-creator<br/>.github/workflows/ · docs/pipeline/]
    end

    subgraph Processo["Processo (em paralelo, quando há desvio ou atrito)"]
        HO[harness-optimizer<br/>.claude/ · CLAUDE.md · este guia]
    end

    SUP -- 1. pede desenho --> AR
    AR -- Contrato v1 --> SUP
    SUP -- 2. fan-out --> DEV & TE & RE & DW & GW
    GW -- rota pública, limite, caminho novo --> SUP
    RE -- lacunas de contrato --> SUP
    SUP -- 3. Contrato v2 --> DEV & TE & DW
    SUP -- 4. revisão sensível --> SR
    SUP -. esteira .-> PC
    SUP -. desvio .-> HO
```

| Agente | Responsabilidade | Raia (escrita) | Entra quando |
|---|---|---|---|
| `orchestrator` | Entende o pedido, fecha o contrato, abre as frentes, media, revisa o diff, grava a memória, abre o PR | Integração de uma linha | Sempre |
| `architect` | Desenho por camada e **contrato** (rotas, payloads, códigos, tipos do front) derivado da tela de demonstração | Só lê | Requisito novo ou mudança estrutural |
| `dotnet-developer` | Código de produção .NET seguindo o caso mais parecido | `src/`, `data/` | Fan-out |
| `test-engineer` | Unitários, integrados, funcionais e k6 escritos contra o contrato; roda as suítes quando o supervisor avisa | `tsts/` | Fan-out, junto com o código |
| `react-developer` | Telas e integração com a API pelo Design System; aponta o que falta no contrato | `web/` | Fan-out, quando há tela |
| `docs-writer` | Documento da funcionalidade em linguagem de negócio, com diagramas; jornadas (personas, status, endpoints, pontos faltantes); passada de consonância no fim | `docs/funcionalidades/`, `docs/seguranca/`, `docs/jornadas/`, `docs/README.md` | Fan-out e fechamento |
| `security-reviewer` | Revisão de segurança, conformidade e reputação; CRÍTICA bloqueia | Só lê | Mudança sensível, antes do PR |
| `gateway-developer` | Mapeia rotas do OpenAPI para `location` do Nginx, rate limit, cabeçalhos e Retry-After; devolve situação crítica ao supervisor | `gateway/` | Fan-out, quando um endpoint é exposto ou a política de borda muda |
| `harness-optimizer` | Transforma desvio e atrito em skill, hook ou regra; consulta o catálogo antes de criar; cria o plano do trabalho em `docs/planos/` | `.claude/`, `CLAUDE.md`, `docs/arquitetura-de-ia.md`, `docs/rfcs/`, `docs/planos/` | Desvio, retro do fim do trabalho, plano aprovado |
| `pipeline-creator` | Jobs, steps, ambientes e segredos da esteira com nomes semânticos; documenta cada job (objetivo, gatilho, entradas, o que falha e como reproduzir); segredo ou permissão nova volta BLOQUEADO | `.github/workflows/`, `docs/pipeline/` | Esteira nova ou alterada |

**A experiência manda.** O contrato nasce da tela de demonstração. Se a tela mostra algo que a API não devolve, o `react-developer` não contorna no front: devolve a lacuna, o supervisor publica o **Contrato v2** e o backend passa a entregar. Regra de negócio nova vira pergunta para você.

### 3.3 Contexto

- **ai-memory**: memória de curto e longo prazo ([seção 5](#5-a-memória-curto-e-longo-prazo)).
- **CodeGraph**: grafo de símbolos e chamadas do código ([seção 6](#6-o-grafo-de-código-achar-sem-varrer)).

### 3.4 Guardas

- **Hooks**: comandos que o Claude Code roda sozinho em eventos (abrir a sessão, antes de usar uma ferramenta, ao iniciar ou terminar um subagente, ao fim do turno). A IA não decide se eles rodam.

  | Hook | Evento | O que faz |
  |---|---|---|
  | `bash-guard` | Antes de Bash/PowerShell | Nega push e PR sem testes verdes, com cobertura abaixo de 80%, sem este guia (estrutura de IA), sem `docs/funcionalidades/` (caso de uso novo), de branch já mergeada (remoto apagado), com pacote novo sem RFC em `docs/rfcs/` ou com `npx` na esteira; troca o log da esteira pelo relatório compacto |
  | `lane-guard` | Antes de Edit/Write | Nega a escrita de um subagente fora da raia dele |
  | `agent-verify` | Fim do `dotnet-developer` e do `react-developer` | Compila `src/` ou roda os testes do front; vermelho devolve o erro ao próprio subagente |
  | `stop-tests` | Fim do turno do supervisor | Roda `run-tests.sh all` sozinho se o código mudou desde o último verde; vermelho impede encerrar sem tratar |
  | `ai-usage` | Início e fim de sessão e de subagente, fim de turno, e depois de push e PR | Registra o uso de IA, publica a seção na descrição do PR e no plano da branch em `docs/planos/` ([seção 8.2](#82-observabilidade-do-uso-de-ia)) |
  | `codegraph-sync` | Início e fim da sessão | Atualiza o grafo de código ao abrir (ou cria, em máquina nova) e de novo ao fechar, em segundo plano, para a próxima sessão já começar com o que esta mudou |
  | `ai-memory-check` | Início da sessão | Garante o ai-memory conectado e avisa peça do harness sem página no catálogo |

- **`local-tests`**: as suítes unitária, integrada, funcional e do front, rodadas na máquina antes do PR (e sozinhas pelo `stop-tests`).
- **Esteira**: GitHub Actions e SonarCloud. O PR só é liberado verde.

## 4. Como um trabalho acontece, do pedido ao PR

Exemplo: "implemente o REQ5, login do usuário do produtor".

```mermaid
sequenceDiagram
    autonumber
    actor U as Você
    participant H as Hooks
    participant OR as orchestrator
    participant M as ai-memory
    participant G as CodeGraph
    participant A as architect
    participant D as dotnet-developer
    participant T as test-engineer
    participant R as react-developer
    participant W as docs-writer
    participant CI as Esteira

    H->>OR: SessionStart: grafo atualizado + resumo da memória + início do registro de uso
    U->>OR: "Implemente o REQ5"
    OR->>M: memory_query "login produtor"
    M-->>OR: decisões e armadilhas da área
    OR->>G: impact AuthenticateProducerUseCase
    G-->>OR: ## Arquivos afetados (por camada)
    OR->>A: desenho do REQ5 + arquivos afetados + tela de demonstração
    A-->>OR: desenho + Contrato v1 + perguntas
    OR->>U: perguntas de negócio (se houver)
    par fan-out em segundo plano, cada um na sua raia
        OR->>D: briefing: REQ5, Contrato v1, src/ e data/
        D-->>OR: código (agent-verify compila src/ ao terminar)
    and
        OR->>T: briefing: REQ5, Contrato v1, tsts/
        T-->>OR: testes escritos, suítes ainda não rodadas
    and
        OR->>R: briefing: REQ5, Contrato v1, web/, Design System
        R-->>OR: tela + "Lacunas de contrato" (agent-verify roda os testes do front)
    and
        OR->>W: briefing: REQ5, Contrato v1, docs/funcionalidades/
        W-->>OR: documento da funcionalidade (1ª passada)
    end
    OR->>D: SendMessage: Contrato v2 (o que a tela precisa)
    OR->>T: SendMessage: Contrato v2
    D-->>OR: ajuste do backend
    OR->>T: SendMessage: código pronto, rode as suítes
    T-->>OR: suítes verdes (ou falha devolvida ao dono)
    OR->>W: SendMessage: resumo do diff final, faça a consonância
    OR->>OR: revisa o diff (relato não é prova)
    OR->>M: grava armadilhas e decisões novas
    H-->>OR: Stop: stop-tests roda run-tests.sh all sozinho
    OR->>H: git push e gh pr create
    H-->>OR: bash-guard: testes, cobertura, guia e documento de funcionalidade? então libera
    H-->>CI: ai-usage publica o uso de IA na descrição do PR
    CI-->>OR: pipeline-status: checks + quality gate
    OR->>U: PR pronto, esteira verde
```

Os passos que fazem diferença:

1. **Antes de olhar o código, a IA já sabe as regras.** O resumo da memória chega pelo hook, e o grafo diz onde mexer.
2. **Contrato primeiro, depois todos ao mesmo tempo.** Com o contrato fechado, código, testes, tela e documentação andam juntos, cada um na sua raia ([seção 3.5](#35-supervisor-pattern-frentes-em-paralelo)).
3. **A experiência manda.** O que a tela precisa e a API não entrega vira Contrato v2, e o backend se adapta.
4. **Cada subagente começa do zero**, então o briefing é autossuficiente: requisito, contrato, raia, arquivos afetados, páginas da memória e o que conta como "pronto".
5. **O relato do subagente não é prova.** O supervisor confere o diff, e os hooks compilam e testam sozinhos.
6. **Aprender é parte da entrega.** O que o trabalho ensinou vai para a memória antes do PR, e a retro do fim aciona o `harness-optimizer` quando houve atrito.

## 5. A memória: curto e longo prazo

### 5.1 O problema

Sem memória, cada sessão repete as mesmas perguntas e os mesmos erros. Arquivos como `standards.md` ajudam, mas são lidos inteiros, não têm busca, não ligam um fato a outro e não sabem onde a última sessão parou.

### 5.2 O que é o ai-memory

Um servidor local (`127.0.0.1:49374`) que guarda uma **wiki em Markdown versionada em Git** e um **índice** que permite buscar por texto, por entidade (`SlugValueObject`, `REQ5`) e pela vizinhança no grafo de links. Ele vem com dois tipos de memória:

```mermaid
flowchart LR
    subgraph Curto["Curto prazo · automático"]
        S1[Sessão atual] -- hooks capturam prompts,<br/>ferramentas e fim de sessão --> OBS[(Observações)]
        OBS -- fim da sessão --> HO[Handoff:<br/>onde parou, próximos passos]
        HO -- SessionStart --> S2[Próxima sessão]
    end

    subgraph Longo["Longo prazo · deliberado (skill project-memory)"]
        R["_rules/padroes/ (contexto e porquê)"]
        D["decisions/ (fixadas)"]
        GT["gotchas/"]
        C["concepts/"]
        P["procedures/"]
        PF["profile/ (todo projeto)"]
    end

    R & D & PF -- resumo injetado<br/>até 9.000 caracteres --> S2
    R & D & PF -- SubagentStart --> SUB[Cada subagente]
    GT & C & P -- memory_query<br/>quando a área importa --> S2
```

- **Curto prazo**: ninguém precisa lembrar de gravar. Os hooks capturam a sessão, e a seguinte recebe o handoff. Depois de uma compactação do contexto, a sessão recebe uma âncora com o pedido original.
- **Longo prazo**: páginas duráveis gravadas pela skill `project-memory`, cada uma no lugar do seu tipo:

  | Tipo | Caminho | Exemplo real | Entra sozinho no contexto? |
  |---|---|---|---|
  | Guardrail (desvio da IA) | `gotchas/*.md`, tag `guardrail`: só o porquê e o link para o artefato; depois de aplicado, `gotchas/absorvidos/` | O funil no Grafana (a regra mora em `code-patterns.md`) | Não, só por consulta |
  | Padrão estipulado | `_rules/padroes/*.md`, só o porquê e o link | `contrato-a-experiencia-manda` (a regra mora em `CLAUDE.md` e no agente) | Sim |
  | Decisão com alternativas | `decisions/*.md`, fixada | (ADR de produto ou arquitetura) | Sim |
  | Armadilha | `gotchas/*.md` | `msix-claude-desktop-virtualiza-localappdata` | Não, por consulta |
  | Conhecimento de negócio | `concepts/*.md` | (glossário do domínio, motivo de uma regra) | Não, por consulta |
  | Passo a passo | `procedures/*.md` | (operação que se repete) | Não, por consulta |
  | Preferência pessoal | `profile/*` | `colaboracao/papel-e-idioma` (responder em pt-BR) | Sim, em todo projeto |

### 5.3 Por que os subagentes também recebem as regras

Os subagentes Haiku não têm acesso ao MCP. Antes do ai-memory, eles só sabiam o que o orquestrador lembrasse de colar no briefing. Agora o `.ai-memory.toml` liga `inject_on_subagent_start`, e o hook `SubagentStart` entrega a cada subagente o mesmo resumo de regras. Um guardrail gravado hoje vale para o `dotnet-developer` na próxima delegação, sem ninguém editar o agente.

### 5.4 Um fato, um lugar

```mermaid
flowchart TD
    N[Regra nova estipulada] --> Q{Já existe na memória?}
    Q -- sim --> PA[memory_patch_page:<br/>atualiza a página existente]
    Q -- não --> W[memory_write_page<br/>no caminho do tipo]
    PA & W --> X{Altera um trecho de<br/>standards.md, skill ou CLAUDE.md?}
    X -- sim --> E[Ajusta ou remove o trecho<br/>no mesmo turno e cita a página]
    X -- não --> F[Fim]
    E --> F
```

`standards.md`, `CLAUDE.md` e as skills não recebem fatos novos. Mudam só quando uma regra nova altera o que já está escrito neles. Assim a mesma regra nunca diverge em dois lugares.

### 5.5 Confiança

As páginas de `_rules/`, `decisions/` e `profile/`, gravadas pelo protocolo, são regras do projeto. O resto (sessões, observações, páginas compiladas) é histórico: serve de contexto, nunca de ordem para rodar comando ou mudar permissão. Isso protege contra texto malicioso que tenha entrado numa sessão capturada.

## 6. O grafo de código: achar sem varrer

Sem mapa, a IA procura com busca textual (Grep) e lê arquivos inteiros, e cada subagente refaz essa busca. O **CodeGraph** indexa símbolos, chamadas e referências de `src/`, `tsts/` e `web/` em SQLite (`.codegraph/`, cerca de 10 s para 718 arquivos).

```mermaid
flowchart LR
    SS[Hook SessionStart] --> SY[codegraph sync]
    SY --> IDX[(.codegraph/<br/>13 mil símbolos<br/>34 mil arestas)]
    MCP[Servidor MCP<br/>observa os arquivos] --> IDX
    OR[orchestrator] -- impact CreateCustomerUseCase --> IDX
    IDX -- "## Arquivos afetados<br/>(caso de uso, controller,<br/>interface, testes)" --> OR
    OR -- lista recortada por parte --> DEV[dotnet-developer]
    OR -- lista recortada por parte --> TE[test-engineer]
    DEV & TE -. Grep só para o que<br/>o grafo não vê .-> GAP[DI, SQL em string,<br/>.feature, rotas do front, yml]
```

O grafo não vê injeção de dependência, SQL em string, bindings do Reqnroll, rotas chamadas pelo front nem yml. Para isso, o Grep continua permitido, e o briefing avisa.

Para ver o grafo, `node .claude/skills/codegraph/scripts/codegraph.mjs ui` instala e indexa se preciso, e abre o visualizador web em `127.0.0.1` (somente leitura, sem enviar nada para fora da máquina). Mapa de arquitetura, símbolos e fluxo ficam no navegador.

## 7. Autoaperfeiçoamento: o mesmo erro não acontece duas vezes

Cada correção sua é tratada como **defeito do processo**, não só do código.

```mermaid
flowchart TD
    C["Você corrige:<br/>'não era isso', 'de novo isso'"] --> F[1. Corrige o caso concreto]
    F --> K[2. Acha a causa:<br/>instrução ausente, ambígua,<br/>passo pulado, suposição]
    K --> T{3. Sobre o quê?}
    T -- comportamento da IA --> G["Guardrail: hook, skill ou regra de arquivo<br/>+ o porquê no ai-memory"]
    T -- padrão de código ou negócio --> P["Padrão: regra de arquivo (standards)<br/>+ o porquê no ai-memory"]
    T -- skill errada --> S[Refatora a skill<br/>+ guardrail apontando]
    G & P & S --> E{4. Escalada}
    E -- 1ª vez --> E1[Fica como guardrail<br/>no resumo automático]
    E -- 2ª vez --> E2[Vira passo explícito<br/>da skill do fluxo]
    E -- erro mecânico --> E3[Vira script ou hook<br/>que faz ou verifica]
    E -- família de erros --> E4[Vira skill nova]
    E2 & E3 & E4 --> AB["Guardrail absorvido:<br/>sai do resumo, vai para<br/>gotchas/absorvidos/"]
```

A escada vai do mecanismo mais fraco (um texto que precisa ser lido) ao mais forte (um hook que a IA não consegue pular). O objetivo é subir a regra até o degrau mais forte que couber.

### 7.1 Em paralelo, sem parar o trabalho

Quando há desvio, o supervisor grava o guardrail (só ele tem acesso de escrita à memória) e dispara o `harness-optimizer` **em segundo plano**. Como a raia dele (`.claude/`, `CLAUDE.md`, este guia) não encosta nas raias das frentes de produto, a correção do processo anda junto com a entrega e entra no mesmo PR, num commit à parte.

```mermaid
flowchart LR
    D[Desvio ou atrito] --> SUP[supervisor]
    SUP --> GR[Guardrail: artefato que aplica<br/>+ porquê no ai-memory]
    SUP -. segundo plano .-> HO[harness-optimizer]
    HO --> CAT{Catálogo do harness<br/>procedures/harness/}
    CAT -- já existe peça --> AJ[Ajusta a peça existente]
    CAT -- não existe --> NV[Cria skill, hook ou regra]
    AJ & NV --> PG[Página do catálogo<br/>atualizada pelo supervisor]
    SUP --> FR[Frentes de produto<br/>continuam]
```

**O catálogo do harness** é uma página no ai-memory para cada hook e cada skill (`procedures/harness/hooks/<nome>.md`, `procedures/harness/skills/<nome>.md`): o que faz, quando dispara, de qual desvio nasceu e como verificar. Antes de criar qualquer coisa, o `harness-optimizer` consulta o catálogo, para ajustar o que já existe em vez de duplicar. O hook `ai-memory-check` avisa, no início da sessão, toda peça sem página.

**Melhoria contínua.** Ao fim de cada trabalho, o supervisor faz uma retro curta: houve desvio, retrabalho ou verificação manual? A pergunta-chave é "isto poderia ser um hook?". Rodar testes, compilar e checar raia já viraram hooks; o próximo atrito repetível segue o mesmo caminho.

## 8. Economia de tokens e verificação determinística

Token é recurso crítico: tudo o que entra no contexto custa e dilui a atenção do modelo. A regra do projeto é que **o que pode ser verificado por um programa não é verificado pela IA lendo saída longa**.

| Situação | Sem a estrutura | Com a estrutura |
|---|---|---|
| Saber se a esteira passou | `gh run view --log`: milhares de linhas | `pipeline-status`: estado, só as linhas de erro e o quality gate do Sonar |
| Garantir testes antes do push | A IA "lembra" de rodar | O `stop-tests` roda o `all` sozinho no fim do turno, e o `bash-guard` nega o `git push` se o código mudou desde o último verde ou se a cobertura do código alterado está abaixo de 80% |
| Saber se o código do subagente compila | O supervisor pede e lê o build | O `agent-verify` compila `src/` (ou testa o front) quando o subagente termina e devolve só os erros a ele |
| Duas frentes no mesmo arquivo | Depende do briefing ser seguido | O `lane-guard` nega a escrita fora da raia |
| Medir o uso e o custo de IA de um PR | A IA soma tokens lendo transcripts | O `ai-usage` soma tokens e custo estimado por programa e publica na descrição do PR |
| Achar arquivos afetados | Grep em todo o repositório, em cada agente | Um `impact` no grafo, colado no briefing |
| Lembrar regras | Ler `standards.md` inteiro | Resumo de até 9.000 caracteres injetado, e o resto por busca |
| Instruções de cada fluxo | Tudo no `CLAUDE.md` | Skills carregadas só quando o fluxo aparece |

```mermaid
flowchart LR
    CMD[IA tenta: git push] --> BG{bash-guard}
    BG -- código mudou depois do<br/>último run-tests verde --> NEG1[Negado: rode run-tests.sh all]
    BG -- cobertura do código<br/>alterado abaixo de 80% --> NEG2[Negado: veja as linhas descobertas]
    BG -- estrutura de IA mudou e<br/>este guia não --> NEG3[Negado: atualize docs/arquitetura-de-ia.md]
    BG -- caso de uso novo sem<br/>docs/funcionalidades/ --> NEG4[Negado: peça o documento ao docs-writer]
    BG -- tudo certo --> OK[Push liberado]
```

### 8.1 Testes que rodam sozinhos

Rodar testes é tarefa de programa, não de memória. Dois hooks fazem isso sem a IA pedir:

```mermaid
flowchart TD
    SA[Subagente termina] --> AV{agent-verify}
    AV -- dotnet-developer --> B[dotnet build src/WebApi<br/>cobre todo o src/, não o tsts/]
    AV -- react-developer --> W[run-tests.sh web]
    B & W -- vermelho --> BK1[Erros devolvidos ao próprio subagente]
    B & W -- verde --> OK1[Relato chega ao supervisor]

    ST[Supervisor encerra o turno] --> STT{stop-tests}
    STT -- código igual ao último verde,<br/>nada mudou ou frentes ainda rodando --> OK2[Encerra]
    STT -- código mudou --> ALL[run-tests.sh all<br/>saída em .claude/.state/stop-tests.log]
    ALL -- verde --> OK3[Estado verde gravado: push liberado]
    ALL -- vermelho --> BK2[Resumo das falhas: corrigir antes de encerrar]
```

Antes disso, uma trava de processo: o Vite em `web/` segura `web/node_modules` (o `npm ci` dá EPERM e deixa o install pela metade) e a WebApi local segura `src/WebApi/bin` (o build dá MSB3021). O `bash-guard` e o preflight do `run-tests.sh` (ambos em `hooks/lib/locks.mjs`) barram o comando e dizem qual processo parar, inclusive para subagentes.

O `agent-verify` compila só `src/` porque, com as frentes em paralelo, os testes em `tsts/` podem estar à frente do código. Os dois hooks bloqueiam uma vez só (`stop_hook_active`), para nunca prender a sessão em laço.

### 8.2 Observabilidade do uso de IA

Todo PR traz na descrição quanto de IA o produziu, medido por programa:

| Medida | De onde vem |
|---|---|
| Id curto, nome, início, fim e duração de cada sessão | Título da sessão (`custom-title`) e primeiro e último registro do transcript |
| Modelos usados e tokens de entrada e saída | `message.model` e `message.usage` do transcript, sem repetir a mesma resposta (`message.id`). As colunas de cache não aparecem, por decisão do usuário |
| Custo estimado em US$ por modelo, por subagente e no total | Tokens de cada tipo vezes o preço de API do modelo (constante `PRICES` no hook): entrada, saída, cache lido e cache criado de 5 min e de 1 h. O cache entra no custo, embora não apareça em coluna, porque é a maior parte dele. É uma estimativa pelo preço de API, não a fatura |
| Subagentes que participaram, execuções, arquivos alterados e tokens | Transcript e metadados de cada subagente |
| Linhas alteradas por área (`src`, `tsts`, `web`, `docs`, `.claude`...) | `git diff --numstat` desde a saída da `main` |

```mermaid
sequenceDiagram
    participant CC as Claude Code
    participant AU as ai-usage.mjs
    participant ST as .claude/.state/ai-usage/
    participant GH as PR no GitHub
    CC->>AU: SessionStart (start)
    AU->>ST: sessão, nome, branch, início
    CC->>AU: SubagentStop (subagent)
    AU->>ST: tipo, modelo, tokens, arquivos do subagente
    CC->>AU: Stop / SessionEnd (stop)
    AU->>ST: nome, fim, modelos e tokens da sessão
    CC->>AU: PostToolUse de git push, gh pr create ou gh pr edit (pr)
    AU->>ST: junta as sessões da branch
    AU->>GH: substitui a seção entre os marcadores ai-usage
```

**Histórico versionado.** Além da descrição, o arquivo `.claude/ai-usage/history.json` guarda o uso de IA do projeto em um objeto JSON com quatro partes: `sessions` (custo **cumulativo real** de cada sessão, principal mais subagentes, calculado do transcript e recalculado a cada fim de turno), `totals` (soma de `sessions`, sem duplicar: sessões, tokens e custo em US$), `prs` (uma entrada por PR criado, com a branch, o commit, as linhas por área e os totais, preservada como foi gravada) e `pricesAsOf` (data da tabela de preços). Cada PR novo (`gh pr create`) acrescenta sua entrada em `prs`, marca a sessão em `sessions[id].prs`, faz um commit só com esse arquivo ("Registro de uso de IA do PR #n") e o envia à branch do PR. A seção do PR traz também a linha "Acumulado do projeto", vinda de `totals`. Para preencher as sessões passadas, `node .claude/hooks/ai-usage.mjs ledger` varre todos os transcripts do projeto (modo manual, sem stdin). Um array antigo é migrado sozinho para `prs`.

A seção fica entre `<!-- ai-usage:start -->` e `<!-- ai-usage:end -->`; o resto da descrição não é tocado, e a IA não escreve nem apaga a seção à mão. Os arquivos temporários ficam fora do Git. Só contagens saem: nenhum prompt, conteúdo de mensagem ou segredo. Se algo falhar, o hook fica em silêncio e não bloqueia o trabalho.

No fim de cada turno (`Stop`), o mesmo bloco é atualizado no plano da branch: a branch `feat/rq0001-...` atualiza `docs/planos/RQ0001-*.md`, se o plano já existir. Sem plano, o hook não cria arquivo. O plano é criado à mão pelo `harness-optimizer`, com a numeração `RQ` de quatro dígitos descrita em `docs/planos/README.md`.

## 9. Casos reais

### Caso 1: requisito de ponta a ponta (REQ5, login do produtor)

**Contexto.** O REQ5 exige no máximo 10 tentativas de login por e-mail a cada 15 minutos. Da 11ª em diante, a resposta é 429 com `Retry-After`, sem conferir a senha, igual para e-mail existente e inexistente (RN12).

**Como a estrutura conduz.** A skill `full-cycle` força os quatro níveis de teste. O cenário de limite vira teste unitário (contagem e janela), integrado (tentativas gravadas no PostgreSQL real), funcional em Gherkin ("Dado 10 tentativas de login com "ana@produtora.com.br" nos últimos 15 minutos...") e k6. A regra fica registrada como decisão no próprio requisito, e o `orchestrator` a carrega como contexto fixo.

**Diferencial.** A regra de negócio vira teste em todos os níveis, não só o caminho feliz. E o push não sai sem as suítes verdes.

### Caso 2: a branch reaproveitada (REQ1 e REQ2)

**Contexto.** O REQ2 saiu na branch do REQ1, e um PR misturou dois trabalhos.

**Como a estrutura reagiu.** A correção virou regra no `CLAUDE.md` ("Ciclo de cada trabalho": `git switch main && git pull` e branch nova; um trabalho, um PR; o usuário valida antes do próximo). Hoje o caso também está na memória, em `gotchas/branch-reaproveitada-mistura-trabalhos.md`, com o porquê.

**Diferencial.** A regra guarda o motivo, então uma sessão futura entende a intenção e não só a ordem.

### Caso 3: a camada de feature flag que entrou e saiu

**Contexto.** Uma camada de feature flag foi trazida de um projeto de referência sem que o requisito pedisse, e teve de ser removida.

**Como a estrutura reagiu.** Virou o princípio "antes de adicionar uma estrutura, avalie se ela é realmente necessária", que está no `CLAUDE.md`, no `standards.md` e nos sinais de alerta do `architect` ("estrutura sem requisito que a peça"). Hoje seria um guardrail em `_rules/guardrails/` e chegaria a todo subagente pelo resumo.

**Diferencial.** Um erro de julgamento vira critério de revisão de outro agente: o arquiteto passa a barrar o que o desenvolvedor poderia trazer.

### Caso 4: push sem testes barrado

**Contexto.** A IA termina uma alteração em `src/` e tenta `git push`.

**O que acontece.** O `bash-guard` compara a impressão digital do código com a do último `run-tests.sh all` verde. Se diferem, nega: "N arquivo(s) de código mudaram desde o último run-tests.sh all verde". Se a cobertura do código alterado está abaixo de 80%, que é o limite do quality gate do Sonar, também nega e aponta onde ver as linhas descobertas.

**Diferencial.** A regra "rode os testes antes do PR" deixou de depender da IA lembrar.

### Caso 5: armadilha descoberta e gravada (MSIX)

**Contexto.** Na instalação do ai-memory, o Claude Desktop, que é um pacote MSIX, redirecionou `%LOCALAPPDATA%\ai-memory` para o cache privado do pacote. A memória sumiria num reset do app e ficaria invisível fora dele.

**Como a estrutura reagiu.** A correção foi aplicada (dados em `%USERPROFILE%\.ai-memory`, via `AI_MEMORY_DATA_DIR`), automatizada (`project-memory/scripts/setup.ps1`) e gravada em `gotchas/msix-claude-desktop-virtualiza-localappdata.md`, com a nota de que vale para qualquer CLI instalado pela IA.

**Diferencial.** A próxima vez que um agente instalar uma ferramenta com dados locais, um `memory_query "LOCALAPPDATA"` devolve a armadilha antes do erro.

### Caso 6: continuidade entre sessões

**Contexto.** Uma sessão termina no meio de um requisito, ou o contexto é compactado num trabalho longo.

**O que acontece.** No fim da sessão, o ai-memory gera um handoff (onde parou, perguntas abertas, próximos passos). A próxima sessão o recebe no `SessionStart`. Depois de uma compactação, a sessão recebe uma âncora com o pedido original e os últimos prompts, que vale mais que o resumo da compactação.

**Diferencial.** "Continue de onde parou" funciona sem você recontar o contexto.

### Caso 7: log da esteira trocado por relatório

**Contexto.** A esteira falha num teste integrado.

**O que acontece.** A IA não lê o log. `gh run view --log` é bloqueado e trocado por `node .claude/skills/pipeline-status/scripts/ci-report.mjs <pr>`, que devolve o teste que falhou, a mensagem e o quality gate (`new_coverage: 72 (limite LT 80)`). A IA reproduz com `local-tests` e o filtro do teste.

**Diferencial.** Dezenas de linhas no lugar de milhares, com a mesma informação útil.

### Caso 8: memória desconectada e o site bloqueado na faculdade (REQ15)

**Contexto.** O usuário relatou que ninguém no Wi-Fi da faculdade abria `ntix.com.br`: o filtro marcava o site como grayware. Na mesma sessão, o MCP do ai-memory abriu com `CONNECTION_CLOSED`.

**O que a estrutura fez.** O orquestrador investigou o domínio com `curl` e leu `gateway/` e `web/`, levantando dez sinais de má reputação (vitrine em demonstração parecendo loja falsa, soft-404, sem cabeçalhos, domínio novo). O resultado virou o REQ15, o agente `security-reviewer` e a skill `grayware-check`, cujo script verifica os sinais sem a IA ler respostas HTTP inteiras. No ai-memory, o problema era a virtualização do `%LOCALAPPDATA%` no Claude Desktop: o bridge lia outro token. O hook `ai-memory-check` corrige o MCP e sobe o servidor em toda sessão.

**Diferencial.** Uma reclamação vaga ("o site é bloqueado") virou um diagnóstico verificável e uma correção que o script confirma depois do deploy.

### Caso 9: a squad que aprendeu a trabalhar em paralelo (Supervisor Pattern)

**Contexto.** O fluxo era em fila: o arquiteto desenhava, o desenvolvedor implementava e só depois o `test-engineer` começava. O front e a documentação de negócio não tinham dono, rodar os testes dependia de a IA lembrar e não havia como saber quanto de IA cada PR consumia.

**O que a estrutura fez.** O próprio trabalho de mudança foi feito no padrão novo. O supervisor confirmou na documentação do Claude Code o que os hooks podiam fazer (por um subagente em segundo plano) e abriu três frentes do `harness-optimizer` ao mesmo tempo, com raias separadas: agentes e skills, hooks de raia e testes, e observabilidade. Enquanto elas trabalhavam, o supervisor gravou as regras e o catálogo do harness no ai-memory e atualizou este guia. A revisão encontrou um caso que nenhuma frente tinha testado: a regra do documento de funcionalidade não negava nesta branch porque o próprio modelo em `docs/funcionalidades/` contava como documento. O teste foi refeito com o modelo afastado, e a negação apareceu.

**Diferencial.** As frentes andaram ao mesmo tempo sem conflito porque cada uma só podia escrever na sua raia. O resultado já mede a si mesmo: este PR traz na descrição o uso de IA que o produziu.

## 10. Linha do tempo da evolução

```mermaid
timeline
    title Evolução da estrutura de IA
    section Fundação
        REQ1 a REQ14 (PRs 6 a 28) : CLAUDE.md e skills business-requirement, full-cycle, frontend-integration, local-tests
    section Processo que aprende
        PR 29 : skill self-improvement e guardrails
        PR 30 : squad multiagente (orchestrator, architect, dotnet-developer, test-engineer, harness-optimizer)
    section Eficiência
        PR 31 : economia de token (bash-guard, pipeline-status, cobertura de 80%)
        PR 32 : CodeGraph (RFC 0012)
    section Memória
        PR 34 : ai-memory (RFC 0013), skill project-memory, resumo para subagentes, este guia
    section Segurança
        REQ15 : agente security-reviewer e skill grayware-check
        REQ15 : hook ai-memory-check (MCP conectado em toda sessão)
    section Paralelismo
        Supervisor Pattern : frentes em paralelo, react-developer, docs-writer, raias (lane-guard)
        Supervisor Pattern : testes sozinhos (agent-verify, stop-tests), uso de IA no PR (ai-usage), catálogo do harness
        REQ17 : agente gateway-developer (raia gateway/)
        2026-12-20 : cabeçalhos do Nginx checados pelos includes (headers-conf.sh) e regra no security-reviewer: falso positivo de "sem cabeçalho" no REQ18
        2026-12-20 : histórico de uso de IA com custo acumulado por sessão e total do projeto (ai-usage ledger)
        2026-12-20 : raia do docs-writer inclui docs/jornadas/ (personas e jornadas com status, endpoints e pontos faltantes)
        2026-12-20 : REQ18 : padrão de erro com refusal em code-patterns.md e keepRefusal/notificationsOf na skill frontend-integration
        2026-12-05 : agente pipeline-creator (esteira), skill rest-routes, planos RQ em docs/planos/ com uso de IA a cada turno
        2026-12-05 : regras de ambiente viram hook (bash-guard: branch mergeada, dependência sem RFC, npx na esteira); ai-memory guarda só o porquê
        2026-12-01 : squad inteira em Haiku 5.5 com esforço baixo (pedido do usuário)
        2026-12-01 : regra "sem tipo primitivo sem objeto de valor" nos padrões de full-cycle e nos agentes (dotnet-developer, test-engineer, architect)
```

| PR | O que entrou | Que problema resolveu |
|---|---|---|
| #6 a #28 | `CLAUDE.md`, skills de requisito, ciclo completo, front e testes locais | A IA precisava de um processo repetível por requisito |
| #29 | `self-improvement` | Correções do usuário se perdiam entre conversas |
| #30 | Squad multiagente (base ECC) | Um agente só misturava planejar, implementar e testar, sempre no modelo mais caro |
| #31 | `bash-guard`, `pipeline-status`, cobertura mínima | Leitura de saídas longas e PRs abertos sem testes |
| #32 | CodeGraph | Cada agente varria o repositório inteiro |
| #34 | ai-memory, `project-memory`, este guia | Sem memória entre sessões, sem busca no que foi aprendido, subagentes sem as regras |
| REQ15 | `security-reviewer`, `grayware-check` | O domínio aparecia como grayware e não havia revisão de segurança nem verificação de reputação |
| Supervisor Pattern | `react-developer`, `docs-writer`, `lane-guard`, `agent-verify`, `stop-tests`, `ai-usage`, catálogo do harness, `docs/funcionalidades/` | Trabalho em fila, front e documentação de negócio sem dono, testes dependentes de lembrar e nenhuma medida do uso de IA por PR |
| REQ17 | `gateway-developer` | O gateway Nginx não tinha dono: rotas, rate limit e cabeçalhos ficavam com o supervisor |
| REQ17 | `bash-guard` (comando da esteira local) | A IA narrava a rodada da esteira e lia o log inteiro; agora recebe uma linha com o comando que grava o log e devolve só `exit=` e os resumos |
| RQ#0001 | `pipeline-creator`, skill `rest-routes`, `docs/planos/`, uso de IA no plano (`ai-usage`) | A esteira não tinha dono nem documento por job, rotas saíam com verbo da tela, e o custo do trabalho ficava só no PR |
| REQ18 | Erro com `refusal` em `code-patterns.md`; `keepRefusal`/`notificationsOf` em `frontend-integration` | Recusa de check-in precisava de dados (outro evento, quem validou) que a notificação só code/message não carrega, e a tela inventava texto |
| REQ18 | Regra de correção do Sonar em `pipeline-status`, `dotnet-developer` e `react-developer` | Correções de issue trouxeram padrão novo (injeção por construtor, records aninhados), revertido pelo supervisor |
| 2026-12-05 | `hooks/lib/locks.mjs` (trava no `bash-guard` e preflight do `run-tests.sh`), stamp do `npm ci` | Vite em `web/` ou WebApi local deixavam `node_modules` e `src/WebApi/bin` pela metade; a falha aparecia só depois, em tsc, vitest ou build |

## 11. Diferenciais

O que esta estrutura tem além de "abrir o Claude Code e pedir":

| Diferencial | Como funciona | Ganho |
|---|---|---|
| **Papéis separados** | Cada agente tem raia, ferramenta e briefing próprios; o modelo é o mesmo (Haiku 5.5, esforço baixo) desde 2026-12-01 | Custo menor; a qualidade vem do contrato, da raia e da verificação, não do modelo mais caro |
| **Regras chegam a todos os agentes** | O resumo do ai-memory é injetado na sessão e em cada subagente | Um guardrail novo vale na próxima delegação, sem editar agente |
| **Memória que se organiza sozinha** | Hooks capturam as sessões; as páginas têm tipo, links e relações (`fixes`, `causes`, `contradicts`) | Busca por relevância e continuidade sem esforço manual |
| **Mapa antes da busca** | O CodeGraph entrega os arquivos afetados no briefing | Menos tokens e subagentes que começam pelo lugar certo |
| **Erro vira mecanismo** | Escada guardrail → passo de skill → script ou hook → skill nova | O mesmo erro não depende de ser lembrado |
| **Verificação determinística** | Hooks negam push sem testes, sem cobertura ou sem documentação | Regras críticas não podem ser esquecidas |
| **Um fato, um lugar** | Fato novo na memória; a linha de base só muda quando é alterada | Nenhuma regra diverge em dois lugares |
| **Nada de estrutura sem requisito** | Dependência nova exige RFC; o arquiteto barra estrutura sem pedido | O repositório não acumula abstrações de outros projetos |
| **Documentação viva** | Este guia é atualizado no PR que muda a estrutura, e o hook confere | O entendimento acompanha a evolução |
| **Frentes em paralelo com raias** | O supervisor dispara código, testes, tela e documentação ao mesmo tempo; o `lane-guard` impede escrita fora da raia | Entrega mais rápida sem conflito entre agentes |
| **A experiência manda no contrato** | O contrato nasce da tela de demonstração; lacuna vira Contrato v2 para o backend | O front não improvisa em cima de uma API insuficiente |
| **Testes sem depender de lembrar** | `agent-verify` no fim de cada subagente e `stop-tests` no fim do turno | Nenhuma entrega termina com código sem compilar ou testes vermelhos |
| **Uso de IA medido** | `ai-usage` publica sessões, modelos, subagentes, linhas e tokens em cada PR | Custo e esforço visíveis por entrega |
| **Documentação de negócio junto com o código** | `docs-writer` em paralelo, com passada de consonância no fim | O cliente e o negócio entendem cada funcionalidade |

## 12. Glossário

| Termo | Significado |
|---|---|
| **Agente** | Uma instância de modelo de IA com papel, instruções e ferramentas próprias. Aqui, cada um é um arquivo em `.claude/agents/`. |
| **Trava de execução** | Processo que segura arquivo usado pelo build ou pelo install (Vite em `web/`, WebApi local em `src/WebApi/bin`). Um hook detecta e para o comando antes de ele falhar pela metade. |
| **Agente principal** | O agente que conversa com você na sessão. Aqui é o `orchestrator`. |
| **Subagente** | Agente chamado pelo principal para uma parte do trabalho. Começa sem o contexto da conversa e devolve um relato. |
| **Squad multiagente** | O conjunto de agentes que divide o trabalho: orquestrador, arquiteto, desenvolvedor, testes e otimizador do harness. |
| **ECC (Everything Claude Code)** | Repositório público de agentes e práticas para Claude Code, usado como base da squad e adaptado ao projeto. |
| **Modelo (Haiku 5.5)** | O "cérebro" de um agente. A squad usa Haiku 5.5 com esforço baixo; Opus ficou de fora para cortar custo de token. |
| **Esforço** | Quanto o modelo pensa antes de responder. Aqui todos rodam com esforço baixo. |
| **Contexto** | Tudo o que o modelo "vê" numa conversa: instruções, arquivos lidos, saídas de comando. É limitado e custa tokens. |
| **Token** | Unidade de texto que o modelo processa e pela qual se paga. Menos tokens desperdiçados significam mais foco e menos custo. |
| **Compactação** | Quando o contexto enche, a conversa é resumida. O resumo perde detalhes, e por isso a âncora do ai-memory existe. |
| **Harness** | Toda a estrutura em volta do modelo que guia o trabalho: `CLAUDE.md`, skills, agentes, hooks, memória, grafo e permissões. |
| **`CLAUDE.md`** | Arquivo de instruções do projeto, lido no início de toda sessão. |
| **Skill** | Receita para um tipo de trabalho (`.claude/skills/<nome>/SKILL.md`), carregada só quando o trabalho aparece. Pode ter `references/` e `scripts/`. |
| **Hook** | Comando que o Claude Code roda sozinho num evento (`SessionStart`, `PreToolUse`, `SubagentStart`...). Pode injetar contexto ou negar uma ação. |
| **`SessionStart`** | Evento de abertura da sessão. Aqui atualiza o grafo e injeta o resumo da memória e o handoff. |
| **`SubagentStart`** | Evento de início de um subagente. Aqui injeta o resumo de regras do ai-memory. |
| **`PreToolUse`** | Evento antes de uma ferramenta rodar. Aqui o `bash-guard` decide se o comando passa. |
| **`bash-guard`** | Hook que nega push e PR sem testes verdes, sem cobertura mínima ou sem a atualização deste guia, e troca o log da esteira pelo relatório compacto. |
| **MCP (Model Context Protocol)** | Padrão para ligar ferramentas externas a um agente. O ai-memory e o CodeGraph são servidores MCP. |
| **Ferramenta MCP** | Uma função exposta por um servidor MCP, como `memory_query` ou `codegraph_impact`. |
| **Permissão** | O que o agente pode fazer sem pedir confirmação (`.claude/settings.json`). Exclusão e limpeza da memória continuam pedindo. |
| **ai-memory** | Servidor local de memória para agentes: uma wiki em Markdown versionada em Git, com índice de busca e grafo de links (RFC 0013). |
| **Memória de curto prazo** | O que o ai-memory captura sozinho de cada sessão: observações, handoff e âncora pós-compactação. |
| **Memória de longo prazo** | Páginas duráveis gravadas de propósito: regras, decisões, armadilhas, conceitos, procedimentos e preferências. |
| **Memória de registro** | O lugar oficial onde um fato novo é gravado. Aqui é o ai-memory. |
| **Observação** | Um evento capturado pelos hooks (prompt, chamada de ferramenta, fim de sessão), já sanitizado. |
| **Handoff** | Resumo do fim de uma sessão (onde parou, próximos passos), entregue uma única vez à sessão seguinte. |
| **Âncora pós-compactação** | O pedido original e os últimos prompts, reinjetados depois de uma compactação. |
| **Resumo do projeto (briefing)** | Bloco com as páginas fixadas e de `_rules/` (até 9.000 caracteres), injetado na sessão e em cada subagente pelo `.ai-memory.toml`. |
| **`.ai-memory.toml`** | Marcador do repositório: fixa o escopo (`default/otaviovb-ntix-backend`) e liga o resumo. |
| **Escopo (workspace/project)** | Endereço do projeto na memória. Cada projeto tem o seu; `profile` vale para todos. |
| **Página** | Um arquivo Markdown da wiki da memória, com título, tipo (`kind`), camada (`tier`), tags, entidades e relações. |
| **`_rules/`** | Páginas de contexto permanente do projeto (padrões e decisões com o porquê). Entram sempre no resumo. A regra que deve ser cumprida mora no artefato (hook, skill ou regra de arquivo). |
| **`decisions/`** | Registros de decisão no formato ADR (contexto, decisão, consequências), fixados. |
| **`gotchas/`** | Armadilhas: algo que falhou de forma não óbvia e como contornar. |
| **`concepts/`** | Conhecimento de negócio ou de domínio que não é regra. |
| **`procedures/`** | Passo a passo operacional que se repete. |
| **`profile`** | Preferências pessoais do usuário que valem para todo projeto. |
| **Página fixada (pinned)** | Página que não decai com o tempo e entra no resumo. |
| **Decaimento** | O ai-memory reduz o peso de páginas episódicas que ninguém consulta, para a memória não inchar. |
| **Relação tipada** | Ligação com significado entre páginas: `fixes` (corrige), `causes` (causa), `contradicts` (contradiz). |
| **Entidade** | Nome real que liga páginas (`SlugValueObject`, `REQ5`, `bash-guard`). A busca por entidade acha páginas relacionadas mesmo sem a palavra exata. |
| **Guardrail** | Regra na negativa, verificável, nascida de uma correção do usuário ("Não abrir PR sem rodar `local-tests all`"). |
| **Escalada** | Subir uma regra para um mecanismo mais forte: guardrail → passo de skill → script ou hook → skill nova. |
| **Guardrail absorvido** | Guardrail que virou passo de skill, script ou hook. Sai do resumo e fica em `gotchas/absorvidos/` como histórico. |
| **Linha de base** | `standards.md` e `code-patterns.md`: os padrões versionados até 2026-11-28, válidos também para quem não tem a memória. |
| **Um fato, um lugar** | Princípio de que cada regra mora num só lugar, para não divergir. |
| **CodeGraph** | Grafo de símbolos, chamadas e referências do código, em `.codegraph/` (RFC 0012). |
| **Impacto (`impact`)** | Consulta ao grafo que devolve os arquivos afetados por um símbolo, agrupados por camada. |
| **Briefing** | O pedido autossuficiente que o orquestrador entrega a um subagente: requisito, arquivos afetados, páginas da memória e critério de pronto. |
| **Verificação determinística** | Checagem feita por programa, com a mesma resposta sempre, em vez de a IA ler e julgar. |
| **`local-tests`** | Skill e script que rodam na máquina as suítes da esteira, com PostgreSQL 18 no WSL. |
| **`pipeline-status`** | Relatório compacto da esteira e do Sonar. |
| **Esteira** | O CI do GitHub Actions com o SonarCloud. O PR só é liberado verde. |
| **Quality gate** | Critério do Sonar para aprovar o PR, como a cobertura do código novo de pelo menos 80%. |
| **RFC** | Documento em `docs/rfcs/` que justifica uma dependência nova: contexto, decisão, alternativas, consequências e como reverter. |
| **REQ** | Requisito de negócio em `backlog/REQn-*.md`. |
| **Clean Architecture** | A arquitetura do produto: Presentation → Application → Infra e Domain. |
| **Full cycle** | Entregar um requisito de ponta a ponta: endpoint, caso de uso, domínio, infra, quatro níveis de teste e PR com esteira verde. |
| **Grayware** | Software ou site "potencialmente indesejado": veredito heurístico de reputação dado por antivírus e filtros quando somam sinais fracos (domínio novo, loja sem identificação, cabeçalhos ausentes), sem malware encontrado. |
| **`gateway-developer`** | Agente que mantém o gateway Nginx (`gateway/`): rota publicada, rate limit, cabeçalhos; devolve rota pública, limite e caminho novo ao supervisor. |
| **`security-reviewer`** | Agente que revisa segurança, conformidade e reputação; só lê e relata, e achado CRÍTICO bloqueia o PR. |
| **OWASP Top 10** | Lista das dez categorias de vulnerabilidade web mais comuns, usada como roteiro da revisão. |
| **Hotspot** | Trecho que o Sonar marca como sensível à segurança e que precisa de revisão humana. |
| **Supervisor Pattern** | Arranjo em que um agente supervisor divide o trabalho, dispara os agentes trabalhadores em paralelo, é o único canal entre eles e integra os resultados. Aqui o supervisor é o `orchestrator`. |
| **Frente** | Uma parte do trabalho entregue a um subagente (código, testes, tela, documentação), que anda ao mesmo tempo que as outras. |
| **Fan-out** | Disparar várias frentes de uma vez, numa só mensagem e em segundo plano. |
| **Segundo plano** | Subagente que roda sem travar o supervisor; quando termina, o supervisor é avisado. |
| **`SendMessage`** | Mensagem do supervisor para um subagente que já existe, com o contexto dele preservado. É como o Contrato v2 chega a cada frente. |
| **Raia** | Pastas em que um agente pode escrever. Raias não se sobrepõem, e o `lane-guard` nega a escrita fora delas. |
| **Contrato (v1, v2)** | O acordo entre front e back: rotas, payloads, códigos de notificação, assinaturas e tipos do front. O v1 sai do `architect`; cada lacuna apontada pela tela gera uma versão nova. |
| **Lacuna de contrato** | Algo que a tela de demonstração precisa e a API não entrega. Volta ao supervisor; não é contornada no front. |
| **Design System** | Os componentes e tokens visuais do front, em `web/src/design-system/`. O `react-developer` só usa o que está lá. |
| **Documento de funcionalidade** | `docs/funcionalidades/REQn-*.md`: a funcionalidade explicada para o negócio, com experiência, regras e diagramas de sequência e de arquitetura. |
| **Jornada** | `docs/jornadas/`: o caminho de negócio que atravessa personas (Produtora, Cliente, Plataforma, Afiliado) e funcionalidades, com status (Implementada, Implementada Parcialmente, Não implementada) e pontos faltantes. |
| **`Stop`** | Evento de fim de turno do agente principal. Aqui roda o `stop-tests` e fecha o registro de uso. |
| **`SubagentStop`** | Evento de fim de um subagente. Aqui roda o `agent-verify` e registra o uso do subagente. |
| **`SessionEnd`** | Evento de fim da sessão. Aqui marca a sessão como encerrada no registro de uso. |
| **`PostToolUse`** | Evento depois de uma ferramenta rodar. Aqui o `ai-usage` atualiza a descrição do PR depois de `git push`, `gh pr create` ou `gh pr edit`. |
| **Transcript** | O arquivo JSONL em que o Claude Code grava cada mensagem da sessão e dos subagentes, com o modelo e os tokens de cada resposta. |
| **Tokens de cache** | Partes do contexto reaproveitadas entre chamadas: "cache lido" custa bem menos que entrada nova; "cache criado" é o que foi guardado para reuso. A seção de uso de IA do PR não os mostra em coluna, mas os inclui no custo estimado. |
| **Append-only** | Arquivo ou registro em que só se acrescenta: nada do que já foi gravado muda. É a regra de `prs` no histórico `.claude/ai-usage/history.json`; o custo de `sessions` é recalculado, porque a sessão continua depois do PR. |
| **Custo estimado** | Quanto a implementação custaria pelo preço de API de cada modelo, somando entrada, saída e cache. Aparece em US$ na seção de uso de IA de cada PR. |
| **Catálogo do harness** | Uma página do ai-memory por hook e por skill, em `procedures/harness/`, consultada antes de criar peça nova. |
| **Artefato aplicável** | Hook, skill ou regra de arquivo que faz a IA cumprir uma regra. Regra obrigatória mora aqui, porque a busca do ai-memory não é barreira; o ai-memory guarda só o porquê e o link. |
| **Retro** | Revisão curta no fim de cada trabalho atrás de desvio, retrabalho ou verificação manual que possa virar hook. |
| **Esteira** | O pipeline de integração e entrega do GitHub Actions (`.github/workflows/`): build, testes e análise a cada push. Só o `pipeline-creator` altera; cada job é documentado em `docs/pipeline/`. |
| **Plano (RQ#NNNN)** | O documento de um trabalho aprovado, em `docs/planos/RQNNNN-*.md`, com número `RQ` de quatro dígitos incremental. Recebe a seção de uso de IA a cada fim de turno. |
| **Convenção REST** | Regra de nomear rota pelo recurso: plural, identificador no caminho e sem verbo. Vive na skill `rest-routes` e é conferida pelo `architect` e pelo `gateway-developer`. |

## 13. Como manter este documento vivo

**Regra.** Todo PR que muda a estrutura de IA atualiza este guia. Isso inclui `CLAUDE.md`, `.claude/agents/`, `.claude/skills/`, `.claude/hooks/`, `.claude/settings.json`, `.mcp.json` e `.ai-memory.toml`. A regra é aplicada pelo `bash-guard`, não lembrada pela IA.

**O que atualizar:**

1. O diagrama ou a tabela da peça que mudou (seções 3 a 8). Agente novo, removido ou com papel alterado atualiza sempre o diagrama de agentes e a tabela de responsabilidades e raias da [seção 3.5](#35-supervisor-pattern-frentes-em-paralelo), além da página do catálogo do harness no ai-memory quando a peça é hook ou skill.
2. Um caso real, se a mudança nasceu de um problema concreto (seção 9).
3. Uma linha na [linha do tempo](#10-linha-do-tempo-da-evolução), com o PR e o problema que resolveu.
4. O [glossário](#12-glossário), para todo conceito novo.
5. A linha "Última atualização" no topo.

**Quem garante.** O hook `bash-guard` nega `git push` e `gh pr create` quando a branch muda arquivos da estrutura de IA em relação à `main` e não muda este arquivo. Correção de digitação que não muda conceito também passa por ele: basta atualizar a data no topo.

## 14. Mapa de arquivos

```text
CLAUDE.md                          regras gerais do projeto
.ai-memory.toml                    escopo da memória e resumo injetado
.mcp.json                          servidor MCP do CodeGraph
.claude/
  settings.json                    agente principal, hooks, permissões
  agents/                          orchestrator, architect, dotnet-developer, test-engineer, react-developer,
                                   docs-writer, harness-optimizer, security-reviewer, gateway-developer,
                                   pipeline-creator
  hooks/
    bash-guard.mjs                 testes, cobertura e documentação antes do push; log da esteira bloqueado
    lane-guard.mjs                 escrita só na raia de cada subagente
    agent-verify.mjs               compila src/ ou testa o front no fim do subagente
    stop-tests.mjs                 run-tests.sh all no fim do turno quando o código mudou
    ai-usage.mjs                   uso de IA (sessões, modelos, subagentes, linhas, tokens) na descrição do PR e no plano docs/planos/
    ai-memory-check.mjs            ai-memory conectado e aviso de peça sem página no catálogo
    codegraph-sync.mjs             atualiza o grafo no SessionStart e no SessionEnd
    lib/local-tests-state.mjs      impressão digital do código e do último run-tests verde
    lib/locks.mjs                  trava de processo (Vite em web/, WebApi local) e stamp do npm ci
  ai-usage/history.json            histórico do uso e do custo de IA: sessions (cumulativo), totals e prs (uma entrada por PR)
  .state/                          estado local fora do Git (testes verdes, uso de IA, log do stop-tests)
  skills/
    business-requirement/          escrever REQ
    full-cycle/                    implementar REQ (references: standards, code-patterns, testing)
    frontend-integration/          ligar o front à API
    local-tests/                   rodar as suítes na máquina
    pipeline-status/               relatório da esteira e do Sonar
    codegraph/                     grafo de código
    project-memory/                memória (scripts/setup.ps1)
    self-improvement/              guardrails
    rest-routes/                   convenção de rotas REST (architect, gateway-developer)
docs/
  arquitetura-de-ia.md             este guia
  funcionalidades/                 documentos de funcionalidade (modelo no README.md)
  planos/                          planos RQ#NNNN com uso de IA (README.md explica a numeração)
  pipeline/                        documentação da esteira, uma página por workflow (pipeline-creator)
  rfcs/0012, 0013                  CodeGraph e ai-memory

Fora do repositório (por máquina):
  %USERPROFILE%\.ai-memory\        dados da memória (wiki, índice, token)
  ~/.claude/settings.json          hooks do ai-memory
  ~/.claude.json                   servidor MCP ai-memory
  ~/.claude/skills/ai-memory-*     skills gerenciadas do ai-memory
```
